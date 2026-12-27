"""Takes the mod's model and pictures apart: python3 extract.py <Phantasm.KR44.dll>, in the folder for the working files.

Writes kr/geo.pkl (every mesh with its place, material and paint sheet), kr/map0.png to map22.png, and the colours of the mod's two
other liveries. Needs monodis, which comes with Mono.
"""
import gzip
import io
import os
import pickle
import struct
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image


class Reader:
    def __init__(self, data):
        self.data, self.at = data, 0

    def int(self):
        self.at += 4
        return struct.unpack_from('<i', self.data, self.at - 4)[0]

    def array(self, kind, count):
        self.at += 4 * count
        return np.frombuffer(self.data, kind, count, self.at - 4 * count).copy()

    def bytes(self):
        size = self.int()
        self.at += size
        return self.data[self.at - size:self.at]

    def text(self):
        return self.bytes().decode()


def main(dll):
    dll = os.path.abspath(dll)
    os.makedirs('kr', exist_ok=True)
    os.makedirs('new', exist_ok=True)
    with tempfile.TemporaryDirectory() as resources:
        subprocess.run(['monodis', '--mresources', dll], cwd=resources, check=True, stdout=subprocess.DEVNULL)
        with open(f'{resources}/PALA.Visuals', 'rb') as f:
            r = Reader(gzip.decompress(f.read()))
        for livery in ('Breakwater', 'Nocturne'):
            for sheet in range(1001, 1006):
                Image.open(f'{resources}/KR44.{livery}.Color.{sheet}.png').convert('RGB').save(f'kr/{livery.lower()}_{sheet}.png', compress_level=1)
    if r.int() != 14409:
        raise SystemExit('this is another version of the mod')
    for i in range(23):
        picture = Image.open(io.BytesIO(r.bytes()))
        picture.convert('RGBA' if i >= 16 else 'RGB').save(f'kr/map{i}.png', compress_level=1)
    r.text()  # the weapons the aircraft may carry
    meshes = []
    for _ in range(r.int()):
        part, material, place = r.text(), r.text(), r.array('<f4', 3)
        colour, (metal, rough), sheet = r.array('<f4', 3), r.array('<f4', 2), r.int()
        corners, indices = r.int(), r.int()
        q, t = r.array('<f4', corners * 8).reshape(-1, 8), r.array('<i4', indices).reshape(-1, 3).astype(int)
        uv = q[:, 6:8].copy()
        if 'Door' in part and material == 'Ice blue':  # as the mod does when it loads them
            sheet = 1007
            uv[:, 0] -= 6
        m = np.eye(4)
        m[:3, 3] = place
        meshes.append(dict(path=f'{part}/{material}', m=m, v=q[:, :3], n=q[:, 3:6], uv=uv, tris=[t], mats=[f'{sheet} {material}'],
                           c=colour, metal=float(metal), rough=float(rough)))
    with open('kr/geo.pkl', 'wb') as f:
        pickle.dump(meshes, f)
    print(len(meshes), 'meshes')


if __name__ == '__main__':
    main(sys.argv[1])
