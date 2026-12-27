"""Shade in corners and under overhangs, worked out by Blender on the finished shape."""

import bpy
import numpy as np

U = lambda a: np.stack([a[..., 0], a[..., 2], a[..., 1]], -1)


def _object(name, V, T, UV=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(U(np.asarray(V, float)).tolist(), [], np.asarray(T)[:, ::-1].tolist())
    if UV is not None:
        k = np.empty(len(me.loops), int)
        me.loops.foreach_get("vertex_index", k)
        me.uv_layers.new(name="u").data.foreach_set("uv", np.asarray(UV, "f4")[k].ravel())
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def openness(tree, V, reach=1.6, rays=24, seed=1):
    """How much of the sky over a flat face is free, 0 to 1. tree: everything that may stand in the way."""
    from kit import newell

    n, c = newell(V), V.mean(0)
    d = np.random.default_rng(seed).normal(size=(rays, 3))
    d = d / np.linalg.norm(d, axis=1, keepdims=True) + n * 1.001
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    spots = [c] + [c + (a - c) * 0.6 for a in V]
    return np.mean([tree.ray_cast(s + n * 0.003, k, reach)[0] is None for s in spots for k in d])


def shade(groups, W=1024, samples=48, reach=1.6):
    """groups: for each part that moves by itself (points, triangles, places on the sheet, other points, their triangles)"""
    out = np.full((W, W), np.nan, "f4")
    for V, T, UV, V2, T2 in groups:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        import addon_utils

        addon_utils.enable("cycles", default_set=True)
        s = bpy.context.scene
        s.render.engine = "CYCLES"
        s.cycles.samples = samples
        s.world = bpy.data.worlds.new("w")
        s.world.light_settings.distance = reach
        s.render.bake.margin = 2
        s.render.bake.margin_type = "EXTEND"
        o = _object("own", V, T, UV)
        if len(V2):
            _object("rest", V2, T2)
        im = bpy.data.images.new("ao", W, W, float_buffer=True)
        im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(np.full(W * W * 4, -1, "f4"))
        m = bpy.data.materials.new("m")
        m.use_nodes = True
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = im
        m.node_tree.nodes.active = t
        o.data.materials.append(m)
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.bake(type="AO", use_clear=False)
        a = np.empty(W * W * 4, "f4")
        im.pixels.foreach_get(a)
        a = a.reshape(W, W, 4)[::-1, :, 0]
        ok = a >= 0
        out[ok] = a[ok]
    from scipy.ndimage import distance_transform_edt, gaussian_filter

    bad = ~np.isfinite(out)
    i = distance_transform_edt(bad, return_distances=False, return_indices=True)
    out = out[i[0], i[1]]
    return out
