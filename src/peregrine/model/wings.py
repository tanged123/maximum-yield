"""The swing wing: python3 wings.py <work> <folder> writes wings.bin there. Needs hull.npz, which hull.py leaves in <work>.

With its wings spread the aircraft wears the Huntsman's own shapes. While they move, and as long as they are swept, the plugin draws
the pieces made here instead. Each side is cut along a line from the kink of the leading edge to the corner of the trailing edge:

- The wing outside the line is rigid. It turns about a pivot inside the hull, with a tongue that reaches in under the hull's skin.
- The hull inside the line stays, and its skin gives way a little where the wing needs room.
- A plate above and one below slide out of the hull over the wing before it turns. They end in a rounded lip that stands clear of it.
- Dark strips follow the leading and the trailing edge round the bend between hull and wing.

What changes its shape is stored at a number of stages, and the game mixes neighbouring ones. The first stages move the plates, the
others turn the wing. The pieces of the hull are the author's, cut in two, so wings.bin stays out of the repository like hull.bin.

Everything is in the aircraft's axes and metres (x right, y up, z ahead). In plan views a point is (x, z) on the right side."""
import os
import struct
import sys

import bpy  # noqa: F401  (Blender as a module: it brings mathutils)
import numpy as np
from mathutils.bvhtree import BVHTree
from scipy.ndimage import binary_closing, binary_erosion, distance_transform_edt, gaussian_filter, map_coordinates, maximum_filter, median_filter
from scipy.spatial import cKDTree

import export
import pack
import paint
from joint import (CUT, HULL_EDGE, KINK, LEAN, PIVOT, SWEEP, WING_EDGE, WING_TAIL, along_cut, along_tail, off_cut, off_tail, outside_cut, smooth,
                   tail_of_hull)

LEADING, TRAILING = .46, .15                    # widths of the dark strips
TIP_NARROWER = .14                              # the leading strip narrows by this share towards the tip
LIP, THICK = .045, .026                         # how far a plate's end stands above the wing, and how thick it is there

PLATES_UNTIL = .2                               # SwingWing.cs has the same: until then the plates move, after that the wing turns
STAGES = [(g, 0.) for g in (.15, .35, .65, 1.)] + [(1., s / 8) for s in range(1, 9)]
FIRST = (1e-3, 0.)                              # the plates still in the hull

HULL, PARTS = 0, 1                              # which picture a piece wears
STILL, MOVED = 2e-4, .01                        # smaller changes of place and direction are left out
PLACES, DIRECTIONS = 10000, 15000               # changes are stored as whole numbers: tenths of a millimetre, for example

HULL_SIDE = ('NX_Wing_Root_*', 'NX_Elevon_Inner_*_Mesh', 'NX_Wing_Mid_*', 'NX_Slat_Inner_*_Mesh', 'NX_Slat_Mid_*_Mesh', 'NX_Wing_LERX_*')
WING_SIDE = ('NX_Wing_Outer_*', 'NX_Elevon_Outer_*_Mesh', 'NX_Elevon_OuterUpper_*_Mesh', 'NX_Elevon_OuterLower_*_Mesh', 'NX_Slat_Outer_*_Mesh',
             'NX_Tiperon_*_Mesh')

def tongue(z):
    """How far the wing reaches in behind the cut."""
    return .35 * np.clip((CUT[0, 1] - z) / 6, 0, 1)


def turned(x, z, sweep):
    a = SWEEP * sweep
    dx, dz = x - PIVOT[0], z - PIVOT[1]
    return PIVOT[0] + dx * np.cos(a) + dz * np.sin(a), PIVOT[1] - dx * np.sin(a) + dz * np.cos(a)


def turn_matrix(sweep):
    """What SwingWing.cs does with the wing: about the pivot, first round the vertical axis, then leaning up towards the tail."""
    a, b = SWEEP * sweep, LEAN * sweep
    yaw = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    lean = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
    return lean @ yaw


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


# ---- heights of the wing on a grid, right side
STEP = .04
GX, GZ = np.meshgrid(np.arange(2.4, 11.4, STEP), np.arange(-11.6, 2., STEP), indexing='ij')


def filled(grid):
    nearest = distance_transform_edt(np.isnan(grid), return_distances=False, return_indices=True)
    return grid[nearest[0], nearest[1]]


def at(grid, x, z, missing=np.nan):
    known = ~np.isnan(grid)
    where = [(np.atleast_1d(x) - GX[0, 0]) / STEP, (np.atleast_1d(z) - GZ[0, 0]) / STEP]
    weight = map_coordinates(known.astype(float), where, order=1, cval=0)
    value = map_coordinates(np.where(known, grid, 0), where, order=1, cval=0)
    return np.where(weight > .5, value / np.maximum(weight, 1e-6), missing)


def tree(pieces):
    corners, triangles, count = [], [], 0
    for p in pieces:
        corners.append(p.v)
        triangles.append(p.t + count)
        count += len(p.v)
    return BVHTree.FromPolygons(np.concatenate(corners).tolist(), np.concatenate(triangles).tolist())


