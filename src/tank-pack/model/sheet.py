"""From pieces to a finished vehicle: drops faces nobody can see, lays the rest out on one sheet, and gives every spot of the
sheet its place in space, so that paint can be described in metres on the vehicle itself."""

import numpy as np

from kit import newell


class Chart:
    def __init__(s, kind):
        s.kind = kind
        s.faces = []  # (piece, face number, places in metres)


def triangles(V, F):
    return np.array([(q[0], q[i], q[i + 1]) for q in F for i in range(1, len(q) - 1)])


def seen(pieces, others=(), rays=48, seed=3):
    """For each piece, which faces can be seen from anywhere outside"""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    V, F, own = [], [], []
    for k, p in enumerate(list(pieces) + list(others)):
        b = len(V)
        V += [tuple(q) for q in p.v]
        for q in p.f:
            for i in range(1, len(q) - 1):
                F.append((q[0] + b, q[i] + b, q[i + 1] + b))
    tree = BVHTree.FromPolygons(V, F, epsilon=0.0)
    r = np.random.default_rng(seed)
    D = r.normal(size=(rays, 3))
    D /= np.linalg.norm(D, axis=1, keepdims=True)
    out = []
    for p in pieces:
        ok = []
        for q in p.f:
            P = p.v[q]
            n = newell(P)
            c = P.mean(0)
            spots = [c] + [c + (a - c) * t for a in P for t in (0.9, 0.5)] + [((a + b) / 2 - c) * 0.93 + c for a, b in zip(P, np.roll(P, -1, 0))]
            hit = False
            for i, s in enumerate(spots):
                o = Vector(s + n * 0.0015)
                for d in np.roll(D, i * 7, axis=0):
                    k = d @ n
                    if abs(k) < 0.04:
                        continue
                    d = d if k > 0 else -d
                    if tree.ray_cast(o, Vector(d))[0] is None:
                        hit = True
                        break
                if hit:
                    break
            ok.append(hit)
        out.append(ok)
    return out


def charts(pieces, ok):
    """Groups faces into flat patches. Pieces that share a word share the patches of the first of them."""
    out = []
    masters = {}
    place = {}  # (piece number, face number) -> (chart, places)
    order = sorted(range(len(pieces)), key=lambda i: -sum(ok[i]))
    for pi in order:
        p = pieces[pi]
        if p.share in masters if p.share else False:
            mi = masters[p.share]
            m = pieces[mi]
            same = [sorted(q) for q in m.f] == [sorted(q) for q in p.f]
            cm, cp = m.v.mean(0), p.v.mean(0)
            good = same
            pair = {}
            if not same:
                for fi, q in enumerate(p.f):
                    if not ok[pi][fi]:
                        continue
                    a = p.v[q] - cp
                    best = min(range(len(m.f)), key=lambda j: np.linalg.norm((m.v[m.f[j]] - cm).mean(0) - a.mean(0)) + (9 if len(m.f[j]) != len(q) else 0))
                    b = m.v[m.f[best]] - cm
                    if len(b) != len(a):
                        break
                    w = [int(np.argmin(np.linalg.norm(b - x, axis=1))) for x in a]
                    if max(np.linalg.norm(b[w] - a, axis=1)) > 0.003:
                        break
                    pair[fi] = (best, w)
                else:
                    good = True
            if good:
                for fi, q in enumerate(p.f):
                    if not ok[pi][fi]:
                        continue
                    if same:
                        j, w = fi, None
                        if (mi, j) in place:
                            c, uv = place[mi, j]
                            mq = m.f[j]
                            if len(set(mq)) == len(mq):
                                w = [mq.index(x) for x in q]
                                if m.flat[j][0] == "grid":  # the same corner has two places at the seam: go by order
                                    w = list(range(len(q))) if mq == q else list(range(len(q)))[::-1]
                            place[pi, fi] = (c, uv[w])
                            c.faces.append((pi, fi, uv[w]))
                    else:
                        j, w = pair[fi]
                        if (mi, j) in place:
                            c, uv = place[mi, j]
                            place[pi, fi] = (c, uv[w])
                            c.faces.append((pi, fi, uv[w]))
                    if (pi, fi) not in place:
                        lay(out, place, pieces, pi, [fi])
                continue
        if p.share:
            masters[p.share] = pi
        groups = {}
        for fi in range(len(p.f)):
            if ok[pi][fi]:
                groups.setdefault(p.flat[fi][:2], []).append(fi)
        for g in groups.values():
            lay(out, place, pieces, pi, g)
    return out, place


