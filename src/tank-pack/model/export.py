"""Packs made vehicles for the plugin. python export.py <folder of make.py> <output folder> [names]

A .tank file is gzip over: "TANK1", the pivots, the points shots leave from (seen from the gun's pivot), the shapes (each
around its own pivot), the far shapes, the solid shapes for hits, and four block-compressed pictures. TankFile.cs reads it. Every length is in metres, with the vehicle's own zero as in the game.
"""

import gzip
import importlib
import pickle
import struct
import sys
from pathlib import Path

import bpy
import etcpak
import numpy as np
from PIL import Image
from scipy.spatial import ConvexHull

import make
from kit import rot

NAMES = ["abrams", "leopard", "t90m", "t72b3", "tos1a", "pereh", "brahmos", "shahed", "escort", "hive", "railgun", "behemoth", "tankette", "tankette_primeva", "command", "command_msv", "drone_truck", "linebreaker_spg", "linebreaker_ew", "kolos"]  # fmt: skip
PEAK = 0.15  # metres the hull's shape for hits reaches over the vehicle's own zero, at least
FAR = dict(chassis=420, turret=190, gun=90, barrel=24)  # triangles of the far shapes; other parts are left out from afar

# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
if 0xF800 not in struct.unpack("<HH", etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)[:4]):
    raise ImportError("this version of etcpak swaps red and blue")


def module(name):
    """the vehicle's script; its other paint has the same one"""
    return importlib.import_module(name if (Path(__file__).parent / f"{name}.py").exists() else name.rpartition("_")[0])


def shots(name, meshes, gun):
    """where shots leave, from the gun's pivot and with the gun level: the muzzles, or the front of every tube"""
    unit = module(name)
    if hasattr(unit, "SHOTS"):
        return unit.SHOTS
    if name == "tos1a":
        y, z = unit.TRUNNION
        return [(x, y1 - y, unit.Z1 + 0.1 - z) for x, y1 in unit.TUBES]
    if name == "pereh":
        return [(x, y, unit.BOX[1] + 0.05) for x, y in unit.CELLS]
    if name == "hive":
        return [(unit.POD * s + x, y, unit.F + 0.05) for x, y in unit.HEX for s in (-1, 1)]
    if name == "brahmos":
        y, z = unit.HINGE
        return [(unit.X * s, unit.Y - y, unit.FRONT - z) for s in (-1, 1)]
    if name == "shahed":
        y, z = unit.HINGE
        return [(0, unit.Y0 + 0.295 + unit.STEP * i - y, unit.Z1 - z) for i in reversed(range(unit.TIERS))]
    if name.startswith("tankette"):
        y, z = unit.TRUNNION
        return [(0, 0, unit.MUZZLE - z)] + [(0.36, -0.08 + 0.17 * j, 0.60 - z) for j in (1, 0)]
    front = meshes.get("barrel", meshes["gun"])["v"][:, 2].max() - gun[2]
    return [(unit.GAP * s, 0, front) for s in (-1, 1)] if name == "behemoth" else [(0, 0, front)]


def level(name, meshes, gun):
    """Some launchers are drawn as they stand at rest. The game tilts them itself, so here they lie flat."""
    unit = module(name)
    tilt = getattr(unit, "TILT", getattr(unit, "REST", 0))
    if tilt:
        back = rot("x", tilt)
        m = meshes["gun"]
        meshes["gun"] = dict(m, v=(m["v"] - gun) @ back.T + gun, n=m["n"] @ back.T)


