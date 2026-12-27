import bpy
import math
import numpy as np
import sys
import os
import re
from load import WORK
from mathutils import Vector
from load import load, PL

R = WORK + '/'
SK = re.compile(r'^\$(d\d_|liner|inside|wingframe|structure)|^cabin_')


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils

    addon_utils.enable('cycles', default_set=True)
    s = bpy.context.scene
    w = bpy.data.worlds.new('w')
    s.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = [n for n in nt.nodes if n.type == 'BACKGROUND'] or [nt.nodes.new('ShaderNodeBackground')]
    bg = bg[0]
    out = [n for n in nt.nodes if n.type == 'OUTPUT_WORLD'] or [nt.nodes.new('ShaderNodeOutputWorld')]
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sp = nt.nodes.new('ShaderNodeSeparateXYZ')
    cr = nt.nodes.new('ShaderNodeValToRGB')
    L = nt.links
    L.new(tc.outputs['Generated'], sp.inputs[0])
    L.new(sp.outputs[2], cr.inputs[0])
    L.new(cr.outputs[0], bg.inputs[0])
    L.new(bg.outputs[0], out[0].inputs[0])
    bg.inputs[1].default_value = 0.8
    e = cr.color_ramp.elements
    e[0].color = (0.5, 0.6, 0.7, 1)
    e[1].position = 0.5
    e[1].color = (0.13, 0.28, 0.58, 1)
    l = bpy.data.lights.new('sun', 'SUN')
    l.energy = 3.4
    l.angle = 0.01
    o = bpy.data.objects.new('sun', l)
    o.rotation_euler = [math.radians(a) for a in (46, 0, -55)]
    s.collection.objects.link(o)


