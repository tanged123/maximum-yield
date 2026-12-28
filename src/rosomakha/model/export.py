"""Writes the files that the plugin reads: python3 export.py <folder> [model] [pictures]. README.md says what it reads.

The model has its own parts. This shares them out among the FS-20's parts, cuts the hull and the wings where the FS-20 has a joint, and
moves everything by SHIFT, so that the balance point of the FS-20, scaled up, lies just ahead of the main wheels."""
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

WORK = os.environ.get('ROSOMAKHA_WORK', '.')
SHIFT = np.array([0, 0, -2.1])
SHEETS = ('skin', 'metal', 'light', 'glass')
SIDES = (('L', -1), ('R', 1))
WIDE = 99.
DECK = .33

# Where the hull is cut, from the back to the front, and the part that carries each piece.
HULL = ((-1.25, 'engine'), (3.45, '$'), (6.45, 'liftFan'), (9.4, 'cockpit'), (WIDE, 'nose'))
# The wing is cut along the middle of its chord, which runs forwards on this wing, z = SWEEP * |x| + MIDDLE.
SWEEP, MIDDLE = .443, -1.966

# The piece, and the part and holder that carry it. {s} is the side. Pieces that aren't here stay away: the author's inside view of the
# cockpit and crew, because the pilots and their view are the FS-20's, and the radar dish behind the closed nose.
OWNERS = {
    'MarkNose1': ('cockpit', ''), 'MarkNose2': ('cockpit', ''), 'Sensor': ('nose', ''), 'Antenna1': ('nose', ''), 'Antenna2': ('nose', ''),
    'Lining_{s}': ('$', ''), 'Fuselage_Center': ('$', ''), 'GunPod': ('$', ''), 'GunBarrels': ('$', ''), 'DorsalBay': ('$', ''),
    'Pylon_ST5': ('$', ''), 'Pylon_ST6': ('$', ''),
    'Canopy_Frame': ('cockpit', 'canopy'), 'Canopy': ('cockpit', 'canopy'), 'Fuselage_Cockpit': ('cockpit', ''), 'Cockpit_Ext': ('cockpit', ''),
    'LiftBay': ('liftFan', ''), 'LiftDoor_{s}': ('liftFan', 'liftdoor_{s}'), 'Nacelle_{s}': ('wingRoot_{s}', ''), 'Canard_{s}': ('wingRoot_{s}', 'canard_{s}'),
    'Pylon_ST4': ('wingRoot_L', ''), 'Pylon_ST7': ('wingRoot_R', ''), 'Pylon_ST3': ('wing1a_L', ''), 'Pylon_ST8': ('wing1a_R', ''),
    'Pylon_ST2': ('wing1a_L', ''), 'Pylon_ST9': ('wing1a_R', ''),
    'Engine_{s}': ('engine', ''), 'NozzleCollar_{s}': ('nozzle', ''), 'NozzleSeg1_{s}': ('nozzle', 'seg1_{s}'), 'NozzleSeg2_{s}': ('nozzle', 'seg2_{s}'),
    'NozzleSeg3_{s}': ('nozzle', 'seg3_{s}'),
    'Slat_In_{s}': ('wing1a_{s}', 'slatin_{s}'), 'Slat_Out_{s}': ('wing2a_{s}', 'slatout_{s}'), 'Flap_{s}': ('elevator_{s}', 'flap_{s}'),
    'Aileron_{s}': ('aileron_{s}', 'aileron_{s}'), 'WingtipRod_{s}': ('wingtip_{s}', ''), 'Boom_{s}': ('tail_{s}', ''), 'Tailplane_{s}': ('tail_{s}', 'tail_{s}'),
    'MarkFin1': ('vstab_R', ''), 'MarkFin2': ('vstab_L', ''), 'Fin_{s}': ('vstab_{s}', ''), 'Rudder_{s}': ('rudder_{s}', 'rudder_{s}'),
    'GearDoor_F_{s}': ('intake', 'gearF_{s}'), 'GearDoor_{s}': ('gearBay_{s}', 'gear_{s}'), 'GearDoor_Inboard_{s}': ('gearBay_{s}', 'gearin_{s}'),
    'GearDoor_F_Lining_{s}': ('intake', 'gearF_{s}'), 'GearDoor_Lining_{s}': ('gearBay_{s}', 'gear_{s}'), 'GearDoor_Inboard_Lining_{s}': ('gearBay_{s}', 'gearin_{s}'),
    'Gear_F': ('intake', 'leg_F'), 'GearArm_F': ('intake', 'leg_F'), 'Gear_F_Lamps': ('intake', 'leg_F'), 'Gear_F_Lower': ('intake', 'foot_F'), 'Wheel_F': ('intake', 'wheel_F'),
    'Gear_{s}': ('gearBay_{s}', 'leg_{s}'), 'GearArm_{s}': ('gearBay_{s}', 'leg_{s}'), 'Gear_{s}_Lower': ('gearBay_{s}', 'foot_{s}'), 'Bogie_{s}': ('gearBay_{s}', 'foot_{s}'),
    'Wheel_{s}': ('gearBay_{s}', 'wheel_{s}'), 'Wheel_{s}_Aft': ('gearBay_{s}', 'wheelaft_{s}'), 'TailGear_{s}': ('tail_{s}', 'tailgear_{s}'), 'TailWheel_{s}': ('tail_{s}', 'tailgear_{s}'),
}
OWNERS |= {f'LiftFan_{i}': ('liftFan', f'fan_{i}') for i in (1, 2, 3, 4)} | {f'LiftVane_{i}': ('liftFan', f'vane_{i}') for i in (1, 2, 3, 4)}
OWNERS |= {f'LiftLouvre_{i}': ('liftFan', f'louvre_{i}') for i in range(1, 7)} | {f'DorsalHatch_{i}': ('$', f'hatch_{i}') for i in range(1, 13)}
OWNERS = {name.replace('{s}', s): tuple(x.replace('{s}', s) for x in owner) for name, owner in OWNERS.items() for s in 'LR'}