def cast(surface, plan, up):
    """Height of a surface at these points of the plan, seen from above (up = 1) or from below (-1)."""
    out = np.full(plan.shape[:-1], np.nan)
    for i in np.ndindex(out.shape):
        hit = surface.ray_cast((plan[i][0], 5 * up, plan[i][1]), (0, -up, 0))[0]
        if hit and abs(hit[1]) < 2:
            out[i] = hit[1]
    return out


def highest(surface, plan, up, finer=3):
    """The highest of what lies under each patch between the points, not only under the points themselves."""
    n, m = plan.shape[:2]
    rows, columns = np.meshgrid(np.arange((n - 1) * finer + 1) / finer, np.arange((m - 1) * finer + 1) / finer, indexing='ij')
    dense = np.stack([map_coordinates(plan[..., i], [rows, columns], order=1) for i in (0, 1)], -1)
    height = up * cast(surface, dense, up)
    return maximum_filter(np.where(np.isnan(height), -9, height), 2 * finer - 1)[::finer, ::finer]


def draped(y, low, width, counts=None):
    """The smoothest surface near y that is nowhere below low."""
    weight = np.ones(y.shape) if counts is None else counts[:, None] * np.ones(y.shape[1])
    total = np.maximum(gaussian_filter(weight, width, mode='nearest'), 1e-6)
    for _ in range(12):
        y = np.maximum(gaussian_filter(y * weight, width, mode='nearest') / total, low)
    y = gaussian_filter(y * weight, width, mode='nearest') / total
    return y + gaussian_filter(maximum_filter(np.maximum(low - y, 0), (9, 5)), (3, 1.5), mode='nearest')


class Piece:
    """A shape with its corners v, normals n, places in the picture uv and triangles t. side is 1, -1, or 0 for one that the game also
    draws mirrored. A turning piece belongs to the wing, but v and n are always where they are on the aircraft."""

    def __init__(self, part, sheet, v, n, uv, t, side=0, turns=False):
        self.part, self.sheet, self.v, self.n, self.uv, self.t, self.side, self.turns = part, sheet, v, n, uv, t, side, turns

    def like(self, **changed):
        new = Piece(self.part, self.sheet, self.v, self.n, self.uv, self.t, self.side, self.turns)
        new.__dict__.update(changed)
        return new


def cut(piece, distance):
    """The piece outside and inside of the line where distance(corners) is 0, on the same corners."""
    v, n, uv = [piece.v], [piece.n], [piece.uv]
    d = distance(piece.v)
    d = np.where(abs(d) < 1e-5, 0, d)
    count, sides = len(d), {1: [], -1: []}
    here = d[piece.t]
    outer, inner = (here > 0).any(1), (here < 0).any(1)
    for a, b, c in piece.t[outer & inner]:
        ring = []
        for p, q in ((a, b), (b, c), (c, a)):
            ring.append((p, np.sign(d[p])))
            if d[p] * d[q] < 0:
                f = d[p] / (d[p] - d[q])
                for values in (v, n, uv):
                    values.append((values[0][p] + (values[0][q] - values[0][p]) * f)[None])
                ring.append((count, 0))
                count += 1
        for side, out in sides.items():
            r = [i for i, s in ring if s * side >= 0]
            out += [(r[0], r[j], r[j + 1]) for j in range(1, len(r) - 1)]
    both = [piece.like(v=np.concatenate(v), n=np.concatenate(n), uv=np.concatenate(uv), t=np.concatenate([piece.t[whole], np.array(sides[side], int).reshape(-1, 3)]))
            for side, whole in ((1, ~inner), (-1, inner & ~outer))]
    return both


def finer(piece, where, longest):
    """Splits triangles there until no edge is longer than this, so that they can bend. Both triangles of an edge are split."""
    v, n, uv, t = piece.v, piece.n, piece.uv, piece.t
    for _ in range(9):
        length = np.stack([np.linalg.norm(v[t[:, (i + 1) % 3]] - v[t[:, i]], axis=1) for i in range(3)], 1)
        split = (length.max(1) > longest) & where(v[t].mean(1))
        if not split.any():
            break
        i = length.argmax(1)
        rows = np.arange(len(t))
        wanted = {tuple(e) for e in np.sort(np.stack([t[rows, i], t[rows, (i + 1) % 3]], 1), 1)[split]}
        middle, new, keep, added = {}, [], np.ones(len(t), bool), []
        for row, corners in enumerate(t):
            found = [k for k in range(3) if (min(corners[k], corners[(k + 1) % 3]), max(corners[k], corners[(k + 1) % 3])) in wanted]
            if not found:
                continue
            k = max(found, key=lambda k: length[row, k])
            a, b, c = corners[k], corners[(k + 1) % 3], corners[(k + 2) % 3]
            edge = (min(a, b), max(a, b))
            if edge not in middle:
                middle[edge] = len(v) + len(added)
                added.append(edge)
            keep[row] = False
            new += [(a, middle[edge], c), (middle[edge], b, c)]
        a, b = np.array(added).T
        v, n, uv = (np.concatenate([values, (values[a] + values[b]) / 2]) for values in (v, n, uv))
        t = np.concatenate([t[keep], np.array(new)])
    return piece.like(v=v, n=n, uv=uv, t=t)


