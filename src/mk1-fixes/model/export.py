"""Packs the Mk.1's shapes and paint into the files that the plugin reads.

export.py <out.npz of assemble.py> <paint folder of paint.py> <mod's meshes: geo.pkl> <its leg bones: bones.pkl> <folder> [shapes] [pictures]
Needs numpy, shapely, pillow and etcpak. See Model.cs and shared/PackedPicture.cs for the layouts. The files hold a few faces of the
author's cockpit, so they don't belong in the public repository.
"""
import gzip
import pickle
import struct
import sys

import etcpak
import numpy as np
import shapely
from PIL import Image
from shapely.ops import polygonize

from assemble import FINISHES, NOSE, SOLID

SKIN, METAL, GLASS, COCKPIT, TORN = range(5)
LIVERIES = 'monarch', 'variation', 'green', 'navy', 'crimson'      # the author's PWMk1_01 to PWMk1_05
TWISTED = {'canardL': 'canard_L', 'canardR': 'Canard_R'}
# Where a part can break off: the part that gets the collar, its neighbour, and the plane between them.
SEAMS = ('fuselage_center', 'fuselage_forward', 3.6), ('fuselage_forward', 'nose', NOSE), ('fuselage_center', 'fuselage_tail', -5.0)
CAP, COLLAR, SLACK = .03, .14, .03
BULKHEAD, LINING = 4.12, .02
DOOR = .028                 # as in assemble.py


def text(s):
    s = s.encode()
    assert len(s) < 128
    return bytes([len(s)]) + s


def quaternion(m):
    """Of a rotation matrix, as x, y, z, w."""
    k = np.array([[m[0, 0] - m[1, 1] - m[2, 2], 0, 0, 0], [m[1, 0] + m[0, 1], m[1, 1] - m[0, 0] - m[2, 2], 0, 0],
                  [m[2, 0] + m[0, 2], m[2, 1] + m[1, 2], m[2, 2] - m[0, 0] - m[1, 1], 0],
                  [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], np.trace(m)]]) / 3
    values, vectors = np.linalg.eigh(k)
    return vectors[:, np.argmax(values)]


class Parts:
    """Meshes in the aircraft's space, by the name of their object. Each has a list of (material, corners, triangles)."""

    def __init__(self, path):
        d = np.load(path)
        self.all = {}
        for key in d.files:
            name, sheet, what = key.split('|')
            if what == 'v':
                self.add(name, {'skin': SKIN, 'metal': METAL, 'glass': GLASS}[sheet], d[key], d[f'{name}|{sheet}|t'])

    def add(self, name, material, corners, faces):
        self.all.setdefault(name, []).append((material, np.asarray(corners, float), np.asarray(faces, int)))


def skin(parts, name):
    return next(v for material, v, _ in parts.all[name] if material == SKIN)


def outline(parts, name, place):
    """The skin's cross-section at z = place, as one polygon of x and y."""
    _, v, t = next(p for p in parts.all[name] if p[0] == SKIN)
    c = v[t][:, :, :3]
    over = c[:, :, 2] > place
    c, over = c[over.any(1) & ~over.all(1)], over[over.any(1) & ~over.all(1)]
    # Turn each triangle so that the corner that is alone on its side comes first.
    alone = np.argmax(over == (over.sum(1) == 1)[:, None], axis=1)
    a, b, d = (c[np.arange(len(c)), (alone + k) % 3] for k in range(3))
    cross = lambda p, q: (p + (q - p) * ((place - p[:, 2]) / (q[:, 2] - p[:, 2]))[:, None])[:, :2].round(4)
    lines = [(tuple(p), tuple(q)) for p, q in zip(cross(a, b), cross(a, d)) if tuple(p) != tuple(q)]
    found = polygonize(shapely.node(shapely.MultiLineString(lines)).geoms)
    whole = shapely.unary_union([shapely.Polygon(p.exterior) for p in found]).buffer(.002).buffer(-.002)
    assert whole.area > .3, f'the cross-section of {name} at {place} is not closed'
    return max(whole.geoms, key=lambda g: g.area) if whole.geom_type == 'MultiPolygon' else whole


