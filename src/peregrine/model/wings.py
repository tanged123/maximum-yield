"""The swing wing: python3 wings.py <work> <folder> writes wings.bin there. Needs hull.npz, which hull.py leaves in <work>.

The plugin always draws the pieces made here in place of the Huntsman's own skin on its wings. Each side is cut along a line from the
kink of the leading edge to the corner of the trailing edge:

- The wing outside the line is rigid. It turns about a pivot inside the hull, with a tongue that reaches in under the hull's skin.
- The hull inside the line stays, and its skin gives way a little where the wing needs room.
- A plate above and one below belong to the hull and reach out over the wing, which slides in and out beneath them. They end in a
  rounded lip that stands clear of it.
- Dark strips follow the leading and the trailing edge. In front they are straight and stiff, with a hard corner between hull and wing.
  Behind, the hull's strip is a rim that never moves in the plan: it goes round a corner and runs out along the plates' ends, and the
  wing's strip, which is stiff too, slides out from under it.

Flaps and slats hang on the Huntsman's own and move with them while the wings are spread. Next to the plates they end early, at a
corner piece that stands still, so that they never hit a plate. The strips are divided in the same places.

What changes its shape is stored at a number of stages, and the game mixes neighbouring ones. The pieces of the hull are the author's,
cut in two, so wings.bin stays out of the repository like hull.bin.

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
from joint import (CUT, HULL_EDGE, HULL_TAIL, KINK, LEAN, PIVOT, SWEEP, WING_EDGE, WING_TAIL, along_cut, along_tail, off_cut, off_tail, outside_cut, smooth,
                   tail_of_hull)

LEADING, TRAILING = .46, .15                    # widths of the dark strips
HULL_AHEAD = 'NX_Intake_*'                      # the hull in front of the wing's root, where the fixed leading strip begins
NOSE_INSET = .047       # how far inside the corner's line the hull's own edge lies where the fixed strip begins
NOSE_NARROWER = .085                            # the fixed one begins as wide as the dark edge painted on the hull
TIP_NARROWER = .14                              # the leading strip narrows by this share towards the tip
TONGUE = .42                                    # how far the wing's leading strip reaches into the hull's
LIP, THICK = .045, .026                         # how far a plate's end stands above the wing, and how thick it is there

# How far the wing has turned; before the first of them it is spread. Closer where the plates' ends go round their bend.
STAGES = [.02, .035, .05, .065, .09, .125, .16, .2, .25, .31, .375, .5, .625, .75, .875, 1.]

HULL, PARTS = 0, 1                              # which picture a piece wears
STILL, MOVED = 2e-4, .01                        # smaller changes of place and direction are left out
PLACES, DIRECTIONS = 10000, 15000               # changes are stored as whole numbers: tenths of a millimetre, for example

HULL_SIDE = ('NX_Wing_Root_*', 'NX_Elevon_Inner_*_Mesh', 'NX_Wing_Mid_*', 'NX_Slat_Inner_*_Mesh', 'NX_Slat_Mid_*_Mesh', 'NX_Wing_LERX_*')
WING_SIDE = ('NX_Wing_Outer_*', 'NX_Elevon_Outer_*_Mesh', 'NX_Elevon_OuterUpper_*_Mesh', 'NX_Elevon_OuterLower_*_Mesh', 'NX_Slat_Outer_*_Mesh',
             'NX_Tiperon_*_Mesh')

FLAP_ENDS = -.37, .39                           # metres outside the cut: between these the flaps beside it stand still
FLAP_GAP = .004
SLATS = (('Inner', .665, 2.655), ('Mid', 2.785, 4.785), ('Outer', 4.915, 7.4))     # from where to where on the wing's leading edge
SLAT_COLUMN = 10                                # the strip bends here with the slats: the column at .226 m
TIP = 8.24                                      # x of the wing's fold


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

    def __init__(self, part, sheet, v, n, uv, t, side=0, turns=False, sweeping=False):
        self.part, self.sheet, self.v, self.n, self.uv, self.t, self.side, self.turns = part, sheet, v, n, uv, t, side, turns
        self.sweeping = sweeping        # only there while the wing moves or is swept

    def like(self, **changed):
        new = Piece(self.part, self.sheet, self.v, self.n, self.uv, self.t, self.side, self.turns, self.sweeping)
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


def end_wall(piece, distance):
    """Closes a cut piece where distance(corners) is 0: from its outline there to the middle between above and below."""
    at_cut = abs(distance(piece.v)) < 1e-5
    edges = np.concatenate([piece.t[:, [i, (i + 1) % 3]] for i in range(3)])
    edges = edges[at_cut[edges].all(1)]
    if not len(edges):
        return []
    ends = piece.v[edges]
    order = np.linspace(ends[..., 2].min(), ends[..., 2].max(), 60)
    low, high = np.full(60, 9.), np.full(60, -9.)
    for a, b in ends:
        a, b = (a, b) if a[2] <= b[2] else (b, a)
        here = (order >= a[2] - .03) & (order <= b[2] + .03)
        y = np.interp(order[here], [a[2], b[2] + 1e-9], [a[1], b[1]])
        low[here], high[here] = np.minimum(low[here], y), np.maximum(high[here], y)
    known = high > -9
    middle = np.interp(ends[..., 2], order[known], ((low + high) / 2)[known])
    v = np.concatenate([ends, np.stack([ends[..., 0], middle, ends[..., 2]], -1)], 1).reshape(-1, 3)
    a = np.arange(len(ends))[:, None] * 4
    t = np.concatenate([a + [0, 1, 3], a + [0, 3, 2]])
    # Seen from the side that was cut away.
    away = np.sign(np.median(distance(piece.v)))
    out = np.array([off_cut[0] * (-1 if piece.v[:, 0].mean() < 0 else 1), 0, off_cut[1]]) * -away
    n = np.repeat(out[None], len(v), 0)
    return [piece.like(sheet=PARTS, v=v, n=n, uv=on_patch(len(v), 'dark'), t=t)]


def divided(piece, line, moving, fixed):
    """A flap in two at this distance outside the cut: what still moves, and the corner that stands still and belongs to another part."""
    out = []
    for keeps, name, end in ((moving, None, line + moving * FLAP_GAP), (-moving, fixed, line)):
        distance = lambda v: outside_cut(abs(v[:, 0]), v[:, 2]) - end
        half = cut(piece, distance)[0 if keeps > 0 else 1]
        if len(half.t):
            half = tidy(half if name is None else half.like(part=name.replace('*', name_side(piece))))
            out += [half] + end_wall(half, distance)
    return out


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


def name_side(piece):
    return '*' if piece.side == 0 else 'R' if piece.side > 0 else 'L'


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
        self.ahead = of_hull(HULL_AHEAD, 'R')
        self.top, self.bottom = self.heights()
        self.nose_edge, self.wing_edge = self.edge_line(HULL_EDGE, -2.2, 0), self.edge_line(WING_EDGE, 0, 10.1)

        self.hull, self.wing = [], [p.like(turns=True) for p in ours]
        for pieces in both.values():
            self.wing += [self.under_ours(pieces[name], ours).like(turns=True) for name in WING_SIDE]
            for name in HULL_SIDE:
                flap = 'Elevon' in name
                outside = lambda v: outside_cut(abs(v[:, 0]), v[:, 2])
                _, hull = cut(pieces[name], outside)
                # Behind a flap the wing must not show when that moves.
                wing, _ = cut(pieces[name], lambda v: outside(v) + (np.minimum(tongue(v[:, 2]), -.03 - FLAP_ENDS[0]) if flap else tongue(v[:, 2])))
                if len(hull.t):
                    for piece in divided(tidy(hull), FLAP_ENDS[0], -1, 'NX_Wing_Root_*') if flap else [hull]:
                        self.hull.append(tidy(finer(piece, lambda p: abs(p[:, 0]) > 2.8, .13)))
                if len(wing.t):
                    self.wing.append(tidy(wing.like(turns=True, part='NX_Wing_Mid_' + name_side(pieces[name]) if flap else wing.part)))
        self.wing = [piece for p in self.wing for piece in (divided(p, FLAP_ENDS[1], 1, 'NX_Wing_Outer_*') if 'Elevon' in p.part else [p])]
        self.hull = [self.inside_rim(ahead_of(p, HULL_TAIL)) for p in self.hull]
        self.wing = [ahead_of(p, WING_TAIL) for p in self.wing]
        self.hull += self.ledge(HULL_TAIL, FLAP_ENDS[0], -1, 'NX_Wing_Root_*')
        self.wing += self.ledge(WING_TAIL, FLAP_ENDS[1], 1, 'NX_Wing_Outer_*')
        self.wing += self.corner_skin()
        self.edges, self.tail = self.leading_strips(), self.wing_tail()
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

    @staticmethod
    def under_ours(piece, ours):
        """The Huntsman's skin a little lower where our longer wing lies on it almost at the same height."""
        piece = finer(piece, lambda p: p[:, 2] < -5.4, .12) if 'Elevon' in piece.part else piece
        surface, v = tree(ours), piece.v.copy()
        plan = np.stack([abs(v[:, 0]), v[:, 2]], 1)
        for up in (1, -1):
            above = np.nan_to_num(up * cast(surface, plan, up), nan=9.) - up * v[:, 1]
            here = (piece.n[:, 1] * up > .3) & (above > -.012) & (above < .005)
            v[here, 1] += up * (above[here] - .005) * smooth((6.7 - plan[here, 0]) / .3)      # not at the drive's fairing
        return piece.like(v=v)

    def ledge(self, edge, line, way, part):
        """A dark strip inside the wing across the gap at the end of a flap, so that nobody can look through it."""
        end = np.array([crossing(edge, line), np.polyval(edge, crossing(edge, line))])
        path = end - along_cut * np.linspace(.03, 1.05, 30)[:, None]
        plan = path[:, None] + off_cut * way * np.array([-1, 3])[None, :, None] * FLAP_GAP
        middle = (at(self.top, *path.T) + at(self.bottom, *path.T)) / 2
        v = np.stack([plan[..., 0], np.repeat(middle[:, None], 2, 1), plan[..., 1]], -1)[~np.isnan(middle)]
        return [ribbon(part, v, up, on_patch(len(v) * 2, 'dark'), turns=way > 0) for up in (1, -1)]

    def corner_skin(self):
        """Skin on the wing beside its flap, where the Huntsman's slot ends and our longer wing begins: the rim leaves that place open."""
        share, out = np.meshgrid(np.linspace(0, 1, 34), np.linspace(-.03, FLAP_ENDS[1] - .006, 20), indexing='ij')
        # From under the wing's dark strip to just behind the slot.
        x = crossing(WING_TAIL, out)
        behind = CUT[1] + off_cut * out[..., None] - np.stack([x, np.polyval(WING_TAIL, x)], -1)
        first = (behind @ along_cut) + .16
        ahead = first + (.64 - first) * share
        plan = CUT[1] - along_cut * ahead[..., None] + off_cut * out[..., None]
        surface = tree([p for p in self.wing if p.side >= 0])
        # It lies on whatever is highest, and sinks into the wing at its front and back end.
        sink = .010 * (1 - smooth((ahead - first) / .06) * smooth((.64 - ahead) / .06))
        pieces = []
        for up in (1, -1):
            y = highest(surface, plan, up)
            y = np.where(y < -1, y.max(), y)
            y = up * (gaussian_filter(y, 2, mode='nearest') + .003 - sink)
            v = np.stack([plan[..., 0], y, plan[..., 1]], -1)
            pieces.append(ribbon('NX_Wing_Outer_*', v, up, export.from_above(v.reshape(-1, 3)), turns=True))
        return pieces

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
        surface, found = tree(self.surface), []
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

    # ---- one stage: how far the wing has turned

    def room(self, sweep):
        """Heights of the turned wing, and how far the hull's skin has to give way for it, above and below."""
        x, z = turned(GX, GZ, -sweep)
        here = outside_cut(x, z) > -tongue(z)
        rise = LEAN * sweep * (PIVOT[1] - GZ)
        top, bottom = (np.where(here, at(m, x, z), np.nan) + rise for m in (self.top, self.bottom))
        hull = ~np.isnan(self.top) & (outside_cut(GX, GZ) < .05)
        inwards = smooth((GX - 3.15) / .35)

        def give(needed):
            needed = np.maximum(np.where(hull, np.nan_to_num(needed + .022), 0), 0) * inwards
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
            out.append(piece.like(t=piece.t[inside[piece.t].all(1)], sweeping=True))
        surface = tree([p for p in hull if p.side >= 0] + out)
        for line, sign in zip(self.hinges, (1, -1)):
            across = unit(np.gradient(line, axis=0)) @ np.array([[0, 1], [-1, 0]])
            y = np.nanmax([sign * cast(surface, line + across * q, sign) for q in (-.02, -.014, .014, .02)], 0) + .0015
            width = .0042 * np.clip((len(line) - 1 - np.arange(len(line))) / 7, .05, 1)
            plan = line[:, None] + across[:, None] * (np.array([-1, 0, 1]) * width[:, None])[..., None]
            v = np.stack([plan[..., 0], np.repeat(y[:, None] * sign, 3, 1), plan[..., 1]], -1)
            out.append(ribbon('NX_Wing_Root_*', v, sign, on_patch(3 * len(line), 'dark')))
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

    def leading_strips(self):
        """The dark strips on the leading edge: one fixed to the hull, one that turns with the wing and starts inside the other. Both are
        stiff and straight, so that they meet in a hard corner. Heights are with the wing spread, as height above (or below) the middle."""
        everything, wing = tree(self.surface + [self.ahead]), tree([p for p in self.wing if p.side >= 0])
        out = []
        for (forth, inwards, places, off), begin, end, step in ((self.nose_edge, -2.2, 0., .04), (self.wing_edge, -TONGUE, 10.0, .06)):
            far = np.arange(begin, end + .001, step)
            on_wing = begin > -1
            if on_wing:
                for edge in (e for _, *ends in SLATS for e in ends):
                    far[np.argmin(abs(far - edge))] = edge
            # The hull's own edge lies up to 5 cm further in just before the corner; the strip goes straight past that.
            path = KINK + forth * far[:, None] - inwards * (np.interp(far, places, off) * smooth((far - .1) / .5))[:, None]
            if not on_wing:                 # it leaves the hull's own edge flush and runs straight out to the corner
                path += inwards * (NOSE_INSET * far / begin)[:, None]
            depth = np.r_[.0, .006, .02, .045, np.linspace(.07, LEADING, 16)]
            wide = 1 - TIP_NARROWER * smooth((far - far[-1] + 2.6) / 2.6) if on_wing else 1 - NOSE_NARROWER * smooth(-(far + 1.) / 1.2)
            in_ = depth * wide[:, None] - .006
            plan = path[:, None] + inwards * in_[..., None]
            if not on_wing:                 # it ends along the mitre of the spread wing
                plan += forth * (np.maximum(in_, 0) * np.tan(SWEEP / 2) * smooth((far + .5) / .5)[:, None])[..., None]
            sides = []
            for up in (1, -1):
                y = whole(up * cast(everything, plan, up), depth)
                if on_wing:
                    own = up * cast(wing, plan, up)
                    y = np.where(np.isnan(own) | (far < .05)[:, None], y, own)
                    tip = np.linalg.norm(plan - PIVOT, axis=-1) > 4.2                      # the folding tip sits a little lower than the rest
                    y = np.where(tip, maximum_filter(y, (9, 3)), y)
                    root = np.argmin(abs(far - .1))
                    y[:root] = y[root]
                    soft = gaussian_filter(y, (14, 1.2), mode='nearest')
                    y = soft + (gaussian_filter(y, (3, 0), mode='nearest') - soft) * smooth((far - 3.) / 1.5)[:, None]
                    y -= .008 * smooth(-far / .08)[:, None]
                else:
                    if up < 0:              # the intake's steep side below stays bare: the strip runs into it instead of down along it
                        y = np.minimum(y, y[:, :1] + .03 + .45 * smooth((far + .95) / .85)[:, None])
                    y = gaussian_filter(y, (12, 1.5), mode='nearest') * smooth((far + 2.2) / .6)[:, None] + y * (1 - smooth((far + 2.2) / .6))[:, None] + (.0015 + .0025 * smooth((far + 2.2) / .5) + .010 * smooth((far + .45) / .45))[:, None]
                sides.append(y + .003 * on_wing)
            front = gaussian_filter((sides[0][:, 3] - sides[1][:, 3]) / 2, 2)
            sides[0][:, 0], sides[1][:, 0] = front, -front
            out.append((plan, sides, wide, depth, far))
        return out

    def leading_line(self, sweep):
        """The leading edge of the turned wing in the plan, with some of the hull's before it."""
        nose, wing = (strip[0][:, 0] for strip in self.edges)
        return np.concatenate([nose, np.stack(turned(wing[:, 0], wing[:, 1], sweep), 1)])

    def rim(self):
        """The line on which the hull ends over the wing at the back: along its trailing edge, round a corner and on along the plates' ends.
        It never changes in the plan. Gives the line, the direction inwards and how wide the dark strip on it is, which runs out ahead."""
        line = tail_corner(hull_outline(.362, 0, RIM_BEND))
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        end = np.linalg.norm(line[TAIL_POINTS - 1] - line[0]) + RIM_AHEAD
        even = np.linspace(0, end, SMOOTH_ROWS)
        path = np.stack([np.interp(even, run, column) for column in line.T], 1)
        along = unit(gaussian_filter(np.gradient(path, axis=0), (2, 0), mode='nearest'))
        wide = TRAILING * gaussian_filter(np.clip((end - even) / (RIM_AHEAD - .10), .04, 1), 2, mode='nearest')
        return path, np.stack([-along[:, 1], along[:, 0]], 1), wide

    def inside_rim(self, piece):
        """The piece with nothing outside the rim's rounded corner."""
        path, inwards, _ = self.rim()
        v = piece.v.copy()
        distance, k = cKDTree(path).query(np.stack([abs(v[:, 0]), v[:, 2]], 1), distance_upper_bound=.2)
        here = np.flatnonzero(np.isfinite(distance) & (k > len(path) // 2) & (k < len(path) - 1))
        k = k[here]
        back = np.maximum(.014 - ((np.stack([abs(v[here, 0]), v[here, 2]], 1) - path[k]) * inwards[k]).sum(1), 0)[:, None] * inwards[k]
        v[here, 0] += np.where(v[here, 0] < 0, -1, 1) * back[:, 0]
        v[here, 2] += back[:, 1]
        return piece.like(v=v)

    def on_wing_tail(self, sweep):
        """The wing's trailing edge, straight from its hidden end inside the hull."""
        x = np.linspace(WING_TAIL_FROM, 7.8, SMOOTH_ROWS)
        return np.stack(turned(x, np.polyval(WING_TAIL, x), sweep), 1)

    def plates(self, sweep, heights, gives, under):
        """The hull's skin over the wing, above and below, with its rounded lip."""
        root = .16
        outer = plate_outline(tail_corner(hull_outline(.362, 0, RIM_BEND)))
        inner = plate_outline(tail_corner(hull_outline(-root, -root, .20), 0))
        lip_there = LIP * (1 - .6 * smooth((np.arange(len(outer)) - 140) / 40)) * smooth((len(outer) - 1 - np.arange(len(outer))) / 22)
        # Where the rim's dark strip lies on it, the plate ends a little inside that.
        outer += unit(inner - outer) * (.022 * smooth((np.arange(len(outer)) - 132) / 14))[:, None]
        reach = np.linalg.norm(outer - inner, axis=1)
        across = (outer - inner) / reach[:, None]
        leading = self.leading_line(sweep)
        away = lambda path, points: cKDTree(path).query(points)[0]
        surface, out = tree(under), []
        columns = np.linspace(0, 1, PLATE_COLUMNS)
        tries = np.linspace(0, 1, 90)
        field = inner[:, None] + (outer - inner)[:, None] * tries[None, :, None]
        taken = away(leading, field) < LEADING - .07
        beyond = (outside_cut(field[..., 0], field[..., 1]) > .02) & (np.arange(len(field)) < 130)[:, None]
        for height, wing, give, sign, shift in ((self.top, heights[0], gives[0], 1, paint.PLATE_TOP), (self.bottom, heights[1], gives[1], -1, paint.PLATE_BOTTOM)):
            # It ends where there is no wing under it any more, or where the leading strip begins.
            no_wing = np.isnan(at(wing, field[..., 0].ravel(), field[..., 1].ravel())).reshape(taken.shape) & beyond
            stop = no_wing | taken
            share = np.where(stop.any(1), tries[np.maximum(stop.argmax(1) - 1, 0)], 1.)
            shown = share * reach > .03
            plan = inner[:, None] + (outer - inner)[:, None] * (share[:, None] * columns)[..., None]
            flat = plan[..., 0].ravel(), plan[..., 1].ravel()
            base = sign * at(filled(height), *flat).reshape(plan.shape[:2]) + gaussian_filter(at(give, *inner.T, 0.), 3)[:, None]
            above_wing = at(gaussian_filter(maximum_filter(sign * filled(wing), 9), 2.5), *flat).reshape(plan.shape[:2])
            end = plan[:, -1]
            lift = gaussian_filter(.001 + (lip_there - .001).clip(0) * smooth((away(leading, end) - LEADING - .04) / .45), 2, mode='nearest')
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
            # Rows without a plate wait on the last one that has it, so that between two stages the plate's end travels along with the
            # corner of the wing instead of coming up through the hull. They already wear the paint of the place they will go to.
            everywhere = np.concatenate([inner[:, None] + (outer - inner)[:, None] * columns[None, :, None],
                                         np.repeat(outer[:, None], plan.shape[1] - PLATE_COLUMNS, 1)], 1)
            painted = np.where(shown[:, None, None], plan, everywhere)
            waiting = np.clip(np.arange(len(shown)), *np.flatnonzero(shown)[[0, -1]])
            plan, y = plan[waiting], y[waiting]
            x0, x1, z0, z1 = paint.PLATE
            worn = np.stack([np.clip(painted[..., 0], x0 + .02, x1 - .02), 0 * y, np.clip(painted[..., 1], z0 + .02, z1 - .02)], -1).reshape(-1, 3)
            piece = ribbon('NX_Wing_Root_*', np.stack([plan[..., 0], y * sign, plan[..., 1]], -1), sign, None, normals_of=PLATE_COLUMNS)
            chosen = np.arange(y.size).reshape(y.shape)[::2].ravel()
            grid = [values[chosen].reshape((len(y) + 1) // 2, -1, values.shape[1]) for values in (piece.v, piece.n, export.from_above(worn, shift))]
            v, n, uv = grid
            plate = ribbon('NX_Wing_Root_*', v, sign, uv.reshape(-1, 2), normals_of=PLATE_COLUMNS)
            plate.n = n.reshape(-1, 3)
            out.append(plate)
        return out

    def draped_strip(self, path, inwards, wide, under, soft):
        """A dark strip along a trailing edge: its corners in the plan, and its heights above and below."""
        depth = np.r_[0., .006, .02, .04, np.linspace(.06, TRAILING, 8)]
        plan = path[:, None] + inwards[:, None] * (depth * wide[:, None] / TRAILING - .004)[..., None]
        surface, sides = tree(under), []
        for sign in (1, -1):
            y = whole(sign * cast(surface, plan, sign), depth)
            low = highest(surface, plan, sign)
            sides.append(draped(np.maximum(y, low), low, soft) + .003)
        middle = (sides[0][:, 2] - sides[1][:, 2]) / 2
        sides[0][:, 0], sides[1][:, 0] = middle, -middle
        return plan, sides

    def wing_tail(self):
        """The strip on the wing's trailing edge. It is stiff: here it is with the wing spread."""
        path = self.on_wing_tail(0)
        along = unit(path[-1] - path[0])
        inwards = np.repeat([[-along[1], along[0]]], len(path), 0)
        plan, sides = self.draped_strip(path, inwards, np.full(len(path), TRAILING), [p for p in self.turned_wing(0) if p.side >= 0], (3, .5))
        flap = crossing(WING_TAIL, FLAP_ENDS[1])
        x = [np.linspace(WING_TAIL_FROM, flap, 14), np.linspace(flap, 7.8, 40)]
        plan, *sides = at_rows((np.concatenate(x) - path[0, 0]) / (path[-1, 0] - path[0, 0]) * (len(path) - 1), plan, *sides)
        out = closed(plan, sides, [('NX_Wing_Outer_*', True, np.s_[:14], np.s_[:]), ('NX_Elevon_Outer_*_Mesh', True, np.s_[14:], np.s_[:])])
        # The outer flap can split, and takes the strip's halves along.
        out[1].part, out[3].part = 'NX_Elevon_OuterUpper_*_Mesh', 'NX_Elevon_OuterLower_*_Mesh'
        return out

    def hull_tail(self, under):
        """The strip on the hull's rim, with the wing sliding out under it."""
        path, inwards, wide = self.rim()
        plan, sides = self.draped_strip(path, inwards, wide, under, (3, .5))
        count = np.arange(len(path))
        flat = path[0, 0] + np.linalg.norm(path - path[0], axis=1) * along_tail[0]     # x, as long as the line is straight
        a, b = (np.interp(x, flat, count) for x in (INNER_FLAP, crossing(HULL_TAIL, FLAP_ENDS[0])))
        rows = np.concatenate([np.linspace(0, a, 10), np.linspace(a, b, 34), np.linspace(b, len(path) - 1, 56)])
        plan, *sides = at_rows(rows, plan, *sides)
        return closed(plan, sides, [('NX_Wing_Root_*', False, np.s_[:10], np.s_[:]), ('NX_Elevon_Inner_*_Mesh', False, np.s_[10:44], np.s_[:]),
                                    ('NX_Wing_Root_*', False, np.s_[44:], np.s_[:])])

    def under_the_strips(self, sweep, pieces):
        """The leading strips at this stage, and the pieces with their front edges tucked in under them."""
        out, around = [], tree([p for p in pieces if p.side >= 0])
        for plan, sides, wide, depth, far in self.edges:
            on_wing, spread, sides = far[0] > -1, plan, [y.copy() for y in sides]
            if on_wing:
                plan = np.stack(turned(plan[..., 0], plan[..., 1], sweep), -1)
                rise = LEAN * sweep * (PIVOT[1] - plan[..., 1])
                sides = [sides[0] + rise, sides[1] - rise]
            # Its back edge lies on whatever is beside it at the moment, within a few centimetres; the front stays as it is.
            border = plan[:, -1:] + unit(plan[:, -1] - plan[:, 0])[:, None] * np.array([-.06, -.03, 0, .03, .06])[None, :, None]
            deep = np.clip((sides[0] + sides[1]) * .3, 0, .03)
            for y, up in zip(sides, (1, -1)):
                beside = np.nan_to_num(up * cast(around, border, up), nan=-9.).max(1) + .003
                more = gaussian_filter(maximum_filter(np.maximum(beside - y[:, -1], 0), 7), 3, mode='nearest')
                if up < 0 and not on_wing:
                    more *= smooth((far + .8) / .5)             # further ahead it ends inside the intake's side
                # What is still inside the hull's strip stays low there.
                past = (plan - KINK) @ self.nose_edge[0] if on_wing else np.ones(plan.shape[:2])
                y += more[:, None] * smooth((depth - .05) / (LEADING - .08)) * smooth(past / .1) - deep * smooth(-past / .12)
            path, inwards = plan[:, 0], unit(plan[:, -1] - plan[:, 0])
            nearest, tucked = cKDTree(path), []
            for p in pieces:
                q = np.stack([abs(p.v[:, 0]), p.v[:, 2]], 1)
                distance, k = nearest.query(q, distance_upper_bound=LEADING + .1)
                k = np.where(np.isfinite(distance), k, 0)
                inside = ((q - path[k]) * inwards[k]).sum(1) / wide[k]
                here = np.flatnonzero(np.isfinite(distance) & (inside < LEADING - .004) & (k > 0) & (k < len(path) - 1) & ((q - KINK) @ self.nose_edge[0] > (-.02 if on_wing else -9)))
                if len(here):
                    v, k, inside = p.v.copy(), k[here], inside[here]
                    back = np.maximum(.014 - inside, 0)[:, None] * inwards[k]
                    v[here, 0] += np.where(v[here, 0] < 0, -1, 1) * back[:, 0]
                    v[here, 2] += back[:, 1]
                    column = np.interp(np.maximum(inside, .014) + .006, depth, np.arange(len(depth)))
                    top, bottom = (map_coordinates(y, [k.astype(float), column], order=1) for y in sides)
                    gap, middle = np.minimum(.010, (LEADING - inside) * .2), (top - bottom) / 2
                    raised = np.maximum(np.minimum(-bottom + gap, middle - .0005) - v[here, 1], 0)
                    if not on_wing:                             # and there the intake's side stays where it is
                        raised *= 1 - smooth((raised - .02) / .05) * (1 - smooth((far[k] + .8) / .5))
                    v[here, 1] = np.minimum(v[here, 1] + raised, np.maximum(top - gap, middle + .0005))
                    p = p.like(v=v)
                tucked.append(p)
            pieces = tucked
            if on_wing:
                out += self.wing_strip(plan, sides, far, spread[..., 0])
            else:
                out += closed(plan, sides, [('NX_Wing_LERX_*', False, np.s_[:], np.s_[:])])
                # The closed, hard end of the hull's strip, which the wing's comes out of.
                wall = np.stack([np.stack([plan[-1, :, 0], y, plan[-1, :, 1]], -1) for y in (sides[0][-1], -sides[1][-1])])
                end = ribbon('NX_Wing_LERX_*', wall, 1, on_patch(2 * len(depth), 'edge'))
                end.n = np.repeat([[self.nose_edge[0][0], 0, self.nose_edge[0][1]]], 2 * len(depth), 0)
                out.append(end)
        return out, pieces

    @staticmethod
    def wing_strip(plan, sides, far, x):
        """The wing's leading strip, divided where the slats end, where they bend, and at the fold."""
        front, back, everything = np.s_[:SLAT_COLUMN + 1], np.s_[SLAT_COLUMN:], np.s_[:]
        stretches, begin = [], 0
        for name, *ends in SLATS:
            first, last = (int(np.argmin(abs(far - e))) for e in ends)
            carrier = 'NX_Wing_Outer_*' if name == 'Outer' else 'NX_Wing_Mid_*'
            stretches += [(carrier, True, coarser(begin, first), everything), (f'NX_Slat_{name}_*_Mesh', True, coarser(first, last), front),
                          (carrier, True, coarser(first, last), back)]
            begin = last
        stretches.append(('FOLD_Tiperon_*', True, coarser(begin, len(far) - 1), everything))
        out = []
        for i, piece in enumerate(closed(plan, sides, stretches)):
            part, _, rows, columns = stretches[i % len(stretches)]
            here = x[rows][:, columns].ravel()
            if part.startswith('FOLD') or here.max() < TIP:
                out.append(piece)
                continue
            tip, inner = cut(piece, lambda v: here - TIP)
            out += [tidy(tip.like(part='FOLD_Tiperon_*')), tidy(inner)]
        return out

    def stage(self, sweep):
        """Every piece at this stage, always in the same order and with the same corners."""
        top, bottom, up, down = self.room(sweep)
        hull = self.bent_hull(up, down)
        slots, wing = self.dark_slots(hull, up, down), self.turned_wing(sweep)
        right = [p for p in hull + slots + wing if p.side >= 0]
        turn = turn_matrix(sweep)
        wing_tail = [p.like(v=moved(p.v, turn, 1), n=directed(p.n, turn, 1)) for p in self.tail]
        plate = self.plates(sweep, (top, bottom), (up, down), right + wing_tail)
        tail = self.hull_tail(right + wing_tail + plate) + wing_tail
        strip, tucked = self.under_the_strips(sweep, hull + slots + wing + plate)
        return tucked + tail + strip


SMOOTH_ROWS = 100                               # of a trailing strip, before it is divided
TAIL_POINTS = 60                                # of the hull's rim on its straight part
RIM_BEND, CORNER_RADIUS = .42, .30              # where the rim leaves the trailing edge for the plates' ends, and how round that corner is
RIM_AHEAD = .52                                 # how far its dark strip goes on from there, narrower and narrower
WING_TAIL_FROM = 5.10                           # x of the hidden end of the wing's trailing strip
INNER_FLAP = 3.47                               # x where the inner flap begins
PLATE_COLUMNS = 18


def ahead_of(piece, edge):
    """The piece with nothing behind this trailing edge near the joint, where the strip is straighter than the Huntsman's own edge."""
    v = piece.v.copy()
    x = abs(v[:, 0])
    limit = np.polyval(edge, x) + .014
    v[:, 2] = np.where((x < 7.7) & (x > 2.95) & (v[:, 2] < limit), limit, v[:, 2])
    return piece.like(v=v)


def crossing(edge, outside):
    """x where a trailing edge is this far outside the cut."""
    a, b = (outside_cut(x, np.polyval(edge, x)) for x in (0., 1.))
    return (outside - a) / (b - a)


def at_rows(rows, *grids):
    """The grids at these rows, which can lie between two of theirs."""
    return [np.stack([np.interp(rows, np.arange(len(grid)), column) for column in grid.reshape(len(grid), -1).T], 1).reshape(len(rows), *grid.shape[1:]) for grid in grids]


def tail_corner(outline, radius=None):
    """An outline from hull_outline the other way round, from the trailing edge ahead, with a rounded corner behind."""
    radius = CORNER_RADIUS if radius is None else radius
    corner, end, ahead = outline[-2], outline[-1], outline[-3::-1]
    into, out = unit(corner - end), unit(ahead[0] - corner)
    angle = np.arccos(np.clip(into @ out, -1, 1))
    cut_off = radius * np.tan(angle / 2)
    straight = end + (corner - into * cut_off - end) * np.linspace(0, 1, TAIL_POINTS)[:, None]
    left = np.array([-into[1], into[0]])
    turns = np.linspace(0, angle, 14)[1:, None]
    arc = straight[-1] + radius * (into * np.sin(turns) + left * (1 - np.cos(turns)))
    return np.concatenate([straight, arc, ahead[(ahead - corner) @ out > cut_off + .005]])


def plate_outline(line):
    """The rows of a plate from front to back: down the straight side, round the corners, and a little way in along the trailing edge."""
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    begin = np.interp(crossing(HULL_TAIL, -.30), line[:TAIL_POINTS, 0], run[:TAIL_POINTS])
    bend = run[len(line) - 130]
    rows = np.concatenate([np.linspace(begin, bend, 90, endpoint=False), np.linspace(bend, run[-1], 130)])[::-1]
    return np.stack([np.interp(rows, run, column) for column in line.T], 1)


def coarser(first, last):
    """Rows of the wing's leading strip: all of them near the joint, further out every fourth."""
    rows = np.arange(first, last + 1)
    return rows[(rows < 40) | (rows % 4 == 0) | (rows == first) | (rows == last)]


def hull_outline(off_line, off_edge, bend):
    """A line in the plan at these distances outside the cut and outside the hull's trailing edge, with the corner cut off straight."""
    on_tail = np.array([4., tail_of_hull(4.)])
    start = CUT[0] + off_cut * off_line
    corner = start + along_cut * np.linalg.solve(np.array([along_cut, along_tail]).T, on_tail + off_tail * off_edge - start)[0]
    a, b = corner - along_cut * bend, corner - along_tail * bend
    end = on_tail + off_tail * off_edge - along_tail * ((4. - 2.95) / along_tail[0])
    return np.concatenate([start + (a - start) * np.linspace(.004, 1, 130)[:, None], a + (b - a) * np.linspace(0, 1, 52)[1:-1, None], [b, end]])


def whole(y, depth):
    """Fills in where a strip hangs over nothing."""
    y = y.copy()
    for row in y:
        known = ~np.isnan(row)
        if known.sum() > 1:
            row[:] = np.interp(depth, depth[known], row[known])
    known = np.flatnonzero(~np.isnan(y).any(1))
    return np.stack([np.interp(np.arange(len(y)), known, column) for column in y[known].T], 1)


def closed(plan, sides, stretches):
    """The upper and lower half of an edge strip, which meet at its front, cut into stretches for hull and wing."""
    out = []
    for y, up in zip(sides, (1, -1)):
        v = np.stack([plan[..., 0], y * up, plan[..., 1]], -1)
        n = ribbon('', v, up, None).n.reshape(v.shape)
        for part, turns, rows, columns in stretches:
            piece = ribbon(part, v[rows][:, columns], up, on_patch(y[rows][:, columns].size, 'edge'), turns)
            piece.n = n[rows][:, columns].reshape(-1, 3)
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
    first = as_stored(joint.stage(0), 0)
    later = []
    for sweep in STAGES:
        later.append(as_stored(joint.stage(sweep), sweep))
        print(f'{sweep:.0%} swept', flush=True)
    out = []
    for i, piece in enumerate(first):
        stages = [stage[i] for stage in later]
        if piece.sheet == PARTS:
            piece.t = clockwise(piece, stages[-1])
        dv, dn = np.array([s.v - piece.v for s in stages]), np.array([s.n - piece.n for s in stages])
        changing = np.flatnonzero((abs(dv).max((0, 2)) > STILL) | (abs(dn).max((0, 2)) > MOVED))
        out.append((piece, changing, dv[:, changing], dn[:, changing]))
    return joined(out)


def joined(pieces):
    """One piece of all that go together, because the game draws each of them by itself."""
    together = {}
    for entry in pieces:
        p = entry[0]
        together.setdefault((p.part, p.sheet, p.turns, p.sweeping, p.side), []).append(entry)
    out = []
    for entries in together.values():
        starts = np.cumsum([0] + [len(p.v) for p, *_ in entries])
        v, n, uv = (np.concatenate([getattr(p, k) for p, *_ in entries]) for k in ('v', 'n', 'uv'))
        t = np.concatenate([p.t + start for (p, *_), start in zip(entries, starts)])
        out.append((entries[0][0].like(v=v, n=n, uv=uv, t=t), np.concatenate([changing + start for (_, changing, *_), start in zip(entries, starts)]),
                    np.concatenate([dv for *_, dv, _ in entries], 1), np.concatenate([dn for *_, dn in entries], 1)))
    return out


def write(pieces, folder):
    data = b'PW02' + struct.pack('<ffi', PLACES, DIRECTIONS, len(STAGES)) + np.array(STAGES, '<f4').tobytes() + struct.pack('<i', len(pieces))
    for p, changing, dv, dn in pieces:
        assert len(p.v) < 65536 and abs(dv * PLACES).max(initial=0) < 32767
        data += pack.text(p.part) + struct.pack('<BBBbii', p.sheet, p.turns, p.sweeping, p.side, len(p.v), p.t.size)
        data += np.c_[p.v, p.n, p.uv].astype('<f4').tobytes() + p.t.astype('<u2').tobytes()
        data += struct.pack('<i', len(changing)) + changing.astype('<u2').tobytes() + np.concatenate([dv * PLACES, dn * DIRECTIONS], -1).round().astype('<i2').tobytes()
    pack.write(f'{folder}/wings.bin', data)
    print(len(pieces), 'pieces,', sum(len(p.v) for p, *_ in pieces), 'corners,', sum(len(c) for _, c, *_ in pieces), 'of them change')


if __name__ == '__main__':
    source, target = sys.argv[1:]
    os.makedirs(target, exist_ok=True)
    write(make(source), target)