def lay(out, place, pieces, pi, faces):
    p = pieces[pi]
    c = Chart(p.flat[faces[0]][0])
    c.dens = p.dens
    if c.kind == "plane":
        n = sum(newell(p.v[p.f[f]]) for f in faces)
        n = n / np.linalg.norm(n)
        a = np.array([0.0, 1, 0]) if abs(n[1]) < 0.9 else np.array([0.0, 0, 1])
        u = np.cross(a, n)
        u /= np.linalg.norm(u)
        w = np.cross(n, u)
        uv = [np.c_[p.v[p.f[f]] @ u, p.v[p.f[f]] @ w] for f in faces]
    else:
        uv = [np.array(p.flat[f][2], float) for f in faces]
    A = np.vstack(uv)
    # turn it so that its box is small; upright counts for a little, it keeps straight lines crisp
    best = None
    from scipy.spatial import ConvexHull

    try:
        H = A[ConvexHull(A).vertices]
    except Exception:
        H = A
    angles = [0.0] if c.kind == "grid" else [0.0] + [np.arctan2(*(b - a)[::-1]) for a, b in zip(H, np.roll(H, -1, 0))]
    for t in angles:
        R = np.array([[np.cos(t), np.sin(t)], [-np.sin(t), np.cos(t)]])
        q = H @ R.T
        s = np.prod(np.ptp(q, 0)) * (1.0 if t == 0 else 1.04)
        if best is None or s < best[0] - 1e-9:
            best = (s, R)
    R = best[1]
    uv = [q @ R.T for q in uv]
    lo = np.vstack(uv).min(0)
    uv = [q - lo for q in uv]
    size = np.vstack(uv).max(0)
    if size[1] > size[0]:
        uv = [np.c_[q[:, 1], size[0] - q[:, 0]] for q in uv]
        size = size[::-1]
    c.size = np.maximum(size, 0.004)
    for f, q in zip(faces, uv):
        c.faces.append((pi, f, q))
        place[pi, f] = (c, q)
    c.own = list(c.faces)
    out.append(c)


def pack(C, W, pad=3):
    """The largest scale at which all charts fit on a W x W sheet (skyline packing)."""

    def fit(ppm):
        order = sorted(C, key=lambda c: (-c.size[1] * c.dens, -c.size[0]))
        sky = [(0, 0, W)]  # x, y, width
        got = {}
        for c in order:
            w = int(np.ceil(c.size[0] * ppm * c.dens)) + 2 * pad
            h = int(np.ceil(c.size[1] * ppm * c.dens)) + 2 * pad
            best = None
            for turn, (a, b) in enumerate(((w, h), (h, w))):
                for i in range(len(sky)):
                    x = sky[i][0]
                    if x + a > W:
                        break
                    y, left, j = 0, a, i
                    waste = 0
                    while left > 0:
                        y = max(y, sky[j][1])
                        left -= sky[j][2]
                        j += 1
                    if y + b > W:
                        continue
                    k = i
                    left = a
                    while left > 0:
                        waste += (y - sky[k][1]) * min(left, sky[k][2])
                        left -= sky[k][2]
                        k += 1
                    s = (y + b + waste / a * 0.8, x)
                    if best is None or s < best[0]:
                        best = (s, x, y, a, b, turn)
            if best is None:
                return None
            _, x, y, a, b, turn = best
            got[id(c)] = (x + pad, y + pad, turn)
            new = []
            for q in sky:
                x0, x1 = q[0], q[0] + q[2]
                if x1 <= x or x0 >= x + a:
                    new.append(q)
                    continue
                if x0 < x:
                    new.append((x0, q[1], x - x0))
                if x1 > x + a:
                    new.append((x + a, q[1], x1 - x - a))
            new.append((x, y + b, a))
            new.sort()
            sky = []
            for q in new:
                if sky and sky[-1][1] == q[1]:
                    sky[-1] = (sky[-1][0], q[1], sky[-1][2] + q[2])
                else:
                    sky.append(q)
        return got

    a, b = 20.0, 900.0
    keep = None
    for _ in range(11):
        m = (a + b) / 2
        g = fit(m)
        if g:
            a, keep = m, g
        else:
            b = m
    for c in C:
        c.x, c.y, c.turn = keep[id(c)]
        c.ppm = a * c.dens
    return a


def put(c, uv):
    """places in metres -> pixels of the sheet, y downward"""
    q = uv * c.ppm
    if c.turn:
        q = np.c_[c.size[1] * c.ppm - q[:, 1], q[:, 0]]
    return q + [c.x, c.y]


