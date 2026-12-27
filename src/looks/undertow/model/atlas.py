"""Unwraps the pieces of an aircraft onto one sheet, and tells for every pixel which place on the aircraft it paints."""
import numpy as np
from scipy.ndimage import distance_transform_edt

import shape


class Chart:
    """Triangles that lie side by side on the sheet. raw: their places in metres (n x 3 x 2). side: 0 on a skin, else which of the
    six directions it is seen from. It is rotated so that it fills its box well."""

    def __init__(self, piece, side, rows, raw, density):
        self.piece, self.side, self.rows, self.raw, self.density = piece, side, rows, raw, density
        self.rotation = np.eye(2) if side == 0 else upright(raw.reshape(-1, 2))
        flat = raw @ self.rotation
        self.low = flat.reshape(-1, 2).min(0)
        self.flat = flat - self.low
        self.size = self.flat.reshape(-1, 2).max(0)


def upright(p):
    """The rotation that gives a set of places the smallest box. It stays as it is unless that saves much."""
    if np.ptp(p, 0).min() < .3:
        return np.eye(2)
    best, area = np.eye(2), .85 * np.ptp(p, 0).prod()
    for angle in np.radians(np.arange(2, 90, 2)):
        r = np.array([[np.cos(angle), -np.sin(angle)], [np.sin(angle), np.cos(angle)]])
        a = np.ptp(p @ r, 0).prod()
        if a < area:
            best, area = r, a
    return best


def islands(corners, flat):
    """Splits a chart into its connected parts if that saves much room."""
    which = shape.pieces(corners.reshape(-1, 3), np.arange(len(corners) * 3).reshape(-1, 3))
    groups = [which == i for i in range(which.max() + 1)]
    box = lambda p: np.prod(np.ptp(p.reshape(-1, 2), 0) + .06)
    return groups if sum(box(flat[g]) for g in groups) < .7 * box(flat) else [np.ones(len(corners), bool)]


def charts(pieces, bodies, painted, sheets=()):
    """Skins are unrolled, everything else is seen from its six sides. sheets: parts that only have two sides, with their axis."""
    out = []
    for piece in pieces:
        use = np.isin(piece.materials, painted)
        if not use.any():
            continue
        c = piece.corners
        flat = shape.face_normals(c)
        side = np.zeros(len(c), int)
        axis = np.abs(flat).argmax(1)
        for start, k in sheets:
            if piece.part.startswith(start):
                axis = np.where(np.abs(flat[:, k]) > .1, k, axis)
        side = axis * 2 + (np.take_along_axis(flat, axis[:, None], 1)[:, 0] > 0) + 1
        if piece.skin:
            along = (bodies[piece.body].normal(c.mean(1)) * flat).sum(1)
            body = bodies[piece.body]
            r, turn, _ = body.polar(c.mean(1))
            on = r > .86 * body.at(body.new, c.mean(1)[:, 2], turn)  # the walls of a wheel bay face outwards too
            side = np.where((along > .55) & on, 0, side)
        for s in np.unique(side[use]):
            rows = np.flatnonzero(use & (side == s))
            p = c[rows]
            if s == 0:
                body = bodies[piece.body]
                half = np.sign(p.mean(1)[:, 0] - body.mid[:, 0].mean()).repeat(3)
                places = body.unroll(p.reshape(-1, 3), half).reshape(-1, 3, 2)
            else:
                k = (s - 1) // 2
                places = np.stack([p[:, :, 2 if k != 2 else 0], -p[:, :, 1] if k != 1 else p[:, :, 0]], 2)
            for part in [slice(None)] if s == 0 else islands(p, places):
                out.append(Chart(piece, s, rows[part], places[part], piece.density))
    return out


