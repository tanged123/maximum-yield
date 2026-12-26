"""Builds a model's parts and their distant versions. Run with a Python that has bpy:

    python build.py <gear, engine or fittings> <work folder>

Writes <model>.blend there, which bake.py and export.py read.
"""
import importlib
import json
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from shapes import join


def reduced(source, name, share):
    o = bpy.data.objects.new(name, source.data.copy())
    bpy.context.collection.objects.link(o)
    d = o.modifiers.new("fewer", "DECIMATE")
    d.ratio = share
    return join(name, [o])


def main(model, out):
    source = importlib.import_module(model)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    source.materials()
    total = {}
    for name, (make, far) in source.parts().items():
        if far == "detail":
            made = [join(f"{name}.{d}", *make(d)) for d in range(3)]
        else:
            made = [join(f"{name}.0", *make())]
            if far:
                made.append(reduced(made[0], f"{name}.1", far))
        for o in made:
            o.data.calc_loop_triangles()
            total[o.name] = len(o.data.loop_triangles)
    print(json.dumps(total))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, model + ".blend"), compress=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
