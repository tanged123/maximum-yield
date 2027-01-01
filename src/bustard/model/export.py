"""Writes the files that the plugin reads: python3 export.py <folder> [model] [pictures]. README.md says what it reads.

The model has its own parts. This shares them out among the CI-22's parts, cuts the hull, the wings and the tail where the CI-22 has a
joint, and moves everything by SHIFT, so that the balance point lies near the aircraft's own origin."""
import collections, itertools, os, pickle, struct, sys
import numpy as np
from PIL import Image
from scipy.optimize import linprog
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import ConvexHull

HERE = os.path.dirname(os.path.abspath(__file__))
for other in ('../../courier-fixes/model', '../../shared/model', '../../black-widow/model'):
    sys.path.append(os.path.join(HERE, other))
import pack  # noqa: E402
from meshes import picture, shape, simpler, text, tidy  # noqa: E402
from smooth import cut, merge  # noqa: E402

WORK = os.environ.get('BUSTARD_WORK', '.')
SHIFT = np.array([0, 0, .2])
SHEETS = ('skin', 'metal', 'light', 'glass', 'cabin')
MATERIALS = {'UC48_Skin_Columbia': 'skin', 'UC48_Mech': 'metal', 'UC48_Cockpit': 'cabin', 'UC48_Glass': 'glass', 'UC48_Lamp': 'light'}
SIDES = (('L', -1), ('R', 1))
WIDE = 99.

# The piece, and the part and holder that carry it. {s} is the side. A list is cut: each entry is the upper end along an axis, and what
# carries the piece below it. Pieces that aren't here stay away: needles, the screen and the inside of the glass, which only the
# author's own cockpit view needs, and the author's gun mounts, because the guns are the game's.
OWNERS = {
    'Fuselage_Mid': [(1, -1., ('fuselage', '')), (1, .8, [(2, .95, ('$', '')), (2, WIDE, ('cockpit_R', ''))]), (1, WIDE, ('intake', ''))],
    'Hold_Interior': ('$', ''), 'Ramp': ('fuselage', 'ramp'), 'SillLeg_{s}': ('fuselage', ''),
    'Fuselage_Cockpit': [(2, 2.72, ('cockpit_R', '')), (2, WIDE, ('cockpit_F', ''))], 'CrewDoor_{s}': ('cockpit_F', ''),
    'Fuselage_Nose': ('nose', ''), 'SensorBall': ('nose', 'ball'), 'NoseFork': ('cockpit_F', 'leg_F'), 'NoseWheel': ('cockpit_F', 'wheel_F'),
    'SideDoor_{s}': ('pylon_{s}', 'door_{s}'),
    'Wing_Inner_{s}': ('wing1_{s}', ''), 'Strut_{s}': ('wing1_{s}', ''), 'Pylon_In_{s}': ('wing2_{s}', ''), 'Pylon_Out_{s}': ('wing3_{s}', ''),
    'Wing_Outer_{s}': 'wing', 'Flap_In_Fore_{s}': ('flap_{s}', 'flapfore_{s}'), 'Flap_In_Aft_{s}': ('flap_{s}', 'flapaft_{s}'),
    'Flap_Out_Fore_{s}': ('aileron_{s}', 'outfore_{s}'), 'Flap_Out_Aft_{s}': ('aileron_{s}', 'outaft_{s}'), 'Spoiler_{s}': ('wing2_{s}', 'spoiler_{s}'),
    'Nacelle_{s}': ('propHub_{s}', ''), 'PropHub_{s}': ('propHub_{s}', 'prop_{s}'),
    'Stub_{s}': ('nacelle_{s}', ''), 'MainLinkUp_{s}': ('nacelle_{s}', ''), 'MainAxle_{s}': ('nacelle_{s}', 'leg_{s}'), 'MainLinkLow_{s}': ('nacelle_{s}', 'leg_{s}'),
    'MainWheel_{s}': ('nacelle_{s}', 'wheel_{s}'),
    'Fuselage_Tail': [(0, 0, ('tailboom_L', '')), (0, WIDE, ('tailboom_R', ''))], 'TailCap': [(0, 0, ('tailboom_L', '')), (0, WIDE, ('tailboom_R', ''))],
    'AftDoor': ('tailboom_R', 'aftdoor'),
    'Fin': [(2, -5., [(0, 0, 'back_L'), (0, WIDE, 'back_R')]), (2, WIDE, [(0, 0, ('vstab2_L', '')), (0, WIDE, ('vstab2_R', ''))])],
    'Rudder': [(0, 0, ('rudder_L', 'rudder_L')), (0, WIDE, ('rudder_R', 'rudder_R'))],
    'Rudder_Aft': [(0, 0, ('rudder_L', 'rudderaft_L')), (0, WIDE, ('rudder_R', 'rudderaft_R'))],
    'Tailplane_{s}': ('hstab', ''), 'Elevator_{s}': ('elevator', 'elevator'),
    'Cockpit_Interior': ('cockpit_F', 'cabin'), 'Column_{s}': ('cockpit_F', 'cabin'), 'Yoke_{s}': ('cockpit_F', 'cabin'), 'Pedal_1': ('cockpit_F', 'cabin'),
    'Pedal_2': ('cockpit_F', 'cabin'), 'Throttles': ('cockpit_F', 'cabin'),
}
OWNERS['Fin'][0] = (2, -5., [(0, 0, ('vstab1_L', '')), (0, WIDE, ('vstab1_R', ''))])
OWNERS |= {f'PropBlade_{{s}}_{i}': ('propHub_{s}', f'blade_{{s}}_{i}') for i in range(1, 5)}
# Four lift blowers under each outer wing. Folded, their blades belong to the wing. A second set stands out and turns.
BLOWERS = {1: 'wing2', 2: 'wing2', 3: 'wing3', 4: 'wing3'}
OWNERS |= {f'LiftHub_{{s}}{i}': (f'{part}_{{s}}', f'blower_{{s}}{i}') for i, part in BLOWERS.items()}
OWNERS |= {f'LiftBlade_{{s}}{i}_{k}': 'blower' for i in BLOWERS for k in range(1, 6)}


