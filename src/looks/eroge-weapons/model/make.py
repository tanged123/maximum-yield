"""Makes the plugin's files, one for each weapon, with models and paint that are wholly our own (weapons.py, second_group.py):

    python3 -I make.py <ErogeWeaponPack DLL> <output folder> [weapons]

From the pack it takes only where each part sits, and it says where a new part is larger or smaller than the old one.
Takes about ten seconds a weapon. Needs numpy, Pillow, UnityPy, etcpak and bpy (Blender as a Python module).
"""

import gzip
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import etcpak
import numpy as np
import UnityPy
from PIL import Image

import bake
import original
import second_group
import weapons
from forge import sheet

ALL = {**weapons.ALL, **second_group.ALL}
WIDTH, HEIGHT = 2048, 1024
MOVING = ("wing", "tail", "flap", "rudder")  # these fold out, so they must not carry the shade of the folded place

# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
if 0xF800 not in struct.unpack("<HH", etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)[:4]):
    raise ImportError("this version of etcpak swaps red and blue")


def text(s):
    data = s.encode()
    assert len(data) < 128
    return bytes([len(data)]) + data


def shape(path, mesh):
    points, corners = len(mesh["v"]), mesh["t"][0]
    assert points < 65536
    floats = b"".join(np.asarray(mesh[k], "<f4").tobytes() for k in ("v", "n", "uv"))
    return text(path) + struct.pack("<H", points) + floats + struct.pack("<I", corners.size) + corners.astype("<u2").tobytes()


def picture(channels, opaque=False):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    image = Image.fromarray((np.clip(channels, 0, 1) * 255 + 0.5).astype("u1"), "RGBA").transpose(Image.FLIP_TOP_BOTTOM)
    compress = etcpak.compress_bc1 if opaque else etcpak.compress_bc3
    size, data = image.size, b""
    while True:
        a = np.asarray(image)
        a = np.pad(a, ((0, max(0, 4 - a.shape[0])), (0, max(0, 4 - a.shape[1])), (0, 0)), "edge")
        data += compress(np.ascontiguousarray(a).tobytes(), a.shape[1], a.shape[0])
        if image.size == (1, 1):
            return struct.pack("<HHI", *size, len(data)) + data
        image = image.resize((max(1, image.width // 2), max(1, image.height // 2)), Image.BOX)


def shade(model):
    """Baked shade, never quite black."""
    baked = np.array(bake.ao(model))
    for island in model.islands:
        x, y, w, h = island.rect
        here = slice(max(0, y - 4), y + h + 4), slice(max(0, x - 4), x + w + 4)
        baked[here] = np.maximum(baked[here], 0.62 if island.name in MOVING else 0.22)
    return baked


def make(weapon, old, folder):
    model, paint, names = ALL[weapon]()
    model.pack(WIDTH, HEIGHT)
    paths = {part: path.partition("/")[2] for part, path in names.items()}  # without the prefab's own name
    assert set(paths.values()) == set(old), f"{weapon}: other parts than in the pack"
    shapes = []
    for part, path in paths.items():
        matrix, low, high = old[path]
        mesh = model.mesh(part, matrix)
        points = mesh["v"] @ matrix[:3, :3].T + matrix[:3, 3]
        off = max(np.abs(points.min(0) - low).max(), np.abs(points.max(0) - high).max())
        assert off < 0.05, f"{weapon} {path}: {off * 100:.0f} cm off the old size"
        if off > 0.012:
            print(f"  {path}: {off * 100:.1f} cm off the old size")
        shapes.append(shape(path, mesh))
    colour, normal, gloss = sheet(model, paint, seed=sum(map(ord, weapon)))
    one = np.ones((HEIGHT, WIDTH))
    data = b"EWLK1" + bytes([len(shapes)]) + b"".join(shapes)
    data += picture(np.dstack([colour, one]), opaque=True)
    data += picture(np.dstack([gloss[..., 0], shade(model), 0 * one, gloss[..., 1]]))  # metal, shade, nothing, smoothness
    data += picture(np.dstack([one, normal[..., 1] / 2 + 0.5, one, normal[..., 0] / 2 + 0.5]))  # x in alpha keeps the most detail
    (folder / f"{weapon}.bin").write_bytes(gzip.compress(data, 9, mtime=0))
    print(f"{weapon}: {len(shapes)} parts, {round(model.ppm)} pixels a metre", flush=True)


def main():
    environment = UnityPy.load(original.bundle(sys.argv[1]))
    folder = Path(sys.argv[2])
    folder.mkdir(parents=True, exist_ok=True)
    for weapon in sys.argv[3:] or ALL:
        make(weapon, original.parts(environment, weapon), folder)


if __name__ == "__main__":
    main()
