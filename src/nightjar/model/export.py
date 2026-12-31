"""Writes the files that the plugin reads: python3 export.py <folder> [model] [pictures]. Run source.py and paint.py first.

The author's model already comes in parts named after the KR-67's. This joins it with the new engines, cuts both where the KR-67 has
parts that the author's doesn't, and moves everything DZ ahead, so that the wheels come to stand where the KR-67 has its own."""
import collections, os, pickle, struct, sys
import numpy as np
from PIL import Image
from scipy.spatial import ConvexHull, cKDTree
from engines import WORK, engines, flat, turn
from paint import COATED, FIN, INSIDE, OURS, on, patch

HERE = os.path.dirname(os.path.abspath(__file__))
for other in ('../../courier-fixes/model', '../../shared/model', '../../black-widow/model'):
    sys.path.append(os.path.join(HERE, other))
import pack  # noqa: E402
from meshes import picture, shape, simpler, text, tidy  # noqa: E402
from smooth import cut, merge  # noqa: E402

DZ = 2.75
SHEETS = ('skin', 'light')
LIGHT = 'Formation strip'
SIDES = (('L', -1), ('R', 1))

# What turns, besides the doors: the part, the author's piece, a point on its line, the line, and how far it may go.
SURFACES = {'inner': ('flap', 'flap_upper', (2.777, .106, -7.465), (1, 0, -.11), 18), 'outer': ('aileron', 'aileron', (4.152, .106, -7.617), (1, 0, -.11), 20),
            'fin': ('elevator', 'elevator', (2.003, .12, -7.23), (.048, 1, -.47), 18)}
# The leading edge of each half of the wing, from and to (x, z). A strip this deep behind it belongs to the KR-67's slats.
EDGES, DEEP = {'wing1': ((2.78, -2.62), (4.15, -4.34)), 'wing2': ((4.15, -4.34), (5.42, -5.87))}, .55
# Where the engine housings are cut into intake, engine and nozzle.
CUTS = -4.45, -7.7
# How far behind the skin its dark inside lies, and how much room there has to be behind that (m).
LINING, ROOM = .015, .03
# The KR-67's fins stand on a part of their own. Here only shots know it: a box at the foot of the fin (x, y, z from and to).
FOOT = (1.86, 2.16), (.12, .42), (-7.6, -6.1)

# How far the closed shapes for shots go, where a part's corners would reach into a part that it isn't joined to: least and most of
# x (outwards), y and z. The parts would push each other apart.
WIDE = 99.
REACH = {'intake': ((1.2, -WIDE, -WIDE), (2.76, WIDE, 1.05)), 'engine': ((1.2, -WIDE, -WIDE), (2.76, WIDE, WIDE)), 'nozzle': ((1.2, -WIDE, -WIDE), (2.76, .5, WIDE)),
         'elevator': ((0, .55, -WIDE), (WIDE, WIDE, WIDE)), 'gearbay': ((0, -WIDE, -6.2), (WIDE, WIDE, -4.75)), 'cockpit': ((-WIDE, -WIDE, -.4), (WIDE, WIDE, WIDE))}


def dressed(material, numbers, points):
    """Where a material's corners lie on the sheet."""
    if material in COATED:
        return flat(points[:, 0], points[:, 2])
    if material == 'Flight fin paint':
        return on(FIN, np.stack([(points[:, 2] + 10.6) / 5.2, points[:, 1] / 2.1], 1))
    return patch(numbers[material], len(points))


def replaced(part, material, centre):
    """Whether a triangle belongs to the author's engine boxes, which engines.py replaces. The ramp under the forebody stays."""
    x, y, z = np.abs(centre[:, 0]), centre[:, 1], centre[:, 2]
    gone = (x > 1.16) & (x < 2.9) & (z < -1.9) & (y < -.055)
    if part.startswith(('engine', 'intake', 'nozzle')) and material not in ('Blue titanium', 'Thermal RCC'):
        gone |= (x > 1.16) & (z < -1.9) & (y < .09)
    if part.startswith(('intake', 'wingRoot')):
        gone &= ~((y > -.21) & (z > (-3.4 if material == 'Duct soot' else -2.95)))
    return gone


def slats(mesh, half, sign):
    """The strip behind the leading edge, and the rest."""
    (x0, z0), (x1, z1) = EDGES[half]
    shift = lambda v, way: np.c_[v[:, :2], v[:, 2] - way * (z0 + (v[:, 0] * sign - x0) * (z1 - z0) / (x1 - x0) - DEEP)]
    rest, strip = cut((shift(mesh[0], 1), *mesh[1:]), 2, 0.)
    return (shift(strip[0], -1), *strip[1:]), (shift(rest[0], -1), *rest[1:])


