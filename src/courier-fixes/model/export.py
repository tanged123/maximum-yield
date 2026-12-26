"""Packs a baked model for the plugin: gear.bin, engine.bin or fittings.bin (gzip), read by PartModel.cs.

    python export.py <gear, engine or fittings> <work folder> <output file>

Layout, little endian: the layout numbers as JSON-free pairs, the parts with their versions, then three textures with all
their smaller sizes. Points are turned into Unity's axes here: x right, y up, z forward.
"""
import importlib
import os
import struct
import sys

import bpy
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pack import relief, texture, write


def text(s):
    b = s.encode()
    return struct.pack("<B", len(b)) + b


def mesh(o, skin_place):
    """Vertices split where normal or texture place differ; triangles in two lists, texture sheet and livery."""
    m = o.data
    m.calc_loop_triangles()
    n = len(m.loops)
    vertex, normal, uv = np.empty(n, np.int32), np.empty(n * 3, np.float32), np.empty(n * 2, np.float32)
    m.loops.foreach_get("vertex_index", vertex)
    m.corner_normals.foreach_get("vector", normal)
    m.uv_layers.active.data.foreach_get("uv", uv)
    points = np.empty(len(m.vertices) * 3, np.float32)
    m.vertices.foreach_get("co", points)
    points, normal, uv = points.reshape(-1, 3)[vertex], normal.reshape(-1, 3), uv.reshape(-1, 2)
    skin = {i for i, k in enumerate(m.materials) if k.name.split(".")[0] == "skin"}
    painted, centre = np.zeros(n, bool), np.empty((n, 3), np.float32)
    for f in m.polygons:
        if f.material_index in skin:
            painted[f.loop_start:f.loop_start + f.loop_total] = True
            centre[f.loop_start:f.loop_start + f.loop_total] = f.center
    if painted.any() and skin_place:       # otherwise the model has them already
        uv[painted] = skin_place(o.name, points[painted], centre[painted])
    keys = np.concatenate([np.round(points * 2e4), np.round(normal * 200), np.round(uv * 65535)], 1).astype(np.int64)
    _, first, index = np.unique(keys, axis=0, return_index=True, return_inverse=True)
    index = index.reshape(-1)
    lists = ([], [])
    for t in m.loop_triangles:
        a, b, c = (index[l] for l in t.loops)
        lists[t.material_index in skin].append((a, c, b))      # the axis swap mirrors the winding
    swap = [0, 2, 1]
    p, k, u = points[first][:, swap], normal[first][:, swap], uv[first]
    k = np.clip(np.round(k / np.maximum(np.linalg.norm(k, axis=1, keepdims=True), 1e-6) * 127), -127, 127).astype(np.int8)
    assert len(first) < 65536
    out = struct.pack("<HII", len(first), len(lists[0]) * 3, len(lists[1]) * 3)
    out += p.astype("<f4").tobytes() + k.tobytes() + np.round(np.clip(u, 0, 1) * 65535).astype("<u2").tobytes()
    return out + b"".join(np.array(l, "<u2").tobytes() for l in lists)


def main(model, folder, target):
    source = importlib.import_module(model)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(folder, model + "-baked.blend"))
    out = b"GEAR1" + struct.pack("<B", len(source.LAYOUT))
    for k, v in source.LAYOUT.items():
        out += text(k) + struct.pack("<f", v)
    names = sorted(o.name for o in bpy.data.objects if o.type == "MESH")
    out += struct.pack("<B", len(names))
    for n in names:
        out += text(n) + mesh(bpy.data.objects[n], getattr(source, "skin_place", None))
    read = lambda n: Image.open(os.path.join(folder, f"{model}-{n}.png")).convert("RGBA")
    out += texture(read("colour"), 1)
    out += texture(read("metal").resize((1024, 1024), Image.BOX), 3)
    out += relief(read("relief").resize((1024, 1024), Image.BOX))
    write(target, out)


if __name__ == "__main__":
    main(*sys.argv[1:4])
