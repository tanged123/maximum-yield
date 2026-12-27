"""bakes how open to the sky each spot of the skin is: ao.py -> kr/ao1001.png ..."""

import pickle, re, numpy as np, bpy

U = lambda a: np.stack([a[..., 0], a[..., 2], a[..., 1]], -1)
xs = [
    x
    for x in pickle.load(open('kr/shaped.pkl', 'rb'))
    if not re.search('^(Inner|Gear|Wheel|Door|NoseDoor|Bay|Cannon|Deck|Seat|Stick|Throttle|tacScreen)', x['path'])
]
bpy.ops.wm.read_factory_settings(use_empty=True)
import addon_utils

addon_utils.enable('cycles', default_set=True)
S = bpy.context.scene
S.world = bpy.data.worlds.new('w')
S.world.light_settings.distance = 2.5
S.render.engine = 'CYCLES'
S.cycles.samples = 48
S.render.bake.margin = 8
G = {}
for x in xs:
    k = x['mats'][0][:4]
    k = k if k in ('1001', '1002', '1003', '1004', '1005') else 'rest'
    G.setdefault(k, []).append(x)
O = {}
for k, l in G.items():
    V = []
    T = []
    uv = []
    N = []
    b = 0
    for x in l:
        w = x['v'] + x['m'][:3, 3]
        t = x['tris'][0]
        t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
        V.append(U(w))
        N.append(U(x['n']))
        T.append(t + b)
        uv.append(x['uv'])
        b += len(w)
    V, T, uv, N = map(np.concatenate, (V, T, uv, N))
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    flip = (f * N[T].sum(1)).sum(1) < 0
    T[flip] = T[flip][:, ::-1]
    _, i = np.unique(np.sort(T, 1), axis=0, return_index=True)
    T = T[np.sort(i)]
    me = bpy.data.meshes.new(k)
    me.from_pydata(V.tolist(), [], T.tolist())
    li = np.empty(len(me.loops), int)
    me.loops.foreach_get('vertex_index', li)
    me.uv_layers.new(name='u').data.foreach_set('uv', uv[li].astype('f4').ravel())
    me.shade_smooth()
    o = bpy.data.objects.new(k, me)
    bpy.context.collection.objects.link(o)
    O[k] = o
for k, o in O.items():
    if k == 'rest':
        continue
    im = bpy.data.images.new(k, 1024, 1024)
    m = bpy.data.materials.new(k)
    m.use_nodes = True
    n = m.node_tree.nodes.new('ShaderNodeTexImage')
    n.image = im
    m.node_tree.nodes.active = n
    o.data.materials.append(m)
    for q in O.values():
        q.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type='AO')
    import os

    im.filepath_raw = os.path.abspath(f'kr/ao{k}.png')
    im.file_format = 'PNG'
    im.save()
    print(k)