def gathered():
    """All meshes by part, holder and sheet, still in the author's places, and what turns: name, part, the KR-67's own door, point, line, angle."""
    hinges, materials, meshes = pickle.load(open(f'{WORK}/author.pkl', 'rb'))
    numbers = {m[0]: i for i, m in enumerate(materials + OURS)}
    sets, moving = collections.defaultdict(list), []
    for name, (x, y, z, angle, *_) in hinges.items():
        if '|' in name:
            door, part, source = name.split('|')
            moving.append((door.split('_')[1], part, source, (x, y, z), (0, 0, 1), angle))
    for name, (part, _, at, line, angle) in SURFACES.items():
        moving += [(f'{name}_{side}', f'{part}_{side}', '', np.multiply(at, (s, 1, 1)), np.multiply(line, (1, 1, s) if name != 'fin' else (s, 1, 1)), angle) for side, s in SIDES]
    owner = {name: part for name, part, *_ in moving}
    visible = {f'{piece}_{side}_visible': f'{name}_{side}' for name, (_, piece, *_) in SURFACES.items() for side, _ in SIDES}

    for name, material, points, normals, triangles in meshes:
        if '@' in name or '|' in name or '#' in name or 'amage' in name or 'Gear_' in name or 'Booster' in name:
            continue
        triangles = triangles[~replaced(name, material, points[triangles].mean(1))]
        mesh = points, normals, dressed(material, numbers, points), triangles
        holder = visible.get(name) or (name.split('_')[1] if name.startswith('NightjarHinge_') else '')
        part = owner[holder] if holder else '$' if name == 'Root' else name
        sheet = 'light' if material == LIGHT and part.startswith(('cockpit', 'elevator')) else 'skin'
        if sheet == 'light' and part == 'cockpit':
            left, right = cut(mesh, 0, 0.)
            sets[part, 'light_L', sheet].append(left)
            sets[part, 'light_R', sheet].append(right)
        elif part[:-2] in EDGES:
            strip, rest = slats(mesh, part[:-2], -1 if part.endswith('L') else 1)
            sets[f'{part[:-2]}_F{part[-1]}', '', sheet].append(strip)
            sets[part, '', sheet].append(rest)
        else:
            sets[part, holder, sheet].append(mesh)

    for name, material, (points, normals, uv, triangles) in engines():
        side = name[-1]
        uv = uv if material == 'Blue titanium' else on(INSIDE, uv) if material == 'inside' else patch(numbers[material], len(points))
        z = points[triangles, 2].mean(1)
        for part, here in (('intake', z > CUTS[0]), ('engine', (z <= CUTS[0]) & (z > CUTS[1])), ('nozzle', z <= CUTS[1])):
            if name.startswith('duct'):
                here = np.full(len(z), part == 'intake')     # the duct reaches into the engine, but nobody sees where it ends
            elif name.startswith('jet'):
                here = np.full(len(z), part == 'nozzle')
            sets[f'{part}_{side}', '', 'skin'].append((points, normals, uv, triangles[here]))
    return sets, moving, numbers


def spread(points, triangles, step=.03):
    """Points all over the triangles, no further apart than a step: where they are, which way their triangle faces, and which it is."""
    a, b, c = (points[triangles[:, i]] for i in range(3))
    across = np.cross(b - a, c - a)
    faces = across / (np.linalg.norm(across, axis=1, keepdims=True) + 1e-12)
    rows = np.ceil(np.max([np.linalg.norm(b - a, axis=1), np.linalg.norm(c - a, axis=1), np.linalg.norm(c - b, axis=1)], axis=0) / step).astype(int) + 1
    places, which = [], []
    for count in np.unique(rows):
        of = np.flatnonzero(rows == count)
        i, j = np.array([(i, j) for i in range(count + 1) for j in range(count + 1 - i)]).T / count
        places.append((a[of, None] + (b - a)[of, None] * i[:, None] + (c - a)[of, None] * j[:, None]).reshape(-1, 3))
        which.append(np.repeat(of, len(i)))
    which = np.concatenate(which)
    return np.concatenate(places), faces[which], which


def skins(meshes):
    """The whole hull's surface, to look up what is on the far side of a skin."""
    places, faces, _ = zip(*(spread(v, turn(v, n, t)) for v, n, _, t in meshes))
    return cKDTree(np.concatenate(places)), np.concatenate(faces)


def roomy(points, triangles, hull, depth):
    """Which triangles have no skin that faces the other way within this depth behind them."""
    tree, faces = hull
    places, own, which = spread(points, triangles)
    thin = np.zeros(len(triangles), bool)
    for at, face, of, near in zip(places, own, which, tree.query_ball_point(places, depth)):
        if not thin[of] and near:
            thin[of] = ((faces[near] @ face < -.3) & ((tree.data[near] - at) @ face < .002)).any()
    return ~thin


