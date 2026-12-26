"""Building blocks for vehicles: convex blocks, slabs, turned parts and pipes with flat facets and hard edges.

Axes are Unity's: x right, y up, z forward, in metres. Every piece is a closed skin whose faces look outward."""

import numpy as np
from scipy.spatial import ConvexHull


class Piece:
    def __init__(s, v, f, cls="armour", name="", share=None, smooth=30.0, dens=1.0, flat=None):
        s.v = np.asarray(v, float)
        s.f = [list(map(int, q)) for q in f]
        # where a face lies on the sheet: ("plane", word) is drawn as seen from straight ahead, faces with the same word together;
        # ("grid", word, places) is a bent strip rolled out flat
        s.flat = flat or [("plane", i) for i in range(len(s.f))]
        s.dens = dens  # how sharp its paint is, 1 is normal
        s.cls = [cls] * len(s.f) if isinstance(cls, str) else list(cls)
        s.name = name
        s.share = share  # pieces with the same word lie on one place of the sheet
        s.smooth = smooth  # faces that meet at less than this angle look round
        s.outward()

    def outward(s):
        vol = 0.0
        for q in s.f:
            a = s.v[q[0]]
            for i in range(1, len(q) - 1):
                vol += a @ np.cross(s.v[q[i]], s.v[q[i + 1]])
        if vol < 0:
            s.flip()

    def flip(s):
        s.f = [q[::-1] for q in s.f]
        s.flat = [c if c[0] == "plane" else (c[0], c[1], c[2][::-1]) for c in s.flat]

    def moved(s, d=(0, 0, 0), turn=None, about=(0, 0, 0)):
        v = s.v
        if turn is not None:
            v = (v - about) @ np.asarray(turn).T + about
        return s.copy(v + np.asarray(d, float))

    def copy(s, v=None, **k):
        p = Piece.__new__(Piece)
        p.__dict__.update(s.__dict__)
        p.f = [list(q) for q in s.f]
        p.cls = list(s.cls)
        p.v = s.v.copy() if v is None else v
        p.__dict__.update(k)
        return p

    def mirrored(s, **k):
        p = s.copy(s.v * [-1, 1, 1], **k)
        p.flip()
        return p

    def paint(s, cls, test):
        """another kind of surface for the faces for which test(middle, normal) holds"""
        for i, q in enumerate(s.f):
            p = s.v[q]
            n = newell(p)
            if test(p.mean(0), n):
                s.cls[i] = cls
        return s


def newell(p):
    n = np.cross(p, np.roll(p, -1, 0)).sum(0)
    return n / max(np.linalg.norm(n), 1e-12)


def rot(axis, deg):
    a = np.radians(deg)
    c, s = np.cos(a), np.sin(a)
    return {
        "x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]),
        "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]),
        "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]]),
    }[axis]


def hull(points, tol=0.004, **k):
    """The convex block around some points; neighbouring triangles in one plane become one face."""
    P = np.unique(np.round(np.asarray(points, float), 5), axis=0)
    h = ConvexHull(P)
    T = h.simplices
    eq = h.equations
    n = len(T)
    par = list(range(n))

    def root(i):
        while par[i] != i:
            i = par[i]
        return i

    for i in range(n):
        for j in h.neighbors[i]:
            if eq[i, :3] @ eq[j, :3] > 0.99985 and np.abs(P[T[j]] @ eq[i, :3] + eq[i, 3]).max() < tol:
                par[root(i)] = root(j)
    groups = {}
    for i in range(n):
        groups.setdefault(root(i), []).append(i)
    F = []
    for g in groups.values():
        N = eq[g, :3].mean(0)
        N /= np.linalg.norm(N)
        ids = np.unique(T[g])
        p = P[ids]
        c = p.mean(0)
        a = np.cross(N, [0.3, 0.9, 0.31])
        a /= np.linalg.norm(a)
        b = np.cross(N, a)
        q = np.c_[(p - c) @ a, (p - c) @ b]
        if len(ids) > 3:
            try:
                o = ConvexHull(q).vertices
                ids, q = ids[o], q[o]
            except Exception:
                pass
        ids = ids[np.argsort(np.arctan2(q[:, 1], q[:, 0]))]
        F.append(ids if newell(P[ids]) @ N > 0 else ids[::-1])
    return Piece(P, F, **k)


def box(x0, x1, y0, y1, z0, z1, c=0.0, top=None, **k):
    """A block; c cuts its upright and upper edges, top (dx, dz front, dz rear) pulls the upper face in."""
    x0, x1 = sorted((x0, x1))
    dx, df, dr = top or (0, 0, 0)
    P = []
    for y, i in ((y0, 0), (y1 - c, 0), (y1, 1)) if c else ((y0, 0), (y1, 0)):
        t = (y - y0) / (y1 - y0)
        a, b = x0 + dx * t + c * i, x1 - dx * t - c * i
        e, f = z0 + dr * t + c * i, z1 - df * t - c * i
        if c:
            P += [(a + c, y, e), (b - c, y, e), (b, y, e + c), (b, y, f - c), (b - c, y, f), (a + c, y, f), (a, y, f - c), (a, y, e + c)]
        else:
            P += [(a, y, e), (b, y, e), (b, y, f), (a, y, f)]
    return hull(P, **k)


