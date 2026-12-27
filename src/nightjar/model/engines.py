"""The Nightjar's new engines: housings under the wing with their intakes and exhausts, in place of the author's.

They grow out of the author's belly, whose height source.py measures. All places are in the author's metres: x right, y up, z ahead."""
import os
import numpy as np
from scipy import ndimage
from scipy.interpolate import PchipInterpolator

WORK = os.environ.get('NIGHTJAR_WORK', 'work')
H, X0, Z0 = .02, -6.4, -10.8            # the map of the belly: metres per point, and where it begins
EDGE = .10                              # height of the hull's edge
OUTLINE = np.array([(0, 10.30), (.24, 9.42), (.70, 7.45), (1.19, 5.07), (1.60, 2.3), (1.98, -.2), (2.25, -1.45), (2.74, -2.52),
                    (5.86, -6.22), (5.90, -6.42), (5.90, -8.42), (1.25, -9.98), (0, -10.42)])

unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)
ease = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


def edge_gap(x, z, line=OUTLINE):
    """Distance to an outline, given for the right half."""
    x, best = np.abs(x), np.full(np.shape(x), 99.)
    for (x0, z0), (x1, z1) in zip(line[:-1], line[1:]):
        dx, dz = x1 - x0, z1 - z0
        t = np.clip(((x - x0) * dx + (z - z0) * dz) / (dx * dx + dz * dz), 0, 1)
        best = np.minimum(best, np.hypot(x - x0 - t * dx, z - z0 - t * dz))
    return best


class Belly:
    """The hull's underside, smoothed, so that the housings join it without steps."""

    def __init__(self):
        y = np.load(f'{WORK}/raw.npz')['lo']
        r, c = np.mgrid[:y.shape[0], :y.shape[1]]
        x, z = (c + .5) * H + X0, (r + .5) * H + Z0
        front = OUTLINE[:-3]
        soft = np.clip(.42 * np.interp(z, front[::-1, 1], front[::-1, 0]), .02, .50)      # how far in from the edge the skin starts to fall away
        inner = (np.abs(y) < 5) & (edge_gap(x, z, front) > soft * .55) & (edge_gap(x, z) > .02)
        w, v = inner.astype(float), np.where(inner, y, 0)
        # Points near the edge take the height of their neighbours further in, found in ever wider circles.
        level, known = np.zeros_like(y), np.zeros(y.shape, bool)
        for size in (.40, .25, .6, 1.5):
            a, b = (ndimage.gaussian_filter(q, size / H) for q in (v, w))
            take = ~known & (b > (.35 if size == .40 else .02))
            level[take] = (a / np.maximum(b, 1e-9))[take]
            known |= take
        self.level = ndimage.spline_filter(ndimage.gaussian_filter(level, .05 / H), order=2)

    def at(self, x, z):
        x, z = np.asarray(x, float), np.asarray(z, float)
        y = ndimage.map_coordinates(self.level, [(z - Z0) / H - .5, (x - X0) / H - .5], order=2, prefilter=False, mode='nearest')
        front, back = OUTLINE[:-3], OUTLINE[-4:]
        soft = np.clip(.42 * np.interp(z, front[::-1, 1], front[::-1, 0]), .02, .50)
        t = np.clip(edge_gap(x, z, front) / soft, 0, 1)
        return EDGE + (y - EDGE) * (1 - (1 - t) ** 1.9) * np.clip(edge_gap(x, z, back) / .30, 0, 1) ** .9


def turn(v, n, t):
    """Triangles clockwise as seen from outside, as the game wants them."""
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    bad = (f * n[t].sum(1)).sum(1) < 0
    t = t.copy(); t[bad] = t[bad][:, ::-1]
    return t


MIDDLE = 2.02
STATIONS = np.array([  # z, half width, lowest point
    (-2.80, .765, -.68), (-3.3, .815, -.73), (-4.0, .82, -.775), (-5.2, .82, -.765), (-6.4, .81, -.70), (-7.6, .79, -.60), (-8.8, .76, -.475), (-9.75, .73, -.36)])