def solid(mesh, over=None):
    """A plain closed shape round a part, for hits. Guns and aerials have little surface and are left out.
    over: a point that has to lie inside; if it doesn't, the shape gets a small peak there."""
    a, b, c = (mesh["v"][mesh["t"][:, i]] for i in range(3))
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1)
    middle = (a + b + c) / 3
    lo, hi = np.zeros(3), np.zeros(3)
    for k in range(3):
        order = np.argsort(middle[:, k])
        share = np.cumsum(area[order]) / area.sum()
        lo[k], hi[k] = middle[order[np.searchsorted(share, 0.015)], k], middle[order[np.searchsorted(share, 0.985)], k]
    P = np.clip(np.concatenate([a, b, c]), lo - 0.05, hi + 0.05)
    # the outermost points in 60 directions keep it under the 255 faces the game's physics allows
    i = np.arange(60) + 0.5
    up, turn = 1 - 2 * i / 60, np.pi * (1 + 5**0.5) * i
    side = np.sqrt(1 - up**2)
    P = np.unique(P[np.argmax(P @ np.array([side * np.cos(turn), up, side * np.sin(turn)]), axis=0)], axis=0)
    h = ConvexHull(P)
    if over is not None and (h.equations[:, :3] @ over + h.equations[:, 3]).max() > 0:
        P = np.vstack([P, over])
        P = P[ConvexHull(P).vertices]
        h = ConvexHull(P)
    t = h.simplices.copy()
    n = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]])
    inward = (n * h.equations[:, :3]).sum(1) < 0
    t[inward] = t[inward][:, ::-1]
    n = P - P.mean(0)
    return dict(v=P, n=n / np.linalg.norm(n, axis=1, keepdims=True), uv=np.zeros((len(P), 2)), t=t)


def solids(name, meshes, where):
    """The shapes for hits. A large vehicle has several on its hull, or shots would hit the air between its parts."""
    # The game looks for the ground straight down from the vehicle's own zero. Only a line that starts inside the hull's
    # shape passes it. One that starts above it finds the hull, and the springs then lift the vehicle into the sky.
    inside = dict(chassis=np.array([0, PEAK, 0]))
    unit, out = module(name), {}
    for n in getattr(unit, "SOLID", ("chassis", "turret", "gun")):
        if n in meshes:
            out[n] = meshes[n], where[n]
    for n, test in getattr(unit, "BLOCKS", {}).items():
        m = meshes["chassis"]
        keep = test(m["v"][m["t"]].mean(1) + [0, unit.PIVOT, 0])
        out[n] = dict(m, t=m["t"][keep]), where["chassis"]
    return [shape(n, solid(m, inside.get(n)), p) for n, (m, p) in out.items()]


def pivots(name):
    """where each part turns, over the vehicle's own zero"""
    unit = module(name)
    zero = getattr(unit, "PIVOT", make.PIVOT)
    at = lambda x, y, z: np.array([x, y - zero, z], float)
    if hasattr(unit, "TURNS"):  # a vehicle with other parts than a tank's names them itself, over the ground
        return dict(chassis=np.zeros(3), **{part: at(*p) for part, p in unit.TURNS.items()})
    ring = getattr(unit, "RING", (0.0, 0.0))
    if name in ("t90m", "t72b3", "tos1a"):
        import t72

        ring, deck = t72.RING, t72.DECK
    elif name in ("escort", "hive"):
        import vanguard

        ring, deck = vanguard.RING, vanguard.DECK
    else:
        deck = getattr(unit, "DECK", zero)
    out = dict(chassis=np.zeros(3), turret=at(ring[0], deck, ring[1]))
    y, z = next(getattr(unit, k) for k in ("TRUNNION", "HINGE", "HEAD") if hasattr(unit, k))
    out["gun"] = out["barrel"] = at(ring[0], y, z)
    if "mg" in getattr(unit, "WHERE", {}):
        x, y, z = unit.WHERE["mg"]
        out["mg"], out["mggun"] = at(x, y, z), at(x, y + 0.33, z)
    return out