def flat(shape, z, towards):
    """A polygon as a wall at z that is seen from the side `towards` (1 or -1)."""
    corners = np.array([g.exterior.coords[:3] for g in shapely.constrained_delaunay_triangles(shape).geoms])
    corners = np.concatenate([corners, np.full(corners.shape[:2] + (1,), z)], 2)
    wrong = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])[:, 2] * towards < 0
    corners[wrong] = corners[wrong][:, ::-1]
    return corners


def black(parts, name, corners, normals):
    """Adds plain black triangles, one normal each."""
    k = FINISHES.index('black')
    spot = [(k % 4 + .5) / 4, (k // 4 + .5) / 4]
    rows = np.concatenate([corners, np.repeat(np.asarray(normals)[:, None], 3, 1), np.broadcast_to(spot, corners.shape[:2] + (2,))], 2).reshape(-1, 8)
    parts.add(name, METAL, rows, np.arange(len(rows)).reshape(-1, 3))


def thicken_doors(parts):
    """The doors are an outer and an inner sheet. Their open edges get a wall in between."""
    for name in [name for name in parts.all if name.startswith('door_')]:
        _, v, t = next(p for p in parts.all[name] if p[0] == SKIN)
        _, same = np.unique(v[:, :3].round(4), axis=0, return_inverse=True)
        a, b = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]).T
        key = np.sort(np.stack([same.ravel()[a], same.ravel()[b]], 1), 1)
        _, back, count = np.unique(key, axis=0, return_inverse=True, return_counts=True)
        open_ones = count[back.ravel()] == 1
        a, b = a[open_ones], b[open_ones]
        inner = v[:, :3] - v[:, 3:6] / np.linalg.norm(v[:, 3:6], axis=1, keepdims=True) * DOOR
        c = np.concatenate([np.stack([v[b, :3], v[a, :3], inner[a]], 1), np.stack([v[b, :3], inner[a], inner[b]], 1)])
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        good = np.linalg.norm(n, axis=1) > 1e-9
        black(parts, name, c[good], n[good] / np.linalg.norm(n[good], axis=1, keepdims=True))


def line_cockpit(parts):
    """The hull around the cockpit gets a black inner side. The author's cockpit leaves gaps through which one saw the ground."""
    _, v, t = next(p for p in parts.all['fuselage_forward'] if p[0] == SKIN)
    c, n = v[t][:, :, :3], v[t][:, :, 3:6]
    around = c[:, :, 2].min(1) > BULKHEAD - .1
    c, n = c[around], n[around]
    inner = (c - n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9) * LINING)[:, ::-1]
    face = np.cross(inner[:, 1] - inner[:, 0], inner[:, 2] - inner[:, 0])
    size = np.linalg.norm(face, axis=1)
    black(parts, 'fuselage_forward', inner[size > 1e-9], face[size > 1e-9] / size[size > 1e-9, None])


def close(parts):
    """Walls inside both parts at every seam, so that no torn part is hollow, and a collar that hides a gap while they shake."""
    for owner, other, place in SEAMS:
        inside = -1 if skin(parts, owner)[:, 2].mean() < place else 1
        shape = outline(parts, owner, place + inside * .002).buffer(-.012)
        for name in (owner, other):
            # Each wall looks out of its part, towards the seam.
            towards = 1 if skin(parts, name)[:, 2].mean() < place else -1
            c = flat(shape, place - towards * CAP, towards)
            corners = np.concatenate([c, np.broadcast_to([0, 0, towards], c.shape), c[..., :2]], 2).reshape(-1, 8)
            parts.add(name, TORN, corners, np.arange(len(corners)).reshape(-1, 3))
        reach = -inside
        ring = np.array(shape.buffer(-SLACK).simplify(.004).exterior.coords)
        a, b = ring[:-1], ring[1:]
        z0, z1 = np.full(len(a), place - reach * CAP), np.full(len(a), place + reach * COLLAR)
        c = np.concatenate([np.stack([np.c_[a, z0], np.c_[b, z0], np.c_[b, z1]], 1), np.stack([np.c_[a, z0], np.c_[b, z1], np.c_[a, z1]], 1)])
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        middle = np.array(shape.centroid.coords[0])
        if ((c.mean(1)[:, :2] - middle) * n[:, :2]).sum() < 0:
            c, n = c[:, ::-1], -n
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        black(parts, owner, c, n)
    # Behind the pilot's seat. The glass ends there, and one would see into the hull.
    c = flat(outline(parts, 'fuselage_forward', BULKHEAD).buffer(-.012), BULKHEAD, 1)
    black(parts, 'fuselage_forward', c, np.broadcast_to([0., 0., 1.], (len(c), 3)))


