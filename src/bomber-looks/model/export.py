"""Packs the pictures and shapes for the plugin: python export.py <folder of the .bin files> <name>...
A name is an aircraft and one of gray, green, black, desert, relief, gloss or shapes, as in centurion_green.
The B-1B's liveries are dyess, dark, euro and white."""
import os
import pickle
import re
import struct
import sys

import numpy as np
from PIL import Image

sys.path.insert(1, os.path.join(os.environ.get('PACK_SOURCE', os.path.join(os.path.dirname(os.path.abspath(__file__)), '../..')), 'courier-fixes/model'))
import etcpak
import moved
import pack

WORK = os.environ.get('LOOKS_WORK', '/work')


def colour(image):
    """As pack.texture does, but BC7: the simpler format gives pale paint pink and blue patches."""
    data, w = b'', image.width
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    while w >= 1:
        a = np.asarray(image if w == image.width else image.resize((w, w), Image.BOX))
        a = a if w >= 4 else np.tile(a[:1, :1], (4, 4, 1))
        data += etcpak.compress_bc7(np.ascontiguousarray(a).tobytes(), max(w, 4), max(w, 4), None)
        w //= 2
    return struct.pack('<BHI', 7, image.width, len(data)) + data


def moving(moves):
    """Faces of the mod that get another place on the sheet: how far, and which."""
    return struct.pack('<B', len(moves)) + b''.join(struct.pack('<ffH', dx, dy, len(i)) + i.astype('<u2').tobytes() for dx, dy, i in moves)


def additions(aircraft):
    """What shapes.py added to each part of the mod: only our own points and faces."""
    old = {x['path']: x for x in pickle.load(open(f'{WORK}/{aircraft}/geo.pkl', 'rb'))}
    made, turned = [], moved.load()[0] if aircraft == 'praetor' else {}
    for x in pickle.load(open(f'{WORK}/{aircraft}/shaped.pkl', 'rb')):
        before = len(old[x['path']]['v'])
        if len(x['v']) == before:
            continue
        m = [i for i, (a, b) in enumerate(zip(old[x['path']]['tris'], x['tris'])) if len(a) != len(b)]
        assert len(m) == 1, x['path']
        faces = x['tris'][m[0]][len(old[x['path']]['tris'][m[0]]):] - before
        assert faces.min() >= 0
        path = re.sub('^/[^/]+/?', '', x['path']).encode()
        points = np.concatenate([x['v'][before:], x['n'][before:], x['uv'][before:]], 1).astype('<f4')
        assert np.isfinite(points).all()
        assert len(path) < 128          # the length is one byte, as C#'s BinaryReader wants for short names
        k, moves = turned.pop(x['path'], (m[0], []))
        assert k == m[0]
        made.append(struct.pack('<B', len(path)) + path + struct.pack('<HBH', before, m[0], len(points)) + points.tobytes()
                    + struct.pack('<i', faces.size) + faces.astype('<u2').tobytes() + moving(moves))
    for path, (k, moves) in turned.items():          # parts that get no fittings
        name = re.sub('^/[^/]+/?', '', path).encode()
        made.append(struct.pack('<B', len(name)) + name + struct.pack('<HBHi', len(old[path]['v']), k, 0, 0) + moving(moves))
    return struct.pack('<B', len(made)) + b''.join(made)


def replacements():
    """The B-1B's rounded parts, whole. How the nozzles bend is carried along with the paint's places."""
    import b1geo
    import smooth
    old = b1geo.geo()
    bends = {(p['name']): p['blend'] for a in pickle.load(open(f'{WORK}/b1b/acts.pkl', 'rb')).values() for p in a['parts'] if 'blend' in p}
    for x in old:
        for _, moves, normals in bends.get(x['path'].split('/')[-1], []):
            assert normals is None
            x['uv'] = np.hstack([x['uv'], moves])
    text = lambda t: struct.pack('<B', len(t.encode())) + t.encode()
    made = []
    for x, y in zip(old, smooth.b1b(old)):
        if len(x['v']) == len(y['v']) and np.allclose(x['v'], y['v'], atol=1e-5):
            continue
        faces, name = np.concatenate(y['tris']), x['path'].split('/')[-1]
        assert len(y['v']) < 65535 and faces.max() < len(y['v']) and np.isfinite(y['v']).all() and np.isfinite(y['uv']).all()
        moves = bends.get(name, [])
        made.append(text(x['group']) + text(name) + struct.pack('<HH', len(x['v']), len(y['v'])) + y['v'].astype('<f4').tobytes() + y['n'].astype('<f4').tobytes()
                    + y['uv'][:, :2].astype('<f4').tobytes() + struct.pack('<i', faces.size) + faces.astype('<u2').tobytes() + struct.pack('<B', len(moves))
                    + b''.join(text(m[0]) + y['uv'][:, 2 + 3 * i:5 + 3 * i].astype('<f4').tobytes() for i, m in enumerate(moves)))
    return struct.pack('<H', len(made)) + b''.join(made)


def main(out, names):
    os.makedirs(out, exist_ok=True)
    for name in names:
        aircraft, what = name.split('_')
        new = f'{WORK}/{aircraft}/new/'
        if what == 'shapes':
            data = replacements() if aircraft == 'b1b' else additions(aircraft)
        elif what == 'relief':
            data = pack.relief(Image.open(new + 'n.png'))
        elif what == 'gloss':
            data = pack.texture(Image.open(new + 'm.png').convert('RGBA'), 3)
        else:
            data = colour(Image.open(f'{new}{what}.png').convert('RGBA'))
        print(name, end=' ')
        pack.write(os.path.join(out, name + '.bin'), data)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
