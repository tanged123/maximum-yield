"""Shade in the corners (ambient occlusion), worked out by Blender on the finished shape."""

import numpy as np, bpy

U = lambda a: np.stack([a[..., 0], a[..., 2], a[..., 1]], -1)


def ao(model, w=1024, n=48, dist=0.25):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils

    addon_utils.enable("cycles", default_set=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = n
    s.cycles.use_denoising = False
    W = bpy.data.worlds.new("w")
    s.world = W
    W.light_settings.distance = dist
    h = w * model.H // model.W
    im = bpy.data.images.new("ao", w, h, float_buffer=True)
    im.colorspace_settings.name = "Non-Color"
    mt = bpy.data.materials.new("m")
    mt.use_nodes = True
    t = mt.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = im
    mt.node_tree.nodes.active = t
    obs = []
    for first in (True, False):
        V = []
        F = []
        UV = []
        NN = []
        k = 0
        for L in model.parts.values():
            for p in L:
                if p["first"] != first:
                    continue
                x, y, ww, hh = p["isl"].rect
                i = p["isl"]
                V.append(p["v"])
                NN.append(p["n"])
                F.append(p["t"][:, ::-1] + k)
                k += len(p["v"])
                UV.append(np.c_[(x + p["uv"][:, 0] / i.w * ww) / model.W, 1 - (y + hh - p["uv"][:, 1] / i.h * hh) / model.H])
        if not V:
            continue
        V, F, UV, NN = map(np.concatenate, (V, F, UV, NN))
        q = np.sort(F, 1)
        _, u = np.unique(q, axis=0, return_index=True)
        F = F[np.sort(u)]
        me = bpy.data.meshes.new("m")
        me.from_pydata(U(V).tolist(), [], F.tolist())
        li = np.empty(len(me.loops), int)
        me.loops.foreach_get("vertex_index", li)
        me.uv_layers.new(name="u").data.foreach_set("uv", UV[li].astype("f4").ravel())
        me.shade_smooth()
        me.normals_split_custom_set(U(NN)[li].tolist())
        me.materials.append(mt)
        o = bpy.data.objects.new("o", me)
        bpy.context.collection.objects.link(o)
        obs.append((o, first))
    for o, f in obs:
        o.select_set(f)
    bpy.context.view_layer.objects.active = obs[0][0]
    s.render.bake.margin = 6
    bpy.ops.object.bake(type="AO")
    a = np.array(im.pixels[:], "f4").reshape(h, w, 4)[::-1, :, 0]
    from PIL import Image, ImageFilter

    a = Image.fromarray((a.clip(0, 1) * 255).astype("u1")).filter(ImageFilter.GaussianBlur(1.2)).resize((model.W, model.H), Image.BICUBIC)
    return np.asarray(a, "f4") / 255