def tidy(piece):
    """Without corners that no triangle uses."""
    used, index = np.unique(piece.t.ravel(), return_inverse=True)
    return piece.like(v=piece.v[used], n=piece.n[used], uv=piece.uv[used], t=index.reshape(-1, 3))


def on_patch(count, patch):
    return export.plain(np.zeros((count, 3)), patch)


def ribbon(part, v, up, uv, turns=False, normals_of=None):
    """A strip over a grid of corners. normals_of limits which columns say what is outside: a rolled lip faces every way."""
    rows, columns = v.shape[:2]
    n = unit(np.cross(np.gradient(v, axis=0), np.gradient(v, axis=1)))
    if normals_of is None:
        n *= np.where(n[..., 1:2] * up < 0, -1, 1)
    else:
        n *= np.where(np.median(n[:, 2:normals_of - 2, 1], axis=1) * up < 0, -1, 1)[:, None, None]
    n[np.linalg.norm(n, axis=-1) < .5] = (0, up, 0)
    a = (np.arange(rows - 1)[:, None] * columns + np.arange(columns - 1)).ravel()
    t = np.concatenate([np.stack([a, a + 1, a + columns + 1], 1), np.stack([a, a + columns + 1, a + columns], 1)])
    return Piece(part, PARTS, v.reshape(-1, 3), n.reshape(-1, 3), uv, t, turns=turns)