# The author's materials that go onto our two sheets of metal. Everything of the cockpit that shows through the canopy is dark.
METAL, DARK, GLASS, LAMPS = 'KR37_GearMech', ('KR37_Deck', 'KR37_DeckPanels', 'KR37_Cockpit'), 'KR37_CanopyGlass', 'KR37_Lights_Emit'

# What turns: the holder, the part, what carries its axis, a point on it, the axis, and how far it goes.
# The model has every door shut and the legs down.
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
FAN = (0, .996, .087)                                  # the four fans lean back a little
MOVERS = [('canopy', 'cockpit', '', (0, 1.08, 6.66), X, 0), ('inside', 'cockpit', '', (0, DECK, 8.2), Z, 0),
          ('leg_F', 'intake', '', (0, -.92, 9.06), X, 90), ('foot_F', 'intake', '', (0, -1.97, 8.94), X, 0), ('wheel_F', 'intake', '', (0, -1.97, 8.94), X, 0)]
MOVERS += [(f'fan_{i + 1}', 'liftFan', '', (.33 * x, .42, z), FAN, 0) for i, (z, x) in enumerate(((5.69, -1), (5.69, 1), (4.39, -1), (4.39, 1)))]
MOVERS += [(f'vane_{i + 1}', 'liftFan', '', (0, -1.07, z), X, 18) for i, z in enumerate((5.87, 5.29, 4.71, 4.13))]
MOVERS += [(f'louvre_{i + 1}', 'liftFan', '', (0, .78, 5.82 - .4 * i), X, 55) for i in range(6)]
# Four hatches in each row open to the outside, or to the middle of their pair.
MOVERS += [(f'hatch_{4 * row + i + 1}', '$', '', (x, 1., z), Z, 100 * (1 if x < 0 else -1)) for row, z in enumerate((2.14, -.56, -3.26)) for i, x in enumerate((-.88, -.44, .44, .88))]
for side, s in SIDES:
    MOVERS += [(f'seg1_{side}', 'nozzle', '', (.95 * s, -.35, -4.49), Z, 0), (f'seg2_{side}', 'nozzle', f'seg1_{side}', (.95 * s, -.35, -5.11), (.7071 * s, 0, .7071), 0),
               (f'seg3_{side}', 'nozzle', f'seg2_{side}', (.95 * s, -.35, -5.55), Z, 0),
               (f'liftdoor_{side}', 'liftFan', '', (.66 * s, -1.15, 4.99), Z, 82 * s), (f'canard_{side}', f'wingRoot_{side}', '', (1.87 * s, .12, 6.1), X, 20),
               (f'slatin_{side}', f'wing1a_{side}', '', (4.28 * s, .17, 1.06), (.954, .033 * s, .297 * s), 25), (f'slatout_{side}', f'wing2a_{side}', '', (7.63 * s, .05, 2.11), (.954, .033 * s, .297 * s), 25),
               (f'flap_{side}', f'elevator_{side}', '', (4.03 * s, .18, -1.38), (.869, .03 * -s, .494 * s), 25), (f'aileron_{side}', f'aileron_{side}', '', (7.58 * s, .05, .64), (.869, .03 * -s, .494 * s), 25),
               (f'tail_{side}', f'tail_{side}', '', (2.26 * s, .05, -10.76), X, 22), (f'rudder_{side}', f'rudder_{side}', '', (2.36 * s, 1.96, -11.47), (.236 * s, .899, -.367), 35),
               (f'tailgear_{side}', f'tail_{side}', '', (1.95 * s, -.2, -12.2), X, 80),
               (f'gearF_{side}', 'intake', '', (.455 * s, -1.06, 8.34), Z, 90 * s), (f'gear_{side}', f'gearBay_{side}', '', (1.955 * s, -.80, -.01), Z, 80 * s), (f'gearin_{side}', f'gearBay_{side}', '', (1.46 * s, -1.135, -.01), Z, -85 * s),
               (f'leg_{side}', f'gearBay_{side}', '', (1.8 * s, -.75, -.87), X, -90), (f'foot_{side}', f'gearBay_{side}', '', (1.8 * s, -1.82, -1.01), X, 0),
               (f'wheel_{side}', f'gearBay_{side}', '', (1.8 * s, -1.82, -.49), X, 0), (f'wheelaft_{side}', f'gearBay_{side}', '', (1.8 * s, -1.82, -1.53), X, 0)]