# The metal sheet is made of bands of one colour each. The author paints the blowers white with red tips, the large propellers dark with
# yellow ones. Here all of them look alike: from the band between the first two heights, the paint moves up by the third.
LIKE_THE_LARGE = ((.1172, .1484, .0312), (.0469, .0586, -.0117))


def filled(owner, s):
    if isinstance(owner, str):
        return owner.replace('{s}', s)
    if isinstance(owner, tuple):
        return tuple(filled(x, s) if isinstance(x, (str, tuple, list)) else x for x in owner)
    return [filled(x, s) for x in owner]


OWNERS = {name.replace('{s}', s): filled(owner, s) for name, owner in OWNERS.items() for s in 'LR'}

# What turns: the holder, the part, what carries its axis, a point on it, the axis, and how far it goes.
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
MOVERS = [('cabin', 'cockpit_F', '', (0, -.3, 3.2), Z, 0), ('ball', 'nose', '', (0, -1.33, 5.19), Y, 0), ('leg_F', 'cockpit_F', '', (0, -1.66, 4.8), Y, 0),
          ('wheel_F', 'cockpit_F', '', (0, -1.66, 4.78), X, 0), ('ramp', 'fuselage', '', (0, -1.37, -2.95), X, 26), ('aftdoor', 'tailboom_R', '', (0, .32, -7.65), X, 22),
          ('elevator', 'elevator', '', (0, 2.62, -8.121), X, 25)]
for side, s in SIDES:
    out = (.993, -.05 * s, .115 * s)
    MOVERS += [(f'door_{side}', f'pylon_{side}', '', (s, -.39, -1.95), Z, 0), (f'flapfore_{side}', f'flap_{side}', '', (1.12 * s, .667, -.776), X, 25),
               (f'flapaft_{side}', f'flap_{side}', f'flapfore_{side}', (1.12 * s, .733, -1.118), X, 20),
               (f'outfore_{side}', f'aileron_{side}', '', (4.26 * s, .664, -.77), out, 25), (f'outaft_{side}', f'aileron_{side}', f'outfore_{side}', (4.26 * s, .73, -1.111), out, 20),
               (f'spoiler_{side}', f'wing2_{side}', '', (4.85 * s, 1.009, -.35), (.993, -.07 * s, .08 * s), 45),
               (f'prop_{side}', f'propHub_{side}', '', (2.66 * s, .41, 2.54), Z, 0), (f'leg_{side}', f'nacelle_{side}', '', (1.78 * s, -1.55, -.64), X, 0),
               (f'wheel_{side}', f'nacelle_{side}', '', (1.78 * s, -1.55, -.64), X, 0), (f'rudder_{side}', f'rudder_{side}', '', (0, .76, -6.897), (0, .89, -.45), 25),
               (f'rudderaft_{side}', f'rudder_{side}', f'rudder_{side}', (0, .76, -7.569), (0, .93, -.36), 20)]
    MOVERS += [(f'blade_{side}_{i}', f'propHub_{side}', '', (2.66 * s, .41, 2.54), line, 0) for i, line in enumerate(((1, 1, 0), (-1, 1, 0), (-1, -1, 0), (1, -1, 0)), 1)]
    MOVERS += [(f'{kind}_{side}{i}', f'{part}_{side}', '', (x * s, y, 1.44), Z, 0) for (i, part), (x, y) in zip(BLOWERS.items(), ((4.59, .74), (5.72, .68), (6.85, .62), (7.98, .56)))
               for kind in ('blower', 'fan')]
    # The folded blades of one part of the wing come and go together.
    MOVERS += [(f'folded_{i}_{side}', f'wing{i}_{side}', '', (5.5 * s, .7, 1.2), Z, 0) for i in (2, 3)]

