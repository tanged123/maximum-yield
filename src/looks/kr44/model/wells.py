"""The wells and the outer doors of the main landing gear, fitted into the hull.

In the mod each well is a box 5 cm wider than the hull, so it sticks out on both sides, and its door is straight where the hull bulges,
which leaves a slot above the door. Here the well ends at the hull, open on the door's side, and the door follows the hull.
"""

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

FRONT, REAR = -8.227, -9.829  # the ends of a door
TOP, CEILING, FLOOR = -1.463, -1.45, -1.95  # the door's upper edge in the mod, the well's upper and lower end
INNER = 0.9  # the well's wall beside the engine
THICK = 0.018
GAP = 0.012  # between the hull and the well
APART = 0.001  # the two sides of a wall
EDGE = -1.438  # the door's upper edge, just below the hull's

at = lambda x: x['m'][:3, 3]


def outline(hull, z, heights):
    """How far out the hull reaches at one place along it, for each height."""
    w = np.concatenate([(x['v'] + at(x))[x['tris'][0]] for x in hull])
    w = w[(w[..., 2].min(1) < z) & (w[..., 2].max(1) > z)]
    a, b = w, np.roll(w, -1, 1)
    cross = (a[..., 2] - z) * (b[..., 2] - z) < 0
    t = np.where(cross, (z - a[..., 2]) / np.where(cross, b[..., 2] - a[..., 2], 1), 0)
    p = a + (b - a) * t[..., None]
    ends = np.array([p[i][cross[i]] for i in range(len(p)) if cross[i].sum() == 2])[..., :2]  # the cut through the hull, as short lines
    out = []
    for y in heights:
        low, high = ends[..., 1].min(1), ends[..., 1].max(1)
        s = ends[(low <= y) & (high >= y) & (high > low)]
        f = (y - s[:, 0, 1]) / (s[:, 1, 1] - s[:, 0, 1])
        out.append((s[:, 0, 0] + (s[:, 1, 0] - s[:, 0, 0]) * f).max())
    return np.array(out)


def sheets(rows, both=False):
    """Triangles between neighbouring rows of points, with even shading along them."""
    v, n, t = [], [], []
    for a, b in zip(rows[:-1], rows[1:]):
        k = len(a)
        i = np.arange(k - 1) + sum(map(len, v))
        quads = np.r_[np.c_[i, i + k, i + 1], np.c_[i + 1, i + k, i + k + 1]]
        p = np.r_[a, b]
        along = np.gradient(p[:k], axis=0) + np.gradient(p[k:], axis=0)
        normal = np.cross(b - a, along)
        normal /= np.linalg.norm(normal, axis=1)[:, None]
        v.append(p), n.append(np.r_[normal, normal]), t.append(quads)
    v, n, t = map(np.concatenate, (v, n, t))
    if both:
        v, n, t = np.r_[v + n * APART, v - n * APART], np.r_[n, -n], np.r_[t, t[:, ::-1] + len(v)]
    return v, n, t


def replaced(x, keep, v, n, t):
    """The part with only some of its corners, and new faces beside them."""
    old = np.nonzero(keep)[0]
    new = np.full(len(x['v']), -1)
    new[old] = np.arange(len(old))
    tris = x['tris'][0]
    # Our faces wind the same way as their normals point in the mod's own ones.
    p, m = (x['v'][tris], x['n'][tris[:, 0]])
    way = np.sign((np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]) * m).sum(1).mean())
    face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where((np.sign((face * n[t[:, 0]]).sum(1)) == way)[:, None], t, t[:, ::-1])
    kind = x['v'].dtype
    return dict(
        x,
        v=np.r_[x['v'][old], v - at(x)].astype(kind),
        n=np.r_[x['n'][old], n].astype(kind),
        uv=np.r_[x['uv'][old], np.zeros((len(v), 2))].astype(x['uv'].dtype),
        tris=[np.r_[new[tris[np.isin(tris, old).all(1)]], t + len(old)]],
    )


def pieces(x):
    w = x['v'] + at(x)
    _, same = np.unique(w.round(4), axis=0, return_inverse=True)
    t = same.ravel()[x['tris'][0]]
    size = same.max() + 1
    _, piece = connected_components(coo_matrix((np.ones(2 * len(t)), (t[:, :2].T.ravel(), t[:, 1:].T.ravel())), (size, size)))
    piece = piece[same.ravel()]
    return w, [np.nonzero(piece == i)[0] for i in np.unique(piece)]


def inside(w):
    return w[:, 2].max() < -8.2 and w[:, 2].min() > -9.85 and w[:, 1].min() > -1.96