# How far the closed shapes for shots go, where a part would reach into one that it isn't joined to. They would push each other apart.
# Least and most of x (outwards), y and z. A part with a whole box has nothing of its own to wear.
REACH = {'$': ((-1.95, -1.05, -1.2), (1.95, .95, 3.4)), 'engine': ((-1.55, -WIDE, -4.2), (1.55, WIDE, -1.3)), 'nozzle': ((-1.5, -WIDE, -WIDE), (1.5, WIDE, -4.25)),
         'liftFan': ((-WIDE, -WIDE, 3.5), (WIDE, WIDE, 6.4)), 'cockpit': ((-WIDE, -.95, 6.5), (WIDE, WIDE, 9.35)), 'wingRoot': ((1.6, -WIDE, 3.5), (WIDE, WIDE, 6.9)),
         'wing1a': ((2.02, -WIDE, -WIDE), (5.8, WIDE, 3.4)), 'wing1b': ((2.32, -WIDE, -WIDE), (5.8, WIDE, WIDE)), 'wing2a': ((5.95, -WIDE, -WIDE), (9.2, WIDE, WIDE)),
         'wing2b': ((5.95, -WIDE, -WIDE), (9.2, WIDE, WIDE)), 'tail': ((1.62, -WIDE, -WIDE), (2.28, .33, -4.3)), 'vstab': ((0, .36, -WIDE), (WIDE, WIDE, -7.7))}
BOXES = {'intake': ((-.4, .4), (-1.15, -1.), (7.0, 9.2)), 'fuselage_R': ((-.35, .35), (-1.1, -.9), (-3.6, -1.6)), 'gearBay': ((1., 1.9), (-1.05, -.3), (-1.15, 1.1)), 'weaponBay': ((.05, .9), (.4, .9), (-1.15, 3.35))}
# The FS-20's joints. Two parts that share none must not touch.
JOINTS = """liftFan-$ cockpit-liftFan cockpit-$ nose-cockpit nose-liftFan intake-cockpit intake-liftFan wingRoot-liftFan wingRoot-intake wingRoot-wingRoot wingRoot-weaponBay wingRoot-gearBay
wingRoot-cockpit engine-$ engine-liftFan nozzle-engine nozzle-$ fuselage_R-engine wing1b-engine wing1b-wing1a wing1b-gearBay wing2b-wing1b wing2b-wing2a wing2b-engine elevator-wing2b
elevator-wing1b elevator-tail aileron-wing2b aileron-wingtip tail-engine tail-wing1b tail-nozzle vstab-tail vstab-wing1b vstab-engine rudder-vstab gearBay-$ gearBay-weaponBay gearBay-gearBay
gearBay-fuselage_R weaponBay-$ weaponBay-weaponBay wing1a-$ wing1a-gearBay wing2a-wing1a wing2a-$ wing2a-gearBay wingtip-wing2a wingtip-wing2b""".split()