def keep_cockpit(parts, mod):
    """A few faces of the author's cockpit are in the same mesh as his hull and glass."""
    for name in ('fuselage_forward', 'canopyGlassR'):
        x = mod['PWMk1_' + name]
        faces = x['tris'][x['mats'].index('Cockpit')]
        used, back = np.unique(faces, return_inverse=True)
        turn = x['m'][:3, :3]
        parts.add(name, COCKPIT, np.c_[x['v'][used] @ turn.T + x['m'][:3, 3], x['n'][used] @ np.linalg.inv(turn), x['uv'][used]], back.reshape(-1, 3))


def moved(corners, into):
    """Corners in another object's space. `into` turns and shifts only."""
    out = corners.copy()
    out[:, :3] = corners[:, :3] @ into[:3, :3].T + into[:3, 3]
    out[:, 3:6] = corners[:, 3:6] @ into[:3, :3].T
    return out


def record(target, parent, before, place, turn, meshes):
    """See Model.Read. A target without a parent is an object of the mod; `before` is its number of corners, 0 where it doesn't matter."""
    out, kept, start = b'', [], 0
    for material, v, t in meshes:
        # Triangles without a face have no direction either.
        c = v[t][:, :, :3]
        t = t[np.linalg.norm(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]), axis=1) > 1e-10]
        used, t = np.unique(t, return_inverse=True)
        kept.append(v[used])
        out += struct.pack('<BI', material, t.size) + (t.ravel() + start).astype('<u2').tobytes()
        start += len(used)
    corners = np.concatenate(kept)
    assert len(corners) < 65536 and np.isfinite(corners).all(), target
    corners[:, 3:6] /= np.maximum(np.linalg.norm(corners[:, 3:6], axis=1, keepdims=True), 1e-9)
    return (text(target) + text(parent) + struct.pack('<i7fHB', before, *place, *turn, len(corners), len(meshes)) + corners.astype('<f4').tobytes() + out)


def merged(meshes):
    """One mesh for each material, the skin first: the game puts the livery on the first."""
    out = []
    for material in sorted({m for m, _, _ in meshes}):
        same = [(v, t) for m, v, t in meshes if m == material]
        starts = np.cumsum([0] + [len(v) for v, _ in same])
        out.append((material, np.concatenate([v for v, _ in same]), np.concatenate([t + s for (_, t), s in zip(same, starts)])))
    return out