def lined(mesh, dark, hull):
    """With a dark inside, which shows when the part beside this one is shot off. Where the hull is thin, the inside would show on its far side."""
    v, n, _, t = simpler(*mesh, .008)
    t = t[roomy(v, turn(v, n, t), hull, LINING + ROOM)] if len(t) else t
    if not len(t):
        return mesh
    return merge([mesh, (v - n * LINING, -n, np.tile(dark, (len(v), 1)), t[:, ::-1])])


def levels(mesh, hull, dark):
    """The mesh for three distances. A part of the hull, for which the whole hull's surface is given, gets a dark inside."""
    near = tidy(*mesh)
    mid = simpler(*near, .012)
    mid = mid if len(mid[3]) else near
    far = simpler(*mid, .05)
    far = far if len(far[3]) else mid
    return (lined(near, dark, hull) if hull else near), mid, far


def solid(points, shrink=.985):
    """A closed shape round a part for shots and crashes, a little smaller than what is seen, so that neighbours don't push each other."""
    hull = ConvexHull(points)
    v, t = points[hull.vertices], np.searchsorted(hull.vertices, hull.simplices)
    v = (v - v.mean(0)) * shrink + v.mean(0)
    out = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where((out * hull.equations[:, :3]).sum(1, keepdims=True) < 0, t[:, ::-1], t)
    for error in (.01, .02, .04, .08):
        small = simpler(v, np.zeros_like(v), np.zeros((len(v), 2)), t, error)
        if len(small[3]) <= 200:                       # the game's physics takes 255 at most
            break
    return small[0], small[3]


def solids(sets):
    points = collections.defaultdict(list)
    for (part, holder, _), meshes in sets.items():
        if not holder.startswith(('Bay', 'Gear')):
            points[part] += [m[0][np.unique(m[3])] for m in meshes]
    out = {}
    for part, all_ in points.items():
        name, side = (part[:-2], -1 if part.endswith('L') else 1) if part[-2:] in ('_L', '_R') else (part, 1)
        all_ = np.concatenate(all_) * [side, 1, 1]
        out[part] = solid((np.clip(all_, *REACH[name]) if name in REACH else all_) * [side, 1, 1])
    for side, s in SIDES:
        out['tail_' + side] = solid(np.array([(s * x, y, z) for x in FOOT[0] for y in FOOT[1] for z in FOOT[2]]), 1)
    return out


def model():
    sets, moving, numbers = gathered()
    ahead = np.array([0, 0, DZ])
    pieces = [(key, merge(meshes)) for key, meshes in sets.items() if any(len(m[3]) for m in meshes)]
    data, total = struct.pack('<4si', b'NJ72', len(pieces)), np.zeros(3, int)
    hull = skins([(v + ahead, *rest) for (_, holder, _), (v, *rest) in pieces if not holder.startswith(('Bay', 'Gear'))])
    for (part, holder, sheet), (v, n, uv, t) in pieces:
        shapes = levels((v + ahead, n, uv, turn(v, n, t)), hull if sheet == 'skin' and not holder and part != 'cockpit' else None, patch(numbers['dark'], 1)[0])
        total += [len(s[3]) for s in shapes]
        data += text(part) + text(holder) + struct.pack('<B', SHEETS.index(sheet)) + b''.join(shape(*s) for s in shapes)
    data += struct.pack('<i', len(moving))
    for name, part, source, at, line, angle in moving:
        data += text(name) + text(part) + text(source) + np.r_[at + ahead, line / np.linalg.norm(line), angle].astype('<f4').tobytes()
    closed = solids(sets)
    data += struct.pack('<i', len(closed))
    for part, (v, t) in closed.items():
        data += text(part) + struct.pack('<ii', len(v), t.size) + (v + ahead).astype('<f4').tobytes() + t.astype('<u2').tobytes()
    print(len(pieces), 'pieces with', total, 'triangles,', len(closed), 'solids')
    return data


if __name__ == '__main__':
    folder, which = sys.argv[1], sys.argv[2:] or ['model', 'pictures']
    os.makedirs(folder, exist_ok=True)
    if 'model' in which:
        pack.write(f'{folder}/shapes.bin', model())
    if 'pictures' in which:
        load = lambda name: Image.open(f'{WORK}/{name}.png').convert('RGBA')
        pack.write(f'{folder}/colour.bin', picture(load('colour')))
        pack.write(f'{folder}/relief.bin', pack.relief(load('relief')))
        pack.write(f'{folder}/gloss.bin', picture(load('gloss')))
