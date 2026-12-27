"""Covers for the main landing gear: what is seen from below when the gear is up.

As on the real aircraft, the outer wheel closes its own well and stays bare. Three things go around it:
  cover()   a panel on the leg that closes the slot from the wing to the wheel, in the paint of the wing and the belly beside it
  well()    a painted ring that makes the mod's oval hole as round and as small as the wheel
  seal()    a dark rubber lip between that ring, or the panel's end, and the tyre

Everything is worked out for the right side with the gear up, in the aircraft's axes, and mirrored for the left.
"""
import numpy as np
import common

FOLD = np.radians(80)                                   # how far the mod's main legs fold
HINGE = np.array([3.35, -1.05, .95])
IN, OUT = np.array([-np.sin(FOLD), -np.cos(FOLD), 0]), np.array([np.cos(FOLD), -np.sin(FOLD), 0])   # down the folded leg; out of the wheel's face
WHEEL = HINGE + 2.14 * IN                               # the wheels' middle; their radius is .58
HOLE, LIP = .628, .588                                  # radius of the round well, and of the seal's inner edge
HALF, END = .214, 3.612                                 # half the panel's width (the slot's is .22), and where it ends in the wing
CORNER = 2.347                                          # where the wing meets the belly
CLEAR = .118                                            # how far the panel stays from the middle of the leg


def turn_down(p):
    """From the aircraft with the gear up to the axes of the right leg."""
    d = np.asarray(p) - HINGE
    return np.stack([d @ OUT, -(d @ IN), d[..., 2]], -1)


class Skin:
    """The mod's painted faces around the gear, to read heights and places on the paint sheet from."""
    def __init__(self, x, side):
        w = common.world(x) * [side, 1, 1]
        t = x['tris'][0][common.outer(x)[0]]
        c = w[t].mean(1)
        n = np.cross(w[t[:, 1]] - w[t[:, 0]], w[t[:, 2]] - w[t[:, 0]]) * side
        area = np.linalg.norm(n, axis=1)
        n /= np.maximum(area, 1e-12)[:, None]
        # slivers say little about the paint, and faces that look up are the wing's upper side
        near = (area > 2e-4) & (n[:, 1] < .2) & (np.abs(w[t][:, :, 2] - .95).min(1) < 1.2) & (c[:, 1] < -.9) & (c[:, 0] > 0)
        self.p, self.u, self.n = w[t[near]], x['uv'][t[near]], n[near]

    def places(self, at, points):
        """Places on the sheet for the points, all from the face nearest to at, so that a strip never crosses the sheet."""
        a, b, c = self.p[:, 0], self.p[:, 1], self.p[:, 2]
        def bary(q):
            e, f, g = b - a, c - a, q - a
            ee, ef, ff, ge, gf = (e * e).sum(1), (e * f).sum(1), (f * f).sum(1), (g * e).sum(1), (g * f).sum(1)
            d = ee * ff - ef ** 2
            v, w = (ff * ge - ef * gf) / d, (ee * gf - ef * ge) / d
            return np.stack([1 - v - w, v, w], 1)
        k = np.clip(bary(at), 0, None)
        k /= k.sum(1, keepdims=True)
        i = np.linalg.norm((k[:, :, None] * self.p).sum(1) - at, axis=1).argmin()
        return np.array([bary(q)[i] @ self.u[i] for q in points])


def belly_line(belly):
    """The belly's outline beside the well, which is the same all along it: heights by place from the middle."""
    q = belly.p[belly.n[:, 1] < -.3].reshape(-1, 3)
    q = q[np.abs(q[:, 2] - .95) < .75]
    x = np.unique(q[:, 0].round(3))
    y = np.array([q[np.abs(q[:, 0] - v) < .002][:, 1].min() for v in x])
    return lambda v: np.interp(v, x, y)


def around(line, angle, r):
    """The point of the belly's surface at that angle around the folded wheel's axle, r away from it."""
    p = WHEEL + r * (np.cos(angle) * -IN + np.sin(angle) * np.array([0, 0, 1.]))
    s = .55
    for _ in range(12):
        q = p + s * OUT
        s += (q[1] - line(q[0])) / -OUT[1]
    return p + s * OUT


def wing_height(x, z):
    """The wing's underside beside the slot is flat."""
    return -1.155 + (x - 3.62) * .0913 - (z - .73) * .0725


def panel(line):
    """The panel's outer face as rows of points across it, from the wing's end to the wheel, in three pieces that meet in edges."""
    z = np.linspace(-HALF, HALF, 15)
    round_ = np.clip(np.cos(np.pi / 2 * z / HALF), 0, 1) ** 1.2
    wing = []
    for x in np.r_[END, np.linspace(3.5, CORNER, 13)]:
        p = np.stack([np.full_like(z, x), wing_height(x, z + .95), z + .95], 1)
        need = np.maximum(CLEAR - (p - HINGE) @ OUT, 0)[7]          # the leg lies a little lower than the wing near the belly
        p[:, 1] -= need * round_
        wing.append(p)
    wing = np.array(wing)
    low = 2.275
    last = np.array([around(line, np.arcsin(v / HOLE), HOLE) for v in z])
    wall = []
    for k in np.linspace(0, 1, 5):
        a, b = wing[-1], np.stack([np.full_like(z, 2.33), np.full_like(z, -1.687), z + .95], 1)
        wall.append(a + (b - a) * k)
    floor = [np.stack([x := low + (last[:, 0] - low) * k, line(x), z + .95], 1) for k in np.linspace(0, 1, 8)]
    return wing, np.array(wall), np.array([wall[-1]] + floor)


