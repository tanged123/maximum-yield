"""Packs an aircraft for the plugin: ./run.sh export.py <aircraft> <folder of the .bin files> [shapes|relief|gloss|<livery>]...
Without names it packs everything."""
import importlib
import os
import pickle
import struct
import sys

import numpy as np
from PIL import Image

import archive
import pack
from skin import WORK


def shapes(plane):
    """The rounded parts, whole."""
    old = archive.placed(pickle.load(open(f'{WORK}/{plane.NAME}/acts.pkl', 'rb')), plane.GROUPS)
    text = lambda t: struct.pack('<B', len(t.encode())) + t.encode()          # the length is one byte, as C#'s BinaryReader wants for short names
    made = []
    for x, y in zip(old, plane.shaped(old)):
        if len(x['v']) == len(y['v']) and np.allclose(x['v'], y['v'], atol=1e-5) and np.allclose(x['n'], y['n'], atol=1e-3):
            continue
        faces = np.concatenate(y['tris'])
        assert not x['bends'] and len(y['v']) < 65535 and faces.max() < len(y['v']) and np.isfinite(y['v']).all() and np.isfinite(y['uv']).all()
        assert max(len(x['group']), len(x['path'])) < 128
        made.append(text(x['group']) + text(x['path']) + struct.pack('<HH', len(x['v']), len(y['v'])) + y['v'].astype('<f4').tobytes() + y['n'].astype('<f4').tobytes()
                    + y['uv'][:, :2].astype('<f4').tobytes() + struct.pack('<i', faces.size) + faces.astype('<u2').tobytes())
    print(len(made), 'of', len(old), 'parts')
    return struct.pack('<H', len(made)) + b''.join(made)


def main(name, out, *wanted):
    plane = importlib.import_module(name)
    os.makedirs(out, exist_ok=True)
    picture = lambda what: Image.open(f'{WORK}/{plane.NAME}/new/{what}.png').convert('RGBA')
    for what in wanted or ('shapes', 'relief', 'gloss', *plane.LIVERIES):
        if what == 'shapes':
            data = shapes(plane)
        elif what == 'relief':
            data = pack.relief(picture(what))
        elif what == 'gloss':
            data = pack.texture(picture(what), 3)
        else:
            data = pack.colour(picture(what))
        pack.write(os.path.join(out, f'{name}_{what}.bin'), data)


if __name__ == '__main__':
    main(*sys.argv[1:])
