"""Works out how open to the sky each spot of the skin is. shade.py <shapes.npz> <out.png>

The landing gear and the glass are left out, because they move or let light through.
"""
import sys

import bpy
import numpy as np

shapes, target = sys.argv[1:3]
SIZE = 1024
bpy.ops.wm.read_factory_settings(use_empty=True)
import addon_utils
addon_utils.enable('cycles', default_set=True)
d = np.load(shapes)


def mesh(name, keys):
    points, normals, places, faces, count = [], [], [], [], 0
    for key in keys:
        v, t = d[key], d[key[:-1] + 't']
        points.append(v[:, [0, 2, 1]]); normals.append(v[:, [3, 5, 4]]); places.append(v[:, 6:]); faces.append(t[:, ::-1] + count)
        count += len(v)
    points, normals, places, faces = map(np.concatenate, (points, normals, places, faces))
    m = bpy.data.meshes.new(name)
    m.from_pydata(points.tolist(), [], faces.tolist())
    m.polygons.foreach_set('use_smooth', [True] * len(faces))
    m.uv_layers.new().data.foreach_set('uv', places[faces.ravel()].astype(np.float32).ravel())
    m.normals_split_custom_set_from_vertices(normals.tolist())
    o = bpy.data.objects.new(name, m)
    bpy.context.collection.objects.link(o)
    return o


skin = mesh('skin', [k for k in d.files if k.endswith('|skin|v')])
mesh('rest', [k for k in d.files if k.endswith('|metal|v') and not k.startswith('VTOL') and not k.startswith('door')])
picture = bpy.data.images.new('shade', SIZE, SIZE, float_buffer=False)
picture.colorspace_settings.name = 'Non-Color'
material = bpy.data.materials.new('skin')
material.use_nodes = True
node = material.node_tree.nodes.new('ShaderNodeTexImage')
node.image = picture
material.node_tree.nodes.active = node
skin.data.materials.append(material)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 48
scene.world = bpy.data.worlds.new('sky')
scene.world.light_settings.distance = 1.2
bpy.context.view_layer.objects.active = skin
skin.select_set(True)
bpy.ops.object.bake(type='AO', margin=6)
picture.filepath_raw = target
picture.file_format = 'PNG'
picture.save()