def mat(name, color=(0.6, 0.6, 0.62), img=None, normal=None, mask=None, rough=0.73, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    L = nt.links
    b.inputs['Base Color'].default_value = (*color, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal

    def t(p, nc=False):
        n = nt.nodes.new('ShaderNodeTexImage')
        n.image = bpy.data.images.load(p)
        if nc:
            n.image.colorspace_settings.name = 'Non-Color'
        return n

    if img:
        L.new(t(img).outputs[0], b.inputs['Base Color'])
    if normal:
        nm = nt.nodes.new('ShaderNodeNormalMap')
        L.new(t(normal, True).outputs[0], nm.inputs[1])
        L.new(nm.outputs[0], b.inputs['Normal'])
    if mask:  # r metal, g roughness, b shade
        sp = nt.nodes.new('ShaderNodeSeparateColor')
        L.new(t(mask, True).outputs[0], sp.inputs[0])
        L.new(sp.outputs[0], b.inputs['Metallic'])
        L.new(sp.outputs[1], b.inputs['Roughness'])
    g = nt.nodes.new('ShaderNodeNewGeometry')
    tr = nt.nodes.new('ShaderNodeBsdfTransparent')
    mx = nt.nodes.new('ShaderNodeMixShader')
    out = nt.nodes['Material Output']
    L.new(g.outputs['Backfacing'], mx.inputs[0])
    L.new(b.outputs[0], mx.inputs[1])
    L.new(tr.outputs[0], mx.inputs[2])
    L.new(mx.outputs[0], out.inputs[0])
    return m


def add(name, v, ix, m, off=(0, 0, 0)):
    if not len(ix):
        return
    me = bpy.data.meshes.new(name)
    p = v[:, :3] + np.array(off)
    p = p[:, [0, 2, 1]]
    me.vertices.add(len(p))
    me.vertices.foreach_set('co', p.astype('f4').ravel())
    f = ix[(ix[:, 0] != ix[:, 1]) & (ix[:, 1] != ix[:, 2]) & (ix[:, 0] != ix[:, 2])]
    if not len(f):
        return
    f = f[:, ::-1]
    me.loops.add(f.size)
    me.loops.foreach_set('vertex_index', f.ravel().astype('i4'))
    me.polygons.add(len(f))
    me.polygons.foreach_set('loop_start', np.arange(0, f.size, 3, dtype='i4'))
    me.update(calc_edges=True)
    li = f.ravel()
    me.uv_layers.new(name='u').data.foreach_set('uv', v[li, 6:8].astype('f4').ravel())
    me.materials.append(m)
    me.shade_smooth()
    # winding of the file against its normals
    n = v[li, 3:6][:, [0, 2, 1]]
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    me.normals_split_custom_set(n.tolist())
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def ground(z):
    g = bpy.data.meshes.new('g')
    g.from_pydata([(-400, -400, z), (400, -400, z), (400, 400, z), (-400, 400, z)], [], [(0, 1, 2, 3)])
    g.materials.append(mat('gr', (0.42, 0.42, 0.40), rough=0.9))
    bpy.context.collection.objects.link(bpy.data.objects.new('g', g))


def shot(cam, at, fov, path, w=1000, h=562, n=12):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = n
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 3
    s.cycles.transparent_max_bounces = 16
    s.render.resolution_x = w
    s.render.resolution_y = h
    s.view_settings.view_transform = 'AgX'
    s.view_settings.look = 'AgX - Medium High Contrast'
    s.view_settings.exposure = 0.2
    s.render.image_settings.file_format = 'JPEG'
    s.render.image_settings.quality = 92
    c = bpy.data.cameras.new('c')
    c.angle = math.radians(fov)
    c.clip_end = 2000
    o = bpy.data.objects.new('c', c)
    bpy.context.collection.objects.link(o)
    o.location = (cam[0], cam[2], cam[1])
    o.rotation_euler = (Vector((at[0], at[2], at[1])) - o.location).to_track_quat('-Z', 'Y').to_euler()
    s.camera = o
    s.render.filepath = os.path.abspath(path)
    bpy.ops.render.render(write_still=True)


TUR = (0.003, -0.52, 34.2482)
VIEWS = {  # x, up, forward
    'game': {'e9': ((-30, 1.5, 36), (-6, 1, 0), 56), 'p5': ((-27, 2, 31), (-5, 1, 0), 56), 'yal': ((-44, 2, 58), (-9, 1, 2), 56)},
    'eng': {'e9': ((-21, -1.0, 11), (-12, -1.0, 1), 34), 'p5': ((-10, -0.8, 10), (-4.9, -1.8, 1), 40), 'yal': ((-22, -2.0, 21), (-12.5, -3, 6), 36)},
    'nose': {'e9': ((-13, 1.8, 29), (-0.5, 0.2, 14), 42), 'p5': ((-12, 1.6, 25.5), (-0.5, 0, 10.5), 42), 'yal': ((-19, 2, 50), (-1, 0, 25), 46)},
    'rear': {'e9': ((-30, 7, -40), (-1, 1.5, -8), 46), 'p5': ((-27, 8, -40), (-1, 1.5, -9), 46), 'yal': ((-40, 10, -66), (-1, 2, -13), 46)},
    'top': {'e9': ((-32, 26, 20), (-7, 0, -2), 50), 'p5': ((-28, 22, 18), (-6, 0, -2), 50), 'yal': ((-46, 36, 30), (-10, 0, -3), 50)},
    'gear': {'e9': ((-9, -1.8, 6), (-3, -1.6, -1), 36), 'p5': ((-9, -2.6, 4), (-2.6, -2.2, -2.5), 36), 'yal': ((-17, -4, 13), (-4, -3.6, 1), 36)},
}


def plane(k, m=None, data=None):
    d = data or load(PL[k]['bin'])
    m = m or mat('skin', img=R + PL[k]['img'])
    for n, (v, ix, _, _) in d.items():
        if SK.match(n) or n in ('$navlens',):
            continue
        add(n, v, ix, m, TUR if n in ('$carrier', '$turret') else (0, 0, 0))
    if k == 'p5':
        g = load('neptune-gear.bin')
        gm = mat('gear', img=R + 'neptune-gear.png')
        for n, (v, ix, _, _) in g.items():
            add(n, v, ix, gm)
    ground(PL[k]['g'])


if __name__ == '__main__':
    k, mode, vs = sys.argv[1:4]
    reset()
    plane(k, mat('clay') if mode == 'clay' else None)
    for v in vs.split(','):
        shot(*VIEWS[v][k], f'{WORK}/{k}_{mode}_{v}.jpg')
