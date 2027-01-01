"""New shapes: rounds the coarse outer skin, then narrows and rounds the nose. geo.pkl in, shaped.pkl out."""

import re, pickle, sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from smooth import smooth, weld
from wells import fit

SKIN = lambda x: x['mats'][0][:4] in ('1001', '1002', '1003', '1004', '1005')
# ---- the nose. Stations along the aircraft: half width now, half width wanted, height factor
Z = np.array([-3.0, -2.0, -1.0, 0.0, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.04])
H = np.array([1.37, 1.27, 1.18, 1.10, 0.98, 0.94, 0.88, 0.79, 0.69, 0.57, 0.41, 0.23, 0.03])
T = np.array([1.37, 1.25, 1.09, 0.94, 0.79, 0.72, 0.655, 0.592, 0.520, 0.435, 0.325, 0.190, 0.030])
KY = np.array([1.00, 1.00, 1.00, 1.00, 1.00, 1.00, 1.00, 1.07, 1.10, 1.13, 1.15, 1.15, 1.10])
YC = np.array([-0.9, -0.9, -0.9, -0.9, -0.9, -0.9, -0.92, -0.96, -1.01, -1.06, -1.11, -1.15, -1.16])
P = np.array([0.55, 0.55, 0.55, 0.55, 0.54, 0.46, 0.12, 0, 0, 0, 0, 0, 0])  # the canopy and what is in it stay
LONG = 1.10
FROM = 2.1


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


from scipy.interpolate import PchipInterpolator as PC

fH, fT, fK, fY, fP = [PC(Z, a) for a in (H, T, KY, YC, P)]


def narrow(w):
    z = np.clip(w[:, 2], Z[0], Z[-1])
    h, t, k, yc, p = [f(z) for f in (fH, fT, fK, fY, fP)]
    ax = np.abs(w[:, 0])
    p = p * step(-1.2, -0.75, w[:, 1])
    D = np.maximum(h - p, 1e-3)
    s = (t - p) / D
    on = step(-1.95, -1.45, w[:, 1])  # the intake below keeps its width
    d = np.clip(ax - p, 0, D)
    c = np.where(p > 0.02, 1 - s, 0) / D
    lin = np.where(p > 0.02, 1, s)
    blend = np.clip(p / 0.12, 0, 1)
    inside = (1 - blend) * (d * s) + blend * (d - (1 - s) * d * d / D)  # full scaling ahead of the windshield, only the shoulders beside the canopy
    move = ax - p - inside * 1.0
    move = np.where(ax <= p, 0, np.where(ax < h, d - inside, (h - t) * (1 - step(0, 1.6, ax - h))))
    y = yc + (w[:, 1] - yc) * k
    zz = np.where(w[:, 2] > FROM, FROM + (w[:, 2] - FROM) * (1 + (LONG - 1) * step(FROM, FROM + 0.8, w[:, 2])), w[:, 2])
    return np.stack([np.sign(w[:, 0]) * (ax - move * on), w[:, 1] + (y - w[:, 1]) * on, zz], 1)


def bend(x, rigid=False):
    """moves the points, and turns the normals with them"""
    o = x['m'][:3, 3]
    w = x['v'] + o
    q = narrow(w)
    if rigid:  # the gun moves in one piece with the skin beside it
        a = w.copy()
        a[:, 0] = np.sign(w[:, 0]) * fH(np.clip(w[:, 2], Z[0], Z[-1]))
        q = w + (narrow(a) - a) * [1, 0, 0]
        return dict(x, v=(q - o).astype('f4'))
    e = 1e-3
    J = np.stack([(narrow(w + np.eye(3)[i] * e) - narrow(w - np.eye(3)[i] * e)) / (2 * e) for i in range(3)], 2)
    n = np.einsum('nji,nj->ni', np.linalg.inv(J), x['n'])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    return dict(x, v=(q - o).astype('f4'), n=n.astype('f4'))


INSIDE = re.compile('^(Deck|Seat|Stick|Throttle|tacScreen|Canopy|Gear|Wheel|Burner|Nozzle|Bay|Door|NoseDoor)')
FLAT = re.compile('^(Wing|Tip|Root|Canard|Fin|Tailplane|Elevon|Rudder)')  # thin and straight on purpose
FOOT = (np.array([1.0, 1.2, 1.4, 1.6, 1.8, 1.95]), np.array([0.50, 0.50, 0.48, 0.39, 0.31, 0.12]))  # half width of the windshield's frame


