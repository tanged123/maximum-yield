"""Writes the plugin's files: python3 export.py <work> <folder> [model] [pictures]

Needs what hull.py, paint.py, tiles.py, flame.py and icon.py leave in <work>. parts.npz holds our own shapes, right half, in the aircraft's
axes and metres (x right, y up, z ahead). Every shape goes to the Huntsman's part beneath it, so that it moves and breaks off with it."""
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

import pack
import paint

SKIN, GLOW, WINDOW = 0, 1, 2
FUSELAGE, ENGINE = -.8, -5.2        # z where the parts of the engine humps meet
TIPERON = 8.17                      # x where the moving wingtip begins
DOOR = .016                         # thickness of a launcher's lid


class Model:
    def __init__(self):
        self.pieces = []

    def add(self, part, sheet, v, n, uv, t):
        """part has a * where the Huntsman's names have L or R. Adds the left half as well."""
        used, index = np.unique(t.ravel(), return_inverse=True)
        v, n, uv, t = v[used], n[used], uv[used], index.reshape(-1, 3)
        for side, sign in (('R', 1), ('L', -1)):
            self.pieces.append((part.replace('*', side), sheet, v * [sign, 1, 1], n * [sign, 1, 1], uv, t if sign > 0 else t[:, ::-1]))

    def whole(self, part, sheet, v, n, uv, t):
        """Something that isn't mirrored."""
        self.pieces.append((part, sheet, v, n, uv, t))

    def data(self):
        out = struct.pack('<i', len(self.pieces))
        for part, sheet, v, n, uv, t in self.pieces:
            assert len(v) < 65536
            out += pack.text(part) + struct.pack('<Bii', sheet, len(v), t.size) + np.c_[v, n, uv].astype('<f4').tobytes() + t.astype('<u2').tobytes()
        return out


def from_above(v, shift=(0, 0)):
    return np.c_[(v[:, 0] + shift[0]) / 12, (v[:, 2] + shift[1]) / 24 + .5]


def plain(v, patch):
    return from_above(np.tile([paint.PATCHES[patch][0], 0, paint.PATCHES[patch][1]], (len(v), 1)))


def lathe(profile, sides=14):
    """A round shape about z from pairs of z and radius, front first."""
    p = np.array(profile, float)
    a = np.arange(sides) * 2 * np.pi / sides
    v = np.stack([p[:, 1:] * np.cos(a), p[:, 1:] * np.sin(a), np.repeat(p[:, :1], sides, 1)], -1)
    slope = np.gradient(p[:, 1]) / np.minimum(np.gradient(p[:, 0]), -1e-6)
    n = np.stack([np.tile(np.cos(a), (len(p), 1)), np.tile(np.sin(a), (len(p), 1)), np.repeat(-slope[:, None], sides, 1)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    i = np.arange(sides)
    j = (i + 1) % sides
    t = np.concatenate([np.concatenate([np.stack([r * sides + i, r * sides + j, (r + 1) * sides + j], 1),
                                        np.stack([r * sides + i, (r + 1) * sides + j, (r + 1) * sides + i], 1)]) for r in range(len(p) - 1)])
    return outward(v.reshape(-1, 3), n.reshape(-1, 3), t)


def outward(v, n, t):
    """Clockwise seen from outside, as Unity draws them."""
    front = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t].sum(1)).sum(1) > 0
    return v, n, np.where(front[:, None], t, t[:, ::-1])


def box(corners, thick):
    """A thin plate under four corners in a ring."""
    top = np.array(corners, float)
    up = np.cross(top[1] - top[0], top[2] - top[0])
    up *= np.sign(up[1]) / np.linalg.norm(up)
    low = top - up * thick
    faces = [top, low[::-1]] + [np.array([top[i], top[(i + 1) % 4], low[(i + 1) % 4], low[i]]) for i in range(4)]
    middle = (top.mean(0) + low.mean(0)) / 2
    v, n, t = [], [], []
    for face in faces:
        normal = np.cross(face[1] - face[0], face[2] - face[0])
        normal /= np.linalg.norm(normal)
        normal *= np.sign(normal @ (face.mean(0) - middle))
        k = len(v)
        v += list(face)
        n += [normal] * 4
        t += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    return outward(np.array(v), np.array(n), np.array(t))


def hull_parts(model, parts, name, sheet, uv):
    v, n, t = (parts[f'{name}.{k}'] for k in 'vnt')
    z = v[t].mean(1)[:, 2]
    for part, here in (('NX_Intake_*', z > FUSELAGE), ('NX_Engine_*', (z <= FUSELAGE) & (z > ENGINE)), ('NX_Engine_Aft_*', z <= ENGINE)):
        if here.any():
            model.add(part, sheet, v, n, uv(v), t[here])