def shapes(source, geo, bones):
    parts = Parts(source)
    mod = {}
    for x in pickle.load(open(geo, 'rb')):
        if x['path'].startswith('PWMK1/PWMk1_') and 'collider' not in x['path'].lower():
            mod[x['path'].split('/')[-1]] = x
    legs = {path.split('/')[-1]: pair[1] for path, pair in pickle.load(open(bones, 'rb')).items()}
    close(parts)
    thicken_doors(parts)
    line_cockpit(parts)
    keep_cockpit(parts, mod)
    still, records = ([0, 0, 0], [0, 0, 0, 1]), []
    for name, meshes in parts.all.items():
        meshes = merged(meshes)
        if name.startswith('door_'):
            # The hinge runs along the outer edge of each door, which is where it lies highest.
            v = np.concatenate([v for _, v, _ in meshes])
            side = 1 if name.endswith('R') else -1
            outer = 'Out' in name
            x = side * (np.max if outer else np.min)(v[:, 0] * side)
            hinge = np.array([x, v[np.abs(v[:, 0] - x) < .01, 1].max(), 0])
            shift = np.eye(4)
            shift[:3, 3] = -hinge
            owner = 'PWMk1_fuselage_' + {'F': 'forward', 'K': 'tail'}.get(name[5], 'center')
            records.append(record('Mk1 ' + name, owner, 0, hinge, still[1], [(m, moved(v, shift), t) for m, v, t in meshes]))
        elif name.startswith('VTOL_PadCarrier_'):
            # The wheel is an object of its own on the leg's last bone, so that it can turn.
            v = meshes[0][1]
            low, high = v[:, :3].min(0), v[:, :3].max(0)
            middle = (low + high) / 2
            shift, bone = np.eye(4), np.linalg.inv(legs[name])
            shift[:3, 3] = -middle
            records.append(record('Mk1 wheel_' + name[-1], name, 0, (bone @ [*middle, 1])[:3], quaternion(bone[:3, :3]), [(m, moved(v, shift), t) for m, v, t in meshes]))
        elif name.startswith('VTOL_'):
            records.append(record(name, '', 0, *still, [(m, moved(v, np.linalg.inv(legs[name])), t) for m, v, t in meshes]))
        else:
            target = 'PWMk1_' + TWISTED.get(name, name)
            into = np.linalg.inv(mod[target]['m'])
            assert np.allclose(into[:3, :3] @ into[:3, :3].T, np.eye(3), atol=1e-4), target
            records.append(record(target, '', len(mod[target]['v']), *still, [(m, moved(v, into), t) for m, v, t in meshes]))
    print(len(records), 'shapes')
    return struct.pack('<IH', 0x53314B4D, len(records)) + b''.join(records)


def packed(image):
    """BC7 with every smaller size, bottom row first as Unity wants it."""
    image = image.convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
    size, data, w = image.width, b'', image.width
    while w >= 1:
        small = np.asarray(image if w == size else image.resize((w, w), Image.BOX))
        if w < 4:
            small = np.tile(small[:1, :1], (4, 4, 1))
        data += etcpak.compress_bc7(np.ascontiguousarray(small).tobytes(), max(w, 4), max(w, 4), None)
        w //= 2
    return struct.pack('<BHI', 7, size, len(data)) + data


def relief(path):
    """The game reads x from the alpha and y from the green."""
    r = np.asarray(Image.open(path).convert('RGB'))
    full = np.full_like(r[..., 0], 255)
    return Image.fromarray(np.dstack([full, r[..., 1], full, r[..., 0]]), 'RGBA')


def finishes(what):
    """The small sheet of plain finishes: colour, or metal in red and gloss in alpha."""
    cells = np.zeros((16, 16, 4), np.uint8)
    for k, name in enumerate(FINISHES):
        colour, metal, rough = SOLID[name]
        cells[k // 4 * 4:k // 4 * 4 + 4, k % 4 * 4:k % 4 * 4 + 4] = np.round(np.array([*colour, 1] if what == 'colour' else [metal, 0, 0, 1 - rough]) * 255)
    return Image.fromarray(cells[::-1].copy(), 'RGBA')


def write(path, data):
    with open(path, 'wb') as f:
        f.write(gzip.compress(data, 6, mtime=0))
    print(path.split('/')[-1], len(data) >> 10, 'KB')


def main(source, paint, geo, bones, folder, *wanted):
    if not wanted or 'shapes' in wanted:
        write(f'{folder}/shapes.bin', shapes(source, geo, bones))
    if not wanted or 'pictures' in wanted:
        for name in LIVERIES:
            write(f'{folder}/{name}.bin', packed(Image.open(f'{paint}/{name}.png').convert('RGB')))
        write(f'{folder}/relief.bin', packed(relief(f'{paint}/relief.png')))
        write(f'{folder}/gloss.bin', packed(Image.open(f'{paint}/gloss.png')))
        write(f'{folder}/shade.bin', packed(Image.open(f'{paint}/shade.png').convert('RGB').resize((2048, 2048), Image.BOX)))
        for what in 'colour', 'gloss':
            write(f'{folder}/finish_{what}.bin', packed(finishes(what)))


if __name__ == '__main__':
    main(*sys.argv[1:])
