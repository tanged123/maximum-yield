#!/usr/bin/env python3
"""Makes a lighter version of one model from a Blueprinter pack, for LighterModels.cs.

  simplify.py <LZ4 pack from BepInEx/Blueprinter_Cache> <model name> <allowed error> <output folder>

The error is a share of the model's size; 0.0005 moves the surface by less than 1 mm on a 1.8 m missile. The result
keeps a part of the model's own points, so its textures fit as before. Look at both versions before using one: thin
or perforated parts break first. Needs: pip install UnityPy numpy meshoptimizer
"""
import gzip, os, struct, sys
import meshoptimizer, numpy as np, UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

pack, name, error, out = sys.argv[1], sys.argv[2], float(sys.argv[3]), sys.argv[4]
found = [m for m in (o.read() for o in UnityPy.load(pack).objects if o.type.name == "Mesh") if m.m_Name == name]
if len(found) != 1:
    sys.exit(f"{len(found)} models are called {name}")
mesh = MeshHandler(found[0])
mesh.process()
if len(found[0].m_SubMeshes) != 1 or found[0].m_BoneNameHashes:
    sys.exit("only models with one material and no bones")

def channel(values, width):
    return np.ascontiguousarray(np.array(values, np.float32).reshape(len(points), -1)[:, :width])

points = np.array(mesh.m_Vertices, np.float32).reshape(-1, 3)
corners = np.array([t for part in mesh.get_triangles() for t in part], np.uint32).reshape(-1)
kept = np.zeros_like(corners)
count = meshoptimizer.simplify(kept, corners, points, target_index_count=3, target_error=error)
used, kept = np.unique(kept[:count], return_inverse=True)

key = name.encode()
assert len(key) < 128
data = struct.pack("<iB", 1, len(key)) + key + struct.pack("<ii", len(points), len(used))
for values in (points, channel(mesh.m_Normals, 3), channel(mesh.m_Tangents, 4), channel(mesh.m_UV0, 2)):
    data += values[used].astype("<f4").tobytes()
data += struct.pack("<i", count) + kept.astype("<i4").tobytes()
path = os.path.join(out, name + ".model")
with open(path, "wb") as file:
    file.write(gzip.compress(data, 9, mtime=0))
print(f"{path}: {count // 3} triangles instead of {len(corners) // 3}, {len(used)} points instead of {len(points)}")
