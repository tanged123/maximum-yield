"""Takes the parts, their places and the pictures out of the mod: python3 -I extract.py <.nobp file> <work folder>"""

import sys, pickle, numpy as np, UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

W = sys.argv[2]
e = UnityPy.load(open(sys.argv[1], 'rb').read())
by = {o.path_id: o for o in e.objects}
for o in e.objects:
    if o.type.name == 'Texture2D':
        t = o.read()
        if t.m_Width >= 512 and ('atlas' in t.m_Name or 'png' in t.m_Name):
            t.image.save(f'{W}/{t.m_Name}.png', compress_level=1)
T = {}


def loc(t):
    q = t.m_LocalRotation
    x, y, z, w = q.x, q.y, q.z, q.w
    r = np.array(
        [
            [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
            [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
            [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
        ]
    )
    m = np.eye(4)
    s = t.m_LocalScale
    p = t.m_LocalPosition
    m[:3, :3] = r * np.array([s.x, s.y, s.z])
    m[:3, 3] = [p.x, p.y, p.z]
    return m


def world(pid):
    if pid not in T:
        t = by[pid].read()
        f = t.m_Father.path_id
        g = t.m_GameObject.read()
        m, pa, ac = (np.eye(4), '', True) if f == 0 else world(f)
        T[pid] = (m @ loc(t), pa + '/' + g.m_Name, ac and bool(g.m_IsActive))
    return T[pid]


go = {}
for o in e.objects:
    if o.type.name == 'Transform':
        t = o.read()
        go[t.m_GameObject.path_id] = o.path_id
rend = {}
for o in e.objects:
    if o.type.name == 'MeshRenderer':
        r = o.read()
        rend[r.m_GameObject.path_id] = ([by[m.path_id].read().m_Name if m.path_id in by else None for m in r.m_Materials], r.m_Enabled)
out = []
cache = {}
for o in e.objects:
    if o.type.name != 'MeshFilter':
        continue
    f = o.read()
    g = f.m_GameObject.path_id
    if g not in go or f.m_Mesh.path_id not in by:
        continue
    m, p, a = world(go[g])
    out.append((p, a, m, f.m_Mesh.path_id, *rend.get(g, ([], False))))
pickle.dump(out, open(W + '/tree.pkl', 'wb'))
used = {x[3] for x in out}
M = {}
for i in used:
    k = by[i].read()
    h = MeshHandler(k)
    h.process()
    M[i] = (
        k.m_Name,
        np.array(h.m_Vertices, 'f4').reshape(-1, 3),
        np.array(h.m_Normals, 'f4').reshape(len(h.m_Vertices), -1)[:, :3] if h.m_Normals is not None else None,
        np.array(h.m_UV0, 'f4').reshape(len(h.m_Vertices), -1)[:, :2] if h.m_UV0 is not None else None,
        [np.array(t, 'i4').reshape(-1, 3) for t in h.get_triangles()],
    )
pickle.dump(M, open(W + '/mesh.pkl', 'wb'))
print(len(out), 'parts,', len(M), 'meshes')
