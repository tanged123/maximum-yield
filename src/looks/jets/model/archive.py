"""Reads what a Macmillan jet's plugin carries inside: its parts and its pictures.

python archive.py <aircraft> <folder with the resources of its DLL>
writes <LOOKS_WORK>/<aircraft>/acts.pkl (every part as the mod has it) and src/*.png."""
import glob
import gzip
import io
import os
import pickle
import struct
import sys
import zipfile

import numpy as np
import scipy.ndimage as nd
import texture2ddecoder
from PIL import Image

WORK = os.environ['LOOKS_WORK']


class Reader:
    def __init__(self, data):
        self.data, self.at = data, 0

    def take(self, count):
        self.at += count
        return self.data[self.at - count:self.at]

    def number(self):
        return struct.unpack('<i', self.take(4))[0]

    def text(self):
        return self.take(self.number()).decode()

    def floats(self, rows, columns):
        return np.frombuffer(self.take(4 * rows * columns), '<f4').reshape(rows, columns).copy()


def group(r):
    """One of the model's groups: pivots, the parts that hang on them, and clips that move them."""
    pivots = [(r.text(), r.number(), r.floats(1, 3)[0], r.floats(1, 4)[0], r.floats(1, 3)[0]) for _ in range(r.number())]
    parts = []
    for _ in range(r.number()):
        part = dict(name=r.text(), mat=r.text(), parent=r.number())
        points = r.number()
        part['v'], part['n'], part['uv'] = r.floats(points, 3), r.floats(points, 3), r.floats(points, 2)
        corners = r.number()
        part['t'] = np.frombuffer(r.take(4 * corners), '<i4').reshape(-1, 3).astype(int)
        part['bends'] = [(r.text(), r.floats(points, 3), r.floats(points, 3) if r.take(1)[0] else None) for _ in range(r.number())]
        parts.append(part)
    for _ in range(r.number()):          # the clips aren't needed here
        r.text()
        for _ in range(r.number()):
            r.number()
            wide = 4 if r.number() == 1 else 3
            r.floats(r.number(), wide)
    return dict(pivots=pivots, parts=parts)


def model(folder):
    r = Reader(gzip.open(glob.glob(folder + '/*airframe.gz')[0]).read())
    r.take(4)
    groups = {r.text(): group(r) for _ in range(r.number())}
    assert r.at == len(r.data)
    return groups


def picture(folder, name, stub):
    """The mod keeps a 40 byte note in place of each picture, with the name of the packed one."""
    if stub[:7] != b'MAE/BC7':
        return Image.open(io.BytesIO(stub))
    data = gzip.open(glob.glob(f'{folder}/MAE.Graphics.{stub[8:].hex()}?.bc.gz')[0]).read()
    width, height = struct.unpack('<2i', data[4:12])
    whole = data[20:20 + ((width + 3) // 4) * ((height + 3) // 4) * 16]
    # the first row of the data is the bottom one
    return Image.frombytes('RGBA', (width, height), texture2ddecoder.decode_bc7(whole, width, height), 'raw', 'BGRA').transpose(Image.FLIP_TOP_BOTTOM)


def turn(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def placed(groups, wanted):
    """The parts of some groups in place on the aircraft, in the form that ../../bombers/model/smooth.py works on."""
    out = []
    for name in wanted:
        places = []
        for _, parent, move, rotation, scale in groups[name]['pivots']:
            m = np.eye(4)
            m[:3, :3], m[:3, 3] = turn(rotation) * scale, move
            places.append(places[parent] @ m if parent >= 0 else m)
        for p in groups[name]['parts']:
            out.append(dict(group=name, path=p['name'], v=p['v'].astype(float), n=p['n'].astype(float), uv=p['uv'].astype(float), tris=[p['t']], mats=[p['mat']],
                            m=places[p['parent']] if p['parent'] >= 0 else np.eye(4), active=True, bends=p['bends']))
    return out


def marked(aircraft, file, places):
    """The squadrons' numbers, letters and badges, whole: what stands out from the paint around it at these places,
    which are left, top, right and bottom in pixels of the mod's sheet."""
    a = np.asarray(Image.open(f'{WORK}/{aircraft}/src/{file}').convert('RGB'), 'f4')
    hull = np.load(f'{WORK}/{aircraft}/map.npz')['hull'].reshape(2048, 2, 2048, 2).all((1, 3))
    found = np.zeros(hull.shape, bool)
    for left, top, right, bottom in places:
        place = np.s_[top:bottom, left:right]
        around = np.median(a[place][hull[place]], axis=0)
        differs = (np.abs(a[place] - around).max(2) > 20) & hull[place]
        blots, count = nd.label(nd.binary_closing(differs, iterations=2), np.ones((3, 3)))
        large = np.bincount(blots.ravel(), minlength=count + 1) > 25          # smaller ones are specks of dirt
        large[0] = False
        found[place] |= nd.binary_fill_holes(large[blots])
    return nd.binary_dilation(found)


def main(aircraft, folder):
    target = f'{WORK}/{aircraft}'
    os.makedirs(target + '/src', exist_ok=True)
    groups = model(folder)
    pickle.dump(groups, open(target + '/acts.pkl', 'wb'))
    for name, g in groups.items():
        print(name, len(g['pivots']), 'pivots', len(g['parts']), 'parts', sum(len(p['t']) for p in g['parts']), 'faces')
    archive = zipfile.ZipFile(glob.glob(folder + '/*liveries.zip')[0])
    for name in archive.namelist():
        if name.endswith('.png'):
            os.makedirs(os.path.dirname(f'{target}/src/{name}'), exist_ok=True)
            picture(folder, name, archive.read(name)).convert('RGBA').save(f'{target}/src/{name}', compress_level=1)


if __name__ == '__main__':
    main(*sys.argv[1:])
