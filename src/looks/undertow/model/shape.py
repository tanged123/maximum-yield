"""Rounds an aircraft of Undertow that is built from flat sided tubes.

A Body measures the outline of a tube, as a radius for every place along it and every angle round it, and makes a smooth outline
that still encloses the cabin. Whatever belongs to the body moves outwards by the difference, so doors, windows and hinges stay
flush with the skin.
"""
import numpy as np
from scipy.ndimage import gaussian_filter1d, map_coordinates, maximum_filter1d
from scipy.spatial import ConvexHull
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

TURN = 2 * np.pi


def weld(points, step=2e-4):
    """The same number for all points in one place."""
    return np.unique(np.round(np.asarray(points) / step).astype(np.int64), axis=0, return_inverse=True)[1].ravel()


def pieces(points, tris):
    """Splits triangles into connected pieces. Returns one number for each triangle."""
    k = weld(points)[tris]
    n = k.max() + 1
    graph = coo_matrix((np.ones(2 * len(k)), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 2]])), (n, n))
    return connected_components(graph, False)[1][k[:, 0]]


def face_normals(corners):
    n = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def split_long(corners, too_long, rounds=9):
    """Halves edges of triangles (n x 3 x 3) for which too_long(a, b) is true. Both sides of an edge agree, so no gaps open."""
    owner = np.arange(len(corners))
    for _ in range(rounds):
        a, b = corners[:, [0, 1, 2]], corners[:, [1, 2, 0]]
        swap = [tuple(p) > tuple(q) for p, q in zip(a.reshape(-1, 3).round(4), b.reshape(-1, 3).round(4))]
        swap = np.array(swap).reshape(-1, 3, 1)
        lo, hi = np.where(swap, b, a), np.where(swap, a, b)
        cut = too_long(lo.reshape(-1, 3), hi.reshape(-1, 3)).reshape(-1, 3)
        if not cut.any():
            break
        mid = (lo + hi) / 2
        out, who = [corners[~cut.any(1)]], [owner[~cut.any(1)]]


        for s in range(3):                                           # turn each triangle so that its cuts come first
            c = np.roll(cut, -s, 1)
            v = np.roll(corners, -s, 1)
            m = np.roll(mid, -s, 1)
            one = c[:, 0] & ~c[:, 1] & ~c[:, 2]
            two = c[:, 0] & c[:, 1] & ~c[:, 2]
            for rows, tris in ((one, ((v, 0, m, 0, v, 2), (m, 0, v, 1, v, 2))),
                               (two, ((v, 0, m, 0, m, 1), (m, 0, v, 1, m, 1), (v, 0, m, 1, v, 2)))):
                for p, i, q, j, r, k in tris:
                    out.append(np.stack([p[rows, i], q[rows, j], r[rows, k]], 1))
                    who.append(owner[rows])
        full = cut.all(1)
        v, m = corners[full], mid[full]
        for t in ((v[:, 0], m[:, 0], m[:, 2]), (m[:, 0], v[:, 1], m[:, 1]), (m[:, 2], m[:, 1], v[:, 2]), (m[:, 0], m[:, 1], m[:, 2])):
            out.append(np.stack(t, 1))
            who.append(owner[full])
        corners, owner = np.concatenate(out), np.concatenate(who)
    return corners, owner


