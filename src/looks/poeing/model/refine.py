"""Rounds a model: splits edges whose shading says that the surface between their ends is curved, and moves the new points out to it.

All sections are done together, damage variants included, so that neighbours split a shared edge alike and no gaps open."""

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree


def ids(rows):
    return np.unique(rows, axis=0, return_inverse=True)[1].ravel()


def weld(points, near=0.0015):
    """The same number for points that lie together."""
    one = ids(np.round(points / 1e-5).astype('i8'))
    first = np.unique(one, return_index=True)[1]
    pairs = cKDTree(points[first]).query_pairs(near, output_type='ndarray')
    graph = coo_matrix((np.ones(len(pairs)), (pairs[:, 0], pairs[:, 1])), (len(first), len(first)))
    return connected_components(graph, False)[1][one]


def facing(v, t):
    """How well each triangle agrees with the shading of its corners, 1 is best."""
    p = v[t, :3]
    g = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    size = np.linalg.norm(g, axis=1)
    return np.where(size > 1e-9, (v[t, 3:6] * g[:, None]).sum(2).min(1) / np.maximum(size, 1e-9), 1)


def split(t, mid):
    """Triangles cut at the given middles (-1: this edge stays whole), and the triangle each came from."""
    has = mid >= 0
    every = np.arange(len(t))
    tris, parent = [t[~has.any(1)]], [every[~has.any(1)]]
    for k in range(3):
        c, w, x = np.roll(has, -k, 1), np.roll(t, -k, 1), np.roll(mid, -k, 1)
        one, two = c[:, 0] & ~c[:, 1] & ~c[:, 2], c[:, 0] & c[:, 1] & ~c[:, 2]
        for rows, shape in ((one, ((0, 3, 2), (3, 1, 2))), (two, ((0, 3, 4), (3, 1, 4), (0, 4, 2)))):
            six = np.concatenate([w[rows], x[rows]], 1)
            for i in shape:
                tris.append(six[:, i])
                parent.append(every[rows])
    full = has.all(1)
    six = np.concatenate([t[full], mid[full]], 1)
    for i in ((0, 3, 5), (3, 1, 4), (5, 4, 2), (3, 4, 5)):
        tris.append(six[:, i])
        parent.append(every[full])
    return np.concatenate(tris), np.concatenate(parent)


def refine(data, skip=lambda name: False, least=0.003, rounds=3, widest=50.0, shortest=0.03, still=None):
    """`still` tells for points whether they lie where nothing may move, for walls too thin for it."""
    names = [n for n in data if len(data[n][1]) and not skip(n)]
    v = np.concatenate([data[n][0] for n in names]).astype('f4')
    start = np.cumsum([0] + [len(data[n][0]) for n in names])
    t = np.concatenate([data[n][1] + s for n, s in zip(names, start)]).astype('i8')
    part = np.repeat(np.arange(len(names)), [len(data[n][1]) for n in names])
    variant = np.array([int(n[2]) if n[:2] == '$d' and n[2:3].isdigit() and n[3:4] == '_' else 0 for n in names])
    limit = np.cos(np.radians(widest))
    for _ in range(rounds):
        spot = weld(v[:, :3])
        a, b = t, np.roll(t, -1, 1)
        flat = np.stack([np.minimum(a, b).ravel(), np.maximum(a, b).ravel()], 1)
        code = flat[:, 0] * len(v) + flat[:, 1]
        _, first, own = np.unique(code, return_index=True, return_inverse=True)
        edge = flat[first]  # each edge once for each section and seam side
        p, q, n, m = v[edge[:, 0], :3], v[edge[:, 1], :3], v[edge[:, 0], 3:6], v[edge[:, 1], 3:6]
        d = q - p
        size = np.linalg.norm(d, axis=1)
        out = ((d * n).sum(1)[:, None] * -n + (d * m).sum(1)[:, None] * m) / 8
        far = np.linalg.norm(out, axis=1)
        ok = ((n * m).sum(1) > limit) & (far < 0.14 * size) & (size > shortest)
        if still:
            ok &= ~(still(p) | still(q))
        far = np.where(ok, far, 0)
        s = np.sort(spot[edge], 1)
        pair = np.unique(s[:, 0] * (spot.max() + 1) + s[:, 1], return_inverse=True)[1].ravel()
        per = pair[own]  # an edge with nothing on its other side stays, it may be a T joint
        whole = np.bincount(per[variant[part].repeat(3) == 0], minlength=pair.max() + 1)
        key = per * 8 + variant[part].repeat(3)
        same = np.bincount(key, minlength=(pair.max() + 1) * 8)
        sides = np.zeros(pair.max() + 1)
        np.maximum.at(sides, per, whole[per] + np.where(variant[part].repeat(3) > 0, same[key], 0))
        far = np.where(sides[pair] > 1, far, 0)
        cand = np.flatnonzero(far > least)  # nor may an edge move that has a point of a neighbour on it
        cand = cand[np.unique(pair[cand], return_index=True)[1]]
        places = v[np.unique(spot, return_index=True)[1], :3]
        tree = cKDTree(places)
        mids = (p[cand] + q[cand]) / 2
        near = tree.query_ball_point(mids, size[cand] / 2 * 0.98)
        n_near = np.array([len(x) for x in near])
        if n_near.sum():
            who, hit = np.repeat(np.arange(len(cand)), n_near), np.concatenate([np.array(x, 'i8') for x in near if x])
            e = d[cand][who] / size[cand][who, None]
            w = places[hit] - p[cand][who]
            off = np.linalg.norm(w - (w * e).sum(1)[:, None] * e, axis=1)
            stop = np.zeros(pair.max() + 1, bool)
            stop[pair[cand[np.unique(who[off < 0.003])]]] = True
            far = np.where(stop[pair], 0, far)
        order = np.lexsort((-far, pair))
        lead = order[np.r_[True, np.diff(pair[order]) > 0]]  # the copy of an edge that bends most decides for all
        far, out = far[lead][pair], out[lead][pair]
        while True:  # split, and take back what would fold a thin edge over
            cut = far > least
            fresh = np.zeros(len(edge), 'i8') - 1
            fresh[cut] = len(v) + np.arange(cut.sum())
            new = (v[edge[cut, 0]] + v[edge[cut, 1]]) / 2
            new[:, :3] += out[cut]
            new[:, 3:6] /= np.maximum(np.linalg.norm(new[:, 3:6], axis=1, keepdims=True), 1e-9)
            points = np.concatenate([v, new])
            tris, parent = split(t, fresh[own].reshape(-1, 3))
            moved = cut[own].reshape(-1, 3).any(1)[parent]
            bad = np.unique(parent[moved][facing(points, tris[moved]) < np.minimum(0.2, facing(points, t)[parent[moved]] - 0.05)])
            if not len(bad):
                break
            keep = np.zeros(pair.max() + 1, bool)
            keep[pair[own].reshape(-1, 3)[bad]] = True
            far = np.where(keep[pair], 0, far)
        if not cut.any():
            break
        v, t, part = points, tris, part[parent]
    order = np.argsort(part, kind='stable')
    t, part = t[order], part[order]
    ends = np.searchsorted(part, np.arange(len(names) + 1))
    done = dict(data)
    for i, n in enumerate(names):
        tri = t[ends[i] : ends[i + 1]]
        used, tri = np.unique(tri, return_inverse=True)
        done[n] = (v[used], tri.reshape(-1, 3).astype('i4'), *data[n][2:])
    return done