def slab(outline, x0, x1, axis="x", **k):
    """A flat shape pushed through some thickness. outline: (z, y) for x, (x, z) for y, (x, y) for z; may be hollowed."""
    o = np.asarray(outline, float)
    m = len(o)

    def put(t):
        if axis == "x":
            return np.c_[np.full(m, t), o[:, 1], o[:, 0]]
        if axis == "y":
            return np.c_[o[:, 0], np.full(m, t), o[:, 1]]
        return np.c_[o[:, 0], o[:, 1], np.full(m, t)]

    V = np.vstack([put(x0), put(x1)])
    F = [list(range(m))[::-1], list(range(m, 2 * m))] + [[i, (i + 1) % m, m + (i + 1) % m, m + i] for i in range(m)]
    return Piece(V, F, **k)


def loft(rings, caps=True, **k):
    """Skin over rings with the same number of corners."""
    R = [np.asarray(r, float) for r in rings]
    m = len(R[0])
    V = np.vstack(R)
    F, flat = [], []
    run = np.r_[0, np.cumsum([np.linalg.norm(b - a, axis=1).mean() for a, b in zip(R, R[1:])])]
    round_ = np.linalg.norm(R[0] - np.roll(R[0], -1, 0), axis=1).mean()
    for i in range(len(R) - 1):
        for j in range(m):
            a, b = i * m + j, i * m + (j + 1) % m
            F.append([a, b, b + m, a + m])
            flat.append(("grid", "skin", [(run[i], j * round_), (run[i], (j + 1) * round_), (run[i + 1], (j + 1) * round_), (run[i + 1], j * round_)]))
    if caps:
        F += [list(range(m))[::-1], [(len(R) - 1) * m + j for j in range(m)]]
        flat += [("plane", "a"), ("plane", "b")]
    return Piece(V, F, flat=flat, **k)


def turned(profile, n=12, axis="z", at=(0, 0, 0), turn=0.0, cls="armour", **k):
    """A lathe part. profile: (place along the axis, radius); a radius of 0 closes the end. cls: one word or one for each step."""
    a = (np.arange(n) + 0.5) / n * 2 * np.pi + np.radians(turn)
    V, idx = [], []
    for t, r in profile:
        if r < 1e-6:
            idx.append([len(V)] * n)
            V.append((0, 0, t))
        else:
            idx.append(list(range(len(V), len(V) + n)))
            V += [(np.cos(q) * r, np.sin(q) * r, t) for q in a]
    F, C, flat = [], [], []
    steps = [cls] * (len(profile) - 1) if isinstance(cls, str) else list(cls)
    for i in range(len(profile) - 1):
        for j in range(n):
            q = [idx[i][j], idx[i][(j + 1) % n], idx[i + 1][(j + 1) % n], idx[i + 1][j]]
            (t0, r0), (t1, r1) = profile[i], profile[i + 1]
            wide = 2 * np.pi * max(r0, r1) / n
            far = np.hypot(t1 - t0, r1 - r0)
            if len(set(q)) < 3:
                continue
            if min(r0, r1) < 1e-6 or abs(t1 - t0) < 0.8 * abs(r1 - r0):
                flat.append(("plane", "step%d" % i))
                q = list(dict.fromkeys(q))
            else:
                flat.append(("grid", "step%d" % i, [(j * wide, 0), ((j + 1) * wide, 0), ((j + 1) * wide, far), (j * wide, far)]))
            F.append(q)
            C.append(steps[i])
    if profile[0][1] > 1e-6:
        F.append(idx[0][::-1])
        C.append(steps[0])
        flat.append(("plane", "start"))
    if profile[-1][1] > 1e-6:
        F.append(idx[-1])
        C.append(steps[-1])
        flat.append(("plane", "end"))
    V = np.array(V, float)
    if axis == "x":
        V = V[:, [2, 1, 0]] * [1, 1, -1]
    elif axis == "y":
        V = V[:, [0, 2, 1]] * [1, 1, -1]
    k.setdefault("smooth", 40.0)
    return Piece(V + at, F, cls=C, flat=flat, **k)


