"""Small modelling helpers for Blender's Python module (bpy). Blender axes: x right, y forward, z up, metres."""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

MATERIALS = {}


def material(name, rgb, roughness, metallic=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    node = m.node_tree.nodes.get("Principled BSDF")
    node.inputs["Base Color"].default_value = (*rgb, 1)
    node.inputs["Roughness"].default_value = roughness
    node.inputs["Metallic"].default_value = metallic
    m["rgb"], m["roughness"], m["metallic"] = rgb, roughness, metallic
    MATERIALS[name] = m
    return m


def finish(bm, name, mat, bevel=0.0, segments=2, smooth=40, facing=None):
    """Turns a bmesh into an object with sharp edges above an angle, and an optional bevel.
    An open surface needs facing, the direction its front looks to."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if facing is not None:
        facing = Vector(facing)
        if sum(f.normal.dot(facing) * f.calc_area() for f in bm.faces) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    mesh.materials.append(MATERIALS[mat])
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(smooth))
    if bevel:
        b = o.modifiers.new("bevel", "BEVEL")
        b.width, b.segments, b.limit_method = bevel, segments, "ANGLE"
        b.angle_limit, b.harden_normals = math.radians(35), True
    return o


def lathe(name, a, b, profile, mat, sides=24, smooth=35):
    """Turns a profile of (distance from a towards b, radius) around the line a-b."""
    a, b = Vector(a), Vector(b)
    turn = (b - a).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
    frame = Matrix.Translation(a) @ turn
    bm = bmesh.new()
    rings = []
    for t, r in profile:
        r = max(r, 1e-4)
        rings.append([bm.verts.new(frame @ Vector((r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), t)))
                      for i in range(sides)])
    for p, q in zip(rings, rings[1:]):
        for i in range(sides):
            bm.faces.new((p[i], p[(i + 1) % sides], q[(i + 1) % sides], q[i]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4)
    return finish(bm, name, mat, smooth=smooth)


def tube(name, a, b, r, mat, sides=16, chamfer=None):
    """A solid round bar with chamfered ends."""
    length = (Vector(b) - Vector(a)).length
    c = min(chamfer if chamfer is not None else r * .18, length * .2)
    return lathe(name, a, b, [(0, 0), (0, r - c), (c, r), (length - c, r), (length, r - c), (length, 0)], mat, sides)


def prism(name, points, axis, low, high, mat, bevel=.012, segments=1):
    """A flat outline pushed out along an axis."""
    place = {"x": lambda p, t: (t, p[0], p[1]), "y": lambda p, t: (p[0], t, p[1]), "z": lambda p, t: (p[0], p[1], t)}[axis]
    bm = bmesh.new()
    a, b = [bm.verts.new(place(p, low)) for p in points], [bm.verts.new(place(p, high)) for p in points]
    bm.faces.new(a[::-1])
    bm.faces.new(b)
    for i in range(len(points)):
        j = (i + 1) % len(points)
        bm.faces.new((a[i], a[j], b[j], b[i]))
    return finish(bm, name, mat, bevel, segments)


def box(name, centre, size, mat, bevel=.012):
    x, y, z = centre
    w, d, h = (s / 2 for s in size)
    return prism(name, [(x - w, y - d), (x + w, y - d), (x + w, y + d), (x - w, y + d)], "z", z - h, z + h, mat, bevel)


def hose(name, points, r, mat):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.resolution_u = "3D", r, 1, 5
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for p, q in zip(spline.bezier_points, points):
        p.co, p.handle_left_type, p.handle_right_type = q, "AUTO", "AUTO"
    curve.materials.append(MATERIALS[mat])
    o = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(o)
    return o


def sheet(name, rows, mat, facing, smooth=60):
    """An open surface through rows of points, whose front looks towards facing."""
    bm = bmesh.new()
    grid = [[bm.verts.new(p) for p in row] for row in rows]
    for p, q in zip(grid, grid[1:]):
        for i in range(len(p) - 1):
            bm.faces.new((p[i], p[i + 1], q[i + 1], q[i]))
    return finish(bm, name, mat, smooth=smooth, facing=facing)


def join(name, objects, origin=(0, 0, 0)):
    """Applies modifiers, merges the objects into one mesh and moves its origin."""
    view = bpy.context.evaluated_depsgraph_get()
    view.update()
    made = []
    for o in objects:
        mesh = bpy.data.meshes.new_from_object(o.evaluated_get(view), preserve_all_data_layers=True, depsgraph=view)
        n = bpy.data.objects.new(name, mesh)
        n.matrix_world = o.matrix_world
        bpy.context.collection.objects.link(n)
        made.append(n)
    for o in objects:
        bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in made:
        o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    if len(made) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    o.data.transform(Matrix.Translation(-Vector(origin)))
    return o