def place(all_charts, size, gap=5):
    """Finds the finest scale (pixels for each metre) at which all charts fit, and gives each its corner on the sheet."""
    order = sorted(all_charts, key=lambda c: -c.size.max() * c.density)

    def attempt(scale):
        line = np.zeros(size, int)                                   # how far down each column is used
        for c in order:
            w, h = (np.ceil(c.size * scale * c.density).astype(int) + 2 * gap)
            c.turned = w < h * .9 and h < size
            if c.turned:
                w, h = h, w
            if w > size:
                return False
            steps = np.unique(np.r_[0, np.flatnonzero(np.diff(line)) + 1, size - w])
            steps = steps[steps <= size - w]
            tops = np.array([line[x:x + w].max() for x in steps])
            best = np.lexsort((steps, tops))[0]
            x, y = steps[best], tops[best]
            if y + h > size:
                return False
            line[x:x + w] = y + h
            c.corner = np.array([x + gap, y + gap])
        return True

    low, high = 20., 900.
    while high - low > 2:
        mid = (low + high) / 2
        low, high = (mid, high) if attempt(mid) else (low, mid)
    assert attempt(low)
    for c in all_charts:
        flat = c.flat[:, :, ::-1] if c.turned else c.flat
        c.pixels = flat * low * c.density + c.corner
    return low


def rasterize(all_charts, size):
    """For every pixel the triangle it belongs to and its shares of the three corners. Triangles are numbered through all charts."""
    which = np.full((size, size), -1, np.int32)
    share = np.zeros((size, size, 2), np.float32)
    number = 0
    for c in all_charts:
        for t in c.pixels:
            lo = np.maximum(np.floor(t.min(0) - 1).astype(int), 0)
            hi = np.minimum(np.ceil(t.max(0) + 1).astype(int), size - 1)
            e1, e2 = t[1] - t[0], t[2] - t[0]
            area = e1[0] * e2[1] - e1[1] * e2[0]
            if abs(area) > 1e-9:
                x = np.arange(lo[0], hi[0] + 1) + .5 - t[0, 0]
                y = (np.arange(lo[1], hi[1] + 1) + .5 - t[0, 1])[:, None]
                b, g = (x * e2[1] - y * e2[0]) / area, (e1[0] * y - e1[1] * x) / area
                slack = .8 / max(np.sqrt(abs(area)), 1)
                hit = (b > -slack) & (g > -slack) & (b + g < 1 + slack)
                clear = hit & ((which[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] < 0) | ((b >= 0) & (g >= 0) & (b + g <= 1)))
                which[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1][clear] = number
                share[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1][clear] = np.stack([b, g], 2)[clear]
            number += 1
    return which, share


def spread(which):
    """For every pixel the nearest painted one, so that smaller copies of the sheet don't mix in the background."""
    return distance_transform_edt(which < 0, return_distances=False, return_indices=True)


def shadows(pieces, still, rays=40, reach=1.2, seed=3):
    """How open each corner lies to the sky, 0 to 1. Only pieces for which still(part) is true cast shadows."""
    import bpy  # noqa: F401  Blender brings mathutils
    from mathutils.bvhtree import BVHTree
    solid = np.concatenate([p.corners for p in pieces if still(p.part)])
    tree = BVHTree.FromPolygons(solid.reshape(-1, 3).tolist(), np.arange(len(solid) * 3).reshape(-1, 3).tolist())
    r = np.random.default_rng(seed)
    v = r.normal(size=(rays, 3))
    v /= np.linalg.norm(v, axis=1, keepdims=True)
    for p in pieces:
        spots, normals = p.corners.reshape(-1, 3), p.normals.reshape(-1, 3)
        key = np.concatenate([np.round(spots * 500), np.round(normals * 4)], 1).astype(int)
        _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        value = np.empty(len(first))
        for i, k in enumerate(first):
            ways = v + normals[k] * 1.02
            ways /= np.linalg.norm(ways, axis=1, keepdims=True)
            start = spots[k] + normals[k] * .02
            hit = 0.
            for w in ways:
                d = tree.ray_cast(start, w, reach)[3]
                hit += 0 if d is None else 1 - d / reach
            value[i] = 1 - hit / rays
        p.open = value[back.ravel()].reshape(-1, 3)