def normals(P):
    n = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
    return n * np.where((n @ [.35, -1, 0]) < 0, -1, 1)[..., None]


def cover(b, X, side):
    """Adds the panel to the leg (painted part 0) and the seal at its end (dark part 2)."""
    skins = {k: Skin(X[k + ('R' if side > 0 else 'L')], side) for k in ('wing1b_', 'wing1a_', 'belly_A')}
    line = belly_line(skins['belly_A'])
    mirror = np.array([side, 1, 1])
    def add(part, p, n, t, u=None):
        b.add(part, turn_down(p) * mirror, (np.stack([n @ OUT, -(n @ IN), n[..., 2]], -1)) * mirror, t, u)
    cols = 15
    across = np.linspace(0, 1, cols)
    strip = np.array([[k, k + 1, k + cols] for k in range(cols - 1)] + [[k + 1, k + cols + 1, k + cols] for k in range(cols - 1)])
    for i, P in enumerate(panel(line)):
        N = normals(P)
        for r in range(len(P) - 1):
            p, n = P[r:r + 2], N[r:r + 2]
            # the paint beside the slot goes straight on across the panel
            edge = p[:, 0] - [0, 0, .03]
            skin = skins['belly_A' if i else 'wing1b_' if edge[:, 0].mean() > 3 else 'wing1a_']
            uv = skin.places(edge.mean(0), np.concatenate([edge, edge - [0, 0, .03]]))
            uv = uv[:2, None] + (uv[2:, None] - uv[:2, None]) * across[None, :, None]
            add(0, p.reshape(-1, 3), n.reshape(-1, 3), strip, uv.reshape(-1, 2))
            back = p - n * .018
            add(0, back.reshape(-1, 3), -n.reshape(-1, 3), strip, uv.reshape(-1, 2))
            for c, z in ((0, -1.), (-1, 1.)):               # the panel's long edges
                q = np.stack([p[0, c], p[1, c], back[0, c], back[1, c]])
                add(0, q, np.tile([0, 0, z], (4, 1)), [[0, 1, 2], [1, 3, 2]], np.stack([uv[0, c], uv[1, c]] * 2))
    lip(add, 2, line, np.arcsin(np.linspace(-HALF, HALF, 13) / HOLE))


def lip(add, part, line, angles):
    """The rubber between hull and tyre: from the hull's edge in, and up along the tread."""
    rows = []
    for r, deep in ((HOLE + .012, .004), (HOLE - .006, .002), ((HOLE + LIP) / 2, .014), (LIP, .045), (LIP - .002, .11)):
        rows.append([around(line, a, r) - OUT * deep for a in angles])
    P = np.array(rows)
    n = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
    n *= np.where((n @ OUT) < 0, -1, 1)[..., None]
    m = len(angles)
    k = (np.arange(len(P) - 1)[:, None] * m + np.arange(m - 1)).ravel()
    t = np.concatenate([np.stack([k, k + 1, k + m], 1), np.stack([k + 1, k + m + 1, k + m], 1)])
    for s in (1, -1):
        add(part, P.reshape(-1, 3), s * n.reshape(-1, 3), t)


NOTCH = np.arcsin(.2185 / HOLE)                          # half the angle that the slot takes out of the round edge

def mended(x):
    """Some slivers beside the mod's left well share a corner with the hull's inner side and show as black shards.
    Such corners become points of their own, with the normal of their face."""
    t, v, n, u = x['tris'][0].copy(), x['v'], x['n'], x['uv']
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-12)
    f *= np.where((f * n[t].sum(1)).sum(1) < 0, -1, 1)[:, None]
    floor = (v[t][:, :, 1].max(1) < -.44) & (np.abs(v[t][:, :, 2] - 2.425).max(1) < .9)
    face, corner = np.nonzero(((n[t] * f[:, None]).sum(2) < .85) & floor[:, None])
    old = t[face, corner]
    t[face, corner] = len(v) + np.arange(len(old))
    return dict(x, v=np.concatenate([v, v[old]]), n=np.concatenate([n, f[face]]), uv=np.concatenate([u, u[old]]), tris=[t])


