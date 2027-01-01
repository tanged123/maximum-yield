"""Writes the file that the plugin reads (LooksFile.cs)."""
import gzip
import struct

import etcpak
import numpy as np
from PIL import Image

# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
if 0xF800 not in struct.unpack("<HH", etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)[:4]):
    raise ImportError("this version of etcpak swaps red and blue")


def text(s):
    data = s.encode()
    assert len(data) < 128
    return bytes([len(data)]) + data


def picture(channels, opaque, linear):
    """channels: height x width x 4, 0 to 1, bottom row first as Unity wants it. Block-compressed with every smaller size."""
    image = Image.fromarray((np.clip(channels, 0, 1) * 255 + .5).astype("u1"), "RGBA")
    compress = etcpak.compress_bc1 if opaque else etcpak.compress_bc3
    size, data = image.size, b""
    while True:
        a = np.asarray(image)
        a = np.pad(a, ((0, max(0, 4 - a.shape[0])), (0, max(0, 4 - a.shape[1])), (0, 0)), "edge")
        data += compress(np.ascontiguousarray(a).tobytes(), a.shape[1], a.shape[0])
        if image.size == (1, 1): return struct.pack("<??HHI", opaque, linear, *size, len(data)) + data
        image = image.resize((max(1, image.width // 2), max(1, image.height // 2)), Image.BOX)


def colour(rgb): return picture(np.dstack([rgb, np.ones(rgb.shape[:2])]), True, False)


def mask(channels): return picture(channels, False, True)


def relief(normals):
    """The game reads a slope to the side from alpha times red, and one upwards from green."""
    one = np.ones(normals.shape[:2])
    return picture(np.dstack([one, normals[..., 1], one, normals[..., 0]]), False, True)


def model(name, old_points, old_size, corners, submeshes, sheet=-1):
    """corners: n x 8 (position, normal, place on the sheet), in the old mesh's own units."""
    assert len(corners) < 65536, name
    parts = [text(name), struct.pack("<i3fbH", old_points, *old_size, sheet, len(corners))]
    parts += [corners[:, columns].astype("<f4").tobytes() for columns in (slice(0, 3), slice(3, 6), slice(6, 8))]
    parts.append(bytes([len(submeshes)]))
    for triangles in submeshes: parts += [struct.pack("<i", triangles.size), triangles.astype("<u2").tobytes()]
    return b"".join(parts)


def write(path, name, pictures, sheets, models):
    """sheets: for each the numbers of its colour, mask and relief among the pictures, and for paint that takes the aircraft's colour a fourth."""
    tinted = {len(sheet) for sheet in sheets} == {4}
    assert tinted or all(len(sheet) == 3 for sheet in sheets), "either all sheets have a fourth picture or none"
    data = [b"LOOK2" if tinted else b"LOOK1", text(name), bytes([len(pictures)]), *pictures, bytes([len(sheets)]), *map(bytes, sheets), struct.pack("<H", len(models)), *models]
    with open(path, "wb") as file, gzip.GzipFile("", "wb", 6, file, 0) as packed: packed.write(b"".join(data))
