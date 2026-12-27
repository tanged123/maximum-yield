"""Packs everything the plugin shows into the files it reads: python3 export.py <folder> [model] [pictures]. See Model.cs and Picture.cs."""
import os, pickle, struct, sys
import numpy as np
from PIL import Image
from scipy.spatial import ConvexHull
from archive import WORK
from gear import movement
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../courier-fixes/model'))
import pack  # noqa: E402
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
from meshes import picture, shape, simpler, text, tidy  # noqa: E402

PICTURES = ('widow', 'ghost', 'raptor', 'heritage')
SHEETS = ('skin', 'canopy', 'glass', 'light')

# An unused spot of the sheet, painted dark for the inside of the hull: row, column, half its size in pixels.
DARK = (3724, 2398, 240)

# The parts whose shape differs so much from the KR-67's that shots have to be able to hit the new one: how far forward the
# solid shape goes, and how wide it is of the visible part, so that it doesn't touch parts it isn't joined to.
SOLID = {'elevator_L': (0, 1), 'elevator_R': (0, 1), 'tail_L': (-4.6, .8), 'tail_R': (-4.6, .8), 'tail': (-4.4, .55)}


def opened(name, colour):
    image = Image.open(f'{WORK}/{name}.png').convert('RGBA')
    row, column, half = DARK
    image.paste(colour, (column - half, row - half, column + half, row + half))
    return image


def lined(mesh, inner):
    """With a dark inside, which shows when the part beside this one is shot off."""
    v, n, uv, t = mesh
    w, m, _, s = inner
    row, column, _ = DARK
    return np.r_[v, w - m * .004], np.r_[n, -m], np.r_[uv, np.tile([[column / 4096, 1 - row / 4096]], (len(w), 1))], np.r_[t, s[:, ::-1] + len(v)]


def strips(pieces):
    """The glowing strips for formation flying at night, laid on the skin: part, holder, and the four corners as seen from the side (y, z)."""
    out = []
    for side, sign in (('L', -1), ('R', 1)):
        for part, holder, (y0, y1), (z0, z1) in (('cockpit', '', (-.05, .03), (5.55, 6.35)), ('elevator_' + side, 'hinge', (.62, .70), (-7.95, -7.15))):
            v, _, _, t = next(p['near'] for p in pieces if p['part'] == part and p['holder'] == holder and p['sheet'] == 'skin')
            a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
            face = np.cross(b - a, c - a)
            points, normals = [], []
            for z in np.linspace(z0, z1, 9):
                for y in (y0, y1):
                    d = np.stack([b[:, 1:] - a[:, 1:], c[:, 1:] - a[:, 1:]], 2)
                    full = np.abs(np.linalg.det(d)) > 1e-10
                    k = np.full((len(t), 2), -1.)
                    k[full] = np.linalg.solve(d[full], (np.array([y, z]) - a[full, 1:])[..., None])[..., 0]
                    hit = (k.min(1) > -1e-6) & (k.sum(1) < 1 + 1e-6)
                    x = a[:, 0] + k[:, 0] * (b - a)[:, 0] + k[:, 1] * (c - a)[:, 0]
                    i = np.where(hit)[0][np.argmax(x[hit] * sign)]
                    n = face[i] / np.linalg.norm(face[i])
                    n = n * (1 if n[0] * sign > 0 else -1)
                    points.append(np.array([x[i], y, z]) + n * .004)
                    normals.append(n)
            t = np.array([q for i in range(0, 16, 2) for q in ((i, i + 1, i + 2), (i + 1, i + 3, i + 2))])
            points, normals = np.array(points), np.array(normals)
            out_ = np.cross(points[t[:, 1]] - points[t[:, 0]], points[t[:, 2]] - points[t[:, 0]])
            t = np.where((out_ * normals[t[:, 0]]).sum(1, keepdims=True) < 0, t[:, ::-1], t)
            mesh = (points, normals, np.full((len(points), 2), .5), t)
            out.append(dict(part=part, holder=f'light_{side}', sheet='light', near=mesh, mid=mesh))
    return out


def levels(p):
    if p['sheet'] == 'light':
        return p['near'], p['near'], p['near']
    near, mid = tidy(*p['near']), tidy(*p['mid'])
    far = simpler(*mid, .05)
    if len(far[3]) == 0:
        far = mid
    if p.get('hull') and p['part'] != 'cockpit':
        near, mid = lined(near, mid), lined(mid, mid)
    return near, mid, far


def solid_points(pieces, part):
    front, wide = SOLID[part]
    points = np.concatenate([p['mid'][0] for p in pieces if p['part'] == part])
    points = points[points[:, 2] < front]
    middle = (points[:, 0].min() + points[:, 0].max()) / 2
    return np.c_[middle + (points[:, 0] - middle) * wide, points[:, 1:]]


def solid(pieces, part):
    points = solid_points(pieces, part)
    hull = ConvexHull(points)
    v, t = points[hull.vertices], np.searchsorted(hull.vertices, hull.simplices)
    out = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where((out * hull.equations[:, :3]).sum(1, keepdims=True) < 0, t[:, ::-1], t)
    v, _, _, t = simpler(v, np.zeros_like(v), np.zeros((len(v), 2)), t, .02)
    return text(part) + struct.pack('<ii', len(v), t.size) + v.astype('<f4').tobytes() + t.astype('<u2').tobytes()


def model():
    """The pieces in three levels of detail, hinge lines, solid shapes, and the landing gear's movement."""
    pieces, hinges = pickle.load(open(f'{WORK}/pieces.pkl', 'rb'))
    pieces += strips(pieces)
    data, total = struct.pack('<4si', b'BW23', len(pieces)), np.zeros(3, int)
    for p in pieces:
        shapes = levels(p)
        total += [len(s[3]) for s in shapes]
        data += text(p['part']) + text(p['holder']) + struct.pack('<B', SHEETS.index(p['sheet'])) + b''.join(shape(*s) for s in shapes)
    data += struct.pack('<i', len(hinges))
    for name, (at, line) in hinges.items():
        data += text(name) + np.r_[at, line].astype('<f4').tobytes()
    data += struct.pack('<i', len(SOLID)) + b''.join(solid(pieces, part) for part in SOLID)
    moves, rise, middle = movement()
    fold, press = next(iter(moves.values()))
    data += struct.pack('<iii', len(moves), len(fold), len(press))
    for name, (fold, press) in moves.items():
        data += text(name) + fold.astype('<f4').tobytes() + press.astype('<f4').tobytes()
    for tyre in ('Tire_01', 'Tire_02', 'Tire_03'):
        data += middle[tyre].astype('<f4').tobytes() + rise[tyre].astype('<f4').tobytes()
    print(len(pieces), 'pieces with', total, 'triangles')
    return data


if __name__ == '__main__':
    folder, which = sys.argv[1], sys.argv[2:] or ['model', 'pictures']
    os.makedirs(folder, exist_ok=True)
    if 'model' in which:
        pack.write(f'{folder}/shapes.bin', model())
    if 'pictures' in which:
        for name in PICTURES:
            pack.write(f'{folder}/{name}.bin', picture(opened(name, (16, 17, 18, 255))))
        pack.write(f'{folder}/relief.bin', pack.relief(opened('relief', (128, 128, 255, 255))))
        for name in ('gloss', 'gloss_heritage'):
            pack.write(f'{folder}/{name}.bin', picture(opened(name, (0, 0, 0, 60)).resize((2048, 2048), Image.BOX)))
