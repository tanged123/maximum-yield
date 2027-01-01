"""Rounds a coarse mesh: every triangle becomes a curved patch that follows the corners' normals (PN triangles), so that
silhouettes lose their corners while flat panels and sharp edges stay as they are."""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)


def refine(v, n, uv, t, steps, crease=np.cos(np.radians(25))):
    """Splits each triangle into steps x steps smaller ones on its patch."""
    if steps < 2 or not len(t):
        return v, n, uv, t
    _, weld = np.unique(np.round(v, 4), axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    # Each edge of each triangle, and the triangle on its other side.
    a, b = t[:, [0, 1, 2]].ravel(), t[:, [1, 2, 0]].ravel()
    key = lambda x, y: weld[x].astype(np.int64) * (weld.max() + 1) + weld[y]
    ahead, back = key(a, b), key(b, a)
    order = np.argsort(ahead)
    at = np.minimum(np.searchsorted(ahead[order], back), len(order) - 1)
    other = np.where(ahead[order][at] == back, order[at], -1)
    twice = np.unique(ahead, return_counts=True)
    single = np.isin(ahead, twice[0][twice[1] == 1])
    there = (other >= 0) & single

    def handle(start, end, mine, theirs):
        """The point a third of the way along an edge, pushed onto the surface. Both triangles of an edge get the same one."""
        d = v[end] - v[start]
        smooth = (mine * theirs).sum(1) > crease
        mean = unit(mine + theirs)
        bent = d - (d * mean).sum(1, keepdims=True) * mean
        line = unit(np.cross(mine, theirs))
        along = (d * line).sum(1, keepdims=True) * line
        straight = np.linalg.norm(along, axis=1) > .94 * np.linalg.norm(d, axis=1)
        out = np.where(smooth[:, None], bent, np.where(straight[:, None], along, d))
        return v[start] + np.where(there[:, None], out, d) / 3

    theirs_a, theirs_b = n[b[other]], n[a[other]]
    first = handle(a, b, n[a], theirs_a).reshape(-1, 3, 3)
    second = handle(b, a, n[b], theirs_b).reshape(-1, 3, 3)
    corner = v[t]
    middle = (first.sum(1) + second.sum(1)) / 6
    middle = middle + (middle - corner.mean(1)) / 2

    grid = [(i, j) for i in range(steps + 1) for j in range(steps + 1 - i)]
    index = {g: k for k, g in enumerate(grid)}
    w1 = np.array([i for i, _ in grid]) / steps
    w2 = np.array([j for _, j in grid]) / steps
    w0 = 1 - w1 - w2
    P = lambda weight, point: weight[None, :, None] * point[:, None, :]
    points = (P(w0 ** 3, corner[:, 0]) + P(w1 ** 3, corner[:, 1]) + P(w2 ** 3, corner[:, 2])
              + P(3 * w0 ** 2 * w1, first[:, 0]) + P(3 * w0 * w1 ** 2, second[:, 0])
              + P(3 * w1 ** 2 * w2, first[:, 1]) + P(3 * w1 * w2 ** 2, second[:, 1])
              + P(3 * w2 ** 2 * w0, first[:, 2]) + P(3 * w2 * w0 ** 2, second[:, 2])
              + P(6 * w0 * w1 * w2, middle))
    mix = lambda q: P(w0, q[t[:, 0]]) + P(w1, q[t[:, 1]]) + P(w2, q[t[:, 2]])
    small = []
    for i in range(steps):
        for j in range(steps - i):
            small.append((index[i, j], index[i + 1, j], index[i, j + 1]))
            if j < steps - i - 1:
                small.append((index[i + 1, j], index[i + 1, j + 1], index[i, j + 1]))
    faces = np.array(small)[None] + (np.arange(len(t)) * len(grid))[:, None, None]
    return join(points.reshape(-1, 3), unit(mix(n)).reshape(-1, 3), mix(uv).reshape(-1, 2), faces.reshape(-1, 3))


def join(v, n, uv, t):
    """Merges corners that are the same in every way, and drops triangles without area."""
    _, first, where = np.unique(np.round(np.concatenate([v * 20, n * 4, uv * 40], 1), 3), axis=0, return_index=True, return_inverse=True)
    t = where.reshape(-1)[t]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    used, t = np.unique(t, return_inverse=True)
    first = first[used]
    return v[first], n[first], uv[first], t.reshape(-1, 3)


def cut(mesh, axis, value):
    """The two halves of a mesh, below and above a plane across an axis. New corners lie on the plane."""
    v, n, uv, t = mesh
    if not len(t):
        return mesh, mesh
    d = v[:, axis] - value
    d = np.where(np.abs(d) < 1e-5, 0, d)
    side = d[t]
    low, high = (side <= 0).all(1), (side >= 0).all(1)
    high &= ~low
    crossing = ~low & ~high
    below, above = [], []
    corners = np.concatenate([v, n, uv], 1)
    for tri in t[crossing]:
        polygons = [], []
        for i in range(3):
            p, q = tri[i], tri[(i + 1) % 3]
            if d[p] <= 0:
                polygons[0].append(corners[p])
            if d[p] >= 0:
                polygons[1].append(corners[p])
            if d[p] * d[q] < 0:
                # From the same end each time, so that neighbours get the same point.
                lo, hi = (p, q) if d[p] < d[q] else (q, p)
                f = d[lo] / (d[lo] - d[hi])
                middle = corners[lo] * (1 - f) + corners[hi] * f
                polygons[0].append(middle)
                polygons[1].append(middle)
        for polygon, out in zip(polygons, (below, above)):
            out += [(polygon[0], polygon[k], polygon[k + 1]) for k in range(1, len(polygon) - 1)]

    def half(whole, pieces):
        extra = np.array(pieces).reshape(-1, 8)
        points = np.concatenate([corners, extra])
        faces = np.concatenate([t[whole], np.arange(len(extra)).reshape(-1, 3) + len(corners)])
        return join(points[:, :3], unit(points[:, 3:6]), points[:, 6:], faces) if len(faces) else (np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 2)), np.zeros((0, 3), int))
    return half(low, below), half(high, above)