class Joint:
    def __init__(self, work):
        data = np.load(f'{work}/hull.npz')
        names = list(data['names'])

        def of_hull(pattern, side):
            t = data['triangles'][data['part'] == names.index(pattern.replace('*', side))]
            return tidy(Piece(pattern.replace('*', side), HULL, *(data[k].astype(float) for k in ('places', 'normals', 'uv')), t, 1 if side == 'R' else -1))

        own = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'parts.npz'))
        ours = [Piece(part[:-1] + '*', PARTS, v.astype(float), n.astype(float), uv, t) for part, _, v, n, uv, t in export.outer_wing(own).pieces if part.endswith('_R')]
        both = {side: {name: of_hull(name, side) for name in HULL_SIDE + WING_SIDE} for side in 'RL'}
        self.surface = list(both['R'].values()) + ours
        self.top, self.bottom = self.heights()
        self.nose_edge, self.wing_edge = self.edge_line(HULL_EDGE, -2.2, 0), self.edge_line(WING_EDGE, 0, 10.1)

        self.hull, self.wing = [], [p.like(turns=True) for p in ours]
        for pieces in both.values():
            self.wing += [pieces[name].like(turns=True) for name in WING_SIDE]
            for name in HULL_SIDE:
                outside = lambda v: outside_cut(abs(v[:, 0]), v[:, 2])
                _, hull = cut(pieces[name], outside)
                wing, _ = cut(pieces[name], lambda v: outside(v) + tongue(v[:, 2]))
                if len(hull.t):
                    self.hull.append(tidy(finer(hull, lambda p: abs(p[:, 0]) > 2.8, .13)))
                if len(wing.t):
                    self.wing.append(tidy(wing.like(turns=True)))
        self.hinges = [self.hinge(up) for up in (1, -1)]

    def heights(self):
        surface = tree(self.surface)
        plan = np.stack([GX, GZ], -1)
        both = []
        for up in (1, -1):
            height = cast(surface, plan, up)
            known = ~np.isnan(height)
            gaps = binary_closing(known, np.ones((5, 5))) & ~known      # the slots in front of the flaps
            height[gaps] = filled(height)[gaps]
            both.append(height)
        return both

    def edge_line(self, angle, start, end):
        """One leading edge: its direction, the direction inwards, places along it, and how far it really lies from the straight line."""
        forth, out = np.array([np.sin(angle), -np.cos(angle)]), np.array([np.cos(angle), np.sin(angle)])
        far, near = np.full(0, 0.), np.full(0, 0.)
        for p in self.surface:
            for i in range(3):
                a, b = p.v[p.t[:, i]][:, [0, 2]], p.v[p.t[:, (i + 1) % 3]][:, [0, 2]]
                for k in np.linspace(0, 1, 24):
                    q = a + (b - a) * k - KINK
                    far, near = np.r_[far, q @ forth], np.r_[near, q @ out]
        places = np.arange(start, end, .08)
        off = np.array([near[abs(far - q) < .05].max(initial=-9) for q in places])
        return forth, -out, places, gaussian_filter(np.where(abs(off) < .12, off, 0), 1.)

    def hinge(self, up):
        """Where the slot in front of the inner flap runs on the hull."""
        surface, found = tree([p for p in self.hull if p.side > 0]), []
        for x in np.arange(3.30, 5.40, .03):
            z = np.arange(tail_of_hull(x) + .45, -5.25, .0012)
            height = up * cast(surface, np.stack([np.full_like(z, x), z], -1), up)
            height = np.where(np.isnan(height), -9, height)
            slot = 12 + np.flatnonzero(height[12:-12] < np.minimum(height[:-24], height[24:]) - .002)
            if len(slot) and outside_cut(x, z[slot].mean()) < -.03:
                found.append((x, np.median(z[slot])))
        found = np.array(found)
        jumps = np.flatnonzero(abs(np.diff(found[:6, 1])) > .05)
        if len(jumps):
            found = found[jumps[-1] + 1:]
        found[:, 1] = median_filter(found[:, 1], 3, mode='nearest')
        return found

    # ---- one stage: how far the plates are out, and how far the wing has turned

    def room(self, plates, sweep):
        """Heights of the turned wing, and how far the hull's skin has to give way for it, above and below."""
        x, z = turned(GX, GZ, -sweep)
        here = outside_cut(x, z) > -tongue(z)
        rise = LEAN * sweep * (PIVOT[1] - GZ)
        top, bottom = (np.where(here, at(m, x, z), np.nan) + rise for m in (self.top, self.bottom))
        hull = ~np.isnan(self.top) & (outside_cut(GX, GZ) < .05)
        inwards = smooth((GX - 3.15) / .35)

        def give(needed):
            needed = np.maximum(np.where(hull, np.nan_to_num(needed + .022 * plates), 0), 0) * inwards
            return gaussian_filter(maximum_filter(needed, 7), 2.2)
        return top, bottom, give(top - self.top), give(self.bottom - bottom)

    def bent_hull(self, up, down):
        out = []
        slopes = np.gradient(up, STEP), np.gradient(down, STEP)
        for p in self.hull:
            v, n, x = p.v.copy(), p.n.copy(), abs(p.v[:, 0])
            top, bottom = at(self.top, x, v[:, 2]), at(self.bottom, x, v[:, 2])
            share = np.clip((v[:, 1] - bottom) / np.maximum(top - bottom, .01), 0, 1)
            share = np.where(np.isnan(share), n[:, 1] > 0, share)
            share = np.where(n[:, 1] > .3, 1, np.where(n[:, 1] < -.3, 0, share))
            v[:, 1] += share * at(up, x, v[:, 2], 0.) - (1 - share) * at(down, x, v[:, 2], 0.)
            for here, sign, slope in ((n[:, 1] > .3, 1, slopes[0]), (n[:, 1] < -.3, -1, slopes[1])):
                n[here, 0] -= (at(slope[0], x, v[:, 2], 0.) * np.sign(p.v[:, 0]) * p.n[:, 1] * sign)[here]
                n[here, 2] -= (at(slope[1], x, v[:, 2], 0.) * p.n[:, 1] * sign)[here]
            out.append(p.like(v=v, n=unit(n)))
        return out

    def dark_slots(self, hull, up, down):
        """Black behind the slot in front of the inner flap, and a line along it: the wing inside must not show through."""
        out = []
        here = np.s_[int((3. - GX[0, 0]) / STEP):int((5.45 - GX[0, 0]) / STEP), int((-7.35 - GZ[0, 0]) / STEP):int((-5.3 - GZ[0, 0]) / STEP)]
        half = np.maximum(filled(self.top) - filled(self.bottom), 0)[here] / 2
        for height, give, sign in ((self.top, up, 1), (self.bottom, down, -1)):
            inside = binary_erosion(~np.isnan(height) & (outside_cut(GX, GZ) < -.02), np.ones((5, 5)))[here].ravel()
            y = (sign * filled(height) + give)[here] - np.minimum(.012, half * .6)
            piece = ribbon('NX_Wing_Root_*', np.stack([GX[here], y * sign, GZ[here]], -1), sign, on_patch(y.size, 'dark'))
            out.append(piece.like(t=piece.t[inside[piece.t].all(1)]))
        surface = tree([p for p in hull if p.side >= 0] + out)
        for line, sign in zip(self.hinges, (1, -1)):
            across = unit(np.gradient(line, axis=0)) @ np.array([[0, 1], [-1, 0]])
            y = np.nanmax([sign * cast(surface, line + across * q, sign) for q in (-.02, -.014, .014, .02)], 0) + .0015
            width = .0042 * np.clip((len(line) - 1 - np.arange(len(line))) / 7, .05, 1)
            plan = line[:, None] + across[:, None] * (np.array([-1, 0, 1]) * width[:, None])[..., None]
            v = np.stack([plan[..., 0], np.repeat(y[:, None] * sign, 3, 1), plan[..., 1]], -1)
            out.append(ribbon('NX_Elevon_Inner_*_Mesh', v, sign, on_patch(3 * len(line), 'dark')))
        return out

    def turned_wing(self, sweep):
        turn, out = turn_matrix(sweep), []
        for p in self.wing:
            v, x = p.v.copy(), abs(p.v[:, 0])
            # What reaches into the hull is a little thinner, so that it never lies in the same plane as the skin above it.
            inside = np.clip(-outside_cut(x, v[:, 2]) / .06, 0, 1)
            off = v[:, 1] - (at(self.top, x, v[:, 2], 0.) + at(self.bottom, x, v[:, 2], 0.)) / 2
            v[:, 1] -= np.sign(off) * np.minimum(.02 * inside, .6 * abs(off))
            out.append(p.like(v=moved(v, turn, p.side), n=directed(p.n, turn, p.side)))
        return out

    def leading_path(self, sweep):
        """The leading edge in the plan, with directions inwards: along the hull, round the bend and along the wing. The number of points
        on each stretch never changes."""
        forth, inwards, places, off = self.nose_edge
        nose = KINK + forth * places[:, None] - inwards * off[:, None]
        w = KINK + self.wing_edge[0] * self.wing_edge[2][:, None] - self.wing_edge[1] * self.wing_edge[3][:, None]
        wing = np.stack(turned(w[:, 0], w[:, 1], sweep), 1)
        a = HULL_EDGE + SWEEP * (1 - sweep)
        along = np.array([np.sin(a), -np.cos(a)])
        start = np.array(turned(*KINK, sweep))
        across = forth[0] * along[1] - forth[1] * along[0]
        r = start - KINK
        corner = KINK + forth * ((r[0] * along[1] - r[1] * along[0]) / across if abs(across) > .02 else .149)
        nose, wing = nose[(nose - corner) @ forth < -.45], wing[(wing - corner) @ along > .45]
        k = np.linspace(0, 1, 26)[1:-1, None]
        bend = (1 - k) ** 2 * nose[-1] + 2 * k * (1 - k) * corner + k * k * wing[0]
        path = np.concatenate([evenly(nose, NOSE_ROWS), bend, evenly(wing, WING_ROWS)])
        t = unit(gaussian_filter(np.gradient(path, axis=0), (3, 0), mode='nearest'))
        return path, np.stack([t[:, 1], -t[:, 0]], 1)

    def trailing_path(self, plates, sweep):
        """The trailing edge near the corner in the same way, and where the bend is."""
        w0, w1 = (np.array(turned(x, np.polyval(WING_TAIL, x), sweep)) for x in (5.6, 8.1))
        along = unit(w1 - w0)
        on_hull = np.array([3.6, tail_of_hull(3.6)])
        corner = on_hull + along_tail * np.linalg.solve(np.array([along_tail, -along]).T, w0 - on_hull)[0]
        round_ = .02 + .38 * smooth(plates)
        a, b = corner - along_tail * round_, corner + along * round_
        first = corner - along_tail * (corner[0] - 2.95) / along_tail[0]
        k = np.linspace(0, 1, 26)[1:-1, None]
        path = np.concatenate([np.linspace(first, a, TAIL_ROWS), (1 - k) ** 2 * a + 2 * k * (1 - k) * corner + k * k * b, np.linspace(b, np.array(turned(7.8, np.polyval(WING_TAIL, 7.8), sweep)), TAIL_ROWS)])
        t = unit(gaussian_filter(np.gradient(path, axis=0), (2, 0), mode='nearest'))
        return path, np.stack([-t[:, 1], t[:, 0]], 1), TAIL_ROWS + 12

    def plates(self, plates, sweep, heights, gives, under):
        """The hull's skin over the wing, above and below, with its rounded lip."""
        out_by = smooth(plates)
        root = .05 + .11 * out_by
        inner, outer = hull_outline(-root, -root, .40), hull_outline(.012 + .35 * out_by, .004 + .12 * out_by, .45 + .35 * out_by)
        reach = np.linalg.norm(outer - inner, axis=1)
        across = (outer - inner) / reach[:, None]
        leading, trailing = self.leading_path(sweep)[0], self.trailing_path(plates, sweep)[0]
        away = lambda path, points: cKDTree(path).query(points)[0]
        surface, out = tree(under), []
        columns = np.linspace(0, 1, PLATE_COLUMNS)
        tries = np.linspace(0, 1, 90)
        field = inner[:, None] + (outer - inner)[:, None] * tries[None, :, None]
        taken = (away(leading, field) < LEADING - .07) | (away(trailing, field) < .05)
        beyond = (outside_cut(field[..., 0], field[..., 1]) > .02) | ((field - [4., tail_of_hull(4.)]) @ off_tail > .02)
        for height, wing, give, sign, shift in ((self.top, heights[0], gives[0], 1, paint.PLATE_TOP), (self.bottom, heights[1], gives[1], -1, paint.PLATE_BOTTOM)):
            # It ends where there is no wing under it any more, or where a dark strip begins.
            no_wing = np.isnan(at(wing, field[..., 0].ravel(), field[..., 1].ravel())).reshape(taken.shape) & beyond
            stop = no_wing | taken
            share = np.where(stop.any(1), tries[np.maximum(stop.argmax(1) - 1, 0)], 1.)
            shown = share * reach > np.where(np.arange(len(share)) < 170, .03, root + .01)
            plan = inner[:, None] + (outer - inner)[:, None] * (share[:, None] * columns)[..., None]
            flat = plan[..., 0].ravel(), plan[..., 1].ravel()
            base = sign * at(filled(height), *flat).reshape(plan.shape[:2]) + gaussian_filter(at(give, *inner.T, 0.), 3)[:, None]
            above_wing = at(gaussian_filter(maximum_filter(sign * filled(wing), 9), 2.5), *flat).reshape(plan.shape[:2])
            end = plan[:, -1]
            to_strip = np.minimum(away(leading, end) - LEADING, away(trailing, end) - TRAILING)
            lift = gaussian_filter((.001 + (LIP - .001) * smooth((to_strip - .04) / .45)) * smooth(min(1, plates * 3)), 2, mode='nearest')
            y = base + (above_wing - base) * smooth((columns - .25) / .75)
            low = np.where(shown[:, None], highest(surface, plan, sign), -9)
            y = draped(np.maximum(y, low), low, (3, 1), shown)
            y = np.where(shown[:, None], y + lift[:, None] * smooth((columns - .1) / .75), 0) + .003

            half = np.minimum(THICK, lift * .6) / 2
            angle = np.linspace(0, np.pi, 9)[1:]
            lip = end[:, None] + across[:, None] * (half[:, None] * np.sin(angle))[..., None]
            lip_y = y[:, -1:] - half[:, None] * (1 - np.cos(angle))
            length = np.maximum(share * reach, 1e-3)
            back = np.minimum(np.array([.03, .08, .16]), .45 * length[:, None])
            under_y = np.stack([np.interp(1 - back[k] / length[k], columns, y[k]) for k in range(len(y))]) - 2 * half[:, None]
            plan = np.concatenate([plan, lip, end[:, None] - across[:, None] * back[..., None]], 1)
            y = np.concatenate([y, lip_y, under_y], 1)
            # Rows without a plate wait inside the hull.
            plan[~shown] = inner[~shown][:, None]
            y[~shown] = base[~shown][:, :1] - .03
            x0, x1, z0, z1 = paint.PLATE
            worn = np.stack([np.clip(plan[..., 0], x0 + .02, x1 - .02), 0 * y, np.clip(plan[..., 1], z0 + .02, z1 - .02)], -1).reshape(-1, 3)
            piece = ribbon('NX_Wing_Root_*', np.stack([plan[..., 0], y * sign, plan[..., 1]], -1), sign, None, normals_of=PLATE_COLUMNS)
            chosen = np.arange(y.size).reshape(y.shape)[PLATE_KEEP].ravel()
            coarse = ribbon('NX_Wing_Root_*', piece.v[chosen].reshape(len(PLATE_KEEP), -1, 3), sign, export.from_above(worn[chosen], shift), normals_of=PLATE_COLUMNS)
            coarse.n = piece.n[chosen]
            out.append(coarse)
        return out

    def trailing_strip(self, plates, sweep, under):
        path, inwards, middle = self.trailing_path(plates, sweep)
        far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        depth = np.r_[0., .006, .02, .04, np.linspace(.06, TRAILING, 8)]
        wider = 1 + .45 * smooth(plates) * np.exp(-((far - far[middle]) / .28) ** 2)
        plan = path[:, None] + inwards[:, None] * ((depth - .004) * wider[:, None])[..., None]
        surface, sides = tree(under), []
        for sign in (1, -1):
            y = whole(sign * cast(surface, plan, sign), depth)
            low = highest(surface, plan, sign)
            sides.append(draped(np.maximum(y, low), low, (5, .7)) + .003)
        return closed(plan, sides, 2, [('NX_Wing_Root_*', False, np.s_[:TAIL_ROWS + 26]), ('NX_Wing_Outer_*', True, np.s_[TAIL_ROWS + 25:])])

    def leading_strip(self, sweep, pieces, plates):
        """The strip along the leading edge, and the pieces with their front edges tucked in under it."""
        path, inwards = self.leading_path(sweep)
        depth = np.r_[.0, .006, .02, .045, np.linspace(.07, LEADING, 16)]
        far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        narrow = 1 - TIP_NARROWER * smooth((far - far[-1] + 2.6) / 2.6)
        plan = path[:, None] + inwards[:, None] * ((depth - .006) * narrow[:, None])[..., None]
        everything, the_wing, sides = tree([p for p in pieces if p.side >= 0]), tree([p for p in pieces if p.turns and p.side >= 0]), []
        lower_tip = np.linalg.norm(plan - PIVOT, axis=-1) > 4.2      # the folding tip sits a little lower than the rest
        heights = [(whole(up * cast(everything, plan, up), depth), up * cast(the_wing, plan, up)) for up in (1, -1)]
        on_wing = np.all([~np.isnan(w[:, 4:9]).any(1) for _, w in heights], 0)[:, None]
        for (all_, w), up in zip(heights, (1, -1)):
            w = np.where(np.isnan(w), -9, w)
            low = np.where(w > -9, w, all_)
            y = np.where(on_wing, low + (all_[:, -1:] - low[:, -1:]) * smooth((depth - .06) / (LEADING - .06)), all_)
            w = np.where(on_wing, w, -9)
            y = gaussian_filter(np.maximum(y, np.where(lower_tip, maximum_filter(w, (9, 3)), -9)), (5, 0), mode='nearest')
            y = np.maximum(y, np.where(lower_tip, maximum_filter(w, 3), w))
            over = np.maximum(highest(tree(plates), plan, up) + .002 - y, 0)
            y += gaussian_filter(maximum_filter(over, (25, 5)), (9, 1.6), mode='nearest') * smooth((depth - .05) / .05)
            sides.append(y)
        front = gaussian_filter((sides[0][:, 3] - sides[1][:, 3]) / 2, 4)
        lift = .004 * smooth(far / .5)[:, None]                       # it begins flush with the paint that goes on to the nose
        for y, up in zip(sides, (1, -1)):
            y[:, 0] = up * front
            y[:, 1:] += lift

        nearest, tucked = cKDTree(path), []
        for p in pieces:
            q = np.stack([abs(p.v[:, 0]), p.v[:, 2]], 1)
            distance, k = nearest.query(q, distance_upper_bound=LEADING + .1)
            k = np.where(np.isfinite(distance), k, 0)
            inside = ((q - path[k]) * inwards[k]).sum(1) / narrow[k]
            here = np.flatnonzero(np.isfinite(distance) & (inside < LEADING - .004) & (k > 0) & (k < len(path) - 1))
            if len(here):
                v, k, inside = p.v.copy(), k[here], inside[here]
                back = np.maximum(.014 - inside, 0)[:, None] * inwards[k]
                v[here, 0] += np.where(v[here, 0] < 0, -1, 1) * back[:, 0]
                v[here, 2] += back[:, 1]
                column = np.interp(np.maximum(inside, .014) + .006, depth, np.arange(len(depth)))
                top, bottom = (map_coordinates(y, [k.astype(float), column], order=1) for y in sides)
                gap, middle = np.minimum(.010, (LEADING - inside) * .2), (top - bottom) / 2
                v[here, 1] = np.clip(v[here, 1], np.minimum(-bottom + gap, middle - .0005), np.maximum(top - gap, middle + .0005))
                p = p.like(v=v)
            tucked.append(p)
        bend = NOSE_ROWS + 24
        rows = np.r_[bend:bend + 40, bend + 40:len(path) - 1:4, len(path) - 1]
        return closed(plan, sides, 0, [('NX_Wing_LERX_*', False, np.arange(bend + 1)), ('NX_Wing_Outer_*', True, rows)]), tucked

    def stage(self, plates, sweep):
        """Every piece at this stage, always in the same order and with the same corners."""
        top, bottom, up, down = self.room(plates, sweep)
        hull = self.bent_hull(up, down)
        slots, wing = self.dark_slots(hull, up, down), self.turned_wing(sweep)
        right = [p for p in hull + slots + wing if p.side >= 0]
        plate = self.plates(plates, sweep, (top, bottom), (up, down), right)
        tail = self.trailing_strip(plates, sweep, right + plate)
        strip, tucked = self.leading_strip(sweep, hull + slots + wing + plate, plate)
        return tucked + tail + strip


