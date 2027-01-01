"""Reads what paint.py and shapes.py need from the mod: python3 -I extract.py <the mod's .nobp file> <work folder>

Writes its pictures, and map.npz: for every point of the 4096 x 4096 sheet the spot on the aircraft it covers, which way that faces,
and the part."""
import sys
from pathlib import Path

HERE = Path(__file__).parent
sys.path[:0] = [str(HERE.parents[1] / "models" / "model")]

import numba as nb
import numpy as np
import UnityPy

import bundle

S = 4096


@nb.njit
def cover(points, normals, places, number, at, facing, part):
    """Draws triangles onto the sheet. Points just outside a triangle count as its edge until another covers them."""
    for i in range(len(points)):
        x, y = places[i, :, 0] * S - .5, (1 - places[i, :, 1]) * S - .5
        area = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(area) < 1e-9: continue
        for r in range(max(0, int(np.floor(y.min() - .5))), min(S, int(np.ceil(y.max() + .5)) + 1)):
            for c in range(max(0, int(np.floor(x.min() - .5))), min(S, int(np.ceil(x.max() + .5)) + 1)):
                v = ((c - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (r - y[0])) / area
                w = ((x[1] - x[0]) * (r - y[0]) - (c - x[0]) * (y[1] - y[0])) / area
                u = 1 - v - w
                inside = u >= 0 and v >= 0 and w >= 0
                if not inside:
                    off = -min(u, v, w) * np.sqrt(abs(area))
                    if off > 1. or part[r, c] != 0: continue
                for k in range(3):
                    at[r, c, k] = u * points[i, 0, k] + v * points[i, 1, k] + w * points[i, 2, k]
                    facing[r, c, k] = u * normals[i, 0, k] + v * normals[i, 1, k] + w * normals[i, 2, k]
                part[r, c] = number if inside else -number


def main(source, work):
    work = Path(work)
    work.mkdir(exist_ok=True)
    for o in UnityPy.load(source).objects:
        if o.type.name != "Texture2D": continue
        picture = o.read()
        if picture.m_Width > 8 and picture.m_Name.startswith(("varun_livery_", "varun_skin")): picture.image.save(work / (picture.m_Name + ".png"), compress_level=1)
    at, facing, part, names = np.zeros((S, S, 3), "f4"), np.zeros((S, S, 3), "f4"), np.zeros((S, S), "i2"), [""]
    for p in bundle.parts(source, lambda name: name == "baanish_varun"):
        name = p.path.split("/")[-1]
        # the painted skin is the first material of every part that has it
        if "lod1" in name.lower() or name.startswith(PLAIN): continue
        names.append(name)
        t = p.submeshes[0]
        world, normal = p.points @ p.place[:3, :3].T + p.place[:3, 3], p.normals @ np.linalg.inv(p.place[:3, :3])
        cover(world[t], normal[t], p.paint[t], len(names) - 1, at, facing, part)
    facing /= np.maximum(np.linalg.norm(facing, axis=2, keepdims=True), 1e-6)
    np.savez(work / "map.npz", pos=at, nor=facing.astype("f2"), part=part, names=np.array(names))
    print(f"{(part != 0).mean():.0%} of the sheet is used, by {len(names) - 1} parts")


# parts without painted skin
PLAIN = ("gear_", "wheel_", "varun_Airbrake_", "varun_Strip_", "varun_PodHead_", "varun_Petals_", "varun_Release", "cockpit_interior", "warningLights", "targetScreen", "canopyGlass_", "windscreen_", "joystick", "throttle")

if __name__ == "__main__": main(*sys.argv[1:3])
