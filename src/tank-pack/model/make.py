"""Makes one vehicle: shape, sheet, shade and paint. python make.py abrams <folder> [size of the sheet]"""

import hashlib
import importlib
import os
import pickle
import sys

import bpy  # noqa: F401  has to come before mathutils
import numpy as np
from PIL import Image

import bake
import kit
import paint
import sheet

PIVOT = 1.36  # height of the vehicle's own zero over the ground, as in the game's tanks; a unit may have its own


def soup(pieces, picks, W=None):
    """loose triangles of some faces: (piece, face, places on the sheet or None)"""
    V, T, U = [], [], []
    for pi, fi, uv in picks:
        P = pieces[pi].v[pieces[pi].f[fi]]
        T += sheet.fan(P, len(V))
        V += list(P)
        if uv is not None:
            U += [(a / W, 1 - b / W) for a, b in uv]
    return np.array(V).reshape(-1, 3), np.array(T, int).reshape(-1, 3), np.array(U)


def _belts(belt, side):
    """the belts of one side as one skin; a vehicle may have several"""
    all_ = [kit.belt(belt["path"], x * side, belt["half"]) for x in np.atleast_1d(belt["x"])]
    out = {k: np.concatenate([b[k] for b in all_]) for k in ("v", "n", "uv")}
    return dict(out, t=np.concatenate([b["t"] + len(b["v"]) * i for i, b in enumerate(all_)]))


def make(name, out, W=2048):
    """name: the module, or module:side for a vehicle in the other side's paint"""
    name, _, other = name.partition(":")
    unit = importlib.import_module(name)
    name += "_" + other if other else ""
    parts, belt = unit.parts()
    pieces, owner = [], []
    for part, ps in parts.items():
        pieces += ps
        owner += [part] * len(ps)
    body = [i for i, o in enumerate(owner) if o == "chassis"]
    top = [i for i, o in enumerate(owner) if o != "chassis"]
    ok = (sheet.seen([pieces[i] for i in body]) if body else []) + sheet.seen([pieces[i] for i in top])
    C, place = sheet.charts(pieces, ok)
    ppm = sheet.pack(C, W)
    belts = [_belts(belt, s) for s in (-1, 1)] if belt else []
    pivot = getattr(unit, "PIVOT", PIVOT)

    groups = []
    for mine in filter(None, (body, top)):
        own = {(p, f): sheet.put(c, uv) for c in C for p, f, uv in c.own if p in mine}
        V, T, U = soup(pieces, [(p, f, uv) for (p, f), uv in own.items()], W)
        rest = [(p, f, None) for p in range(len(pieces)) if p in mine or mine is top for f in range(len(pieces[p].f)) if (p, f) not in own]
        V2, T2, _ = soup(pieces, rest)
        if mine is body:
            for b in belts:
                T2 = np.vstack([T2, b["t"] + len(V2)])
                V2 = np.vstack([V2, b["v"]])
        groups.append((V, T, U, V2, T2))
    os.makedirs(out, exist_ok=True)
    key = hashlib.sha1(b"".join(np.asarray(a).tobytes() for g in groups for a in g)).hexdigest()[:12]
    kept = f"{out}/{name}_shade_{key}.npy"  # the slow step, only done again when the shape changes
    if os.path.exists(kept):
        shade = np.load(kept)
    else:
        shade = bake.shade(groups)
        np.save(kept, shade)

    spots = sheet.Spots(pieces, C, W)
    k = shade.shape[0] / spots.S
    from scipy.ndimage import map_coordinates

    ao = map_coordinates(shade, [(spots.rows + 0.5) * k - 0.5, (spots.cols + 0.5) * k - 0.5], order=1, mode="nearest").astype("f4")
    p = paint.Paint(spots, ao, other or unit.SIDE, pieces)
    unit.look(p)
    colour, normal, metal, dark = p.pictures()

    b8 = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype("u1")
    full = np.full(dark.shape, 255, "u1")
    save = lambda a, what: Image.fromarray(a).save(f"{out}/{name}_{what}.png", compress_level=1)
    save(b8(colour), "BaseMap")
    x, y = b8(normal[..., 0] * 0.5 + 0.5), b8(normal[..., 1] * 0.5 + 0.5)
    save(np.dstack([full, y, y, x]), "BumpMap")
    m = b8(metal)
    save(np.dstack([m[..., 0], m[..., 0] * 0, m[..., 0] * 0, m[..., 1]]), "MetallicGlossMap")
    save(np.dstack([b8(dark)] * 3), "OcclusionMap")
    meshes = {part: sheet.mesh(pieces, [i for i, o in enumerate(owner) if o == part], place, W, np.array([0, pivot, 0])) for part in parts}
    for s, b in zip(("left", "right"), belts):
        meshes["belt " + s] = dict(b, v=b["v"] - [0, pivot, 0])
    pickle.dump(meshes, open(f"{out}/{name}.pkl", "wb"))
    print(f"{name}: {ppm:.0f} pixels a metre,", {k: len(m["t"]) for k, m in meshes.items()})


if __name__ == "__main__":
    make(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 2048)