def outer_wing(parts, model=None):
    """What makes the outer wings larger than the Huntsman's."""
    model = model or Model()
    v, n, t = (parts[f'deck.{k}'] for k in 'vnt')
    middle, up = v[t].mean(1), n[t].sum(1)[:, 1] > 0
    for part, here in (('CS_Elevon_OuterUpper_*', up & (middle[:, 0] < TIPERON)), ('CS_Elevon_OuterLower_*', ~up & (middle[:, 0] < TIPERON))):
        model.add(part, SKIN, v, n, from_above(v), t[here])
        model.add(part, SKIN, v, -n, plain(v, 'bay'), t[here][:, ::-1])      # seen when the two halves open as an air brake
    model.add('FOLD_Tiperon_*', SKIN, v, n, from_above(v), t[middle[:, 0] >= TIPERON])
    v, n, t = (parts[f'tip.{k}'] for k in 'vnt')
    model.add('FOLD_Tiperon_*', SKIN, v, n, from_above(v), t)
    return model


def shapes(parts):
    model = Model()
    hull_parts(model, parts, 'body', SKIN, from_above)
    hull_parts(model, parts, 'seams', SKIN, lambda v: plain(v, 'dark'))
    hull_parts(model, parts, 'lights', GLOW, lambda v: plain(v, 'dark'))
    for name, sheet, patch in (('frame', SKIN, 'dark'), ('window', WINDOW, 'glass')):
        hull_parts(model, parts, name, sheet, lambda v: plain(v, patch))

    outer_wing(parts, model)
    # The closed cockpit: seams and sensors on the canopy, which open with it, and the seams between the screens inside.
    for name, part, sheet, patch in (('coverseam', 'NX_Canopy_Frame', SKIN, 'dark'), ('sensor', 'NX_Canopy_Frame', SKIN, 'dark'),
                                     ('lens', 'NX_Canopy_Frame', WINDOW, 'glass'), ('dome', 'dome', SKIN, 'dark')):
        v, n, t = (parts[f'{name}.{k}'] for k in 'vnt')
        model.whole(part, sheet, v, n, plain(v, patch), t)
    for name, patch in (('tray', 'dark'), ('bars', 'bay')):
        v, n, t = (parts[f'{name}.{k}'] for k in 'vnt')
        model.add('bay_*', SKIN, v, n, plain(v, patch), t)
    for i, (a, b, c, d) in enumerate(parts['doors'].astype(float).reshape(-1, 4, 3)):
        v, n, t = box([a, b, d, c], DOOR)
        uv = from_above(v)
        uv[4:] = plain(v[4:], 'bay')
        model.add(f'door_*{i}', SKIN, v, n, uv, t)
    v, n, t = lathe([(.10, .002), (.085, .045), (.05, .078), (0, .092), (-.02, .092)])
    model.add('cap_*', SKIN, v, n, plain(v, 'tip'), t)
    v, n, t = lathe([(.62, .002), (.55, .028), (.45, .046), (.34, .055), (-.60, .055), (-.62, .035)])
    model.add('missile_*', SKIN, v, n, plain(v, 'tip'), t)
    return model


def flaps(parts):
    """Every corner at three stages, from just out of the hood to closed. In between it is a parabola through the three."""
    out = b''
    for name in ('flap', 'flapedge'):
        v, n, uv = (parts[f'{name}.{k}'] for k in ('v', 'n', 'uv'))
        out += struct.pack('<i', v.shape[1])
        for stage in range(3):
            out += np.c_[v[stage], n[stage], uv[stage]].astype('<f4').tobytes()
    return out


def flame(work):
    f = json.load(open(f'{work}/flame.json'))
    out = struct.pack('<3f3f3f3iiif', *f['centre'], *f['low'], *f['high'], *f['counts'], f['side'], f['frames'], f['most'])
    return out + struct.pack('<i', len(f['sheets'])) + b''.join(struct.pack('<if4i', *s) for s in f['sheets'])


def write_model(work, folder):
    parts = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'parts.npz'))
    model = shapes(parts)
    cells, doors = parts['cells'], parts['doors']
    data = b'PG01' + model.data() + flaps(parts) + flame(work)
    data += struct.pack('<i', len(doors)) + doors[:, :6].astype('<f4').tobytes() + struct.pack('<i', len(cells)) + cells.astype('<f4').tobytes()
    pack.write(f'{folder}/shapes.bin', data)
    print(len(model.pieces), 'pieces,', sum(len(p[5]) for p in model.pieces), 'triangles')


def write_pictures(work, folder):
    for name in ('hull', 'parts', 'gloss', 'tiles', 'tiles_glow', 'flame', 'icon'):
        pack.write(f'{folder}/{name}.bin', pack.picture(Image.open(f'{work}/{name}.png')))
    pack.write(f'{folder}/tiles_relief.bin', pack.relief(Image.open(f'{work}/tiles_relief.png')))


def write_liveries(work, folder):
    """What liveries.py painted."""
    os.makedirs(f'{folder}/liveries', exist_ok=True)
    for name in os.listdir(f'{work}/liveries'):
        for kind in ('hull', 'parts'):
            pack.write(f"{folder}/liveries/{name.lower().replace(' ', '_')}_{kind}.bin", pack.picture(Image.open(f'{work}/liveries/{name}/{kind}.png')))


if __name__ == '__main__':
    source, target, which = sys.argv[1], sys.argv[2], sys.argv[3:] or ['model', 'pictures', 'liveries']
    os.makedirs(target, exist_ok=True)
    if 'model' in which:
        write_model(source, target)
    if 'pictures' in which:
        write_pictures(source, target)
    if 'liveries' in which:
        write_liveries(source, target)
