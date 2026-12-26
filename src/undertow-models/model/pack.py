"""Writes meshes and textures in the form that ModelFile.cs reads. All points are in Unity's axes: x right, y up, z forward."""
import gzip
import struct

import etcpak
import numpy as np
from PIL import Image

COLOUR, MASK, RELIEF = 0, 1, 2


# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
_red = etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)
if 0xF800 not in struct.unpack("<HH", _red[:4]):
    raise ImportError("this version of etcpak swaps red and blue")


def text(s):
    b = s.encode()
    return struct.pack("<B", len(b)) + b


def texture(name, image, use):
    """Block-compressed with every smaller size, bottom row first as Unity wants it. A relief keeps its x in the alpha and
    its y in the green, which keeps the most detail."""
    image = image.convert("RGBA")
    if use == RELIEF:
        r = np.asarray(image)
        full = np.full_like(r[..., 0], 255)
        image = Image.fromarray(np.dstack([full, r[..., 1], full, r[..., 0]]), "RGBA")
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    w, h = image.size
    data = b""
    while True:
        s = np.asarray(image)
        s = np.pad(s, ((0, max(0, 4 - s.shape[0])), (0, max(0, 4 - s.shape[1])), (0, 0)), "edge")
        pack = etcpak.compress_bc1 if use == COLOUR else etcpak.compress_bc3
        data += pack(np.ascontiguousarray(s).tobytes(), s.shape[1], s.shape[0])
        if image.size == (1, 1):
            break
        image = image.resize((max(1, image.width // 2), max(1, image.height // 2)), Image.BOX)
    return text(name) + struct.pack("<BHHI", use, w, h, len(data)) + data


def mesh(name, points, normals, places, parts):
    """parts: one list of triangles for each material. Equal corners are joined."""
    points, normals, places = (np.asarray(a, np.float32) for a in (points, normals, places))
    normals = normals / np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
    keys = np.concatenate([np.round(points * 1e5), np.round(normals * 120), np.round(places * 32768)], 1).astype(np.int64)
    _, first, index = np.unique(keys, axis=0, return_index=True, return_inverse=True)
    index = index.reshape(-1)
    assert len(first) < 65536, name
    out = text(name) + struct.pack("<HB", len(first), len(parts))
    out += points[first].astype("<f4").tobytes() + np.round(normals[first] * 127).astype("i1").tobytes() + places[first].astype("<f4").tobytes()
    for t in parts:
        t = index[np.asarray(t).reshape(-1)]
        out += struct.pack("<I", len(t)) + t.astype("<u2").tobytes()
    return out


def write(target, meshes, textures):
    data = b"UTMD1" + struct.pack("<B", len(meshes)) + b"".join(meshes) + struct.pack("<B", len(textures)) + b"".join(textures)
    with open(target, "wb") as f:
        f.write(gzip.compress(data, 9, mtime=0))
    return len(data)
