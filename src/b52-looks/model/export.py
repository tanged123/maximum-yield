"""Packs the pictures and shapes for the plugin: export.py <folder of the plugin's files> [names]"""

import gzip
import os
import pickle
import struct
import sys
from multiprocessing import Pool

import etcpak
import numpy as np
from PIL import Image

from livery import DIRT
from load import WORK

Image.MAX_IMAGE_PIXELS = None
_red = etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)
if 0xF800 not in struct.unpack('<HH', _red[:4]):
    raise ImportError('this version of etcpak swaps red and blue')


def picture(image, kind):
    """Block-compressed with every smaller size, bottom row first as Unity wants it. Kind 7 is BC7, 3 is BC3."""
    size, data = image.width, b''
    small = image.convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
    w = size
    while True:
        s = -(-w // 4) * 4
        raw = np.asarray(small)
        raw = np.ascontiguousarray(np.pad(raw, ((0, s - w), (0, s - w), (0, 0)), mode='edge')).tobytes()
        data += etcpak.compress_bc7(raw, s, s, None) if kind == 7 else etcpak.compress_bc3(raw, s, s)
        if w == 1:
            return struct.pack('<BHI', kind, size, len(data)) + data
        w //= 2
        small = small.resize((w, w), Image.BOX)


def relief():
    """x in the alpha and y in the green, which keeps the most detail"""
    a = np.asarray(Image.open(f'{WORK}/b52_nrm.png'))
    full = np.full_like(a[..., 0], 255)
    return picture(Image.fromarray(np.dstack([full, a[..., 1], full, a[..., 0]])), 3)


def gloss():
    """metal in the colours, smoothness in the alpha"""
    a = np.asarray(Image.open(f'{WORK}/b52_msk.png').resize((2048, 2048), Image.BOX))
    return picture(Image.fromarray(np.dstack([a[..., 0]] * 3 + [255 - a[..., 1]])), 3)


def shapes():
    changed = pickle.load(open(f'{WORK}/shapes.pkl', 'rb'))
    data = struct.pack('<B', len(changed))
    for name, (place, pieces) in changed.items():
        start = np.cumsum([0] + [len(v) for v, _ in pieces])
        v = np.concatenate([v for v, _ in pieces]).astype('f8')
        # points no face uses and points that are the same are dropped
        t = np.concatenate([t + s for (_, t), s in zip(pieces, start)])
        v, same = np.unique(v[t.ravel()].astype('<f4'), axis=0, return_inverse=True)
        t = same.reshape(-1, 3)
        assert len(v) < 65536, name
        turn = place[:3, :3]
        points = (v[:, :3] - place[:3, 3]) @ np.linalg.inv(turn).T
        normals = v[:, 3:6] @ turn
        normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
        n = name.encode()
        data += struct.pack('<B', len(n)) + n + struct.pack('<H', len(v))
        data += np.concatenate([points, normals, v[:, 6:8]], 1).astype('<f4').tobytes() + struct.pack('<B', len(pieces))
        ends = np.cumsum([len(q) for _, q in pieces])
        for q in np.split(t, ends[:-1]):
            data += struct.pack('<i', q.size) + q.astype('<u2').tobytes()
    return data


def one(job):
    name, to = job
    data = {'relief': relief, 'gloss': gloss, 'shapes': shapes}[name]() if name not in DIRT else picture(Image.open(f'{WORK}/b52_{name}.png'), 7)
    with open(os.path.join(to, name + '.bin'), 'wb') as file:
        file.write(gzip.compress(data, 6, mtime=0))
    return f'{name} {len(data) / 1e6:.1f} MB'


if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True)
    with Pool(3) as pool:
        for line in pool.imap(one, [(n, sys.argv[1]) for n in (sys.argv[2:] or (*DIRT, 'relief', 'gloss', 'shapes'))]):
            print(line)