NOSE_ROWS, WING_ROWS, TAIL_ROWS, PLATE_COLUMNS = 52, 320, 46, 18
PLATE_KEEP = np.r_[0:260:2, 261]


def evenly(path, count):
    far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    return np.stack([np.interp(np.linspace(0, far[-1], count), far, path[:, i]) for i in (0, 1)], 1)


def hull_outline(off_line, off_edge, bend):
    """A line in the plan at these distances outside the cut and outside the hull's trailing edge, with one round corner."""
    on_tail = np.array([4., tail_of_hull(4.)])
    start = CUT[0] + off_cut * off_line
    corner = start + along_cut * np.linalg.solve(np.array([along_cut, along_tail]).T, on_tail + off_tail * off_edge - start)[0]
    a, b = corner - along_cut * bend, corner - along_tail * bend
    end = on_tail + off_tail * off_edge - along_tail * ((4. - 2.95) / along_tail[0])
    k = np.linspace(0, 1, 52)[1:-1, None]
    return np.concatenate([start + (a - start) * np.linspace(.004, 1, 130)[:, None], (1 - k) ** 2 * a + 2 * k * (1 - k) * corner + k * k * b,
                           b + (end - b) * np.linspace(0, 1, 82)[:, None]])


def whole(y, depth):
    """Fills in where a strip hangs over nothing."""
    y = y.copy()
    for row in y:
        known = ~np.isnan(row)
        if known.sum() > 1:
            row[:] = np.interp(depth, depth[known], row[known])
    known = np.flatnonzero(~np.isnan(y).any(1))
    return np.stack([np.interp(np.arange(len(y)), known, column) for column in y[known].T], 1)