def smooth(z, k):
    return PchipInterpolator(STATIONS[::-1, 0], STATIONS[::-1, k])(z)


def rounded(corners, radii, n):
    """A line through corners with each corner rounded, at n even steps."""
    c = np.asarray(corners, float); out = [c[0]]
    for i in range(1, len(c) - 1):
        a, b = unit(c[i - 1] - c[i]), unit(c[i + 1] - c[i])
        p, q = c[i] + a * radii[i - 1], c[i] + b * radii[i - 1]
        s = np.linspace(0, 1, 9)[:, None]
        out += list((1 - s) ** 2 * p + 2 * s * (1 - s) * c[i] + s ** 2 * q)
    out = np.array(out + [c[-1]])
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(out, axis=0), axis=1))]
    at = np.linspace(0, d[-1], n)
    return np.stack([np.interp(at, d, out[:, k]) for k in (0, 1)], 1)


def loft(rings, closed=False):
    """A skin over sections of equally many points. Returns points, normals, faces and the two running numbers."""
    r = np.asarray(rings); a, b = r.shape[:2]
    du = (np.roll(r, -1, 1) - np.roll(r, 1, 1)) if closed else np.gradient(r, axis=1)
    n = unit(np.cross(du, np.gradient(r, axis=0)))
    i, j = np.mgrid[:a - 1, :b if closed else b - 1]
    k = (j + 1) % b
    f = np.concatenate([np.stack([i * b + j, i * b + k, (i + 1) * b + j], -1).reshape(-1, 3), np.stack([i * b + k, (i + 1) * b + k, (i + 1) * b + j], -1).reshape(-1, 3)])
    return r.reshape(-1, 3), n.reshape(-1, 3), f


def rake(z, y):
    """The front is cut back towards the lower lip, and so is the rear."""
    f = ease(-5.0, -2.8, z) * .95
    b = ease(-8.2, -9.75, z) * .75
    return z + (y - 0) * f - (y - 0) * b


def housing(belly):
    """Outer skin, intake and exhaust of the right engine."""
    out = {}
    zs = np.r_[np.linspace(-2.8, -4.2, 13), np.linspace(-4.4, -8, 17), np.linspace(-8.2, -9.75, 11)]
    skin = []
    for z in zs:
        a, low = smooth(z, 1), smooth(z, 2)
        r = .012 + .22 * ease(-2.85, -4.9, z) * ease(-9.9, -8.6, z)
        ring = rounded([(-(a + r + .02), 0), (-a, 0), (-a * .90, low), (a * .90, low), (a, 0), (a + r + .02, 0)], [r, .27, .27, r], 61)
        x = ring[:, 0] + MIDDLE; y = ring[:, 1]
        zz = rake(z, y)
        base = belly.at(x, zz)
        y = np.where(np.abs(ring[:, 0]) > a * .9, base + (y - 0) * (low - base) / low, y) + .004 * (np.arange(61) % 60 == 0)
        y = y + base * np.clip(1 - ring[:, 1] / low, 0, 1) * (np.abs(ring[:, 0]) <= a * .9)
        skin.append(np.stack([x, y, zz], 1))
    out['skin'] = np.array(skin)

    ROOF = 21

    def inner(z, shrink, top, lift):
        """A closed ring: 61 points that follow the outer skin's, then the roof back to the first."""
        a, low, r = smooth(z, 1) - .045 - shrink, smooth(z, 2) + .03 + lift, .004
        trough = rounded([(-(a + r), top), (-a, top), (-a * .90, low), (a * .90, low), (a, top), (a + r, top)], [r, .25, .25, r], 61)
        roof = np.stack([np.linspace(a + r, -(a + r), ROOF + 2)[1:-1], np.full(ROOF, top)], 1)
        ring = np.concatenate([trough, roof])
        return ring[:, 0] + MIDDLE, ring[:, 1]

    duct = []
    for s in np.linspace(0, 1, 16):
        z = -2.80 - 3.2 * s
        x, y = inner(max(z, -3.8), .03 * s, -.03 - .07 * ease(0, .5, s), .05 * s)
        # Turns from the intake's shape into the round face of the engine.
        turned, f = np.arctan2(y + .38, x - MIDDLE), ease(.25, 1, s)
        x, y = x + (MIDDLE + .32 * np.cos(turned) - x) * f, y + (-.38 + .32 * np.sin(turned) - y) * f
        duct.append(np.stack([x, y, z + (rake(-2.80, y) + 2.80) * (1 - s)], 1))
    out['duct'] = np.array(duct)

    jet = []
    for s in np.linspace(0, 1, 14):
        z = -9.75 + 2.3 * s
        x, y = inner(z, .03 * s, -.02 - .21 * ease(0, .85, s), .13 * ease(.15, 1, s))      # the ramp under the tail comes down to the throat
        jet.append(np.stack([x, y, z + (rake(-9.75, y) + 9.75) * (1 - s)], 1))
    out['jet'] = np.array(jet)
    return out


