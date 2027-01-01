"""Reads the Huntsman's hull: python3 hull.py <NukeOps_Huntsmen.nobp> <work> writes hull.npz, skin.png and ms.png there.

These are the author's and stay out of the repository. hull.npz holds every triangle that wears the skin, in the aircraft's axes and
with its place in the skin's picture, after the inlets and exhausts are enlarged as Warp.cs does it. It also says which of the
Huntsman's parts each triangle belongs to, and whether it has the hull's usual density in the picture, and which region of the damage
display stands for each object of the aircraft."""
import sys

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

SKIN = 'M_NXS_Skin'
PICTURES = {'NX_Skin_B': 'skin', 'NX_Skin_MS': 'ms'}
# How much of the picture's side one metre of hull takes. It is .043 nearly everywhere. A few flat pieces inside the bays show the
# whole picture instead, and must not decide what is painted where.
DENSITY = .02, .09


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def warp(v):
    """Warp.Move, for all points at once."""
    side, px, py, pz = np.where(v[:, 0] < 0, -1, 1), abs(v[:, 0]), v[:, 1], v[:, 2]
    ax, az, ix, iz = .850, .527, -.527, .850
    along, inwards = (px - 2.2) * ax + (pz + 7.86) * az, (px - 2.2) * ix + (pz + 7.86) * iz
    exhaust = (smooth((px + .02) / 1.20) * smooth((1.78 - along) / .58) * smooth((along + 2.15) / .80)
               * smooth((2.9 - inwards) / 1.5) * smooth((inwards + .42) / .40) * smooth((py + .50) / .42))
    wider, deeper = (along - .62) * .20 * exhaust, np.maximum(inwards, 0) * .30 * exhaust
    inlet = smooth((pz + .85) / 1.9) * smooth((4.3 - pz) / 1.3) * smooth((px - .35) / .65) * smooth((.22 - py) / .42) * smooth((4.6 - px) / .9)
    return np.stack([side * (px + wider * ax + deeper * ix + (px - 1.62) * .20 * inlet),
                     py + np.maximum(py - .21, 0) * .26 * exhaust + np.minimum(py + .22, 0) * .07 * inlet,
                     pz + wider * az + deeper * iz], 1)


def warp_normals(v, n):
    """How the surface faces after warp, from how three steps along the axes are stretched."""
    step = 1e-3
    stretched = np.stack([(warp(v + step * axis) - warp(v - step * axis)) / (2 * step) for axis in np.eye(3)], -1)
    n = np.linalg.solve(stretched.transpose(0, 2, 1), n[..., None])[..., 0]
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def placed(transform):
    """Its own place, turn and size as a matrix."""
    p, q, s = (transform[f'm_Local{k}'] for k in ('Position', 'Rotation', 'Scale'))
    x, y, z, w = q['x'], q['y'], q['z'], q['w']
    turn = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    m = np.eye(4)
    m[:3, :3] = turn * [s['x'], s['y'], s['z']]
    m[:3, 3] = p['x'], p['y'], p['z']
    return m


def skin_triangles(bundle):
    objects = {o.path_id: o for o in bundle.objects}
    transforms = {i: o.read_typetree() for i, o in objects.items() if o.type.name == 'Transform'}
    places, normals, uv, triangles, part, names, count = [], [], [], [], [], [], 0

    def walk(i, above, top):
        nonlocal count
        body = objects[transforms[i]['m_GameObject']['m_PathID']].read_typetree()
        if not body['m_IsActive'] or 'LOD' in body['m_Name']:
            return
        # The aircraft itself stands at a height above its origin in the author's file; the game sets its own.
        here = np.eye(4) if top else above @ placed(transforms[i])
        parts = {objects[c['component']['m_PathID']].type.name: objects[c['component']['m_PathID']] for c in body['m_Component']}
        if 'MeshFilter' in parts and 'MeshRenderer' in parts:
            worn = [m['m_PathID'] for m in parts['MeshRenderer'].read_typetree()['m_Materials']]
            mesh = objects.get(parts['MeshFilter'].read_typetree()['m_Mesh']['m_PathID'])
            if mesh and any(k in objects and objects[k].read().m_Name == SKIN for k in worn):
                h = MeshHandler(mesh.read())
                h.process()
                v = np.array(h.m_Vertices, float).reshape(-1, 3) @ here[:3, :3].T + here[:3, 3]
                n = np.linalg.solve(here[:3, :3].T, np.array(h.m_Normals, float).reshape(len(v), -1)[:, :3].T).T
                for k, t in zip(worn, h.get_triangles()):
                    if k in objects and objects[k].read().m_Name == SKIN and len(t):
                        places.append(warp(v))
                        normals.append(warp_normals(v, n))
                        uv.append(np.array(h.m_UV0, float).reshape(len(v), -1)[:, :2])
                        triangles.append(np.array(t).reshape(-1, 3) + count)
                        part.append(np.full(len(triangles[-1]), len(names)))
                        names.append(body['m_Name'])
                        count += len(v)
        for child in transforms[i]['m_Children']:
            walk(child['m_PathID'], here, False)

    for i, t in transforms.items():
        if t['m_Father']['m_PathID'] == 0 and objects[t['m_GameObject']['m_PathID']].read_typetree()['m_Name'] == 'Huntsmen':
            walk(i, None, True)
    return tuple(np.concatenate(a) for a in (places, normals, uv, triangles, part)) + (names,)


def owners(bundle, top='Huntsmen'):
    """The region of the damage display for every object of the aircraft: its own, or that of the nearest one that carries it."""
    objects = {o.path_id: o for o in bundle.objects}
    children, called, first = {}, {}, {}
    for i, o in objects.items():
        if o.type.name in ('Transform', 'RectTransform'):
            t = o.read_typetree()
            children[i] = [c['m_PathID'] for c in t['m_Children']]
            called[i] = objects[t['m_GameObject']['m_PathID']].peek_name()
            if t['m_Father']['m_PathID'] == 0:
                first[called[i]] = i
    regions = {called[i] for i in children[first['NX_StatusDisplay']]}
    found = {}

    def walk(i, region):
        region = called[i] if called[i] in regions else region
        found.setdefault(called[i], region)
        for child in children[i]:
            walk(child, region)

    walk(first[top], top)
    return found


def usual(places, uv, t):
    """Which triangles have the hull's usual density in the picture."""
    size = np.linalg.norm(np.cross(places[t[:, 1]] - places[t[:, 0]], places[t[:, 2]] - places[t[:, 0]]), axis=1)
    a, b = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]
    density = np.sqrt(abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]) / np.maximum(size, 1e-12))
    return (density > DENSITY[0]) & (density < DENSITY[1])


if __name__ == '__main__':
    source, work = sys.argv[1:]
    huntsman = UnityPy.load(source)
    v, n, uv, t, part, names = skin_triangles(huntsman)
    here = usual(v, uv, t)
    carried = owners(huntsman)
    np.savez(f'{work}/hull.npz', places=v.astype('f4'), normals=n.astype('f4'), uv=uv.astype('f4'), triangles=t.astype('i4'), usual=here, part=part, names=names,
             objects=list(carried), regions=list(carried.values()))
    print(here.sum(), 'triangles,', (~here).sum(), 'of another density')
    for o in huntsman.objects:
        if o.type.name == 'Texture2D' and o.read().m_Name in PICTURES:
            o.read().image.save(f'{work}/{PICTURES[o.read().m_Name]}.png', compress_level=1)