def plain(name):
    return name.replace('BS_KR37_', '')


def bare(part):
    return part[:-2] if part[-2:] in ('_L', '_R') and part != 'fuselage_R' else part


def turn(v, n, t):
    """Triangles clockwise as seen from outside, as the game wants them."""
    facing = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    return np.where(((facing * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)


def spare(meshes, size=2048, need=20):
    """The middle of a patch of the metal picture that no triangle uses."""
    used = np.zeros((size // 8, size // 8), bool)
    for _, _, uv, t in meshes:
        c = np.floor(uv[t] % 1 * (size // 8)).astype(int).clip(0, size // 8 - 1)
        for low, high in zip(c.min(1), c.max(1)):
            used[max(low[1] - 1, 0):high[1] + 2, max(low[0] - 1, 0):high[0] + 2] = True
    n = need // 4
    for y in range(0, size // 8 - n):
        for x in range(0, size // 8 - n):
            if not used[y:y + n, x:x + n].any():
                return np.array([(x + n / 2) / (size // 8), (y + n / 2) / (size // 8)])
    raise SystemExit('no room for the dark patch on the metal picture')


def leaning(mesh, slope, side):
    """The mesh with z measured from the middle of the wing's chord, or back again with the slope turned round."""
    v = mesh[0].copy()
    v[:, 2] -= slope * v[:, 0] * side
    return (v, *mesh[1:])


def halves(mesh, side):
    """The back and the front half of a wing."""
    return [leaning(half, -SWEEP, side) for half in cut(leaning(mesh, SWEEP, side), 2, MIDDLE)]


def gathered():
    """All meshes by part, holder and sheet, still in the model's own places, and where the dark patch lies on the metal picture."""
    new, rest, _ = pickle.load(open(f'{WORK}/flat.pkl', 'rb'))
    dark = spare([m[2:] for m in rest if m[1] == METAL and plain(m[0]) in OWNERS])
    sets, seen = collections.defaultdict(list), set()
    for name, material, v, n, uv, t in new + rest:
        name, ours = plain(name), material == 'KR37_Skin'
        sheet = 'skin' if ours else 'metal' if material == METAL or material in DARK else 'glass' if material == GLASS else 'light' if material == LAMPS else None
        side = -1 if name.endswith('_L') else 1
        if sheet is None or name not in OWNERS and not name.startswith(('Body_', 'Wing_')):
            continue
        seen.add(name)
        if material in DARK:
            uv = np.tile(dark, (len(v), 1))
        mesh = np.array(v, float), np.asarray(n, float), np.asarray(uv, float), np.asarray(t)
        holder = ''
        if name.startswith('Body_'):
            pairs, left = [], mesh
            for end, part in HULL[:-1]:
                behind, left = cut(left, 2, end)
                pairs.append((part, behind))
            pairs.append((HULL[-1][1], left))
        elif name == 'DorsalBay':
            pairs = [('$', mesh)]
        elif name.startswith('Wing_'):
            kind = 'wing1' if '_In_' in name else 'wing2'
            pairs = list(zip((f'{kind}b_{name[-1]}', f'{kind}a_{name[-1]}'), halves(mesh, side)))
        else:
            part, holder = OWNERS[name]
            pairs = [(part, mesh)]
        for owner, piece in pairs:
            if len(piece[3]):
                sets[owner, holder, sheet].append(piece)
    # From the inside, a dark deck closes the half of the cockpit that the FS-20's leaves open.
    x, z = (.06, .84), (6.8, 9.6)
    deck = np.array([(x[0], DECK, z[0]), (x[1], DECK, z[0]), (x[1], DECK, z[1]), (x[0], DECK, z[1])])
    sets['cockpit', 'inside', 'metal'].append((deck, np.tile((0., 1., 0.), (4, 1)), np.tile(dark, (4, 1)), np.array([(0, 1, 2), (0, 2, 3)])))
    missing = set(OWNERS) - seen
    if missing:
        raise SystemExit(f'the model has no {sorted(missing)}')
    return sets, dark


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
    for error in (.01, .02, .04, .08):
        small = simpler(v, np.zeros_like(v), np.zeros((len(v), 2)), t, error)
        if len(small[3]) <= 200:                       # the game's physics takes 255 at most
            break
    return small[0], small[3]


def solids(sets):
    points = collections.defaultdict(list)
    for (part, holder, sheet), meshes in sets.items():
        if sheet == 'skin' and bare(part) not in BOXES and not holder.startswith(('hatch', 'canopy', 'liftdoor', 'louvre', 'canard', 'tail_', 'seg2', 'seg3')):
            points[part] += [m[0][np.unique(m[3])] for m in meshes]
    out = {}
    for part, all_ in points.items():
        name = bare(part)
        side = [-1 if part.endswith('_L') else 1, 1, 1]
        all_ = np.concatenate(all_) * side
        out[part] = solid((np.clip(all_, *REACH[name]) if name in REACH else all_) * side)
    for name, box in BOXES.items():
        for part in [name] if name in ('intake', 'fuselage_R') else [f'{name}_{s}' for s in 'LR']:
            out[part] = solid(np.array([(x * (-1 if part.endswith('_L') else 1), y, z) for x in box[0] for y in box[1] for z in box[2]]), 1)
    check(out)
    return out


def check(closed):
    """No two parts without a joint may share a point."""
    planes = {part: ConvexHull(v).equations for part, (v, _) in closed.items()}
    known = {frozenset(joint.split('-')) for joint in JOINTS}
    for a, b in itertools.combinations(closed, 2):
        same = a[-2:] == b[-2:] or not (a[-2:] in ('_L', '_R') and b[-2:] in ('_L', '_R')) or bare(a) == bare(b) or 'fuselage_R' in (a, b)
        if same and (frozenset((bare(a), bare(b))) in known) or a.startswith('rudder_R') and b == 'tail_R' or b.startswith('rudder_R') and a == 'tail_R':
            continue
        both = np.vstack([planes[a], planes[b]])
        deep = linprog([0, 0, 0, -1], A_ub=np.c_[both[:, :3], np.ones(len(both))], b_ub=-both[:, 3], bounds=[(None, None)] * 4)
        if deep.status == 0 and deep.x[3] > .002:
            print(f'TOUCH {a} and {b}: {deep.x[3] * 100:.1f} cm deep near {deep.x[:3].round(2)}')


def model():
    sets, _ = gathered()
    pieces = [(key, merge(meshes)) for key, meshes in sets.items()]
    data, total = struct.pack('<4si', b'KR37', len(pieces)), np.zeros(3, int)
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


def metal(kind):
    """The author's metal at half its size, which is plenty for wheels and wells, with the dark patch painted in."""
    _, dark = gathered()
    source = next(f for f in sorted(os.listdir(f'{WORK}/paint')) if f.startswith(f'KR37_GearMech_{kind}'))
    image = Image.open(f'{WORK}/paint/{source}').convert('RGBA')
    if kind == 'BumpMap':                              # it comes with its x in the alpha, as the game stores it
        _, green, _, alpha = image.split()
        full = Image.new('L', image.size, 255)
        image = Image.merge('RGBA', (alpha, green, full, full))
    colour = {'BaseMap': (14, 16, 19, 255), 'BumpMap': (128, 128, 255, 255), 'MetallicGlossMap': (20, 20, 20, 90)}[kind]
    x, y = dark[0] * image.width, (1 - dark[1]) * image.height
    image.paste(colour, (int(x) - 16, int(y) - 16, int(x) + 16, int(y) + 16))
    return image.resize((1024, 1024), Image.LANCZOS)


if __name__ == '__main__':
    folder, which = sys.argv[1], sys.argv[2:] or ['model', 'pictures']
    os.makedirs(folder, exist_ok=True)
    if 'model' in which:
        pack.write(f'{folder}/shapes.bin', model())
    if 'pictures' in which:
        load = lambda name: Image.open(f'{WORK}/paint/{name}.png').convert('RGBA')
        pack.write(f'{folder}/colour.bin', picture(load('colour')))
        pack.write(f'{folder}/relief.bin', pack.relief(load('relief').resize((2048, 2048), Image.BOX)))
        pack.write(f'{folder}/gloss.bin', picture(load('gloss')))
        pack.write(f'{folder}/metal-colour.bin', picture(metal('BaseMap')))
        pack.write(f'{folder}/metal-relief.bin', pack.relief(metal('BumpMap')))
        pack.write(f'{folder}/metal-gloss.bin', picture(metal('MetallicGlossMap')))