def mend(corners, owner, near=2e-3):
    """Where the end of one edge lies in the middle of another, the longer one is divided there too, or a gap opens when they bend."""
    for _ in range(12):
        key = weld(corners.reshape(-1, 3)).reshape(-1, 3)
        pairs = np.sort(np.stack([key, np.roll(key, -1, 1)], 2), 2).reshape(-1, 2)
        _, which, times = np.unique(pairs, axis=0, return_inverse=True, return_counts=True)
        open_ = (times[which.ravel()] == 1).reshape(-1, 3)
        ends = np.unique(key[open_ | np.roll(open_, 1, 1)])
        spots = np.zeros((key.max() + 1, 3))
        spots[key.ravel()] = corners.reshape(-1, 3)
        spots = spots[ends]
        out, who, changed = [], [], False
        for tri, o, free in zip(corners, owner, open_):
            for i in np.flatnonzero(free):
                a, b, c = tri[i], tri[(i + 1) % 3], tri[(i + 2) % 3]
                way = b - a
                size = np.linalg.norm(way)
                t = (spots - a) @ way / size ** 2
                on = (t * size > 2 * near) & ((1 - t) * size > 2 * near) & (np.linalg.norm(spots - a - t[:, None] * way, axis=1) < near)
                if on.any():
                    p = spots[on][np.abs(t[on] - .5).argmin()]
                    out += [np.stack([a, p, c]), np.stack([p, b, c])]
                    who += [o, o]
                    changed = True
                    break
            else:
                out.append(tri)
                who.append(o)
        corners, owner = np.array(out), np.array(who)
        if not changed:
            break
    return corners, owner


def cut_plane(corners, owner, axis, at):
    """Cuts triangles along a plane, so that none crosses it."""
    d = corners[:, :, axis] - at
    d = np.where(np.abs(d) < 1e-5, 0, d)
    cross = (d.max(1) > 0) & (d.min(1) < 0)
    out, who = [corners[~cross]], [owner[~cross]]
    for tri, e, o in zip(corners[cross], d[cross], owner[cross]):
        for sign in (1, -1):
            side, ring = e * sign, []
            for i in range(3):
                j = (i + 1) % 3
                if side[i] >= 0:
                    ring.append(tri[i])
                if side[i] * side[j] < 0:
                    ring.append(tri[i] + (tri[j] - tri[i]) * side[i] / (side[i] - side[j]))
            for i in range(1, len(ring) - 1):
                out.append(np.array([[ring[0], ring[i], ring[i + 1]]]))
                who.append([o])
    return np.concatenate(out), np.concatenate(who)