def merge(meshes):
    meshes = [m for m in meshes if len(m[3])]
    if not meshes:
        return np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 2)), np.zeros((0, 3), int)
    start = np.cumsum([0] + [len(m[0]) for m in meshes])
    return (*(np.concatenate([m[k] for m in meshes]) for k in range(3)), np.concatenate([m[3] + s for m, s in zip(meshes, start)]))


def both(mesh):
    """With a back on every loose piece over 20 cm that isn't closed. The game draws only the side of a triangle that faces the camera, so
    thin walls would vanish from behind. The smaller ones are knobs and the like, whose backs lie on something."""
    v, n, uv, t = mesh
    _, weld = np.unique(v.round(4), axis=0, return_inverse=True)
    weld = weld.reshape(-1)[t]
    edges, at, uses = np.unique(np.sort(np.concatenate([weld[:, :2], weld[:, 1:], weld[:, ::2]]), 1), axis=0, return_inverse=True, return_counts=True)
    count, piece = connected_components(coo_matrix((np.ones(len(edges)), edges.T), (weld.max() + 1,) * 2), directed=False)
    piece = piece[weld[:, 0]]
    rim = (uses == 1)[at.reshape(-1)].reshape(3, -1).any(0)
    low, high = np.full((count, 3), np.inf), np.full((count, 3), -np.inf)
    np.minimum.at(low, piece, v[t].min(1))
    np.maximum.at(high, piece, v[t].max(1))
    thin = ((np.bincount(piece, rim, count) > 0) & (np.linalg.norm(high - low, axis=1) > .2))[piece]
    used, back = np.unique(t[thin], return_inverse=True)
    return merge([mesh, (v[used] - n[used] * .003, -n[used], uv[used], back.reshape(-1, 3)[:, ::-1])]) if len(used) else mesh