# How far the closed shapes for shots go, where a part would reach into one that it isn't joined to. They would push each other apart.
# Least and most of x (outwards), y and z. A part with a whole box has nothing of its own to wear.
REACH = {'$': ((-1.02, -.95, -2.9), (1.02, .75, .9)), 'cockpit_R': ((-1.02, -WIDE, .98), (1.02, .75, 2.7)), 'cockpit_F': ((-1.02, -1.45, 2.75), (1.02, WIDE, 4.45)),
         'fuselage': ((-1.02, -WIDE, -2.9), (1.02, -1., .9)), 'intake': ((-.8, .8, -2.2), (.8, WIDE, .9)), 'wing1': ((1.08, .6, -WIDE), (4.15, WIDE, WIDE)),
         'wing2': ((4.25, .55, -WIDE), (5.95, WIDE, WIDE)), 'wing3': ((6.05, .5, -WIDE), (8.25, WIDE, WIDE)), 'wingtip': ((8.35, -WIDE, -WIDE), (WIDE, WIDE, WIDE)),
         'propHub': ((2.1, -WIDE, .8), (3.2, WIDE, 2.4)), 'nacelle': ((1.08, -WIDE, -WIDE), (1.7, -1., WIDE)), 'pylon': ((1.03, -.9, -WIDE), (WIDE, .3, WIDE)),
         'tailboom': ((.03, -WIDE, -8.5), (WIDE, .7, -3.05)), 'vstab1': ((.01, .8, -WIDE), (WIDE, 2.4, -5.1)), 'vstab2': ((.01, .8, -4.9), (WIDE, WIDE, WIDE)),
         'rudder': ((.01, .85, -WIDE), (WIDE, 2.3, -7.05)), 'hstab': ((-WIDE, 2.5, -8.05), (WIDE, WIDE, WIDE)), 'elevator': ((-WIDE, -WIDE, -WIDE), (WIDE, WIDE, -8.15))}
# Pairs that would push each other apart if they touched: those without a joint. "tools: check" below lists them.
JOINTS = """propHub-wing1 propHub-$ cockpit_R-$ cockpit_R-fuselage cockpit_R-wing1 cockpit_F-cockpit_R cockpit_F-$ cockpit_F-fuselage nose-cockpit_F nose-cockpit_R fuselage-$ pylon-fuselage pylon-$
intake-$ intake-cockpit_R wing1-$ wing1-fuselage wing2-wing1 wing2-nacelle wing2-$ wing2-intake wing3-wing2 wing3-wing1 wing3-nacelle wingtip-wing3 aileron-wing3 aileron-wing2 flap-wing1 nacelle-wing1 nacelle-$
nacelle-fuselage tailboom-nacelle tailboom-wing1 tailboom-wing2 tailboom-$ tailboom-fuselage tailboom-tailboom vstab1-tailboom vstab1-nacelle vstab1-vstab1 rudder-vstab1 rudder-tailboom hstab-vstab1
hstab-tailboom elevator-hstab elevator-vstab1 vstab2-tailboom vstab2-vstab1 rudder-rudder vstab2-vstab2""".split()


def plain(path):
    return path.split('/')[-1].replace('BS_UC48_', '')


def bare(part):
    return part[:-2] if part[-2:] in ('_L', '_R') and part != 'cockpit_R' else part


