"""Draws the aircraft the way the game shows it, faces only from their lit side:
python3 render.py <views> <file prefix> [paint] [gear 0..1] [bays 0..1] [level 0|1]
Views are listed in VIEWS. SHADE=1 takes the sun away, FINE=1 draws larger pictures."""
import math, os, pickle, sys
import numpy as np
import bpy
from mathutils import Vector
from archive import WORK, matrix
from gear import movement

RIGHT_AHEAD_UP = lambda a: np.stack([a[..., 0], a[..., 2], a[..., 1]], -1)
VIEWS = {
    'front': ((-13, 19, 3.2), (-.3, 1.2, .1), 40), 'rear': ((-11, -19, 6), (0, -1.5, 0), 42), 'top': ((-.01, -6, 27), (0, .3, 0), 45),
    'side': ((-27, .5, 1.2), (0, .3, .2), 45), 'nose': ((-4.6, 14, 2.2), (0, 6.2, .3), 44), 'tail': ((-6, -15, 4), (0, -6, .3), 46),
    'gear': ((-6.5, 6, -1.1), (0, 1, -1), 52), 'under': ((-9, 9, -6.5), (0, .6, 0), 56), 'cockpit': ((-2.8, 8.6, 2.6), (0, 6.3, .85), 44),
    'bay': ((-3.4, 7, -2.6), (0, 2.4, -.2), 52), 'wing': ((-10, 4, 3.5), (-3.6, -.6, .1), 40), 'belly': ((0.01, -2, -25), (0, .3, 0), 46),
    'right': ((15, 15, 4), (.3, .6, 0), 42), 'intake': ((-4.6, 6.4, -.8), (-1.6, 1.0, -.3), 44),
    'exhaust': ((-3.6, -13, 3.1), (-.35, -7.7, .3), 36), 'trough': ((-1.2, -9.6, 7), (-1.2, -7.6, .3), 28)}


def picture(tree, path, data=False):
    node = tree.nodes.new('ShaderNodeTexImage')
    node.image = bpy.data.images.load(path)
    node.image.alpha_mode = 'CHANNEL_PACKED'
    if data:
        node.image.colorspace_settings.name = 'Non-Color'
    return node