def simpler(mesh, most):
    """the same shape with fewer triangles, still on the same sheet"""
    if len(mesh["t"]) <= most:
        return mesh
    me = bpy.data.meshes.new("far")
    # Equal corners are joined first, or the shape falls apart along every edge.
    v, back = np.unique(np.round(mesh["v"], 4), axis=0, return_inverse=True)
    t = back.reshape(-1)[mesh["t"]]
    keep = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])
    t, corner = t[keep], mesh["t"][keep]
    me.from_pydata(v.tolist(), [], t.tolist())
    uv = me.uv_layers.new(name="u")
    uv.data.foreach_set("uv", mesh["uv"][corner.reshape(-1)].astype("f4").ravel())
    o = bpy.data.objects.new("far", me)
    bpy.context.collection.objects.link(o)
    m = o.modifiers.new("d", "DECIMATE")
    m.ratio = most / len(t)
    done = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    done.calc_loop_triangles()
    P = np.array([p.co[:] for p in done.vertices])
    U = np.array([u.uv[:] for u in done.uv_layers[0].data])
    V, UV = [], []
    for tri in done.loop_triangles:
        V += [P[i] for i in tri.vertices]
        UV += [U[i] for i in tri.loops]
    V, UV = np.array(V), np.array(UV)
    n = np.cross(V[1::3] - V[::3], V[2::3] - V[::3])
    # The kit's triangles are wound for Unity; the direction is taken from the near shape so it can't flip.
    a = mesh["v"][mesh["t"]]
    sign = np.sign((np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]) * mesh["n"][mesh["t"][:, 0]]).sum())
    n = np.repeat(sign * n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), 3, axis=0)
    bpy.data.objects.remove(o)
    return dict(v=V, n=n, uv=UV, t=np.arange(len(V)).reshape(-1, 3))


def text(s):
    return bytes([len(s)]) + s.encode()


def shape(name, mesh, pivot):
    assert len(mesh["v"]) < 65536
    floats = b"".join(np.asarray(a, "<f4").tobytes() for a in (mesh["v"] - pivot, mesh["n"], mesh["uv"]))
    t = np.asarray(mesh["t"])
    return text(name) + struct.pack("<H", len(mesh["v"])) + floats + struct.pack("<I", t.size) + t.astype("<u2").tobytes()


def picture(image, opaque, width):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    image = image.convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM)
    if image.width > width:
        image = image.resize((width, width * image.height // image.width), Image.BOX)
    size, data = image.size, b""
    compress = etcpak.compress_bc1 if opaque else etcpak.compress_bc3
    while True:
        a = np.asarray(image)
        a = np.pad(a, ((0, max(0, 4 - a.shape[0])), (0, max(0, 4 - a.shape[1])), (0, 0)), "edge")
        data += compress(np.ascontiguousarray(a).tobytes(), a.shape[1], a.shape[0])
        if image.size == (1, 1):
            return struct.pack("<HHI", *size, len(data)) + data
        image = image.resize((max(1, image.width // 2), max(1, image.height // 2)), Image.BOX)


def export(name, made, out):
    meshes = pickle.load(open(f"{made}/{name}.pkl", "rb"))
    where = pivots(name)
    data = b"TANK1" + bytes([len(where)])
    for part, p in where.items():
        data += text(part) + struct.pack("<3f", *p)
    level(name, meshes, where.get("gun"))
    points = shots(name, meshes, where.get("gun"))
    data += bytes([len(points)]) + b"".join(struct.pack("<3f", *p) for p in points)
    near = [shape(n, m, where.get(n, np.zeros(3))) for n, m in meshes.items()]
    few = getattr(module(name), "FAR", FAR)
    far = [shape(n, simpler(meshes[n], few[n]), where[n]) for n in few if n in meshes]
    for group in (near, far, solids(name, meshes, where)):
        data += bytes([len(group)]) + b"".join(group)
    # The colour keeps the full sheet. The others are smooth enough for half of it, which saves two thirds of the memory.
    # The robot is so small that half of all that still draws it finer than the tanks.
    full = 1024 if name.startswith("tankette") else 2048
    for what, opaque, width in (("BaseMap", True, full), ("BumpMap", False, full // 2), ("MetallicGlossMap", False, full // 2), ("OcclusionMap", True, full // 2)):
        data += picture(Image.open(f"{made}/{name}_{what}.png"), opaque, width)
    Path(out).mkdir(parents=True, exist_ok=True)
    file = Path(out) / f"{name}.tank"
    file.write_bytes(gzip.compress(data, 9, mtime=0))
    print(f"{name}: {len(data) / 1e6:.1f} MB, packed {file.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    for n in sys.argv[3:] or NAMES:
        export(n, sys.argv[1], sys.argv[2])