def turn(v, n, t):
    """Triangles clockwise as seen from outside, as the game wants them."""
    facing = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    return np.where(((facing * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)


def shared(mesh, owner):
    """The mesh, cut as its entry in OWNERS says, with what carries each piece."""
    if isinstance(owner, tuple):
        return [(owner, mesh)]
    out, left = [], mesh
    for axis, end, inside in owner:
        if end == WIDE:
            piece = left
        else:
            piece, left = cut(left, axis, end)
        if len(piece[3]):
            out += shared(piece, inside)
    return out


def standing(mesh, pivot, middle):
    """A blower's folded blade, turned out by 90 degrees about its root."""
    v, n, uv, t = mesh
    out = pivot[:2] - middle[:2]
    out = np.r_[out / np.linalg.norm(out), 0]
    axis = np.cross((0, 0, -1), out)                   # folded it points back, standing it points outwards
    k = np.array([(0, -axis[2], axis[1]), (axis[2], 0, -axis[0]), (-axis[1], axis[0], 0)])
    turned = np.eye(3) + k + k @ k
    return (v - pivot) @ turned.T + pivot, n @ turned.T, uv, t


def repainted(uv):
    """A blower's places on the metal sheet, moved to the large propellers' colours. The sheet repeats beyond its edges."""
    out, height = uv.copy(), uv[:, 1] % 1
    for low, high, by in LIKE_THE_LARGE:
        out[(height > low) & (height < high), 1] += by
    return out


def gathered():
    """All meshes by part, holder and sheet, still in the model's own places."""
    pieces, materials = pickle.load(open(f'{WORK}/shape.pkl', 'rb'))
    sets, seen = collections.defaultdict(list), set()
    pivots = {plain(p['path']): np.asarray(p['m'])[:3, 3] for p in pieces}
    for p in pieces:
        name, m = plain(p['path']), np.asarray(p['m'])
        if name not in OWNERS:
            continue
        seen.add(name)
        v, n = np.asarray(p['v'], float) @ m[:3, :3].T + m[:3, 3], np.asarray(p['n'], float) @ np.linalg.inv(m[:3, :3])
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        side = name[-1] if name[-2:] in ('_L', '_R') else ''
        for t, material in zip(p['tris'], p['mats']):
            sheet = MATERIALS.get(materials[material]['name'])
            t = np.asarray(t).reshape(-1, 3)
            if sheet is None or not len(t):
                continue
            uv = np.asarray(p['uv'], float)
            mesh, owner = (v, n, repainted(uv) if name.startswith('Lift') else uv, t), OWNERS[name]
            if owner == 'blower':
                _, hub, _ = name.split('_')
                part = f'{BLOWERS[int(hub[1])]}_{hub[0]}'
                sets[part, f'folded_{part[4:]}', sheet].append(mesh)
                sets[part, 'fan_' + hub, sheet].append(standing(mesh, pivots[name], pivots['LiftHub_' + hub]))
                continue
            if owner == 'wing':
                s = 1 if side == 'R' else -1
                ends = [(6., f'wing2_{side}'), (8.3, f'wing3_{side}'), (WIDE, f'wingtip_{side}')]
                owner = [(0, end, (part, '')) for end, part in ends] if s > 0 else [(0, -8.3, (ends[2][1], '')), (0, -6., (ends[1][1], '')), (0, WIDE, (ends[0][1], ''))]
            for (part, holder), piece in shared(mesh, owner):
                sets[part, holder, sheet].append(piece)
    missing = set(OWNERS) - seen
    if missing:
        raise SystemExit(f'the model has no {sorted(missing)}')
    return sets


def without_bits(mesh, size):
    """Leaves out bolts, hoses and the like: loose pieces that are smaller than this."""
    v, n, uv, t = mesh
    _, weld = np.unique(v.round(3), axis=0, return_inverse=True)
    weld = weld.reshape(-1)[t]
    count, piece = connected_components(coo_matrix((np.ones(2 * len(t)), (weld[:, :2].T.ravel(), weld[:, 1:].T.ravel())), (weld.max() + 1,) * 2), directed=False)
    piece = piece[weld[:, 0]]
    low, high = np.full((count, 3), np.inf), np.full((count, 3), -np.inf)
    np.minimum.at(low, piece, v[t].min(1))
    np.maximum.at(high, piece, v[t].max(1))
    keep = np.linalg.norm(high - low, axis=1) >= size
    return (v, n, uv, t[keep[piece]]) if keep.any() else mesh


def levels(mesh):
    near = simpler(*tidy(*mesh), .0015)
    mid = simpler(*without_bits(near, .1), .012)
    mid = mid if len(mid[3]) else near
    far = simpler(*without_bits(mid, .4), .05)
    far = far if len(far[3]) else mid
    return near, mid, far


def solid(points, shrink=.985):
    """A closed shape round a part, a little smaller than what is seen, so that neighbours don't push each other."""
    hull = ConvexHull(points)
    v, t = points[hull.vertices], np.searchsorted(hull.vertices, hull.simplices)
    v = (v - v.mean(0)) * shrink + v.mean(0)
    out = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where((out * hull.equations[:, :3]).sum(1, keepdims=True) < 0, t[:, ::-1], t)
    best = v, None, None, t
    for error in (.01, .02, .04, .08):
        small = simpler(v, np.zeros_like(v), np.zeros((len(v), 2)), t, error)
        if len(small[3]) < 4:                          # a thin part that would vanish keeps its shape
            break
        best = small
        if len(small[3]) <= 200:                       # the game's physics takes 255 at most
            break
    return best[0], best[3]


def solids(sets):
    points = collections.defaultdict(list)
    for (part, holder, sheet), meshes in sets.items():
        if sheet == 'skin' and not holder.startswith(('ramp', 'aftdoor', 'spoiler')):
            points[part] += [m[0][np.unique(m[3])] for m in meshes]
    out = {}
    for part, all_ in points.items():
        name = bare(part)
        side = [-1 if part.endswith('_L') else 1, 1, 1]
        all_ = np.concatenate(all_) * side
        out[part] = solid((np.clip(all_, *REACH[name]) if name in REACH else all_) * side)
    check(out)
    return out


def check(closed):
    """No two parts without a joint may share a point."""
    planes = {part: ConvexHull(v).equations for part, (v, _) in closed.items()}
    known = {frozenset(joint.split('-')) for joint in JOINTS}
    for a, b in itertools.combinations(closed, 2):
        if frozenset((bare(a), bare(b))) in known:
            continue
        both = np.vstack([planes[a], planes[b]])
        deep = linprog([0, 0, 0, -1], A_ub=np.c_[both[:, :3], np.ones(len(both))], b_ub=-both[:, 3], bounds=[(None, None)] * 4)
        if deep.status == 0 and deep.x[3] > .002:
            print(f'TOUCH {a} and {b}: {deep.x[3] * 100:.1f} cm deep near {deep.x[:3].round(2)}')


def model():
    sets = gathered()
    pieces = [(key, merge(meshes)) for key, meshes in sets.items()]
    data, total = struct.pack('<4si', b'UC48', len(pieces)), np.zeros(3, int)
    for (part, holder, sheet), (v, n, uv, t) in pieces:
        shapes = levels((v + SHIFT, n, uv, turn(v, n, t)))
        total += [len(s[3]) for s in shapes]
        data += text(part) + text(holder) + struct.pack('<B', SHEETS.index(sheet)) + b''.join(shape(*s) for s in shapes)
    data += struct.pack('<i', len(MOVERS))
    for name, part, parent, at, line, angle in MOVERS:
        data += text(name) + text(part) + text(parent) + np.r_[at + SHIFT, np.divide(line, np.linalg.norm(line)), angle].astype('<f4').tobytes()
    closed = solids(sets)
    data += struct.pack('<i', len(closed))
    for part, (v, t) in closed.items():
        data += text(part) + struct.pack('<ii', len(v), t.size) + (v + SHIFT).astype('<f4').tobytes() + t.astype('<u2').tobytes()
    print(len(pieces), 'pieces with', total, 'triangles,', len(closed), 'solids:', *sorted(closed))
    return data


def sheet(kind, which, size):
    """One of the author's sheets at a smaller size. Theirs come with the normal's x in the alpha, as the game stores it."""
    source = next(f for f in sorted(os.listdir(f'{WORK}/paint')) if f.startswith(f'UC48_{kind}_{which}'))
    image = Image.open(f'{WORK}/paint/{source}').convert('RGBA')
    if which == 'Normal':
        _, green, _, alpha = image.split()
        full = Image.new('L', image.size, 255)
        image = Image.merge('RGBA', (alpha, green, full, full))
    return image.resize((size, size), Image.LANCZOS)


if __name__ == '__main__':
    folder, which = sys.argv[1], sys.argv[2:] or ['model', 'pictures']
    os.makedirs(folder, exist_ok=True)
    if 'model' in which:
        pack.write(f'{folder}/shapes.bin', model())
    if 'pictures' in which:
        pack.write(f'{folder}/colour.bin', picture(Image.open(f'{WORK}/paint/colour.png').convert('RGBA')))
        pack.write(f'{folder}/relief.bin', pack.relief(sheet('Skin', 'Normal', 2048)))
        pack.write(f'{folder}/gloss.bin', picture(sheet('Skin', 'Metallic', 1024)))
        for name, kind in (('metal', 'Mech'), ('cabin', 'Cockpit')):
            pack.write(f'{folder}/{name}-colour.bin', picture(sheet(kind, 'Basecolor', 1024)))
            pack.write(f'{folder}/{name}-relief.bin', pack.relief(sheet(kind, 'Normal', 1024)))
            pack.write(f'{folder}/{name}-gloss.bin', picture(sheet(kind, 'Metallic', 1024)))
