"""Writes textures the way the graphics card reads them, for PartModel.ReadTexture."""
import gzip
import struct

import etcpak
import numpy as np
from PIL import Image

# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
_red = etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)
if 0xF800 not in struct.unpack("<HH", _red[:4]):
    raise ImportError("this version of etcpak swaps red and blue")


def texture(image, kind):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    size, data = image.width, b""
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    w = size
    while w >= 1:
        small = np.asarray(image.resize((w, w), Image.BOX) if w != size else image)
        if w < 4:
            small = np.tile(small[:1, :1], (4, 4, 1))
        raw = np.ascontiguousarray(small).tobytes()
        s = max(w, 4)
        data += etcpak.compress_bc1(raw, s, s) if kind == 1 else etcpak.compress_bc3(raw, s, s)
        w //= 2
    return struct.pack("<BHI", kind, size, len(data)) + data


def relief(image):
    """A normal map with its x in the alpha and its y in the green, which keeps the most detail."""
    r = np.asarray(image.convert("RGBA"))
    full = np.full_like(r[..., 0], 255)
    return texture(Image.fromarray(np.dstack([full, r[..., 1], full, r[..., 0]]), "RGBA"), 3)


def write(target, data):
    packed = gzip.compress(data, 9, mtime=0)
    with open(target, "wb") as f:
        f.write(packed)
    print("bytes", len(data), "packed", len(packed))