def fair(xs):
    """evens out the nose: the mod's rings have different numbers of corners, which leaves dents between them"""

    def polar(w):
        yc = np.interp(w[:, 2], [1, 2, 3, 4, 5.2], [-0.86, -0.92, -1.0, -1.1, -1.15])
        return np.arctan2(w[:, 0], w[:, 1] - yc), np.hypot(w[:, 0], w[:, 1] - yc), yc

    A = []
    for x in xs:  # even samples of the surface
        w = (x['v'] + x['m'][:3, 3])[x['tris'][0]]
        w = w[w[:, :, 2].mean(1) > 0.9]
        n = np.maximum(1, (np.linalg.norm(np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0]), axis=1) * 2500).astype(int))
        w = np.repeat(w, n, 0)
        r = np.random.default_rng(1).dirichlet((1, 1, 1), len(w))
        A.append((w * r[:, :, None]).sum(1))
    A = np.concatenate(A)
    a, r, _ = polar(A)
    a = np.concatenate([a, a - 2 * np.pi, a + 2 * np.pi])
    r = np.tile(r, 3)
    z = np.tile(A[:, 2], 3)
    from scipy.spatial import cKDTree

    SA, SZ = 0.17, 0.42
    tree = cKDTree(np.stack([a / SA, z / SZ], 1))
    out = []
    for x in xs:
        w = x['v'] + x['m'][:3, 3]
        k = np.where(w[:, 2] > 1.6)[0]
        if not len(k):
            out.append(x)
            continue
        q = w[k]
        t, ro, yc = polar(q)
        rn = ro.copy()
        for i, nb in enumerate(tree.query_ball_point(np.stack([t / SA, q[:, 2] / SZ], 1), 2.2)):
            if len(nb) < 30:
                continue
            da, dz = a[nb] - t[i], z[nb] - q[i, 2]
            g = np.exp(-0.5 * ((da / SA) ** 2 + (dz / SZ) ** 2) * 1.5)
            M = np.stack([np.ones_like(da), da, dz, da * da, da * dz, dz * dz], 1)
            rn[i] = np.linalg.lstsq(M * np.sqrt(g)[:, None], r[nb] * np.sqrt(g), rcond=None)[0][0]
        b = step(1.75, 2.3, q[:, 2]) * (1 - step(4.75, 5.0, q[:, 2]))
        rr = ro + (rn - ro) * b
        q = np.stack([np.sin(t) * rr, yc + np.cos(t) * rr, q[:, 2]], 1)
        w[k] = q
        out.append(dict(x, v=w - x['m'][:3, 3]))
    return out


def under(w):
    """lets the skin under the windshield down a little, so that the frame stays free"""
    f = np.interp(w[:, 2], *FOOT, left=0.5, right=0)
    d = 0.012 * step(1.0, 1.3, w[:, 2]) * (1 - step(1.78, 1.9, w[:, 2])) * (1 - step(0, 0.06, np.abs(w[:, 0]) - f)) * (w[:, 1] > -0.6)
    w = w.copy()
    w[:, 1] -= d
    return w


def coaming(skin, like):
    """a dark floor under the windshield instead of bare paint"""
    import trimesh

    m = trimesh.util.concatenate([trimesh.Trimesh(x['v'] + x['m'][:3, 3], x['tris'][0], process=False) for x in skin if x['path'].startswith('Airframe/1001')])
    zs = np.linspace(1.12, 1.915, 18)
    us = np.linspace(-1, 1, 25)
    P = np.array([[u * (np.interp(z, *FOOT) - 0.012), 0, z] for z in zs for u in us])
    o = P + [0, 1, 0]
    import bpy
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector

    t = BVHTree.FromPolygons(m.vertices.tolist(), m.faces.tolist())
    hit = [t.ray_cast(Vector(p), Vector((0, -1, 0))) for p in o]
    y = np.array([h[0][1] if h[0] is not None and h[0][1] > -0.6 else np.nan for h in hit]).reshape(18, 25)
    for j in range(25):
        c = y[:, j]
        g = ~np.isnan(c)
        y[:, j] = np.interp(zs, zs[g], c[g])
    P[:, 1] = y.ravel() + 0.007 - 0.005 * step(1.75, 1.9, P[:, 2])
    T = []
    for i in range(17):
        for j in range(24):
            a = i * 25 + j
            T += [[a, a + 25, a + 1], [a + 1, a + 25, a + 26]]
    T = np.array(T)
    q = trimesh.Trimesh(P, T, process=False)
    n = np.array(q.vertex_normals)
    n *= np.sign(n[:, 1:2])
    g = np.cross(P[T[0, 1]] - P[T[0, 0]], P[T[0, 2]] - P[T[0, 0]])
    T = T if g[1] > 0 else T[:, ::-1]
    return dict(
        like, path='Airframe/Coaming', mesh='Airframe/Coaming', m=np.eye(4), v=P.astype('f4'), n=n.astype('f4'), uv=(P[:, [0, 2]] * 3).astype('f4'), tris=[T]
    )


