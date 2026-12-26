"""python aircraft.py <Undertow's plugin folder> <output folder> [size [name]]: writes a .utrefit (shapes) and a .bin (paint, windows) for each aircraft.

It starts from Undertow's own file and keeps every part, pivot and material name that the mod checks."""
import os
import sys

import numpy as np
from PIL import Image

import airframe
import angler_paint
import atlas
import pack
import refit
import skua_paint
import windows
from angler import Angler
from skua import Skua

AIRCRAFT = ((Angler(), angler_paint), (Skua(), skua_paint))


def painted_names(palette):
    return [name.split("_")[1] for name, v in palette.items() if v[6] & 16]


def places(pieces, canvas, sheets):
    """The place on the sheet of every corner, also for coarser copies of the pieces that were painted."""
    done = {}
    for c in canvas.charts:
        done.setdefault(c.piece.key, []).append(c)
    out = {}
    for piece in pieces:
        uv = np.zeros((len(piece.corners), 3, 2))
        known = done.get(piece.key, [])
        if known:
            for new in atlas.charts([piece], canvas.bodies, canvas.painted, sheets):
                like = [c for c in known if c.side == new.side] or [max(known, key=lambda c: c.size.prod())]
                spots = [new.raw @ c.rotation - c.low for c in like]
                away = [np.linalg.norm(p.mean(1) - np.clip(p.mean(1), 0, c.size), axis=1) for p, c in zip(spots, like)]
                nearest = np.argmin(away, axis=0)
                for i in np.unique(nearest):
                    old, mine = like[i], nearest == i
                    flat = np.clip(spots[i][mine], 0, old.size)
                    pixels = (flat[:, :, ::-1] if old.turned else flat) * canvas.scale * old.density + old.corner
                    uv[new.rows[mine]] = np.stack([pixels[:, :, 0], canvas.size - pixels[:, :, 1]], 2) / canvas.size
        out[id(piece)] = uv
    return out


def join(corners, normals, uv):
    """Loose corners to an indexed mesh."""
    p, n, u = corners.reshape(-1, 3), normals.reshape(-1, 3), uv.reshape(-1, 2)
    key = np.concatenate([np.round(p * 2e4), np.round(n * 200), np.round(u * 65536)], 1).astype(np.int64)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return p[first], n[first], u[first], back.reshape(-1, 3)


def entry(part, lod, pivot, pieces, uv, prefix, mirror=False):
    corners = np.concatenate([p.corners for p in pieces])
    normals = np.concatenate([p.normals for p in pieces])
    spots = np.concatenate([uv[id(p)] for p in pieces])
    names = np.concatenate([p.materials for p in pieces])
    if mirror:
        turn = np.array([-1., 1, 1])
        corners, normals, spots = (corners * turn)[:, ::-1], (normals * turn)[:, ::-1], spots[:, ::-1]
        names = np.where(names == "NavRed", "NavGreen", names)
    size = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1)
    good = size > 1e-8
    v, n, u, t = join(corners[good] - np.array(pivot), normals[good], spots[good])
    names = names[good]
    whole = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])
    return dict(part=part, lod=lod, pivot=pivot, v=v, n=n, uv=u, tris=[(prefix + m, t[whole & (names == m)]) for m in sorted(set(names[whole]))])


def build(plane, paint, folder, size=4096):
    """The new refit file's contents, the canvas with the paint, and the windows' shapes."""
    old = refit.read(os.path.join(folder, "models", plane.NAME + ".utrefit"))
    glass = windows.read(folder, "UT_" + plane.NAME)
    full = [e for e in old["entries"] if e["lod"] == 0]
    parts = {e["part"]: airframe.loose(e) for e in full}
    parts["Canopy"] = glass["UT_Canopy"]
    levels = [plane.geometry(parts, level) for level in range(3)]
    pieces, bodies = levels[0]
    atlas.shadows(pieces, lambda part: not part.startswith(plane.MOVES))
    painted = painted_names(old["palette"])
    canvas = paint.paint([p for p in pieces if p.part != "Canopy"], bodies, painted, size, plane.SHEETS)
    canvas.painted, canvas.bodies = painted, bodies
    entries = []
    for level, (pieces, _) in enumerate(levels):
        uv = places(pieces, canvas, plane.SHEETS)
        for e in old["entries"]:
            part = e["part"]
            if e["lod"] != level:
                continue
            if part.startswith(("Badge", "Interior")):              # Undertow hides badges itself once there is paint
                entries.append(e)
                continue
            left = part[:-1] + "L"
            mirror = part.endswith("_R") and part.startswith(plane.SHARED)
            mine = [p for p in pieces if p.part == (left if mirror else part)]
            if part == "Fuselage" and level == 2:                    # far away the door is no part of its own, and leaves no hole
                mine += [p for p in pieces if p.part in ("CabinDoor", "CrewDoor")]
            entries.append(entry(part, level, e["pivot"], mine, uv, plane.NAME + "_", mirror))
    shapes = [windows.shape("UT_Canopy", [p for p in levels[0][0] if p.part == "Canopy"], ("EXT", "Upper", "Lower"))]
    for level in (1, 2):
        shapes.append(windows.shape(f"UT_Canopy_LOD{level}", [p for p in levels[level][0] if p.part == "Canopy"], None))
    return dict(old, entries=entries), canvas, shapes


def main(folder, target, size=4096, only=""):
    os.makedirs(target, exist_ok=True)
    for plane, paint in AIRCRAFT:
        if only not in ("", plane.NAME):
            continue
        data, canvas, shapes = build(plane, paint, folder, size)
        refit.write(os.path.join(target, plane.NAME + ".utrefit"), data)
        colour, mask, relief = canvas.finish(1.)
        half = lambda im: im.resize((im.width // 2, im.height // 2), Image.BOX)
        memory = pack.write(os.path.join(target, plane.NAME + ".bin"), shapes,
                            [pack.texture("colour", colour, pack.COLOUR), pack.texture("mask", half(mask), pack.MASK), pack.texture("relief", relief, pack.RELIEF)])
        count = [sum(len(t) for e in data["entries"] if e["lod"] == level for _, t in e["tris"]) for level in range(3)]
        print(plane.NAME, "triangles", count, "scale", round(canvas.scale), "pixels a metre, paint", memory // 1000000, "MB in memory")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], *map(int, sys.argv[3:4]), *sys.argv[4:])