def well(x, hull):
    """One of the mod's parts that the wells are made of."""
    w, all_pieces = pieces(x)
    keep, side = np.ones(len(w), bool), []
    v = w.copy()
    for one in all_pieces:
        p = w[one]
        if not inside(p) or np.abs(p[:, 0]).min() < 0.85:
            continue
        x_low, x_high = np.abs(p[:, 0]).min(), np.abs(p[:, 0]).max()
        if x_low > 1.55:  # the outer wall, its ribs and the pipe beside it
            keep[one] = False
        elif x_high > 1.55 and np.ptp(p[:, 1]) > 0.3:  # the wall at an end: again, along the hull
            keep[one] = False
            z = p[:, 2].mean()
            y = np.linspace(FLOOR, CEILING, 14)
            far = np.minimum(*(outline(hull, e, y) for e in (FRONT + 0.03, REAR - 0.03))) - GAP
            side.append((np.sign(p[0, 0]), z, y, far))
        elif x_high > 1.55:  # the ceiling and its ribs
            limit = outline(hull, REAR - 0.03, [p[:, 1].min()])[0], outline(hull, FRONT + 0.03, [p[:, 1].min()])[0]
            v[one, 0] = np.sign(p[0, 0]) * np.minimum(np.abs(p[:, 0]), min(limit) - GAP)
    y = dict(x, v=(v - at(x)).astype(x['v'].dtype))
    made = [sheets([np.c_[s * np.full(14, INNER), h, np.full(14, z)], np.c_[s * far, h, np.full(14, z)]], both=True) for s, z, h, far in side]
    if not made:
        made = [(np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 3), int))]
    n = np.cumsum([0] + [len(m[0]) for m in made])
    return replaced(y, keep, *(np.concatenate([m[i] + (n[j] if i == 2 else 0) for j, m in enumerate(made)]) for i in range(3)))


def door(x, hull):
    w = x['v'] + at(x)
    side = np.sign(at(x)[0])
    ends = []
    for z, e in ((FRONT, FRONT + 0.03), (REAR, REAR - 0.03)):
        # The mod's own bend below, the hull's side above it, both as on the right side.
        p = SHELL[z]
        y = np.linspace(p[0, 1], EDGE, 10)[1:]
        ends.append(np.r_[p[::-1], np.c_[outline(hull, e, y), y]])
    outer = [np.c_[side * p[:, 0], p[:, 1], np.full(len(p), z)] for p, z in zip(ends, (FRONT, REAR))]
    v, n, t = sheets(outer)
    if (n[:, 0] * side).mean() < 0:
        n = -n
    if x['path'].endswith('Fillet enamel'):
        return replaced(x, np.zeros(len(w), bool), v, n, t)
    k = len(outer[0])
    inner = [o - THICK * n[i * k : (i + 1) * k] * [1, 1, 0] for i, o in enumerate(outer)]
    rim = [
        sheets([outer[0], inner[0]], True),
        sheets([outer[1], inner[1]], True),
        sheets([np.array([o[0] for o in outer]), np.array([i[0] for i in inner])], True),
        sheets([np.array([o[-1] for o in outer]), np.array([i[-1] for i in inner])], True),
    ]
    a, b, c = sheets(inner)
    if (b[:, 0] * side).mean() > 0:
        b = -b
    parts = [(a, b, c)] + rim
    base = np.cumsum([0] + [len(p[0]) for p in parts])
    keep = np.ones(len(w), bool)
    for one in pieces(x)[1]:
        if np.ptp(w[one, 2]) > 1:  # the mod's own shell. Its ribs stay
            keep[one] = False
    return replaced(x, keep, *(np.concatenate([p[i] + (base[j] if i == 2 else 0) for j, p in enumerate(parts)]) for i in range(3)))


SHELL = {}


def fit(xs):
    hull = [x for x in xs if x['path'].startswith(('HullCentre/', 'HullAft/', 'Airframe/')) and x['mats'][0][:4] in ('1001', '1004')]
    right = next(x for x in xs if x['path'] == 'DoorR/Fillet enamel')
    w = right['v'] + at(right)
    for z in (FRONT, REAR):
        p = np.unique(w[np.abs(w[:, 2] - z) < 0.01][:, :2].round(4), axis=0)
        p = p[p[:, 1] < TOP - 0.05]  # without the straight upper edge
        # From the top of the bend to the middle of the aircraft.
        SHELL[z] = p[np.argsort(np.arctan2(p[:, 1] + 1.8, p[:, 0] - 0.9))[::-1]]
    out = []
    for x in xs:
        if x['path'] in ('Airframe/Door inner face', 'Airframe/Strut enamel • warm grey', 'Airframe/Titanium'):
            x = well(x, hull)
        elif x['path'].startswith(('DoorL/', 'DoorR/')):
            x = door(x, hull)
        out.append(x)
    return out