def well(b, x, side):
    """Keeps the belly and adds the ring from the mod's hole to the round one."""
    t = mended(x)
    b.keep(0, t, t['tris'][0][common.outer(x)[0]] if common.FRONT_ONLY else t['tris'][0])
    skin = Skin(x, side)
    line = belly_line(skin)
    floor = skin.p[skin.n[:, 1] < -.3][:, :, [0, 2]]
    def on_belly(q):
        a, e, f = floor[:, 0], floor[:, 1] - floor[:, 0], floor[:, 2] - floor[:, 0]
        d, g = e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0], q - a
        v, w = (g[:, 0] * f[:, 1] - g[:, 1] * f[:, 0]) / d, (e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / d
        return ((v > -1e-3) & (w > -1e-3) & (v + w < 1.001)).any()
    angles = np.linspace(NOTCH, 2 * np.pi - NOTCH, 73)
    inner = np.array([around(line, a, HOLE) for a in angles])
    outer = []
    middle = around(line, 0, 0)
    for k, q in enumerate(inner):
        d = (q - middle)[[0, 2]]
        far = q[[0, 2]].copy()
        beside = k in (0, len(inner) - 1)                # the first and the last run along the slot's edges
        if beside:
            d[1], far[1] = 0, .95 + np.sign(far[1] - .95) * .2215
        d /= np.linalg.norm(d)
        for _ in range(120):
            if on_belly(far):
                break
            far += d * .003
        far += d * .012                                  # it goes a little under the mod's edge
        if beside:
            far[1] = q[2]
        outer.append([far[0], line(far[0]), far[1], d[0], d[1]])
    outer = np.array(outer)
    def slope(p):
        n = np.stack([line(p[:, 0] + .02) - line(p[:, 0] - .02), np.full(len(p), -.04), np.zeros(len(p))], 1)
        return n / np.linalg.norm(n, axis=1, keepdims=True)
    M = np.linalg.inv(x['m'])
    mirror = np.array([side, 1, 1])
    def add(part, p, n, t, u=None):
        b.add(part, (p * mirror) @ M[:3, :3].T + M[:3, 3], (n * mirror) @ x['m'][:3, :3], t, u)
    for k in range(len(angles) - 1):
        o, i = outer[k:k + 2, :3] + [0, .003, 0], inner[k:k + 2]
        d = outer[k:k + 2][:, [3, 4]].mean(0)
        beyond = np.stack([o + np.array([d[0], 0, d[1]]) * s for s in (.05, .02)]).reshape(-1, 3)
        beyond[:, 1] = line(beyond[:, 0])
        uv = skin.places(beyond.mean(0), beyond)
        p = np.concatenate([o, i])
        for s in (1, -1):
            q = p - slope(p) * (0 if s > 0 else .012)
            add(0, q, s * slope(p), [[0, 1, 2], [1, 3, 2]], uv)
    # The lining of the mod's slot sticks out of the belly as two pale tabs below the wing: a painted edge hides each.
    y = np.linspace(-1.24, -1.56, 6)
    out = np.stack([2.288 + (y + 1.784) * .171, y], 1)
    uv = skin.places(np.array([2.33, -1.5, .60]), np.stack([np.full(6, 2.335), y, np.full(6, .60)], 1))
    for low, high in ((.694, .7295), (1.1705, 1.206)):
        front = np.array([[*q, z] for z in (low, high) for q in out])
        sides = [np.array([[v, h, z] for v in (2.31, None) for h in y], object) for z in (low, high)]
        strip = np.array([[k, k + 1, k + 6] for k in range(5)] + [[k + 1, k + 7, k + 6] for k in range(5)])
        add(0, front, np.tile([.986, -.168, 0], (12, 1)), strip, np.tile(uv, (2, 1)))
        for q, z in zip(sides, (-1., 1.)):
            q[6:, 0] = out[:, 0]
            add(0, q.astype(float), np.tile([0, 0, z], (12, 1)), strip, np.tile(uv, (2, 1)))


def seal(b, x, side):
    """The seal around the well, in the belly's axes: a part of its own, as the belly has no dark material."""
    line = belly_line(Skin(x, side))
    M = np.linalg.inv(x['m'])
    mirror = np.array([side, 1, 1])
    def add(part, p, n, t, u=None):
        b.add(part, (p * mirror) @ M[:3, :3].T + M[:3, 3], (n * mirror) @ x['m'][:3, :3], t, u)
    lip(add, 0, line, np.linspace(NOTCH, 2 * np.pi - NOTCH, 73))


def under_cover(p, side):
    """Flattens what would stick through the panel: points in the leg's axes."""
    q = p * [side, 1, 1]
    x = HINGE + q[:, :1] * OUT - q[:, 1:2] * IN
    flat = (np.stack([x[:, 0], wing_height(x[:, 0], q[:, 2] + .95), x[:, 2]], 1) - HINGE) @ OUT
    need = np.maximum(CLEAR - flat, 0) * np.clip(np.cos(np.pi / 2 * np.clip(q[:, 2] / HALF, -1, 1)), 0, 1) ** 1.2
    top = np.where((q[:, 1] > -1.03) & (np.abs(q[:, 2]) < .22), flat + need - .03, 9)
    q[:, 0] = np.minimum(q[:, 0], top)
    return q * [side, 1, 1]
