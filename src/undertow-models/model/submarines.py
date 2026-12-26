"""python submarines.py <Undertow's plugin folder> <output folder> [name [size]]: writes a .utrefit (shapes), a .bin (paint)
and a .glb (the pieces it breaks into) for each submarine.

Like aircraft.py, it keeps every part, pivot and name that the mod looks for."""
import os
import struct
import sys

import numpy as np
from PIL import Image

import airframe
import atlas
import boat_paint
import pack
import refit
import wreck
from aircraft import entry, places
from boat import HIDDEN
from boats import BOATS


def speck(e, material):
    """A part that is painted now. The mod still wants to find it, so it keeps a triangle too small to see."""
    tiny = np.array([[0, 0, 0], [1e-3, 0, 0], [0, 1e-3, 0]])
    return dict(part=e["part"], lod=e["lod"], pivot=e["pivot"], v=tiny, n=np.tile([0., 0, 1], (3, 1)), uv=np.zeros((3, 2)), tris=[(material, np.array([[0, 1, 2]]))])


def shape_of_points(name, points):
    """Points for the plugin, in this order, in the form of a shape that isn't drawn."""
    points = np.asarray(points, "<f4")
    return pack.text(name) + struct.pack("<HB", len(points), 0) + points.tobytes() + bytes(3 * len(points)) + bytes(8 * len(points))


def badge_places(boat):
    """Boats.cs moves the badge's parts to these points, in this order. The badge is a flat square through them, so they stand
    clear of the sail where it bulges."""
    points = np.array([boat.badge_pivot(f"Badge_{side}{end}") for side in ("Port", "Stbd") for end in ("", "_Right", "_Up")])
    middle, right, up = points[3:]
    a, b = np.meshgrid(np.linspace(-1, 1, 21), np.linspace(-1, 1, 21))
    square = middle + a.reshape(-1, 1) * (right - middle) + b.reshape(-1, 1) * (up - middle)
    bulge = max(boat.sail.half_width(y, z) - x for x, y, z in square)
    points[:, 0] += np.sign(points[:, 0]) * (bulge + .008)
    print(boat.NAME, "badge stands", round(float(bulge) + .008, 3), "m off the sail")
    return shape_of_points("Badge Places", points)


def lids(old, new, hull):
    """How the lids of the torpedo tubes open on the round bow. They sink below the skin and slide aft under it. The mod's own way
    fits its flat bow, and would push them out through ours. Boats.cs reads three offsets for each lid: down, along, and from the
    old to the new middle of the opening."""
    out = []
    for e in old["entries"]:
        if e["lod"] or "Hatch_Tube" not in e["part"]:
            continue
        mine = [p for p in new if p.part == e["part"]]
        corners = np.concatenate([p.corners for p in mine]).reshape(-1, 3)
        up = np.concatenate([p.normals[p.materials == "Skin"] for p in mine]).reshape(-1, 3).sum(0)
        up /= np.linalg.norm(up)
        aft = np.array([0, 0, -1.]) + up[2] * up
        aft /= np.linalg.norm(aft)
        along = aft * (np.ptp(corners @ aft) + .1)
        for deep in np.arange(.05, 1., .025):
            path = np.concatenate([corners - up * deep + along * part for part in np.linspace(0, 1, 6)])
            r, a, _ = hull.polar(path)
            if (r < hull.at(hull.new, path[:, 2], a) - .03).all():
                break
        else:
            raise ValueError(f"{e['part']} finds no room under the skin")
        middle = lambda p: (p.min(0) + p.max(0)) / 2
        out.append(shape_of_points("Lid " + e["part"], [-up * deep, along, middle(corners) - middle(e["v"] + e["pivot"])]))
        print(e["part"], "sinks", round(float(deep), 3), "m")
    return out


def build(boat, folder, size=4096):
    old = refit.read(os.path.join(folder, "models", boat.NAME + ".utrefit"))
    parts = {e["part"]: airframe.loose(e) for e in old["entries"] if e["lod"] == 0}
    levels = [boat.geometry(parts, level) for level in range(3)]
    pieces, bodies = levels[0]
    prefix = boat.NAME + "_"
    painted = ["Skin"]
    atlas.shadows([p for p in pieces if p.part not in HIDDEN], lambda part: not part.startswith("Propeller"), rays=24)
    canvas = boat_paint.paint(boat, pieces, bodies, painted, size)
    canvas.painted, canvas.bodies = painted, bodies
    entries = []
    for level, (pieces, _) in enumerate(levels):
        uv = places(pieces, canvas, ())
        for e in old["entries"]:
            if e["lod"] != level:
                continue
            mine = [p for p in pieces if p.part == e["part"] and len(p.corners)]
            if e["part"].endswith(("_Up", "_Right")):                # they only tell where the badge is
                entries.append(e)
            elif mine:
                entries.append(entry(e["part"], level, e["pivot"], mine, uv, prefix))
            else:
                entries.append(speck(e, prefix + "Upper"))
    palette = dict(old["palette"])
    palette[prefix + "Skin"] = palette[prefix + "Upper"]
    broken = wreck.Wreck(boat, bodies["hull"], levels[0][0], levels[1][0], lambda pieces: places(pieces, canvas, ()))
    return dict(old, palette=palette, entries=entries), canvas, broken, [badge_places(boat)] + lids(old, levels[0][0], bodies["hull"])


def main(folder, target, only="", size=4096):
    os.makedirs(target, exist_ok=True)
    for boat in BOATS:
        if only not in ("", boat.NAME):
            continue
        data, canvas, broken, points = build(boat, folder, size)
        refit.write(os.path.join(target, boat.NAME + ".utrefit"), data)
        file = boat.NAME + "_BattleDamage_v058.glb"
        print(wreck.build(boat, os.path.join(folder, "models", file), os.path.join(target, file), broken))
        colour, mask, relief = canvas.finish(1.)
        half = lambda im: im.resize((im.width // 2, im.height // 2), Image.BOX)
        memory = pack.write(os.path.join(target, boat.NAME + ".bin"), points,
                            [pack.texture("colour", colour, pack.COLOUR), pack.texture("mask", half(mask), pack.MASK), pack.texture("relief", half(relief), pack.RELIEF)])
        count = [sum(len(t) for e in data["entries"] if e["lod"] == level for _, t in e["tris"]) for level in range(3)]
        print(boat.NAME, "triangles", count, "scale", round(canvas.scale), "pixels a metre, paint", memory // 1000000, "MB in memory", flush=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], *sys.argv[3:4], *map(int, sys.argv[4:]))
