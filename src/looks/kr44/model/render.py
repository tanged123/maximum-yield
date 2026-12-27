"""Draws the aircraft to judge it without the game: render.py kr/shaped.pkl <start of the file names> <views, with commas> [clay].

SET=original, breakwater or nocturne shows our paint, OLD=Breakwater or Nocturne the mod's; GROUND=1 stands it on the ground.
"""

import sys, os, math, pickle, re, numpy as np, bpy
from mathutils import Vector

G, out, views = sys.argv[1:4]
clay = 'clay' in sys.argv[4:]
TEX = os.environ.get('TEX', 'kr')
SKIP = os.environ.get('SKIP', '^(Inner|InnerBody)')
bpy.ops.wm.read_factory_settings(use_empty=True)
import addon_utils

addon_utils.enable('cycles', default_set=True)
U = lambda a: np.stack([a[..., 0], a[..., 2], a[..., 1]], -1)
M = {}


def mat(key, c, x):
    k = 'clay' if clay else key
    if k in M:
        return M[k]
    m = bpy.data.materials.new(k)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    t = int(key.split()[0]) if key[:3] == '100' else 0
    if clay:
        b.inputs['Base Color'].default_value = (0.42, 0.42, 0.42, 1)
        b.inputs['Roughness'].default_value = 0.38
        M[k] = m
        return m
    liv = (os.environ.get('SET') or os.environ.get('OLD') or '').lower()
    nm = key.strip().split(' ', 1)[-1]
    if liv in ('breakwater', 'nocturne'):  # as the mod's Paint.Trim
        d = liv == 'nocturne'
        T = {'Fillet enamel': 0, 'R8 pylon satin': 0, 'Breakwater • fairing': 0, 'Pearl grey': 0, 'Duct • enamel': 1, 'Ice blue': 1, 'Dielectric cap': 2}
        if nm in T:
            c = tuple(
                v**2.2
                for v in (((0.14, 0.17, 0.21), (0.15, 0.17, 0.2), (0.08, 0.1, 0.13)) if d else ((0.3, 0.46, 0.51), (0.5, 0.63, 0.69), (0.11, 0.2, 0.26)))[T[nm]]
            )
    b.inputs['Base Color'].default_value = (*c, 1)
    b.inputs['Metallic'].default_value = x.get('metal', 0)
    b.inputs['Roughness'].default_value = x.get('rough', 0.5)
    if 'CanopyGlass' in key or 'Combiner' in key:
        b.inputs['Alpha'].default_value = 0.3
        b.inputs['Base Color'].default_value = (0.05, 0.1, 0.13, 1)
        b.inputs['Roughness'].default_value = 0.05
    if t:
        SET = os.environ.get('SET')

        def tex(f, nc):
            q = nt.nodes.new('ShaderNodeTexImage')
            q.image = bpy.data.images.load(os.path.abspath(f))
            q.image.alpha_mode = 'CHANNEL_PACKED'
            if nc:
                q.image.colorspace_settings.name = 'Non-Color'
            return q

        i = t - 1001
        n = 2 * i
        new = SET and t != 1006
        col, nor, glo = (
            (f'new/{SET}_{t}.png', f'new/{t}_relief.png', f'new/{t}_gloss.png')
            if new
            else (
                f'kr/{os.environ["OLD"].lower()}_{t}.png' if os.environ.get('OLD') and t != 1006 else f'kr/map{n}.png',
                f'kr/map{n+1}.png',
                f'kr/map{16+i}.png',
            )
        )
        nt.links.new(tex(col, 0).outputs[0], b.inputs['Base Color'])
        q = nt.nodes.new('ShaderNodeNormalMap')
        q.inputs[0].default_value = 1.0 if new else 0.46
        nt.links.new(tex(nor, 1).outputs[0], q.inputs[1])
        nt.links.new(q.outputs[0], b.inputs['Normal'])
        g = tex(glo, 1)
        sp = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(g.outputs[0], sp.inputs[0])
        nt.links.new(sp.outputs[0], b.inputs['Metallic'])
        r = nt.nodes.new('ShaderNodeMath')
        r.operation = 'MULTIPLY_ADD'
        r.inputs[1].default_value = -0.92
        r.inputs[2].default_value = 1
        nt.links.new(g.outputs[1], r.inputs[0])
        nt.links.new(r.outputs[0], b.inputs['Roughness'])
    M[k] = m
    return m


lo = 1e9
for x in pickle.load(open(G, 'rb')):
    if re.search(SKIP, x['path']):
        continue
    w = x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3]
    t = x['tris'][0]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    _, i = np.unique(np.sort(t, 1), axis=0, return_index=True)
    t = t[np.sort(i)]
    if not len(t):
        continue
    lo = min(lo, w[:, 1].min())
    me = bpy.data.meshes.new('m')
    me.from_pydata(U(w).tolist(), [], t[:, ::-1].tolist())
    me.materials.append(mat(x['mats'][0], x.get('c', (0.3, 0.3, 0.3)), x))
    li = np.empty(len(me.loops), int)
    me.loops.foreach_get('vertex_index', li)
    me.uv_layers.new(name='u').data.foreach_set('uv', x['uv'][li].astype('f4').ravel())
    me.shade_smooth()
    me.normals_split_custom_set(U(x['n'])[li].tolist())
    bpy.context.collection.objects.link(bpy.data.objects.new(x['path'][-40:], me))