def pipe(path, r, n=6, close=False, **k):
    """A round bar along some points, with mitred corners."""
    P = np.asarray(path, float)
    m = len(P)
    R = []
    up = None
    for i in range(m):
        a = P[i] - P[i - 1] if (i or close) else P[1] - P[0]
        b = P[(i + 1) % m] - P[i] if (i < m - 1 or close) else P[-1] - P[-2]
        a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
        t = a + b
        t /= np.linalg.norm(t)
        if up is None:
            up = np.cross(t, [0.13, 0.97, 0.21] if abs(t[1]) < 0.9 else [1, 0, 0])
        up = up - t * (up @ t)
        up /= np.linalg.norm(up)
        w = np.cross(t, up)
        s = 1 / max(np.sqrt((1 + a @ b) / 2), 0.5)
        bend = a - b
        bend = bend / np.linalg.norm(bend) if np.linalg.norm(bend) > 1e-6 else up * 0
        q = []
        for j in range(n):
            g = (j + 0.5) / n * 2 * np.pi
            d = up * np.cos(g) + w * np.sin(g)
            q.append(P[i] + r * (d + bend * (d @ bend) * (s - 1)))
        R.append(q)
    k.setdefault("smooth", 70.0)
    if close:
        V = np.vstack(R)
        F = [[i * n + j, i * n + (j + 1) % n, (i + 1) % m * n + (j + 1) % n, (i + 1) % m * n + j] for i in range(m) for j in range(n)]
        w, d = 2 * np.pi * r / n, np.linalg.norm(P - np.roll(P, -1, 0), axis=1).mean()
        flat = [("grid", "skin", [(i * d, j * w), (i * d, (j + 1) * w), ((i + 1) * d, (j + 1) * w), ((i + 1) * d, j * w)]) for i in range(m) for j in range(n)]
        return Piece(V, F, flat=flat, **k)
    return loft(R, **k)


# ---- the running belt, on the game's own track material ----

# across: place from the middle of the belt in half widths, height over the pitch line in metres, picture column, normal (across, up)
BELT = [
    (-1.0, 0.0, 1.942, -0.98, -0.2), (-1.02, 0.04, 1.893, -0.8, 0.6), (-0.7, 0.059, 1.766, -0.09, 0.99), (0.7, 0.059, 1.239, 0.09, 0.99),
    (1.02, 0.04, 1.112, 0.8, 0.6), (1.0, 0.0, 1.064, 0.98, -0.2),
    (1.0, 0.0, 1.064, 0.98, -0.2), (0.97, -0.04, 1.114, 0.59, -0.8), (0.67, -0.021, 1.237, -0.09, -0.99), (-0.67, -0.021, 1.767, 0.09, -0.99),
    (-0.97, -0.04, 1.891, -0.59, -0.8), (-1.0, 0.0, 1.941, -0.98, -0.2),
]  # fmt: skip


def wrap(circles, step=24.0):
    """The path of a belt around wheels (z, y, radius), given in order round the loop, front first and over the bottom."""
    out = []
    n = len(circles)

    def tangent(a, b):
        d = np.subtract(b[:2], a[:2])
        L = np.hypot(*d)
        t = np.arctan2(d[1], d[0])
        return t + np.arccos(np.clip((a[2] - b[2]) / L, -1, 1))

    for i in range(n):
        a, b, c = circles[i - 1], circles[i], circles[(i + 1) % n]
        s, e = tangent(a, b), tangent(b, c)
        e = s - ((s - e) % (2 * np.pi))
        if s - e > np.pi * 1.6:
            e = s
        k = max(1, int(np.ceil(np.degrees(s - e) / step)))
        for q in np.linspace(s, e, k + 1):
            out.append((b[0] + b[2] * np.cos(q), b[1] + b[2] * np.sin(q), np.cos(q), np.sin(q)))
    return out


def belt(path, x, half, per=0.59):
    """Points, normals, picture places and triangles of one belt; path: (z, y, normal z, normal y)"""
    p = np.array(path)
    keep = [0]
    for i in range(1, len(p)):
        if np.hypot(*(p[i, :2] - p[keep[-1], :2])) > 0.02:
            keep.append(i)
    p = np.vstack([p[keep], p[keep[:1]]])
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(p[:, :2], axis=0).T))]
    turns = np.round(d[-1] * per * 8) / 8
    v = d / d[-1] * turns
    V, N, U, T = [], [], [], []
    m = len(BELT)
    for i, (z, y, nz, ny) in enumerate(p):
        for a, h, u, na, nh in BELT:
            V.append((x + a * half, y + ny * h, z + nz * h))
            N.append((na, ny * nh, nz * nh))
            U.append((u, v[i]))
    V, N = np.array(V), np.array(N)
    for i in range(len(p) - 1):
        for j in range(m - 1):
            if j == 5:
                continue
            a = i * m + j
            for t in ((a, a + 1, a + m), (a + 1, a + m + 1, a + m)):
                n = np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]])
                T.append(t if n @ N[list(t)].sum(0) > 0 else t[::-1])
    N /= np.linalg.norm(N, axis=1, keepdims=True)
    return dict(v=V, n=N, uv=np.array(U), t=np.array(T))
