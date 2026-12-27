"""Writes pictures and numbers in the form that Shapes.cs and PackedPicture.cs read."""
import gzip
import struct

import etcpak
import numpy as np
from PIL import Image

# Versions of etcpak differ in which colour comes first. In a block of plain red, one of the two colours must be F800.
_red = etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)
if 0xF800 not in struct.unpack('<HH', _red[:4]):
    raise ImportError('this version of etcpak swaps red and blue')

BC7, DXT5 = 7, 3


def picture(image, kind=BC7):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    assert image.width == image.height
    image = image.convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
    data, w = b'', image.width
    while w >= 1:
        a = np.asarray(image if w == image.width else image.resize((w, w), Image.BOX))
        a = np.ascontiguousarray(a if w >= 4 else np.tile(a[:1, :1], (4, 4, 1))).tobytes()
        s = max(w, 4)
        data += etcpak.compress_bc7(a, s, s, None) if kind == BC7 else etcpak.compress_bc3(a, s, s)
        w //= 2
    return struct.pack('<BHI', kind, image.width, len(data)) + data


def relief(image):
    """A normal map with its x in the alpha and its y in the green, which keeps the most detail."""
    r = np.asarray(image.convert('RGB'))
    full = np.full_like(r[..., 0], 255)
    return picture(Image.fromarray(np.dstack([full, r[..., 1], full, r[..., 0]]), 'RGBA'), DXT5)


def text(s):
    b = s.encode()
    return struct.pack('<B', len(b)) + b


def write(target, data):
    packed = gzip.compress(data, 9, mtime=0)
    with open(target, 'wb') as f:
        f.write(packed)
    print(target, len(data), 'bytes, packed', len(packed))