def material(name, colour=(.5, .5, .5), rough=.5, metal=0., alpha=1., pictures=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tree, bsdf = m.node_tree, m.node_tree.nodes['Principled BSDF']
    link = tree.links.new
    bsdf.inputs['Base Color'].default_value = (*colour, 1)
    bsdf.inputs['Roughness'].default_value, bsdf.inputs['Metallic'].default_value, bsdf.inputs['Alpha'].default_value = rough, metal, alpha
    if pictures:
        paint, relief, gloss = pictures
        link(picture(tree, paint).outputs[0], bsdf.inputs['Base Color'])
        bump = tree.nodes.new('ShaderNodeNormalMap')
        link(picture(tree, relief, True).outputs[0], bump.inputs[1])
        link(bump.outputs[0], bsdf.inputs['Normal'])
        shine = picture(tree, gloss, True)
        split = tree.nodes.new('ShaderNodeSeparateColor')
        link(shine.outputs[0], split.inputs[0])
        link(split.outputs[0], bsdf.inputs['Metallic'])
        rough_ = tree.nodes.new('ShaderNodeMath')
        rough_.operation = 'SUBTRACT'
        rough_.inputs[0].default_value = 1
        link(shine.outputs[1], rough_.inputs[1])
        link(rough_.outputs[0], bsdf.inputs['Roughness'])
    # Seen from behind, a face isn't there.
    out = next(n for n in tree.nodes if n.type == 'OUTPUT_MATERIAL')
    back, mix, clear = (tree.nodes.new(k) for k in ('ShaderNodeNewGeometry', 'ShaderNodeMixShader', 'ShaderNodeBsdfTransparent'))
    link(back.outputs['Backfacing'], mix.inputs[0])
    link(bsdf.outputs[0], mix.inputs[1])
    link(clear.outputs[0], mix.inputs[2])
    link(mix.outputs[0], out.inputs[0])
    return m


def show(name, v, n, uv, t, look):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(RIGHT_AHEAD_UP(v).tolist(), [], t[:, ::-1].tolist())
    mesh.materials.append(look)
    corner = np.empty(len(mesh.loops), int)
    mesh.loops.foreach_get('vertex_index', corner)
    if uv is not None:
        mesh.uv_layers.new(name='u').data.foreach_set('uv', uv[corner].astype('f4').ravel())
    mesh.shade_smooth()
    if n is not None:
        mesh.normals_split_custom_set(RIGHT_AHEAD_UP(n)[corner].tolist())
    bpy.context.collection.objects.link(bpy.data.objects.new(name, mesh))


def turn(at, line, degrees):
    """A turn about a line, clockwise when looking along it as in the game."""
    half = math.radians(degrees) / 2
    m = matrix(np.r_[np.array(line) * math.sin(half), math.cos(half)])
    return m, at - m @ at


def scene(pictures, gear=1., bays=0., level=0, flaps=0., crew=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils
    addon_utils.enable('cycles', default_set=True)
    skin, glass, canopy = material('skin', pictures=pictures), material('glass', (.1, .3, .15), .05, 0, .1), material('canopy', (.02, .025, .03), .04, 0, .35)
    looks = dict(skin=skin, glass=glass, canopy=canopy)
    pieces, hinges = pickle.load(open(f'{WORK}/pieces.pkl', 'rb'))
    move = movement()[0]
    for p in pieces:
        v, n, uv, t = p['near' if level == 0 else 'mid']
        m, at = np.eye(3), np.zeros(3)
        holder = p['holder']
        if holder.startswith('gear:'):
            row = move[holder[5:]][0][round(gear * 25)]
            m, at = matrix(row[3:]), row[:3]
        elif holder.startswith('bay_') and bays:
            m, at = turn(*hinges[holder], bays * (-105 if holder == 'bay_L' else 105))
        elif flaps and p['part'] in hinges:
            m, at = turn(*hinges[p['part']], flaps * (20 if holder == 'edge' else -20))
        show(f"{p['part']} {holder}", v @ m.T + at, n @ m.T, uv, t, looks[p['sheet']])
    if crew and os.path.exists(f'{WORK}/crew.pkl'):
        for name, v, t in pickle.load(open(f'{WORK}/crew.pkl', 'rb')):
            show(name, v, None, None, t, material(name, (.07, .08, .05) if name == 'pilot' else (.03, .03, .03), .7))
    world = bpy.data.worlds.new('sky')
    bpy.context.scene.world = world
    world.use_nodes = True
    tree = world.node_tree
    sky = tree.nodes.get('Background') or tree.nodes.new('ShaderNodeBackground')
    out = next((x for x in tree.nodes if x.type == 'OUTPUT_WORLD'), None) or tree.nodes.new('ShaderNodeOutputWorld')
    place, split, ramp = (tree.nodes.new(k) for k in ('ShaderNodeTexCoord', 'ShaderNodeSeparateXYZ', 'ShaderNodeValToRGB'))
    tree.links.new(place.outputs['Generated'], split.inputs[0])
    tree.links.new(split.outputs[2], ramp.inputs[0])
    tree.links.new(ramp.outputs[0], sky.inputs[0])
    tree.links.new(sky.outputs[0], out.inputs[0])
    ramp.color_ramp.elements[0].color = (.55, .66, .75, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = .5, (.13, .28, .58, 1)
    sky.inputs[1].default_value = .9
    if not os.environ.get('SHADE'):
        light = bpy.data.lights.new('sun', 'SUN')
        light.energy, light.angle = 3.6, .01
        sun = bpy.data.objects.new('sun', light)
        sun.rotation_euler = [math.radians(a) for a in (48, 0, -60)]
        bpy.context.collection.objects.link(sun)
    if gear == 1:
        z = -2.24
        ground = bpy.data.meshes.new('ground')
        ground.from_pydata([(-400, -400, z), (400, -400, z), (400, 400, z), (-400, 400, z)], [], [(0, 1, 2, 3)])
        ground.materials.append(material('ground', (.34, .34, .32), .9))
        bpy.context.collection.objects.link(bpy.data.objects.new('ground', ground))


def shot(view, path, size=(1500, 850) if os.environ.get('FINE') else (1000, 567), samples=12):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces, s.cycles.transparent_max_bounces = samples, True, 3, 16
    s.render.use_persistent_data = True
    s.render.resolution_x, s.render.resolution_y = size
    s.view_settings.view_transform, s.view_settings.look, s.view_settings.exposure = 'AgX', 'AgX - Medium High Contrast', .35
    s.render.image_settings.file_format, s.render.image_settings.quality = 'JPEG', 92
    place, at, angle = VIEWS[view]
    lens = bpy.data.cameras.new('c')
    lens.angle, lens.clip_end = math.radians(angle), 3000
    camera = bpy.data.objects.new('c', lens)
    bpy.context.collection.objects.link(camera)
    camera.location = place
    camera.rotation_euler = (Vector(at) - Vector(place)).to_track_quat('-Z', 'Y').to_euler()
    s.camera, s.render.filepath = camera, path
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    views, prefix = sys.argv[1:3]
    paint = sys.argv[3] if len(sys.argv) > 3 else 'widow'
    gear, bays, level = (float(sys.argv[i]) if len(sys.argv) > i else d for i, d in ((4, 1), (5, 0), (6, 0)))
    folder = WORK if paint != 'old' else f'{WORK}/old'
    scene([f'{folder}/{paint}.png', f'{folder}/relief.png', f'{folder}/gloss.png'], gear, bays, int(level), float(os.environ.get('FLAPS', 0)))
    for view in views.split(','):
        shot(view, f'{prefix}{view}.jpg')
