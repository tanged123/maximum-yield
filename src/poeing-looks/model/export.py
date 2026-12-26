"""Writes the plugin's files: export.py <plane> <folder>"""

import sys
import os
import struct
import numpy as np
import etcpak
from load import WORK
from multiprocessing import Pool
from PIL import Image
from prep import load_plane
from atlas import P5, YAL
from covers import repaint
from radome import move_legs

Image.MAX_IMAGE_PIXELS = None
_red = etcpak.compress_bc1(bytes((255, 0, 0, 255)) * 16, 4, 4)
if 0xF800 not in struct.unpack('<HH', _red[:4]):
    raise ImportError('this version of etcpak swaps red and blue')


def squeeze(a, kind):
    h, w = a.shape[:2]
    a = np.pad(a, ((0, -h % 4), (0, -w % 4), (0, 0)), mode='edge')
    return getattr(etcpak, {7: 'compress_bc7', 5: 'compress_bc5', 3: 'compress_bc3'}[kind])(
        np.ascontiguousarray(a).tobytes(), a.shape[1], a.shape[0], *([None] if kind == 7 else [])
    )


def picture(im, kind, linear, to):
    """all sizes down to one pixel, bottom row first as Unity wants it"""
    im = im.convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
    w, h = im.size
    with open(to, 'wb') as f:
        f.write(b'PLTX' + struct.pack('<BBHH', kind, linear, w, h))
        small = im
        while 1:
            f.write(squeeze(np.asarray(small), kind))
            if w == h == 1:
                break
            w, h = max(1, w // 2), max(1, h // 2)
            small = small.resize((w, h), Image.BOX)
    return to


def model(data, to):
    def name(n):
        b = n.encode()
        assert len(b) < 128
        return bytes([len(b)]) + b

    with open(to, 'wb') as f:
        f.write(b'YAL1' + struct.pack('<i', len(data)))
        for n, (v, t, h, hi) in data.items():
            v = np.array(v, 'f4')
            l = np.linalg.norm(v[:, 3:6], axis=1, keepdims=True)
            v[:, 3:6] /= np.where(l > 1e-6, l, 1)  # some of the mod's are too short
            f.write(
                name(n)
                + struct.pack('<i', len(v))
                + np.asarray(v, '<f4').tobytes()
                + struct.pack('<i', t.size)
                + np.asarray(t, '<i4').tobytes()
                + struct.pack('<i', len(h))
                + np.asarray(h, '<f4').tobytes()
                + struct.pack('<i', hi.size)
                + np.asarray(hi, '<i4').tobytes()
            )
    return to


def gloss(k):
    m = np.asarray(Image.open(f'{WORK}/{k}_msk.png').resize((2048, 2048), Image.BOX))
    return Image.fromarray(np.dstack([m[..., 0]] * 3 + [255 - m[..., 1]]), 'RGBA')


def cockpit(info):
    W, H = info['deck']['size']
    src = Image.open(f'{WORK}/neptune.jpg').convert('RGB')
    o = Image.new('RGB', (W, H), (60, 62, 64))
    for x0, y0, x1, y1, X, Y in info['deck']['copies']:
        a, b = max(0, x0 - 2), max(0, y0 - 2)
        o.paste(src.crop((a, b, x1 + 2, y1 + 2)), (X - (x0 - a), Y - (y0 - b)))
    return o


STEM = {'e9': 'eagle', 'p5': 'neptune', 'yal': 'paint'}
MODEL = {'e9': 'eagle', 'p5': 'neptune', 'yal': 'shape'}


def job(a):
    k, what, to = a
    s = STEM[k]
    data, ex, info = load_plane(k) if what in ('model', 'cockpit') else (None,) * 3
    if what == 'model':
        model(move_legs(data) if k == 'e9' else data, f'{to}/{MODEL[k]}.bin')
        for n in ex and [1] or []:
            model(repaint(ex, info['charts']), f'{to}/neptune-gear.bin')
        if k == 'yal':
            with open(f'{to}/paint.charts.txt', 'w') as f:
                f.write(f"sheet 8192 {YAL['R']} {YAL['sweep'][0]} {YAL['sweep'][1]}\n")
                for n, c in info['charts'].items():
                    f.write(' '.join([str(n)] + [f'{float(x):.6g}' for x in c]) + '\n')
    elif what == 'cockpit':
        picture(cockpit(info), 7, 0, f'{to}/neptune.cockpit.tex')
    elif what == 'relief':
        picture(Image.open(f'{WORK}/{k}_nrm.png'), 5, 1, f'{to}/{s}.relief.tex')
    elif what == 'gloss':
        picture(gloss(k), 3, 1, f'{to}/{s}.gloss.tex')
    elif what.startswith('wear'):
        picture(
            Image.open(f'{WORK}/{k}_{what}.png').resize((2048 if k != 'yal' else 4096,) * 2, Image.BOX),
            7,
            0,
            f"{to}/wear-{s}{'-naval' if 'naval' in what else ''}.tex",
        )
    else:
        picture(Image.open(f'{WORK}/{k}_{what}.png'), 7, 0, f"{to}/{s}{'-naval' if what=='naval' else ''}.tex")
    return what


if __name__ == '__main__':
    k, to = sys.argv[1:3]
    os.makedirs(to, exist_ok=True)
    with Pool(2) as p:
        print(
            k,
            p.map(
                job,
                [(k, w, to) for w in ['std', 'model', 'relief', 'gloss', 'wear'] + (['naval', 'wearnaval', 'cockpit'] if k == 'p5' else [])],
                chunksize=1,
            ),
        )