AROUND = 61                             # points around a housing's outer skin


def engines():
    """Both engines: name, material, and a mesh each. The skin wears the author's coating, whose picture lies flat under the hull: the
    housings' sides are rolled out on it from their middle, so that the tiles run round them without being stretched."""
    right = housing(Belly())
    for side in (1, -1):
        def piece(name, rings, outwards, closed, material, picture):
            r = np.asarray(rings) * [side, 1, 1]
            v, n, f = loft(r, closed)
            n = n if outwards(r, v, n) else -n
            return f"{name}_{'R' if side > 0 else 'L'}", material, (v, n, picture(r, v), turn(v, n, f))

        def away(r, v, n):
            return (n * (v - r.mean(1, keepdims=True).repeat(r.shape[1], 1).reshape(-1, 3))).reshape(*r.shape[:2], 3).sum((0, 1, 2)) > 0

        def rolled(r, v):
            across = np.c_[np.zeros(len(r)), np.linalg.norm(np.diff(r[..., :2], axis=1), axis=2).cumsum(1)]
            across -= across[:, AROUND // 2, None]
            way = np.sign(r[len(r) // 2, -1, 0] - r[len(r) // 2, 0, 0])
            return flat(side * MIDDLE + way * across.ravel(), v[:, 2])

        def inwards(start):
            """Round and round, and in: the exhaust has the left half of its picture, the intake the right half."""
            return lambda r, v: np.stack([start + .01 + .48 * np.tile(np.arange(r.shape[1]) / (r.shape[1] - 1), len(r)),
                                          np.repeat(np.arange(len(r)) / (len(r) - 1), r.shape[1]) * .96], 1)

        nowhere = lambda r, v: np.zeros((len(v), 2))
        yield piece('skin', right['skin'], away, False, 'Blue titanium', rolled)
        yield piece('duct', right['duct'], lambda *a: not away(*a), True, 'inside', inwards(.5))
        yield piece('jet', right['jet'], lambda *a: not away(*a), True, 'inside', inwards(0))
        for name, i, near in (('front', 0, right['duct'][0]), ('rear', -1, right['jet'][0])):
            outer, near = right['skin'][i], near[:AROUND]
            middle = (outer + near) / 2 + [0, 0, .015 if name == 'front' else -.012]
            yield piece('rim_' + name, [outer, middle, near], lambda r, v, n: (n[:, 2].mean() > 0) == (name == 'front'), False, 'rim', nowhere)
        for name, ahead in (('duct', 1.), ('jet', -1.)):
            ring = right[name][-1] * [side, 1, 1]
            k = np.arange(len(ring))
            v, n = np.r_[ring, ring.mean(0)[None]], np.tile([0, 0, ahead], (len(ring) + 1, 1))
            t = np.stack([k, (k + 1) % len(ring), np.full(len(ring), len(ring))], 1)
            yield f"{name}_end_{'R' if side > 0 else 'L'}", name + ' end', (v, n, np.zeros((len(v), 2)), turn(v, n, t))


def flat(x, z):
    """Where a point of the hull lies in the author's coating, which is drawn from above, nose to the right."""
    return np.stack([(z + 10.8) / 21.6, (x + 6.5) / 13], 1)