def normals(p):
    """One normal for each corner of each face: neighbours that meet at a small angle look round."""
    N = np.array([newell(p.v[q]) for q in p.f])
    K = np.round(p.v, 4)
    _, same = np.unique(K, axis=0, return_inverse=True)
    same = same.reshape(-1)
    near = {}
    A = []
    for i, q in enumerate(p.f):
        P = p.v[q]
        A.append(np.linalg.norm(np.cross(P - P[0], np.roll(P, -1, 0) - P[0]).sum(0)))
        for x in q:
            near.setdefault(same[x], []).append(i)
    lim = np.cos(np.radians(p.smooth))
    out = []
    for i, q in enumerate(p.f):
        o = []
        for x in q:
            n = sum(N[j] * A[j] for j in set(near[same[x]]) if N[j] @ N[i] > lim)
            o.append(n / max(np.linalg.norm(n), 1e-12))
        out.append(np.array(o))
    return N, out


def edges(p):
    """For each face and side: +1 for a sharp outer edge, -1 for a sharp inner corner, 0 for a smooth or open one."""
    N = [newell(p.v[q]) for q in p.f]
    key = lambda a: tuple(np.round(p.v[a], 4))
    by = {}
    for i, q in enumerate(p.f):
        for a, b in zip(q, q[1:] + q[:1]):
            by[key(a), key(b)] = i
    out = []
    for i, q in enumerate(p.f):
        o = []
        for a, b in zip(q, q[1:] + q[:1]):
            j = by.get((key(b), key(a)))
            if j is None or N[i] @ N[j] > np.cos(np.radians(max(p.smooth, 12))):
                o.append(0)
            else:
                o.append(1 if (p.v[p.f[j]].mean(0) - p.v[a]) @ N[i] < 1e-6 else -1)
        out.append(o)
    return out


class Spots:
    """Every covered pixel of the sheet (at ss times its size): place, normal, kind of surface, distance to sharp edges."""

    def __init__(s, pieces, C, W, ss=2, bleed=2.5):
        S = W * ss
        s.S, s.ss, s.W = S, ss, W
        s.kinds = sorted({c for p in pieces for c in p.cls})
        s.names = sorted({p.name for p in pieces})
        at = -np.ones((S, S), np.int32)
        P, N, K, M, E, I, PX, near = [], [], [], [], [], [], [], np.full((S, S), 1e9, "f4")
        n = 0
        cache = {}
        for c in C:
            for pi, fi, uv in c.own:
                p = pieces[pi]
                if pi not in cache:
                    cache[pi] = (normals(p), edges(p))
                (fn, cn), ed = cache[pi]
                q = put(c, uv) * ss
                lo = np.maximum(np.floor(q.min(0) - bleed * ss).astype(int), 0)
                hi = np.minimum(np.ceil(q.max(0) + bleed * ss).astype(int), S - 1)
                gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
                t = np.c_[gx.ravel() + 0.5, gy.ravel() + 0.5]
                m = len(q)
                area = np.sum(q[:, 0] * np.roll(q[:, 1], -1) - np.roll(q[:, 0], -1) * q[:, 1])
                sg = 1 if area > 0 else -1
                dist = np.full(len(t), -1e9)  # outside is positive
                line = np.full((m, len(t)), 1e9)
                for k in range(m):
                    a, b = q[k], q[(k + 1) % m]
                    L = np.hypot(*(b - a))
                    if L < 1e-6:
                        continue
                    d = (b - a) / L
                    out = ((t - a) @ np.array([d[1], -d[0]])) * sg
                    line[k] = np.hypot(np.clip(np.maximum(-(t - a) @ d, (t - a) @ d - L), 0, None), out)
                    if _convex(q, sg):
                        dist = np.maximum(dist, out)
                if not _convex(q, sg):
                    dist = np.where(_in(q, t), -1, 1) * line.min(0)
                ok = dist < bleed * ss
                ok &= dist < near[gy.ravel(), gx.ravel()]
                if not ok.any():
                    continue
                t, dist, line = t[ok], dist[ok], line[:, ok]
                gx, gy = gx.ravel()[ok], gy.ravel()[ok]
                near[gy, gx] = np.maximum(dist, 0)
                V = p.v[p.f[fi]]
                pos, nor = _spread(q, V, cn[fi], t)
                lab = np.array(ed[fi])
                px = c.ppm * ss
                e = np.stack([np.where(lab[:, None] == v, line, 1e9).min(0) / px for v in (1, -1)], 1) if m else 0
                at[gy, gx] = np.arange(n, n + len(t))
                n += len(t)
                P.append(pos.astype("f4"))
                N.append(nor.astype("f4"))
                K.append(np.full(len(t), s.kinds.index(p.cls[fi]), "u1"))
                M.append(np.full(len(t), s.names.index(p.name), "u1"))
                I.append(np.full(len(t), fi + pi * 1000, np.int32))
                E.append(e.astype("f4"))
                PX.append(np.full(len(t), 1 / px, "f4"))
        s.at = at
        s.near = near
        use = at[at >= 0]
        back = np.empty(n, np.int32)
        back[use] = np.arange(len(use))
        pick = lambda a: np.concatenate(a)[use]
        s.P, s.N, s.K, s.M, s.I, s.E, s.px = map(pick, (P, N, K, M, I, E, PX))
        s.at[at >= 0] = back[use]
        s.rows, s.cols = np.where(at >= 0)

    def image(s, a, fill=0.0):
        o = np.full((s.S, s.S) + a.shape[1:], fill, "f4")
        o[s.rows, s.cols] = a
        return o


