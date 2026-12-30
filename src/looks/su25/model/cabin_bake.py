"""Puts the Su-25's cockpit together, paints it and packs it:  SU25_WORK=<work folder> python3 cabin_bake.py <folder of the .bin files>

The shell is the mod's own tub, panel and frames as extract.py read them, and cabin.py adds the equipment. Blender lays all of it out
on one sheet and paints it there: worn edges, chips, dirt in the corners and shade under everything. SIZE and SPP make a quick draft.
"""
import math, os, pickle, sys
import numpy as np
import bpy
from PIL import Image
import cabin, cabin_paint
import forms

WORK = os.environ['SU25_WORK'] + '/'
SIZE, SPP = int(os.environ.get('SIZE', '2048')), int(os.environ.get('SPP', '8'))
COLOURS = {'teal': (.115, .245, .215), 'dark': (.028, .031, .033), 'black': (.012, .012, .013), 'rubber': (.016, .016, .017), 'metal': (.23, .23, .225), 'red': (.33, .02, .015),
           'yellow': (.5, .33, .02), 'stripe': (.5, .33, .02), 'grey': (.16, .165, .165), 'white': (.6, .6, .57), 'paper': (.42, .36, .25), 'green': (.02, .16, .06), 'amber': (.45, .17, .02), 'panel': (.02, .02, .02)}
WEAR = {'teal': .75, 'dark': .8, 'black': .25, 'grey': .6, 'red': .4, 'yellow': .6, 'stripe': .7}     # how much of the paint is off the edges


def shell():
    """The mod's own shapes that make the cockpit's inside, in the aircraft's axes, with equal points joined."""
    points, faces = [], []
    _, O = pickle.load(open(WORK + 'su25.pkl', 'rb'))
    wanted = ('/Su25/Su25Exterior/Su-25_root/Cockpit',) + tuple('/Su25/fuselage_F/cockpit/Su25Cockpit/' + n for n in ('Cockpit_root/Panel', 'Cockpit_root/Hub', 'FrontArchInner_Interior', 'CanopyArchInner_Interior'))
    for x in O:
        if x['path'] not in wanted: continue
        w = x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3]
        u, i = np.unique(w.round(5), axis=0, return_inverse=True); i = i.ravel(); o = len(points); points += u.tolist()
        for t in np.concatenate(x['tris']):
            if len(set(i[t])) == 3: faces.append([o + int(q) for q in i[t]])
    return points, faces


