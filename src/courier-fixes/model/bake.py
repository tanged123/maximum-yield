"""Unwraps a model into one texture sheet and paints it: colour with grime and worn edges, metal and gloss, and relief.

    python bake.py <gear, engine or fittings> <work folder>

Writes <model>-colour.png, -metal.png (red: metal, alpha: gloss), -relief.png and -baked.blend. The painted skin is left out,
because the aircraft's livery covers it.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree

SIZE = 2048


def unwrap(objects):
    """All parts side by side in one sheet, each island at the same scale."""
    for o in objects:
        if not o.data.uv_layers:
            o.data.uv_layers.new(name="UVMap")
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.0, correct_aspect=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.0012, rotate=True, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")


def image(name):
    i = bpy.data.images.new(name, SIZE, SIZE, float_buffer=True, alpha=True)
    i.colorspace_settings.name = "Non-Color"
    return i


def pixels(i):
    a = np.empty(SIZE * SIZE * 4, np.float32)
    i.pixels.foreach_get(a)
    return a.reshape(SIZE, SIZE, 4)


def set_shader(kind):
    """Every material as plain light: its colour, its metal and gloss, or how sharp and how sheltered the spot is."""
    for m in bpy.data.materials:
        if "rgb" not in m:
            continue
        t = m.node_tree
        for n in [n for n in t.nodes if n.name != "target"]:
            t.nodes.remove(n)
        out, light = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeEmission")
        t.links.new(light.outputs[0], out.inputs[0])
        if kind == "colour":
            light.inputs[0].default_value = (*m["rgb"], 1)
        elif kind == "surface":
            light.inputs[0].default_value = (m["metallic"], m["roughness"], 1.0 if m.name in ("white", "hub", "primer", "red") else 0.0, 1)
        elif kind == "speckle":         # by place on the part, so that it runs on across the sheet's seams
            place, mix = t.nodes.new("ShaderNodeTexCoord"), t.nodes.new("ShaderNodeCombineColor")
            for i, size in enumerate((2.6, 14.0, 60.0)):
                n = t.nodes.new("ShaderNodeTexNoise")
                n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = size, 4
                t.links.new(place.outputs["Object"], n.inputs["Vector"])
                t.links.new(n.outputs[0], mix.inputs[i])
            t.links.new(mix.outputs[0], light.inputs[0])
        else:
            mix = t.nodes.new("ShaderNodeCombineColor")
            shade = t.nodes.new("ShaderNodeAmbientOcclusion")
            shade.inputs["Distance"].default_value, shade.samples = .22, 24
            edge = t.nodes.new("ShaderNodeBevel")
            edge.inputs["Radius"].default_value, edge.samples = .012, 12
            geometry = t.nodes.new("ShaderNodeNewGeometry")
            dot = t.nodes.new("ShaderNodeVectorMath")
            dot.operation = "DOT_PRODUCT"
            t.links.new(edge.outputs[0], dot.inputs[0])
            t.links.new(geometry.outputs["Normal"], dot.inputs[1])
            up = t.nodes.new("ShaderNodeSeparateXYZ")
            t.links.new(geometry.outputs["Normal"], up.inputs[0])
            half = t.nodes.new("ShaderNodeMath")
            half.operation = "MULTIPLY_ADD"
            half.inputs[1].default_value = half.inputs[2].default_value = .5
            t.links.new(up.outputs["Z"], half.inputs[0])
            t.links.new(shade.outputs["AO"], mix.inputs[0])
            t.links.new(dot.outputs["Value"], mix.inputs[1])
            t.links.new(half.outputs[0], mix.inputs[2])
            t.links.new(mix.outputs[0], light.inputs[0])


def bake(objects, name, samples):
    target = image(name)
    for m in bpy.data.materials:
        if "rgb" not in m:
            continue
        n = m.node_tree.nodes.get("target") or m.node_tree.nodes.new("ShaderNodeTexImage")
        n.name, n.image = "target", target
        m.node_tree.nodes.active = n
    s = bpy.context.scene
    s.cycles.samples = samples
    s.render.bake.margin = 6
    for i, o in enumerate(objects):         # one by one, so that parts don't shade each other
        for other in objects:
            other.hide_render = other is not o
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.bake(type="EMIT", use_clear=i == 0)
    return pixels(target)


def noise(seed, *cells):
    """Soft speckle between 0 and 1 from several sizes of random grid."""
    rng, total = np.random.default_rng(seed), np.zeros((SIZE, SIZE), np.float32)
    at = np.arange(SIZE) / SIZE
    for n, c in enumerate(cells):
        g = rng.random((c + 1, c + 1), np.float32)
        p = at * c
        i = p.astype(int)
        f = p - i
        f = f * f * (3 - 2 * f)
        rows = g[i] * (1 - f)[:, None] + g[i + 1] * f[:, None]
        total += (rows[:, i] * (1 - f) + rows[:, i + 1] * f) / 2 ** n
    return total / sum(.5 ** n for n in range(len(cells)))


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def save(name, rgba, folder):
    i = bpy.data.images.new(name, SIZE, SIZE, alpha=True)
    i.colorspace_settings.name = "Non-Color"
    i.alpha_mode = "CHANNEL_PACKED"
    i.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    i.filepath_raw, i.file_format = os.path.join(folder, name + ".png"), "PNG"
    i.save()


def main(model, folder):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(folder, model + ".blend"))
    s = bpy.context.scene
    s.render.engine, s.cycles.device = "CYCLES", "CPU"
    # what is all livery brings its own places on the livery sheet
    objects = [o for o in bpy.data.objects if o.type == "MESH" and any("rgb" in m and m.name != "skin" for m in o.data.materials)]
    near = [o for o in objects if o.name.endswith(".0")]
    for o in objects:                       # the distant versions stand in the same place and would shade the close ones
        o.hide_render = True
    unwrap(near)
    set_shader("colour")
    colour = bake(near, "colour", 1)
    set_shader("surface")
    surface = bake(near, "surface", 1)
    set_shader("shape")
    shape = bake(near, "shape", 24)
    set_shader("speckle")
    speckle = bake(near, "speckle", 4)
    covered = colour[..., 3:4]

    metal, rough, painted = surface[..., 0], surface[..., 1], surface[..., 2]
    shade, edge, up = shape[..., 0], 1 - shape[..., 1], shape[..., 2]
    coarse, fine, grit = (step(.3, .7, speckle[..., i]) for i in range(3))
    grain = noise(3, 700, 1024)
    dark = step(.12, .03, colour[..., :3].max(axis=2))        # tyres and hoses
    polished = step(.18, .13, rough)
    rgb = colour[..., :3].copy()
    # paint chipped to metal on the edges
    worn = painted * step(.10, .22, edge * (.55 + .9 * fine)) * step(.35, .6, coarse)
    bare = np.array([.36, .37, .38], np.float32)
    rgb += (bare - rgb) * worn[..., None] * .8
    # grime in the corners and on what looks up, oil streaks, and a slightly uneven coat
    grime = np.clip((1 - shade) * 1.25 + .18 * step(.45, .8, coarse) + .10 * step(.6, 1, up), 0, .85) * (1 - .55 * dark) * (1 - .8 * polished) * (.75 + .5 * fine)
    grime = np.clip(grime, 0, .82)
    dirt = np.array([.055, .048, .04], np.float32)
    rgb = rgb * (1 - grime[..., None] * .72) + dirt * grime[..., None] * .72
    rgb *= (.93 + .14 * coarse * .7 + .05 * grit)[..., None]
    srgb = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * np.clip(rgb, 1e-6, None) ** (1 / 2.4) - .055)
    save(model + "-colour", np.dstack([srgb, np.ones_like(metal)]), folder)
    gloss = 1 - np.clip(rough + .30 * grime + .10 * (fine - .5) - .10 * worn, .06, .97)
    metal = np.clip(metal + worn * .8, 0, 1) * (1 - .6 * grime)
    save(model + "-metal", np.dstack([metal, metal, metal, gloss]), folder)
    # relief: cast and painted grain, with the chips a little lower
    height = grain * (1 - .9 * polished)
    gy, gx = np.gradient(height)
    n = np.dstack([-gx * .55, -gy * .55, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    save(model + "-relief", np.dstack([n * .5 + .5, np.ones_like(gx)]), folder)
    print("covered", float((covered > 0).mean()))

    # each face of a distant version takes the colour of the nearest spot on the close one
    for o in objects:
        if o in near:
            continue
        source = bpy.data.objects[o.name.rsplit(".", 1)[0] + ".0"].data
        tree = KDTree(len(source.polygons))
        for f in source.polygons:
            tree.insert(f.center, f.index)
        tree.balance()
        place = source.uv_layers.active.data
        layer = o.data.uv_layers.active or o.data.uv_layers.new(name="UVMap")
        for f in o.data.polygons:
            hits = [source.polygons[i] for _, i, _ in tree.find_n(f.center, 12)]
            same = [h for h in hits if source.materials[h.material_index] == o.data.materials[f.material_index]] or hits
            best = max(same[:4], key=lambda h: h.normal.dot(f.normal))
            uv = sum((place[l].uv for l in best.loop_indices), Vector((0, 0))) / best.loop_total
            for l in f.loop_indices:
                layer.data[l].uv = uv
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, model + "-baked.blend"), compress=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
