"""Packs the shapes and the paint into the files the plugin reads: python3 export.py <folder> [shapes] [sheet numbers...].

Needs kr/geo.pkl (extract.py), kr/shaped.pkl (shapes.py) and new/ (paint.py). See Shapes.cs and Paint.cs for the layouts.
"""
import gzip
import pickle
import struct
import sys

import etcpak
import numpy as np
from PIL import Image

LIVERIES = ('original', 'breakwater', 'nocturne')


def text(s):
    s = s.encode()
    assert len(s) < 128
    return bytes([len(s)]) + s


def write(path, data):
    with open(path, 'wb') as f:
        f.write(gzip.compress(data, 6, mtime=0))


def shapes(folder):
    """Only the parts that differ from the mod's."""
    old = {x['path']: x for x in pickle.load(open('kr/geo.pkl', 'rb'))}
    out = []
    for x in pickle.load(open('kr/shaped.pkl', 'rb')):
        o, t = old.get(x['path']), x['tris'][0]
        if o and o['v'].shape == x['v'].shape and np.allclose(o['v'], x['v'], atol=1e-5) and np.allclose(o['n'], x['n'], atol=.01):
            continue
        part, name = x['path'].split('/', 1)
        # Triangles without a face have no use, and spoil the direction of the relief.
        t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
        assert len(x['v']) < 65536 and np.isfinite(x['v']).all() and np.isfinite(x['n']).all()
        corners = np.c_[x['v'], x['n'], x['uv']].astype('<f4')
        out.append(text(part) + text(name.replace('/', '-')) + struct.pack('<iHi', len(o['v']) if o else 0, len(corners), t.size)
                   + corners.tobytes() + t.astype('<u2').tobytes())
    write(f'{folder}/shapes.bin', struct.pack('<IH', 0x3434524B, len(out)) + b''.join(out))
    print(len(out), 'parts')


def picture(image, kind):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    size, data, w = image.width, b'', image.width
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    while w >= 1:
        small = np.asarray(image if w == size else image.resize((w, w), Image.BOX))
        if w < 4:
            small = np.tile(small[:1, :1], (4, 4, 1))
        raw, s = np.ascontiguousarray(small).tobytes(), max(w, 4)
        data += etcpak.compress_bc5(raw, s, s) if kind == 5 else etcpak.compress_bc7(raw, s, s, None)
        w //= 2
    return struct.pack('<BHI', kind, size, len(data)) + data


def paint(folder, sheet):
    for kind in LIVERIES:
        write(f'{folder}/{kind}_{sheet}.bin', picture(Image.open(f'new/{kind}_{sheet}.png').convert('RGB').convert('RGBA'), 7))
    write(f'{folder}/relief_{sheet}.bin', picture(Image.open(f'new/{sheet}_relief.png').convert('RGBA'), 5))
    write(f'{folder}/gloss_{sheet}.bin', picture(Image.open(f'new/{sheet}_gloss.png').convert('RGBA'), 7))


if __name__ == '__main__':
    if 'shapes' in sys.argv:
        shapes(sys.argv[1])
    for number in sys.argv[2:]:
        if number.isdigit():
            paint(sys.argv[1], int(number))