def paint(name, image):
    """A material that only shines in the colour the sheet is to get."""
    m = bpy.data.materials.new(name); m.use_nodes = True; tree = m.node_tree; tree.nodes.clear(); link = tree.links.new
    def node(kind, **settings):
        n = tree.nodes.new(kind)
        for a, b in settings.items(): setattr(n, a, b)
        return n
    out, light, place = node('ShaderNodeOutputMaterial'), node('ShaderNodeEmission'), node('ShaderNodeTexCoord').outputs['Object']; link(light.outputs[0], out.inputs[0])
    def noise(scale, detail=4): n = node('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail; link(place, n.inputs['Vector']); return n.outputs[0]
    def ramp(x, a, b): n = node('ShaderNodeMapRange'); n.inputs[1].default_value = a; n.inputs[2].default_value = b; link(x, n.inputs[0]); return n.outputs[0]
    def mix(by, a, b, mode='MIX'):
        n = node('ShaderNodeMix', data_type='RGBA', blend_type=mode)
        for i, q in ((0, by), (6, a), (7, b)):
            if isinstance(q, bpy.types.NodeSocket): link(q, n.inputs[i])
            else: n.inputs[i].default_value = q if i == 0 else (*q, 1)
        return n.outputs[2]
    def times(a, b): n = node('ShaderNodeMath', operation='MULTIPLY'); link(a, n.inputs[0]); link(b, n.inputs[1]) if isinstance(b, bpy.types.NodeSocket) else setattr(n.inputs[1], 'default_value', b); return n.outputs[0]
    c = COLOURS[name]
    if name == 'stripe': w = node('ShaderNodeTexWave', bands_direction='DIAGONAL'); w.inputs['Scale'].default_value = 22; link(place, w.inputs['Vector']); base = mix(ramp(w.outputs[1], .48, .52), c, COLOURS['black'])
    else: base = mix(ramp(noise(7), .35, .7), tuple(q * .86 for q in c), tuple(q * 1.12 for q in c))
    if name in WEAR:
        # An edge is where the surface, rounded off by a few millimetres, points another way than the surface itself.
        flat, soft, dot = node('ShaderNodeNewGeometry'), node('ShaderNodeBevel', samples=8), node('ShaderNodeVectorMath', operation='DOT_PRODUCT')
        soft.inputs[0].default_value = .003 if name in ('teal', 'dark') else .0015; link(soft.outputs[0], dot.inputs[0]); link(flat.outputs['Normal'], dot.inputs[1])
        base = mix(times(times(ramp(dot.outputs['Value'], .985, .9), ramp(noise(60, 6), .47, .6)), WEAR[name]), base, (.05, .05, .05) if name == 'black' else (.27, .27, .26))
        base = mix(ramp(noise(140, 3), .715, .74), base, tuple(min(1, q * 1.6 + .02) for q in c))
    for reach, dark, top, samples in ((.09, (.33, .31, .28), .85, 24), (.4, (.45, .45, .46), 1, 16)):
        near = node('ShaderNodeAmbientOcclusion', samples=samples); near.inputs['Distance'].default_value = reach; base = mix(1., base, mix(ramp(near.outputs['AO'], 0, top), dark, (1, 1, 1)), 'MULTIPLY')
    link(base, light.inputs[0]); tree.nodes.active = node('ShaderNodeTexImage', image=image); return m


def bake():
    """Everything, corner by corner in the aircraft's axes: points, normals, places, the triangles of each part, and both pictures"""
    sheet, sizes, unit = cabin_paint.sheet(), {}, cabin.unit
    def measured(k, side, z0, z1, uv, *more): face, w, d = unit(k, side, z0, z1, uv, *more); sizes[next(n for n, q in sheet.items() if q == uv)] = (w, d); return face, w, d
    cabin.unit = measured
    try: kit = cabin.build(sheet)
    finally: cabin.unit = unit
    points, faces = shell(); o, n = len(points), len(faces); points += kit.v; faces += [[o + q for q in f[0]] for f in kit.f]
    paints = ['teal'] * n + [f[1] for f in kit.f]; places = [None] * n + [f[2] for f in kit.f]; smooth = [False] * n + [f[3] for f in kit.f]; groups = ['tub'] * n + [f[4] for f in kit.f]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils; addon_utils.enable('cycles', default_set=True)
    mesh = bpy.data.meshes.new('cabin'); mesh.from_pydata(np.array(points)[:, [0, 2, 1]].tolist(), [], [f[::-1] for f in faces]); it = bpy.data.objects.new('cabin', mesh)
    bpy.context.collection.objects.link(it); bpy.context.view_layer.objects.active = it; it.select_set(True)
    image = bpy.data.images.new('cabin', SIZE, SIZE); names = sorted(set(paints))
    for name in names: mesh.materials.append(paint(name, image))
    mesh.polygons.foreach_set('material_index', [names.index(p) for p in paints]); mesh.polygons.foreach_set('use_smooth', smooth)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.0012, area_weight=0.); bpy.ops.object.mode_set(mode='OBJECT')
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = SPP; s.render.bake.margin = 6; s.world = bpy.data.worlds.new('dark'); bpy.ops.object.bake(type='EMIT')
    image.filepath_raw = WORK + 'cabin.png'; image.file_format = 'PNG'; image.save(); cabin_paint.paint(sizes).save(WORK + 'cabin_labels.png')
    mesh.calc_loop_triangles(); count = len(mesh.loops); co = np.array([v.co for v in mesh.vertices])[:, [0, 2, 1]]; vi = np.empty(count, int); mesh.loops.foreach_get('vertex_index', vi)
    uv = np.empty(count * 2); mesh.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); labelled = np.zeros(len(faces), bool)
    for p, q in zip(mesh.polygons, places):
        if q is not None: uv[list(p.loop_indices)] = q[::-1]; labelled[p.index] = True
    t = np.array([list(x.loops) for x in mesh.loop_triangles])[:, ::-1]; p = np.array([x.polygon_index for x in mesh.loop_triangles]); groups = np.array(groups)
    part = np.where(labelled, 'panels', groups)[p]
    return co[vi], np.array([c.vector for c in mesh.corner_normals])[:, [0, 2, 1]], uv, {n: t[part == n] for n in ('tub', 'panels', 'stick', 'throttle')}


def main(out):
    v, n, uv, parts = bake(); made = []; pivots = {'stick': cabin.STICK, 'throttle': cabin.throttle()}; print('pivots, the same in Cabin.cs:', {a: np.round(b, 4).tolist() for a, b in pivots.items()})
    for name, t in parts.items(): c = t.ravel(); made.append((name, '', False, v[c] - pivots.get(name, (0, 0, 0)), n[c], uv[c], np.arange(len(c)).reshape(-1, 3))); print(name, len(t), 'triangles')
    os.makedirs(out, exist_ok=True); to = lambda f: os.path.join(out, f)
    forms.pack.write(to('cabin.bin'), forms.models(made))
    forms.pack.write(to('cabin_paint.bin'), forms.picture(Image.open(WORK + 'cabin.png').convert('RGBA'))); forms.pack.write(to('cabin_labels.bin'), forms.picture(Image.open(WORK + 'cabin_labels.png').convert('RGBA')))


if __name__ == '__main__': main(sys.argv[1])