def closed(plan, sides, front, stretches):
    """The upper and lower half of an edge strip, which meet at its front, cut into stretches for hull and wing."""
    if front:
        middle = (sides[0][:, front] - sides[1][:, front]) / 2
        sides[0][:, 0], sides[1][:, 0] = middle, -middle
    out = []
    for y, up in zip(sides, (1, -1)):
        v = np.stack([plan[..., 0], y * up, plan[..., 1]], -1)
        n = ribbon('', v, up, None).n.reshape(v.shape)
        for part, turns, rows in stretches:
            piece = ribbon(part, v[rows], up, on_patch(y[rows].size, 'edge'), turns)
            piece.n = n[rows].reshape(-1, 3)
            out.append(piece)
    return out


def moved(v, turn, side):
    """Turns the wing's corners about the pivot; the left one the other way."""
    sign = np.array([-1 if side < 0 else 1, 1, 1])
    pivot = np.array([PIVOT[0], 0, PIVOT[1]])
    return ((v * sign - pivot) @ turn.T + pivot) * sign


def directed(n, turn, side):
    sign = np.array([-1 if side < 0 else 1, 1, 1])
    return (n * sign) @ turn.T * sign


def as_stored(pieces, sweep):
    """Turning pieces the way they are stored: with the wing spread."""
    back, out = turn_matrix(sweep).T, []
    for p in pieces:
        if p.turns:
            p = p.like(v=moved(p.v, back, p.side), n=directed(p.n, back, p.side))
        out.append(p)
    return out


