"""The main wheels' wells: an opening in the hull, its door out of the same skin, and a dark box above it. For export.py.

A mesh is (points, normals, places on the picture, triangles). All places here are the author's, on the right side; `s` is -1 for the left."""
import collections, os, sys
import numpy as np

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../black-widow/model'))
from smooth import cut, merge  # noqa: E402

# The opening's least and most x (outwards) and z, the box's, and the box's ceiling.
OPENING, BOX, CEILING = ((.05, .87), (-2.01, -.845)), ((.03, 9.), (-2.05, -.845)), -.94
BELOW = -1.3                                    # The opening's skin lies below this height, the rest of the hull above.
THICK, LINING = .022, .01


def between(mesh, axis, low, high):
    """What lies between two planes, and what lies outside them."""
    under, rest = cut(mesh, axis, low)
    inside, over = cut(rest, axis, high)
    return inside, [under, over]


def window(mesh, s, x, z, top):
    """What lies in a box that is open below, and the rest."""
    inside, rest = between(mesh, 0, *sorted((x[0] * s, x[1] * s)))
    inside, more = between(inside, 2, *z)
    inside, above = cut(inside, 1, top)
    return inside, [m for m in rest + more + [above] if len(m[3])]


def outline(mesh):
    """The edges that belong to one triangle, as pairs of corners. Corners at one place count as one."""
    v, _, _, t = mesh
    _, first, weld = np.unique(v.round(4), axis=0, return_index=True, return_inverse=True)
    weld, seen = weld.reshape(-1), collections.defaultdict(list)
    for tri in t:
        for a, b in zip(tri, np.roll(tri, -1)):
            if weld[a] != weld[b]:
                seen[frozenset((weld[a], weld[b]))].append((first[weld[a]], first[weld[b]]))
    return [ends[0] for ends in seen.values() if len(ends) == 1]


def quads(corners, towards, dark):
    """Flat faces, each of four corners, that look towards a point."""
    corners = np.asarray(corners, float).reshape(-1, 4, 3)
    n = np.cross(corners[:, 2] - corners[:, 0], corners[:, 3] - corners[:, 1])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    n *= np.sign(((towards - corners.mean(1)) * n).sum(1))[:, None]
    t = np.arange(len(corners))[:, None, None] * 4 + np.array([(0, 1, 2), (0, 2, 3)])
    return corners.reshape(-1, 3), np.repeat(n, 4, 0), np.tile(dark, (len(corners) * 4, 1)), t.reshape(-1, 3)


def inside_of(mesh, depth, dark):
    """The other side of a skin, so far behind it."""
    v, n, _, t = mesh
    return v - n * depth, -n, np.tile(dark, (len(v), 1)), t[:, ::-1]


def well(hull, s, dark):
    """The hull with an opening, the door that shuts it flush, the door's inside, and the well."""
    door, rest = window(hull, s, *OPENING, BELOW)
    hull = merge(rest)
    v, n = door[:2]
    middle = v.mean(0)
    # Outwards from the door's middle for its rim, inwards for the opening's.
    rim = [(v[a], v[b], v[b] - n[b] * THICK, v[a] - n[a] * THICK) for a, b in outline(door)]
    back = merge([inside_of(door, THICK, dark)] + [quads([q], 2 * np.mean(q, 0) - middle, dark) for q in rim])

    around, _ = window(hull, s, *BOX, CEILING)
    lining = inside_of(around, LINING, dark)
    v, n = around[:2]
    centre, (near, _), (aft, fore) = np.array([.45 * s, -1.4, -1.45]), *BOX
    faces = []
    for a, b in outline(around):
        p, q = v[a], v[b]
        at = lambda axis, value: abs(p[axis] - value) < 1e-3 and abs(q[axis] - value) < 1e-3
        if at(1, CEILING):
            faces.append((p, q, (near * s, CEILING, q[2]), (near * s, CEILING, p[2])))
        elif at(0, near * s) or at(2, aft) or at(2, fore):
            faces.append((p, q, (q[0], CEILING, q[2]), (p[0], CEILING, p[2])))
        else:
            faces.append((p, q, q - n[b] * LINING, p - n[a] * LINING))
    return hull, door, back, merge([lining, quads(faces, centre, dark)])


def turned(mesh, pivot, degrees):
    """A mesh turned about a line along z."""
    v, n, uv, t = mesh
    a = np.radians(degrees)
    r = np.array([(np.cos(a), np.sin(a), 0), (-np.sin(a), np.cos(a), 0), (0, 0, 1)])
    return (v - pivot) @ r + pivot, n @ r, uv, t