def shade(xs, crease=38):
    """new normals: every corner shares the shading of the faces around its place that look about the same way, across parts too"""
    W = [x['v'] + x['m'][:3, 3] for x in xs]
    I = weld(W)
    F = []
    C = []
    A = []
    K = []
    for k, (w, i, x) in enumerate(zip(W, I, xs)):
        t = x['tris'][0]
        p = w[t].astype('f8')
        f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        old = x['n'][t].sum(1)
        f *= np.where((f * old).sum(1) < 0, -1, 1)[:, None]
        f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-15)
        a = np.stack(
            [
                np.arccos(
                    np.clip(
                        (lambda u, v: (u * v).sum(1) / np.maximum(np.linalg.norm(u, axis=1) * np.linalg.norm(v, axis=1), 1e-15))(
                            p[:, (j + 1) % 3] - p[:, j], p[:, (j + 2) % 3] - p[:, j]
                        ),
                        -1,
                        1,
                    )
                )
                for j in range(3)
            ],
            1,
        )
        F.append(np.repeat(f, 3, 0))
        C.append(i[t].ravel())
        A.append(a.ravel())
        K.append(np.full(t.size, k))
    F, C, A, K = map(np.concatenate, (F, C, A, K))
    n = C.max() + 1
    order = np.argsort(C, kind='stable')
    start = np.searchsorted(C[order], np.arange(n + 1))
    cos = np.cos(np.radians(crease))
    N = np.empty_like(F)
    for a, b in zip(start[:-1], start[1:]):
        o = order[a:b]
        f = F[o]
        m = ((f @ f.T) > cos) * A[o]
        q = m @ f
        N[o] = q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-12)
    out = []
    for k, x in enumerate(xs):
        t = x['tris'][0]
        c = N[K == k]
        i = t.ravel()
        key = np.concatenate([i[:, None], np.round(c * 200)], 1).astype(int)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        j = i[first]
        out.append(dict(x, v=x['v'][j], uv=x['uv'][j], n=c[first].astype('f4'), tris=[inv.reshape(-1, 3)]))
    return out


def one_probe(xs):
    """The mod has two rods on the tip of the nose, a level one and a longer one that hangs down beside it. The longer one stays, in line
    with the nose."""
    cap = next(x for x in xs if x['path'] == 'Probe/Dielectric cap')
    points = cap['v'] + cap['m'][:3, 3]
    middle = lambda p, z: (lambda ring: (ring.min(0) + ring.max(0)) / 2)(p[np.abs(p[:, 2] - z) < 0.01])
    back, tip = [middle(points, z) for z in sorted(set(points[:, 2].round(2)))[-2:]]
    out = []
    for x in xs:
        if x['path'] == 'Probe/Titanium':
            w = x['v'] + x['m'][:3, 3]
            t = x['tris'][0]
            rods = w[:, 2] > 3  # the rest of the part is further back
            end = w[:, 2].max()
            count, piece = connected_components(coo_matrix((np.ones(2 * len(t)), (t[:, :2].T.ravel(), t[:, 1:].T.ravel())), (len(w), len(w))))
            reach = np.full(count, -np.inf)
            np.maximum.at(reach, piece, w[:, 2])
            long = np.nonzero(rods & (reach[piece] > end - 0.01))[0]
            a, b = [middle(w[long], z) for z in (w[long, 2].min(), end)]
            z = w[long, 2:]
            along = lambda p, q: p + (q - p) * (z - p[2]) / (q[2] - p[2])
            w[long] += along(back, tip) - along(a, b)
            left = np.union1d(np.nonzero(~rods)[0], long)
            new = np.full(len(w), -1)
            new[left] = np.arange(len(left))
            x = dict(x, v=(w - x['m'][:3, 3])[left].astype(x['v'].dtype), n=x['n'][left], uv=x['uv'][left], tris=[new[t[np.isin(t, left).all(1)]]])
        out.append(x)
    return out


def build(xs):
    out = [x for x in xs if not SKIN(x)]
    ys = smooth(
        shade([x for x in xs if SKIN(x)]),
        fine=0.003,
        coarse=0.02,
        most=4,
        still=lambda x: bool(FLAT.search(x['path'])) or x['mats'][0][:4] == '1004',
        calm=lambda w: (np.abs(w[:, 0]) > 0.9) & (w[:, 2] > -1.6) & (w[:, 2] < 0.3) & (w[:, 1] > -1.3) & (w[:, 1] < -0.72),
    )
    cap = [x for x in out if x['path'] == 'Probe/Dielectric cap']
    out = [x for x in out if x['path'] != 'Probe/Dielectric cap']
    ys = fair(ys + cap)
    ys = [y if INSIDE.search(y['path']) else dict(bend(y), v=under(bend(y)['v'] + y['m'][:3, 3]) - y['m'][:3, 3]) for y in ys]
    cap = ys[-1:]
    ys = shade(ys)
    fr = ys + [coaming(ys, next(x for x in xs if x['path'] == 'Deck/Flight deck • Rubber'))]
    for y in out:
        if SKIN(y) or INSIDE.search(y['path']):
            fr.append(y)
            continue
        fr.append(bend(y, y['path'].startswith('Cannon')))
    return fit(one_probe(fr))


if __name__ == '__main__':
    xs = pickle.load(open('kr/geo.pkl', 'rb'))
    ys = build(xs)
    n = lambda g: sum(len(x['tris'][0]) for x in g if SKIN(x))
    print('skin triangles', n(xs), '->', n(ys))
    pickle.dump(ys, open('kr/shaped.pkl', 'wb'))