class Body:
    """One tube along z. half: only its upper half counts, the lower one is a mirror image (a fairing on a roof)."""

    ANGLES, STEP = 256, .04

    def __init__(self, corners, round_deg=15., along=.22, sink=.015, centre=None, half=False, ends=(.12, .12), grow=1., last=1e9, nose=0.):
        self.z0, self.z1 = corners[:, :, 2].min() + 1e-3, min(last, corners[:, :, 2].max() - 1e-3)
        n = max(4, int((self.z1 - self.z0) / self.STEP) + 1)
        self.zs = np.linspace(self.z0, self.z1, n)
        cuts = [self._cut(corners, z) for z in self.zs]
        lo = np.array([c.reshape(-1, 2).min(0) if len(c) else [np.nan] * 2 for c in cuts])
        hi = np.array([c.reshape(-1, 2).max(0) if len(c) else [np.nan] * 2 for c in cuts])
        mid = (lo + hi) / 2
        for k in range(2):
            bad = np.isnan(mid[:, k])
            mid[bad, k] = np.interp(self.zs[bad], self.zs[~bad], mid[~bad, k])
        self.mid = gaussian_filter1d(mid, .4 / self.STEP, axis=0, mode="nearest") if centre is None else np.tile(np.asarray(centre, float), (n, 1))
        self.mid[:, 0] = np.median(self.mid[:, 0])                   # straight ahead, so the seam below is one plane
        self.half = half
        angles = np.arange(self.ANGLES) * TURN / self.ANGLES
        old = np.array([self._radii(c, m, angles) for c, m in zip(cuts, self.mid)])
        if half:                                                     # angle 0 is up
            back = old[:, (-np.arange(self.ANGLES) + self.ANGLES // 2) % self.ANGLES]
            low = np.cos(angles) < 0
            old[:, low] = back[:, low]
        old = self._fill(old)
        sigma = np.radians(round_deg) / (TURN / self.ANGLES)
        share = np.clip((self.zs - self.z1 + nose) / max(nose, 1e-9), 0, 1)
        blunt = np.sqrt(1 - share ** 2)[:, None]                     # a wedge at the front becomes a round nose of this length
        aim = np.where(share[:, None] > 0, np.maximum(old, old[np.argmax(share > 0) - 1]), old) if nose else old
        new = gaussian_filter1d(aim, sigma, axis=1, mode="wrap")
        new = gaussian_filter1d(new, along / self.STEP, axis=0, mode="nearest")
        lack = np.maximum(aim - new - sink, 0)
        lack = maximum_filter1d(lack, int(4 * sigma) | 1, axis=1, mode="wrap")
        lack = maximum_filter1d(lack, int(2 * along / self.STEP) | 1, axis=0, mode="nearest")
        lack = gaussian_filter1d(gaussian_filter1d(lack, 1.3 * sigma, axis=1, mode="wrap"), along / self.STEP, axis=0, mode="nearest")
        new = (new + grow * lack) * blunt
        fade = np.ones(n)
        if ends[0]:
            fade = np.minimum(fade, (self.zs - self.z0) / ends[0])
        if ends[1]:
            fade = np.minimum(fade, (self.z1 - self.zs) / ends[1])
        fade = (fade * fade * (3 - 2 * fade))[:, None]
        self.old, self.new = old, old + (new - old) * fade
        run = np.sqrt(self.new ** 2 + np.gradient(self.new, TURN / self.ANGLES, axis=1) ** 2) * TURN / self.ANGLES
        self.arc = np.concatenate([np.zeros((n, 1)), np.cumsum((run + np.roll(run, -1, 1)) / 2, 1)], 1)
        self.slope_z = np.gradient(self.new, self.zs, axis=0)
        self.slope_a = np.gradient(np.pad(self.new, ((0, 0), (1, 1)), mode="wrap"), TURN / self.ANGLES, axis=1)[:, 1:-1]

    @staticmethod
    def _cut(corners, z):
        d = corners[:, :, 2] - z
        out = []
        for i in range(3):
            j = (i + 1) % 3
            hit = d[:, i] * d[:, j] < 0
            t = np.where(hit, d[:, i] / np.where(hit, d[:, i] - d[:, j], 1), np.nan)[:, None]
            out.append(corners[:, i, :2] + (corners[:, j, :2] - corners[:, i, :2]) * t)
        p = np.stack(out, 1)
        ok = np.isfinite(p[:, :, 0])
        p = p[ok.sum(1) == 2]
        return p[ok[ok.sum(1) == 2]].reshape(-1, 2, 2)

    @staticmethod
    def _radii(lines, mid, angles):
        """The convex outline, so doors and windows leave no dents."""
        spots = lines.reshape(-1, 2)
        if len(spots) < 6 or min(np.ptp(spots, 0)) < 1e-3:
            return np.full(len(angles), np.nan)
        spots = spots[ConvexHull(spots).vertices]
        lines = np.stack([spots, np.roll(spots, -1, 0)], 1)
        d = np.stack([np.sin(angles), np.cos(angles)], 1)[:, None]
        a, e = (lines[:, 0] - mid)[None], (lines[:, 1] - lines[:, 0])[None]
        cross = lambda p, q: p[..., 0] * q[..., 1] - p[..., 1] * q[..., 0]
        below = cross(d, e)
        below = np.where(np.abs(below) < 1e-9, np.nan, below)
        r, t = cross(a, e) / below, cross(a, d) / below
        r = np.where((t > -1e-3) & (t < 1.001) & (r > 0) & (r < 1e3), r, -np.inf)
        r = np.where(np.isnan(r), -np.inf, r).max(1)
        return np.where(np.isfinite(r), r, np.nan)

    @staticmethod
    def _fill(old):
        for row in old:                                              # openings: straight across in angle
            bad = np.isnan(row)
            if bad.any() and not bad.all():
                i = np.arange(len(row))
                row[bad] = np.interp(i[bad], i[~bad], row[~bad], period=len(row))
        empty = np.isnan(old).any(1)
        i = np.arange(len(old))
        for k in range(old.shape[1]):
            old[empty, k] = np.interp(i[empty], i[~empty], old[~empty, k])
        return old

    def polar(self, p):
        z = np.clip(p[:, 2], self.z0, self.z1)
        mid = np.stack([np.interp(z, self.zs, self.mid[:, k]) for k in range(2)], 1)
        d = p[:, :2] - mid
        return np.hypot(d[:, 0], d[:, 1]), np.arctan2(d[:, 0], d[:, 1]) % TURN, mid

    def at(self, grid, z, angle, order=1):
        i = np.clip((z - self.z0) / (self.z1 - self.z0), 0, 1) * (len(self.zs) - 1)
        return map_coordinates(np.concatenate([grid, grid[:, :1]], 1), [i, angle * self.ANGLES / TURN], order=order, mode="nearest")

    def push(self, p, last=1e9):
        """How far each point moves outwards, and in which direction. Beyond last the old outline is taken as at last."""
        r, a, _ = self.polar(p)
        old, new = self.at(self.old, np.minimum(p[:, 2], last), a), self.at(self.new, p[:, 2], a)
        share = np.clip((r - .55 * old) / np.maximum(.3 * old, 1e-6), 0, 1)
        return (new - old) * share, np.stack([np.sin(a), np.cos(a), 0 * a], 1)

    def move(self, p, last=1e9):
        far, way = self.push(p, last)
        return p + far[:, None] * way

    def settle(self, p, near=.03):
        """Like move, but whatever lay in the old skin comes to lie exactly in the new one, also where two tubes met with a step."""
        r, a, mid = self.polar(p)
        low = np.min([self.at(self.old, p[:, 2] + d, a) for d in (-.06, 0, .06)], 0)
        way = np.stack([np.sin(a), np.cos(a)], 1)
        onto = np.concatenate([mid + way * self.at(self.new, p[:, 2], a)[:, None], p[:, 2:]], 1)
        there = r > low - near
        return np.where(there[:, None], onto, self.move(p)), there

    def normal(self, p):
        """The direction of the smooth skin at a place on it."""
        r, a, _ = self.polar(p)
        z, r = p[:, 2], np.maximum(r, 1e-6)
        across, along = self.at(self.slope_a, z, a) / r, self.at(self.slope_z, z, a)
        along = along + self._drift(z, a)
        n = np.stack([np.sin(a) - np.cos(a) * across, np.cos(a) + np.sin(a) * across, -along], 1)
        return n / np.linalg.norm(n, axis=1, keepdims=True)

    def _drift(self, z, a):
        """The middle line isn't straight, so a skin of equal radius still slopes."""
        d = np.gradient(self.mid, self.zs, axis=0)
        return np.interp(z, self.zs, d[:, 0]) * np.sin(a) + np.interp(z, self.zs, d[:, 1]) * np.cos(a)

    def unroll(self, p, side):
        """Places on the unrolled skin: along z, and round it from the top. side: which half a place on the seam belongs to."""
        _, a, _ = self.polar(p)
        a = np.where(a > np.pi, a - TURN, a)
        a = np.where((np.abs(np.abs(a) - np.pi) < 2e-3) & (np.sign(a) != side) , side * np.pi, a)
        i = np.clip((p[:, 2] - self.z0) / (self.z1 - self.z0), 0, 1) * (len(self.zs) - 1)
        full = self.arc[:, -1]
        k = np.where(a < 0, a + TURN, a) * self.ANGLES / TURN
        s = map_coordinates(self.arc, [i, k], order=1, mode="nearest")
        return np.stack([p[:, 2], np.where(a < 0, s - np.interp(i, np.arange(len(full)), full), s)], 1)


class Plane:
    """A wing made of two flat wedges, with the flaps in it. It gets a round nose and a curved back. Whatever sits on it moves along.

    span, thick: the axes along the wing and through it. Each of front, back (z) and middle (thickness axis) is (value at span 0,
    change for each metre). ratio: thickness as a share of the chord, peak: where the old wedges are thickest."""

    STEP = (.16, .3, .5)                                             # of the angle that runs from the nose to the back edge
    LONG = (1.6, 3., 9.)

    def __init__(self, span, thick, front, back, middle, ratio, peak):
        self.span, self.thick, self.front, self.back, self.middle, self.ratio, self.peak = span, thick, front, back, middle, ratio, peak

    def place(self, p):
        """Along the chord (0 nose, 1 back edge), distance from the middle, half the thickness."""
        s = np.abs(p[:, self.span])
        line = lambda k: k[0] + k[1] * s
        chord = line(self.front) - line(self.back)
        return (line(self.front) - p[:, 2]) / chord, p[:, self.thick] - line(self.middle), chord * self.ratio / 2

    def _old(self, c):
        return np.clip(np.minimum(c / self.peak, (1 - c) / (1 - self.peak)), 0, 1)

    @staticmethod
    def _new(c):
        c = np.clip(c, 0, 1)
        return np.maximum(10 * (.2969 * np.sqrt(c) - .126 * c - .3516 * c ** 2 + .2843 * c ** 3 - .1036 * c ** 4), 0)

    def fit(self, corners, skin, level):
        """The moved triangles, the old one of each, and the normals."""
        flat = face_normals(corners)[:, self.thick]
        angle = lambda p: np.arccos(np.clip(1 - 2 * self.place(p)[0], -1, 1))

        def too_long(a, b):
            return (np.abs(angle(a) - angle(b)) > self.STEP[level]) | (np.abs(a[:, self.span] - b[:, self.span]) > self.LONG[level])

        new, who = split_long(corners, too_long, 7) if skin else (corners, np.arange(len(corners)))
        p = new.reshape(-1, 3)
        c, d, half = self.place(p)
        old, now = self._old(c) * half, self._new(c) * half
        share = np.clip(np.abs(d) / np.maximum(old, 1e-3), 0, 1) if skin else 1.
        moved = p.copy()
        moved[:, self.thick] += np.sign(d) * (now - old) * share
        moved = moved.reshape(-1, 3, 3)
        normals = smooth_normals(moved, 42)
        if skin:                                                     # the curve's own direction
            e = 1e-3
            c2 = np.clip(c, 2e-3, 1 - e)
            slope = (self._new(c2 + e) - self._new(c2 - e)) / (2 * e) * self.ratio / 2
            side = np.sign(flat[who]).repeat(3)
            n = np.zeros_like(p)
            n[:, self.thick], n[:, 2] = side, slope
            n /= np.linalg.norm(n, axis=1, keepdims=True)
            normals = np.where(np.abs(flat[who])[:, None, None] > .8, n.reshape(-1, 3, 3), normals)
        return moved, who, normals


def round_ring(corners, middle, sides, reach, step):
    """Makes a ring with flat sides round. The ring turns about an axis along x through middle (y, z)."""
    def turn(p):
        d = p[:, 1:] - middle
        return np.hypot(d[:, 0], d[:, 1]), np.arctan2(d[:, 0], d[:, 1])

    def too_long(a, b):
        (ra, ta), (rb, tb) = turn(a), turn(b)
        return np.minimum(ra, rb) * np.abs((ta - tb + np.pi) % TURN - np.pi) > step

    (r, t) = turn(corners.reshape(-1, 3))
    first = t[r > reach[0]][0]
    corners, owner = split_long(corners, too_long)
    p = corners.reshape(-1, 3)
    r, t = turn(p)
    part = TURN / sides
    grow = np.where((r > reach[0]) & (r < reach[1]), np.cos((t - first) % part - part / 2) / np.cos(part / 2), 1.)
    p = np.concatenate([p[:, :1], middle + (p[:, 1:] - middle) * grow[:, None]], 1)
    return p.reshape(-1, 3, 3), owner


def smooth_normals(corners, degrees=40.):
    """One normal for each corner: the average of the faces in that place within an angle of its own face."""
    face = face_normals(corners)
    key = weld(corners.reshape(-1, 3))
    e1, e2 = np.roll(corners, -1, 1) - corners, np.roll(corners, 1, 1) - corners
    size = np.linalg.norm(e1, axis=2) * np.linalg.norm(e2, axis=2)
    weight = np.arccos(np.clip((e1 * e2).sum(2) / np.maximum(size, 1e-12), -1, 1)).ravel()
    who = np.repeat(np.arange(len(corners)), 3)
    order = np.argsort(key, kind="stable")
    starts = np.flatnonzero(np.r_[True, np.diff(key[order]) > 0, True])
    out, limit = np.empty((len(key), 3)), np.cos(np.radians(degrees))
    for a, b in zip(starts[:-1], starts[1:]):
        ids = order[a:b]
        f = face[who[ids]]
        out[ids] = ((f @ f.T > limit) * weight[ids]) @ f
    size = np.linalg.norm(out, axis=1, keepdims=True)
    return np.where(size > 1e-9, out / np.maximum(size, 1e-12), face[who]).reshape(-1, 3, 3)


def bend(corners, normals):
    """Divides every triangle in four and moves the new points out to where the shading says the round surface is."""
    a, na = corners, normals
    b, nb = np.roll(corners, -1, 1), np.roll(normals, -1, 1)
    mid = (a + b) / 2
    out = -(((mid - a) * na).sum(2, keepdims=True) * na + ((mid - b) * nb).sum(2, keepdims=True) * nb) / 4
    key = weld(mid.reshape(-1, 3))                                   # both faces at an edge must agree: the one that bends more decides
    size = np.linalg.norm(out, axis=2).ravel()
    order = np.lexsort((-size, key))
    first = order[np.r_[True, np.diff(key[order]) > 0]]
    mid = mid + out.reshape(-1, 3)[first][key].reshape(mid.shape)
    nm = na + nb
    nm /= np.maximum(np.linalg.norm(nm, axis=2, keepdims=True), 1e-9)
    four = lambda p, m: np.concatenate([np.stack([p[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], p[:, 1], m[:, 1]], 1),
                                        np.stack([m[:, 2], m[:, 1], p[:, 2]], 1), m])
    return four(corners, mid), four(normals, nm)


def foil(root, tip, thick_root, thick_tip, around=18, along=4, cap=3):
    """A wing panel with a round nose and tip. root and tip: (leading edge, trailing edge) in space; thick: share of the chord."""
    t = np.linspace(0, np.pi, around // 2 + 1)
    x = (1 - np.cos(t)) / 2
    y = 5 * (.2969 * np.sqrt(x) - .126 * x - .3516 * x ** 2 + .2843 * x ** 3 - .1036 * x ** 4)
    ring = np.r_[np.stack([x, y], 1), np.stack([x, -y], 1)[-2:0:-1]]
    root, tip = np.asarray(root, float), np.asarray(tip, float)
    span = tip.mean(0) - root.mean(0)
    up = np.cross(root[1] - root[0], span)
    up /= np.linalg.norm(up)
    up *= np.sign(up[1]) if abs(up[1]) > 1e-3 else 1
    rows = []
    reach = .5 * thick_tip * np.linalg.norm(tip[1] - tip[0]) / np.linalg.norm(span)
    spots = [(s, 1.) for s in np.linspace(0, 1 - reach, along)] + [(1 - reach + reach * np.sin(a), np.cos(a)) for a in np.linspace(0, np.pi / 2, cap + 1)[1:]]
    for s, c in spots:
        a, b = root + (tip - root) * s
        chord, thick = np.linalg.norm(b - a), thick_root + (thick_tip - thick_root) * s
        rows.append(a + (b - a) * ring[:, :1] + up * ring[:, 1:] * thick * chord * max(c, .02))
    rows, n = np.array(rows), len(ring)
    out = []
    for i in range(len(rows) - 1):
        for j in range(n):
            k = (j + 1) % n
            out += [[rows[i, j], rows[i, k], rows[i + 1, k]], [rows[i, j], rows[i + 1, k], rows[i + 1, j]]]
    for j in range(1, n - 1):
        out.append([rows[-1, 0], rows[-1, j], rows[-1, j + 1]])
    out = np.array(out)
    size = np.linalg.norm(np.cross(out[:, 1] - out[:, 0], out[:, 2] - out[:, 0]), axis=1)
    out = out[size > 1e-9]
    outward = ((out.mean(1) - out.reshape(-1, 3).mean(0)) * face_normals(out)).sum()
    return out if outward > 0 else out[:, ::-1]