def clockwise(first, last):
    """Unity draws triangles that are clockwise seen from outside. Some are flat at one stage, so the other one has a say as well."""
    vote = sum((np.cross(p.v[p.t[:, 1]] - p.v[p.t[:, 0]], p.v[p.t[:, 2]] - p.v[p.t[:, 0]]) * p.n[p.t].sum(1)).sum(1) for p in (first, last))
    return np.where(vote[:, None] >= 0, first.t, first.t[:, ::-1])


def make(work):
    """The pieces at the first stage, and for each of them which corners change and how, at every other stage."""
    joint = Joint(work)
    first = as_stored(joint.stage(*FIRST), 0)
    later = []
    for plates, sweep in STAGES:
        later.append(as_stored(joint.stage(plates, sweep), sweep))
        print(f'plates {plates:.0%}, wing {sweep:.0%}', flush=True)
    out = []
    for i, piece in enumerate(first):
        stages = [stage[i] for stage in later]
        if piece.sheet == PARTS:
            piece.t = clockwise(piece, stages[-1])
            piece.uv = stages[-1].uv     # the plates' paint has to go on from the hull's once they are out
        dv, dn = np.array([s.v - piece.v for s in stages]), np.array([s.n - piece.n for s in stages])
        # What is the same at all stages but the first simply starts there: it is under the strips from the beginning.
        if piece.turns and np.ptp(dv, axis=0).max(initial=0) < STILL * 5:
            piece.v, piece.n, dv, dn = stages[-1].v, stages[-1].n, dv * 0, dn * 0
        changing = np.flatnonzero((abs(dv).max((0, 2)) > STILL) | (abs(dn).max((0, 2)) > MOVED))
        out.append((piece, changing, dv[:, changing], dn[:, changing]))
    return out