def _convex(q, sg):
    d = np.roll(q, -1, 0) - q
    e = np.roll(d, -1, 0)
    return ((d[:, 0] * e[:, 1] - d[:, 1] * e[:, 0]) * sg > -1e-3).all()


def _in(q, t):
    c = np.zeros(len(t), bool)
    for a, b in zip(q, np.roll(q, -1, 0)):
        if a[1] == b[1]:
            continue
        k = (a[1] > t[:, 1]) != (b[1] > t[:, 1])
        c ^= k & (t[:, 0] < (b[0] - a[0]) * (t[:, 1] - a[1]) / (b[1] - a[1]) + a[0])
    return c


def _spread(q, V, N, t):
    """place and normal at some spots of a face; three and four corners blend, larger faces are flat"""
    A = np.c_[q, np.ones(len(q))]
    if len(q) == 4:
        A = np.c_[q, np.ones(4), q[:, 0] * q[:, 1]]
        if abs(np.linalg.det(A / [q.max(), q.max(), 1, q.max() ** 2])) > 1e-9:
            B = np.c_[t, np.ones(len(t)), t[:, 0] * t[:, 1]]
            X = np.linalg.solve(A, np.c_[V, N])
            r = B @ X
            return r[:, :3], r[:, 3:] / np.linalg.norm(r[:, 3:], axis=1, keepdims=True).clip(1e-9)
        A = A[:, :3]
    X = np.linalg.lstsq(A, np.c_[V, N], rcond=None)[0]
    r = np.c_[t, np.ones(len(t))] @ X
    return r[:, :3], r[:, 3:] / np.linalg.norm(r[:, 3:], axis=1, keepdims=True).clip(1e-9)


def mesh(pieces, numbers, place, W, origin):
    """Points of one moving part, measured from its pivot"""
    V, N, U, T = [], [], [], []
    for pi in numbers:
        p = pieces[pi]
        _, cn = normals(p)
        for fi, q in enumerate(p.f):
            if (pi, fi) not in place:
                continue
            c, uv = place[pi, fi]
            b = len(V)
            t = put(c, uv) / W
            V += list(p.v[q] - origin)
            N += list(cn[fi])
            U += [(a, 1 - e) for a, e in t]
            T += fan(p.v[q], b)
    V, N, U = np.array(V), np.array(N), np.array(U)
    K = np.round(np.c_[V * 1e4, N * 100, U * 2e4]).astype(np.int64)
    _, a, inv = np.unique(K, axis=0, return_index=True, return_inverse=True)
    return dict(v=V[a].astype("f4"), n=N[a].astype("f4"), uv=U[a].astype("f4"), t=inv.reshape(-1)[np.array(T)].astype(np.int32))


def fan(P, b):
    """triangles of a face; hollow ones are cut ear by ear"""
    m = len(P)
    n = newell(P)
    if m < 4:
        return [(b, b + 1, b + 2)]
    left = list(range(m))
    out = []
    while len(left) > 3:
        for k in range(len(left)):
            i, j, l = left[k - 1], left[k], left[(k + 1) % len(left)]
            a = np.cross(P[j] - P[i], P[l] - P[j]) @ n
            if a <= 1e-9:
                continue
            clean = True
            for x in left:
                if x in (i, j, l):
                    continue
                s = [np.cross(q - p, P[x] - p) @ n for p, q in ((P[i], P[j]), (P[j], P[l]), (P[l], P[i]))]
                if min(s) > -1e-9:
                    clean = False
                    break
            if clean:
                break
        else:
            k = 0
            i, j, l = left[-1], left[0], left[1]
        out.append((b + i, b + j, b + l))
        left.pop(k)
    return out + [(b + left[0], b + left[1], b + left[2])]