S = bpy.context.scene
w = bpy.data.worlds.new('w')
S.world = w
w.use_nodes = True
nt = w.node_tree
bg = nt.nodes.get('Background') or nt.nodes.new('ShaderNodeBackground')
o = [n for n in nt.nodes if n.type == 'OUTPUT_WORLD'] or [nt.nodes.new('ShaderNodeOutputWorld')]
nt.links.new(bg.outputs[0], o[0].inputs[0])
bg.inputs[0].default_value = (0.42, 0.56, 0.75, 1)
bg.inputs[1].default_value = 0.8
l = bpy.data.lights.new('sun', 'SUN')
l.energy = 3.6
l.angle = 0.01
o = bpy.data.objects.new('s', l)
o.rotation_euler = [math.radians(a) for a in (42, 0, 35 if os.environ.get('SUN') == 'F' else 150)]
bpy.context.collection.objects.link(o)
if os.environ.get('GROUND'):
    g = bpy.data.meshes.new('g')
    g.from_pydata([(-400, -400, lo), (400, -400, lo), (400, 400, lo), (-400, 400, lo)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new('gr')
    m.use_nodes = True
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.12, 0.12, 0.12, 1)
    g.materials.append(m)
    bpy.context.collection.objects.link(bpy.data.objects.new('g', g))
S.render.engine = 'CYCLES'
S.cycles.samples = int(os.environ.get('SPP', '12'))
S.cycles.use_denoising = True
S.cycles.max_bounces = 3
S.cycles.transparent_max_bounces = 8
r = os.environ.get('RES', '1100x650').split('x')
S.render.resolution_x, S.render.resolution_y = int(r[0]), int(r[1])
S.view_settings.view_transform = 'AgX'
S.view_settings.look = 'AgX - Medium High Contrast'
S.view_settings.exposure = 0.35
S.render.image_settings.file_format = 'JPEG'
S.render.image_settings.quality = 92
V = {
    'game': ((-6.5, 15, 6.5), (0, -3.5, -0.8), 50),
    'q': ((9, 13, 3.5), (0, -5, -1), 45),
    'nose': ((4.5, 8, 0.8), (0, 2, -0.8), 42),
    'side': ((60, -5, -0.8), (0, -5, -0.8), 20),
    'top': ((0, -5, 70), (0, -5.001, 0), 19),
    'front': ((0, 60, -0.8), (0, 0, -0.8), 15),
    'bottom': ((0, -5, -70), (0, -5.001, 0), 19),
    'rear': ((-9, -24, 4), (0, -9, -0.8), 45),
    'sideN': ((40, 2, -0.7), (0, 2, -0.7), 13),
    'topN': ((0, 2, 40), (0, 1.999, 0), 13),
    'low': ((6, 11, -2.9), (0, -3, -1.2), 50),
    'frontN': ((0, 22, -0.8), (0, 0, -0.8), 17),
    'w1': ((-1.8, 6, 0.9), (-0.5, 1.8, -0.7), 24),
    'w2': ((1.8, 6, 0.9), (0.5, 1.8, -0.7), 24),
    'gun': ((3.4, 2.6, 0.9), (0.8, 0.5, -0.5), 32),
    'gunL': ((-3.4, 2.6, 0.9), (-0.8, 0.5, -0.5), 32),
    'brow': ((1.5, 5.5, 1.6), (0, 2, -0.5), 36),
    'back': ((-7, -20, 3.2), (-0.5, -11, -0.6), 40),
    'belly': ((7, 6, -7), (0, -5, -1), 50),
    'wing': ((6.5, -3, 4.5), (2.8, -9, -1), 48),
    'noseR': ((3.0, 5.2, 0.35), (0.2, 2.2, -0.8), 40),
    'noseL': ((-3.0, 5.2, -0.2), (-0.2, 2.0, -0.9), 40),
    'lerx': ((3.2, 3.2, -0.9), (0.95, 0.3, -0.75), 16),
    'chin': ((2.2, 5.5, -3.2), (0, 1.6, -1.2), 34),
    'tip': ((0.9, 4.2, 0.35), (0, 1.9, -0.33), 16),
    'root': ((4.5, 3.5, -2.2), (1.0, -0.4, -1), 36),
    'cock': ((-3.2, 3.8, 2.2), (0, -0.2, -0.3), 38),
}
for v in views.split(','):
    cam, at, f = V[v]
    c = bpy.data.cameras.new('c')
    c.angle = math.radians(f)
    o = bpy.data.objects.new('c', c)
    bpy.context.collection.objects.link(o)
    o.location = cam
    o.rotation_euler = (Vector(at) - Vector(cam)).to_track_quat('-Z', 'Y').to_euler()
    S.camera = o
    S.render.filepath = os.path.abspath(out + v + '.jpg')
    bpy.ops.render.render(write_still=True)