def weight(plates, sweep):
    return plates * PLATES_UNTIL + sweep * (1 - PLATES_UNTIL)


def write(pieces, folder):
    data = b'PW01' + struct.pack('<ffi', PLACES, DIRECTIONS, len(STAGES)) + np.array([weight(*s) for s in STAGES], '<f4').tobytes() + struct.pack('<i', len(pieces))
    for p, changing, dv, dn in pieces:
        assert len(p.v) < 65536 and abs(dv * PLACES).max(initial=0) < 32767
        data += pack.text(p.part) + struct.pack('<BBbii', p.sheet, p.turns, p.side, len(p.v), p.t.size)
        data += np.c_[p.v, p.n, p.uv].astype('<f4').tobytes() + p.t.astype('<u2').tobytes()
        data += struct.pack('<i', len(changing)) + changing.astype('<u2').tobytes() + np.concatenate([dv * PLACES, dn * DIRECTIONS], -1).round().astype('<i2').tobytes()
    pack.write(f'{folder}/wings.bin', data)
    print(len(pieces), 'pieces,', sum(len(p.v) for p, *_ in pieces), 'corners,', sum(len(c) for _, c, *_ in pieces), 'of them change')


if __name__ == '__main__':
    source, target = sys.argv[1:]
    os.makedirs(target, exist_ok=True)
    write(make(source), target)
