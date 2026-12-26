"""Packs everything the plugin shows into the files it reads: python3 export.py <folder> [model] [pictures]. See Model.cs and Picture.cs."""
import ctypes, os, pickle, struct, sys
import etcpak
import meshoptimizer
import numpy as np
from PIL import Image
from scipy.spatial import ConvexHull
from archive import WORK
from gear import movement
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../courier-fixes/model'))
import pack  # noqa: E402

PICTURES = ('widow', 'ghost', 'raptor', 'heritage')
SHEETS = ('skin', 'canopy', 'glass', 'light')

# An unused spot of the sheet, painted dark for the inside of the hull: row, column, half its size in pixels.
DARK = (3724, 2398, 240)

# The parts whose shape differs so much from the KR-67's that shots have to be able to hit the new one: how far forward the
# solid shape goes, and how wide it is of the visible part, so that it doesn't touch parts it isn't joined to.
SOLID = {'elevator_L': (0, 1), 'elevator_R': (0, 1), 'tail_L': (-4.6, .8), 'tail_R': (-4.6, .8), 'tail': (-4.4, .55)}


def picture(image):
    """As pack.texture does, but BC7, which keeps smooth paint free of coloured blocks."""
    size, data = image.width, b''
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    w = size
    while w >= 1:
        small = np.asarray(image if w == size else image.resize((w, w), Image.BOX))
        if w < 4:
            small = np.tile(small[:1, :1], (4, 4, 1))
        data += etcpak.compress_bc7(np.ascontiguousarray(small).tobytes(), max(w, 4), max(w, 4), None)
        w //= 2
    return struct.pack('<BHI', 7, size, len(data)) + data


def opened(name, colour):
    image = Image.open(f'{WORK}/{name}.png').convert('RGBA')
    row, column, half = DARK
    image.paste(colour, (column - half, row - half, column + half, row + half))
    return image


def tangents(v, n, uv, t):
    """Along the picture's x on each corner, and which way its y goes. Corners where mirrored halves meet must be apart already."""
    a, b = v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]
    c, d = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]
    area = c[:, 0] * d[:, 1] - d[:, 0] * c[:, 1]
    turn = np.where(area < 0, -1., 1.)[:, None]
    along, up = (a * d[:, 1:] - b * c[:, 1:]) * turn, (b * c[:, :1] - a * d[:, :1]) * turn
    x, y = np.zeros_like(v), np.zeros_like(v)
    for k in range(3):
        np.add.at(x, t[:, k], along)
        np.add.at(y, t[:, k], up)
    x -= n * (x * n).sum(1, keepdims=True)
    size = np.linalg.norm(x, axis=1, keepdims=True)
    spare = np.cross(n, np.where(np.abs(n[:, 1:2]) < .9, [[0, 1, 0]], [[1, 0, 0]]))
    x = np.where(size > 1e-12, x / np.maximum(size, 1e-12), spare / np.maximum(np.linalg.norm(spare, axis=1, keepdims=True), 1e-9))
    return np.c_[x, np.where((np.cross(n, x) * y).sum(1) < 0, -1., 1.)]


def tidy(v, n, uv, t):
    """Shares equal corners, but keeps those apart where the picture is mirrored, and drops triangles without a face."""
    a, b = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]
    hand = np.repeat(a[:, 0] * b[:, 1] - b[:, 0] * a[:, 1] < 0, 3)
    corners = np.c_[v[t.ravel()], n[t.ravel()], uv[t.ravel()]]
    _, first, index = np.unique(np.c_[corners[:, :3].round(4), corners[:, 3:6].round(2), corners[:, 6:].round(5), hand], axis=0, return_index=True, return_inverse=True)
    t = index.reshape(-1, 3)
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    used, t = np.unique(t, return_inverse=True)
    corners = corners[first][used]
    return corners[:, :3], corners[:, 3:6], corners[:, 6:], t.reshape(-1, 3)


def simpler(v, n, uv, t, error):
    """For far away: fewer triangles, no further than `error` metres off."""
    floats, whole, size = ctypes.POINTER(ctypes.c_float), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t
    # The wrapper leaves out what the function takes, and without that ctypes passes sizes and fractions wrongly.
    function = meshoptimizer.simplifier.lib.meshopt_simplifyWithAttributes
    function.argtypes = [whole, whole, size, floats, size, size, floats, size, floats, size, ctypes.POINTER(ctypes.c_ubyte), size, ctypes.c_float, ctypes.c_uint, floats]
    function.restype = size
    index, out = t.ravel().astype('u4'), np.zeros(t.size, 'u4')
    looks = np.ascontiguousarray(np.c_[n, uv], 'f4')
    count = meshoptimizer.simplify_with_attributes(out, index, np.ascontiguousarray(v, 'f4'), looks, np.array([.004, .004, .004, .1, .1], 'f4'),
                                                   target_index_count=0, target_error=error, options=meshoptimizer.SIMPLIFY_ERROR_ABSOLUTE)
    used, t = np.unique(out[:count], return_inverse=True)
    return v[used], n[used], uv[used], t.reshape(-1, 3)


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


def text(s):
    return struct.pack('<B', len(s)) + s.encode()


def shape(v, n, uv, t):
    assert len(v) < 65536
    return struct.pack('<ii', len(v), t.size) + np.c_[v, n, uv, tangents(v, n, uv, t)].astype('<f4').tobytes() + t.astype('<u2').tobytes()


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
