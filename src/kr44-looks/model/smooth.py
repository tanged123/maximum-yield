"""Rounds a coarse model: every curved face becomes a patch that bends the way the mod's own shading says (PN triangles).
The corners stay where they are, edges stay closed, sharp edges stay sharp, and each new point lies on the face's own spot of the sheet."""

import re
import numpy as np
from scipy.spatial import Delaunay


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def weld(W, near=0.0015):
    """the same number for points in the same place, whichever part they belong to"""
    from scipy.spatial import cKDTree
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    A = np.concatenate(W)
    p = cKDTree(A).query_pairs(near, output_type='ndarray')
    l = connected_components(coo_matrix((np.ones(len(p)), (p[:, 0], p[:, 1])), (len(A),) * 2), False)[1]
    return np.split(l, np.cumsum([len(w) for w in W])[:-1])


def smooth(xs, fine=0.004, coarse=0.03, most=4, skip=lambda x: False, still=lambda x: False, calm=None, straight=None):
    """skip: other materials; still: parts that keep their shape, so that edges beside them stay straight too; calm: places (world points to yes or no) that stay flat"""
    W = [x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3] for x in xs]
    N = [unit(x['n'] @ np.linalg.inv(x['m'][:3, :3])) for x in xs]
    ids = weld(W)
    straight = set() if straight is None else straight
    firm = set(np.concatenate([ids[i] for i, x in enumerate(xs) if still(x)] + [[]]).astype(int).tolist())
    if calm:
        firm |= set(np.concatenate([i[calm(w)] for i, w in zip(ids, W)]).tolist())
    skip_ = skip
    skip = lambda x: skip_(x) or still(x)
    # the directions in which the faces beside an edge look, at both of its ends
    E = {}
    for i, x in enumerate(xs):
        if skip(x):
            continue
        for t in x['tris']:
            for f in t.tolist():
                for a, b in ((0, 1), (1, 2), (2, 0)):
                    A, B = f[a], f[b]
                    p, q = ids[i][A], ids[i][B]
                    if p == q:
                        continue
                    if p > q:
                        p, q, A, B = q, p, B, A
                    E.setdefault((p, q), [W[i][A], W[i][B], [], []])
                    e = E[p, q]
                    e[2].append(N[i][A])
                    e[3].append(N[i][B])

    def control(P, Q, ns):
        """where the edge leaves P on its way to Q"""
        d = Q - P
        L = np.linalg.norm(d)
        g = []
        for n in ns:
            for h in g:
                if abs(n @ h[0]) > 0.96:
                    h.append(n if n @ h[0] > 0 else -n)
                    break
            else:
                g.append([n])
        g = [unit(np.mean(h, 0)) for h in g]
        if len(g) == 1:
            t = d - (d @ g[0]) * g[0]
        elif len(g) == 2:
            c = unit(np.cross(g[0], g[1]))
            t = c * (d @ c)
        else:
            return P + d / 3
        if np.linalg.norm(t) < L * 0.75:
            return P + d / 3  # turns too sharply to be one curve
        return P + t / 3

    C = {}
    for k, (P, Q, a, b) in E.items():
        c1, c2 = (P + (Q - P) / 3, Q + (P - Q) / 3) if k in straight or k[0] in firm and k[1] in firm else (control(P, Q, a), control(Q, P, b))
        L = np.linalg.norm(Q - P)
        dev = 0.375 * max(np.linalg.norm(c1 - (P + (Q - P) / 3)), np.linalg.norm(c2 - (Q + (P - Q) / 3))) * 2
        C[k] = (c1, c2, 1 if dev < fine else 2 if dev < coarse else most)
    out = []
    folded = set()
    for i, x in enumerate(xs):
        if skip(x):
            out.append(x)
            continue
        im = np.linalg.inv(x['m'][:3, :3])
        V = []
        NN = []
        U = []
        seen = {}
        tris = []

        def add(w, n, u, key):
            k = key
            if k not in seen:
                seen[k] = len(V)
                V.append(w)
                NN.append(n)
                U.append(u)
            return seen[k]

        for t in x['tris']:
            T = []
            for f in t.tolist():
                p = [ids[i][a] for a in f]
                P = W[i][f]
                n = N[i][f]
                u = x['uv'][f]
                if len(set(p)) < 3:
                    continue
                b = {}
                seg = []
                for a, c in ((0, 1), (1, 2), (2, 0)):
                    k = (p[a], p[c])
                    rev = k[0] > k[1]
                    c1, c2, s = C[k[::-1] if rev else k]
                    b[a, c] = c2 if rev else c1
                    b[c, a] = c1 if rev else c2
                    seg.append(s)
                if max(seg) == 1:
                    T.append([add(P[j], n[j], u[j], f[j]) for j in range(3)])
                    continue
                e = sum(b.values()) / 6
                mid = e + (e - P.mean(0)) / 2

                def at(q):
                    r = q[0] ** 3 * P[0] + q[1] ** 3 * P[1] + q[2] ** 3 * P[2] + 6 * q[0] * q[1] * q[2] * mid
                    for (a, c), v in b.items():
                        r = r + 3 * q[a] ** 2 * q[c] * v
                    return r

                pts = [(1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0)]
                own = [f[0], f[1], f[2]]
                for (a, c), s in zip(((0, 1), (1, 2), (2, 0)), seg):
                    for m in range(1, s):
                        q = [0.0, 0.0, 0.0]
                        q[c] = m / s
                        q[a] = 1 - m / s
                        pts.append(tuple(q))
                        own.append((min(f[a], f[c]), max(f[a], f[c]), m if f[a] < f[c] else s - m, s))
                mx = max(seg)
                if mx > 2 and min(np.linalg.norm(P[0] - P[1]), np.linalg.norm(P[1] - P[2]), np.linalg.norm(P[2] - P[0])) > 0.12:
                    for a in range(1, mx):
                        for c in range(1, mx - a):
                            pts.append((a / mx, c / mx, 1 - (a + c) / mx))
                            own.append(('i', len(V), a, c, tuple(f)))
                q = np.array(pts)
                xy = q @ np.array([[0, 0], [1, 0], [0.5, 0.866]])
                D = Delaunay(xy).simplices
                ar = (xy[D[:, 1], 0] - xy[D[:, 0], 0]) * (xy[D[:, 2], 1] - xy[D[:, 0], 1]) - (xy[D[:, 1], 1] - xy[D[:, 0], 1]) * (
                    xy[D[:, 2], 0] - xy[D[:, 0], 0]
                )
                D = D[np.abs(ar) > 1e-6]
                ar = ar[np.abs(ar) > 1e-6]
                D = np.where(ar[:, None] > 0, D, D[:, ::-1])
                X = np.array([at(z) for z in q])
                NQ = q @ n
                g = np.cross(X[D[:, 1]] - X[D[:, 0]], X[D[:, 2]] - X[D[:, 0]])
                g0 = np.cross(P[1] - P[0], P[2] - P[0])
                if ((g * NQ[D].sum(1)).sum(1) < -1e-10).any() and g0 @ n.sum(0) > 0:
                    folded.update((min(p[a], p[c]), max(p[a], p[c])) for a, c in ((0, 1), (1, 2), (2, 0)))
                idx = [add(at(z), unit(z @ n), z @ u, o) for z, o in zip(q, own)]
                T += [[idx[j] for j in s] for s in D]
            tris.append(np.array(T).reshape(-1, 3))
        if not V:
            out.append(x)
            continue
        w = np.array(V)
        nn = np.array(NN)
        out.append(dict(x, v=(w - x['m'][:3, 3]) @ im.T, n=unit(nn @ x['m'][:3, :3]), uv=np.array(U), tris=tris))
    if folded - straight:
        return smooth(xs, fine, coarse, most, skip_, still, calm, straight | folded)  # a face that would fold over keeps straight edges
    return out
