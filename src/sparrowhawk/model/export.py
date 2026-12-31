"""Writes the files that the plugin reads: python3 export.py <folder> [model] [pictures]. README.md says what it reads.

The author's model has its own parts. This shares them out among the VT-7's parts, cuts the hull where the VT-7 has a joint, and
moves everything by SHIFT, so that the wheels come to stand on the ground like the VT-7's and the rotors tilt above its balance point."""
import collections, os, pickle, re, struct, sys
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import ConvexHull

HERE = os.path.dirname(os.path.abspath(__file__))
for other in ('../../courier-fixes/model', '../../shared/model', '../../black-widow/model'):
    sys.path.append(os.path.join(HERE, other))
import pack  # noqa: E402
from meshes import picture, shape, simpler, text, tidy  # noqa: E402
from smooth import cut, merge  # noqa: E402
import wells  # noqa: E402

WORK = os.environ.get('SPARROWHAWK_WORK', '.')
SHIFT = np.array([0, 1.3, -.6])
SHEETS = ('skin', 'metal', 'light')
SIDES = (('L', -1), ('R', 1))
COCKPIT_CUT, TAIL_CUT, WING_CUT, SHOULDER_CUT = 2.5, -3.4, 3.2, -.4

# The author's piece, and the part and holder that carry it. {s} is the side. Pieces that aren't here stay away: the author's cockpit
# (the pilot sits in the VT-7's), the main wheels' doors and wells, which wells.py makes, what is hidden behind closed plates, and the missile cells in the nose, which this version doesn't have.
OWNERS = {
    'Radome': ('nose', ''), 'Fuselage_Nose': ('nose', ''), 'NoseVlsDoor': ('nose', ''), 'ChinGunDoor_{s}': ('nose', ''), 'DAS_Ports': ('nose', ''),
    'EoIrGimbal': ('nose', 'ball'), 'EoIrPitch': ('nose', 'ball'), 'ChinGunYoke': ('nose', 'yoke'), 'ChinGunPitch': ('nose', 'cradle'), 'ChinGunBarrels': ('nose', 'barrels'),
    'Fuselage_Cockpit': ('cockpit_F', ''), 'Canopy': ('cockpit_F', ''), 'Canopy_Frame': ('cockpit_F', ''), 'Canopy_LockStrip': ('cockpit_F', ''),
    'CanopyPlate_Crown': ('cockpit_F', ''), 'CanopyPlate_Aft': ('cockpit_F', ''), 'CanopyPlate_Mid_{s}': ('cockpit_F', ''), 'CanopyPlate_Fwd_{s}': ('cockpit_F', ''),
    'Fuselage_Center': ('$', ''), 'SatcomDome': ('$', ''), 'BayBellyTrapeze': ('$', ''),
    'BayFlankDoor_{s}': ('$', 'flank_{s}'), 'BayBellyDoor_{s}': ('$', 'belly_{s}'),
    'Fuselage_Tail': ('tail', ''), 'TailOval': ('tail', ''), 'EvShutter': ('fuselage_R', ''), 'ExhaustGlow': ('tail', ''), 'Dircm': ('fuselage_R', ''),
    'GearWell_F': ('cockpit_R', ''), 'StubWing_{s}': ('intake_{s}', ''), 'Shoulder': ('$', ''),
    'Wing_{s}': ('wing1_{s}', ''), 'WingtipStub_{s}': ('wing2_{s}', ''), 'Flaperon_In_{s}': ('flap_{s}', 'inner_{s}'), 'Flaperon_Out_{s}': ('aileron_{s}', 'outer_{s}'),
    'Nacelle_{s}': ('wingtip_{s}', 'nacelle_{s}'), 'RotorHub_{s}': ('wingtip_{s}', 'rotor_{s}'),
    'VTail_{s}': ('elevator_{s}', ''), 'Ruddervator_{s}': ('elevator_{s}', 'fin_{s}'), 'ChineLEDs': ('nose', ''),
    'LG_Front_Strut': ('cockpit_R', 'leg_F'), 'LG_Front_Brace': ('cockpit_R', 'leg_F'), 'LG_Front_Piston': ('cockpit_R', 'foot_F'), 'LG_Front_Wheel': ('cockpit_R', 'wheel_F'),
}
for i in range(3):
    OWNERS[f'Cuff_{{s}}_{i}'] = 'wingtip_{s}', 'rotor_{s}'
    OWNERS[f'Blade_{{s}}_{i}'] = 'wingtip_{s}', 'blades_{s}'
for side, _ in SIDES:
    long = {'L': 'Left', 'R': 'Right'}[side]
    for piece, holder in (('Strut', 'leg'), ('Brace', 'leg'), ('Piston', 'foot'), ('Wheel', 'wheel')):
        OWNERS[f'LG_{long}_{piece}'] = f'wingroot_R{side}', f'{holder}_{side}'
    OWNERS[f'LG_Front_Door_{side}'] = 'cockpit_R', f'gearF_{side}'
OWNERS = {name.replace('{s}', s): tuple(x.replace('{s}', s) for x in owner) for name, owner in OWNERS.items() for s in 'LR'}

# Metal that only shows with a closed plate open.
UNSEEN = {'CanopyPlate_Crown', 'CanopyPlate_Aft', 'CanopyPlate_Mid_L', 'CanopyPlate_Mid_R', 'CanopyPlate_Fwd_L', 'CanopyPlate_Fwd_R', 'Canopy', 'SatcomDome', 'ChinGunDoor_L',
          'ChinGunDoor_R', 'NoseVlsDoor', 'Fuselage_Nose'}

# In forward flight the rotors turn 1.25 m ahead of the tilt axis, 3.64 m round their hubs. The author's stub wings reach into that circle, so
# they end at STUB here, and the side doors open only as far as FLANK degrees.
HULL_SIDE, STUB, AUTHOR_STUB, FLANK = 1.03, 2.25, 3.2, 75

# The main wheels' doors hang on this line (x outwards, y) and open so far that they lie above the legs.
GEAR_DOOR, GEAR_OPEN = (.87, -1.475), 125

# What turns: the holder, the part, what carries its axis, a point on it, the axis, and how far it goes.
# Bay doors turn about z from shut to open. The model has the gear doors open, and their angle shuts them.
X, Z = (1, 0, 0), (0, 0, 1)
MOVERS = [('ball', 'nose', '', (0, -1.842, 5.589), (0, 1, 0), 0), ('yoke', 'nose', '', (0, -1.792, 4.581), (0, 1, 0), 0),
          ('cradle', 'nose', 'yoke', (0, -1.921, 4.581), X, 0), ('barrels', 'nose', 'cradle', (0, -1.921, 4.805), Z, 0),
          ('leg_F', 'cockpit_R', '', (0, -1.704, 3.259), X, 92), ('wheel_F', 'cockpit_R', '', (0, -2.779, 3.147), X, 0), ('foot_F', 'cockpit_R', '', (0, -2.443, 3.226), X, 0)]
for side, s in SIDES:
    MOVERS += [('nacelle_' + side, 'wingtip_' + side, '', (5.544 * s, 0, 0), X, 97), ('rotor_' + side, 'wingtip_' + side, 'nacelle_' + side, (5.544 * s, 0, 1.254), Z, 0),
               ('blades_' + side, 'wingtip_' + side, 'rotor_' + side, (5.544 * s, 0, 1.254), Z, 0),
               ('flank_' + side, '$', '', (.986 * s, -.515, .504), Z, FLANK * s), ('belly_' + side, '$', '', (.47 * s, -1.882, .504), Z, 98 * s),
               ('gearF_' + side, 'cockpit_R', '', (.241 * s, -1.899, 2.766), Z, -86 * s), ('gear_' + side, 'wingroot_R' + side, '', (GEAR_DOOR[0] * s, GEAR_DOOR[1], -1.378), Z, -GEAR_OPEN * s),
               ('leg_' + side, 'wingroot_R' + side, '', (.694 * s, -1.579, -.93), X, 122), ('wheel_' + side, 'wingroot_R' + side, '', (1.814 * s, -2.718, -.907), X, 0),
               ('foot_' + side, 'wingroot_R' + side, '', (1.546 * s, -2.404, -.795), X, 0)]
SURFACES = {'inner': ('flap', 'Flaperon_In', (2.268, .054, -.964), 30), 'outer': ('aileron', 'Flaperon_Out', (4.161, .023, -.743), 25), 'fin': ('elevator', 'Ruddervator', (1.316, .36, -6.355), 25)}

# How far the closed shapes for shots go, where a part's corners would reach into one that it isn't joined to. They would push each other
# apart. Least and most of x (outwards), y and z.
WIDE = 99.
REACH = {'intake': ((1.12, -WIDE, -WIDE), (WIDE, WIDE, WIDE)), 'wingroot_F': ((.02, .13, -.38), (1.37, WIDE, WIDE)), 'wingroot_R': ((.02, .13, -WIDE), (1.37, WIDE, -.42)),
         'elevator': ((.45, .3, -WIDE), (WIDE, WIDE, WIDE)), 'wing2': ((0, -WIDE, -WIDE), (5.1, WIDE, WIDE)), 'wingtip': ((5.2, -WIDE, -WIDE), (WIDE, WIDE, WIDE)),
         '$': ((-WIDE, -WIDE, -WIDE), (WIDE, .1, WIDE)), 'cockpit_F': ((-WIDE, -WIDE, -WIDE), (WIDE, .1, WIDE)), 'tail': ((-.6, -WIDE, -WIDE), (.6, .1, WIDE))}
# The VT-7's upright fin and its nozzle have nothing here to wear. Only shots know them: x, y and z from and to.
BOXES = {'vstab1': ((-.08, .08), (.14, .4), (-4.6, -4.2)), 'vstab2': ((-.08, .08), (.42, .6), (-4.6, -4.2)), 'rudder': ((-.08, .08), (.42, .6), (-5, -4.65)),
         'nozzle_main': ((-.3, .3), (-2., -1.92), (-1.6, -1.))}


def plain(name):
    """The author's name without its prefix. Mirroring had also turned the R of other words into an L."""
    name = re.sub(r'^BS_[RL]H68_', '', name)
    return name.replace('LotorHub', 'RotorHub').replace('Luddervator', 'Ruddervator')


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


def gathered():
    """All meshes by part, holder and sheet, still in the author's places, and where the dark patch lies on the metal picture."""
    new, rest, _ = pickle.load(open(f'{WORK}/flat.pkl', 'rb'))
    metal = [m[2:] for m in rest if m[1] == 'RH68_GearMech' and plain(m[0]) in OWNERS]
    dark = spare(metal)
    sets = collections.defaultdict(list)
    for name, material, v, n, uv, t in new + rest:
        name = plain(name)
        ours = material == 'RH68_Skin'
        if name not in OWNERS or not ours and name in UNSEEN and material == 'RH68_GearMech':
            continue
        part, holder = OWNERS[name]
        sheet = 'skin' if ours else 'light' if name == 'ChineLEDs' else 'metal'
        if sheet == 'metal' and material != 'RH68_GearMech':
            uv = np.tile(dark, (len(v), 1))
        mesh = np.array(v, float), np.asarray(n, float), np.asarray(uv, float), np.asarray(t)
        if name.startswith('StubWing'):
            x = np.abs(mesh[0][:, 0])
            mesh[0][:, 0] = np.sign(mesh[0][:, 0]) * np.where(x > HULL_SIDE, HULL_SIDE + (x - HULL_SIDE) * (STUB - HULL_SIDE) / (AUTHOR_STUB - HULL_SIDE), x)
        if name == 'Fuselage_Cockpit':
            back, front = cut(mesh, 2, COCKPIT_CUT)
            pairs = ('cockpit_R', back), ('cockpit_F', front)
        elif name == 'Fuselage_Tail':
            back, front = cut(mesh, 2, TAIL_CUT)
            if ours:
                for side, s in SIDES:
                    front, door, inside, well = wells.well(front, s, dark)
                    pivot = np.array([GEAR_DOOR[0] * s, GEAR_DOOR[1], 0])
                    for which, piece in ('skin', door), ('metal', inside):
                        sets['wingroot_R' + side, 'gear_' + side, which].append(wells.turned(piece, pivot, GEAR_OPEN * s))
                    sets['fuselage_R', '', 'metal'].append(well)
            pairs = ('tail', back), ('fuselage_R', front)
        elif name == 'DAS_Ports':
            back, front = cut(mesh, 2, 0.)
            pairs = ('tail', back), ('nose', front)
        elif name.startswith('Wing_'):
            low, high = cut(mesh, 0, WING_CUT * (1 if name[-1] == 'R' else -1))
            near, far = (low, high) if name[-1] == 'R' else (high, low)
            pairs = ('wing1_' + name[-1], near), ('wing2_' + name[-1], far)
        elif name == 'Shoulder':
            pairs = [(f'wingroot_{end}{side}', half) for side, there in zip('LR', cut(mesh, 0, 0.)) for end, half in zip('RF', cut(there, 2, SHOULDER_CUT))]
        else:
            pairs = [(part, mesh)]
        for owner, piece in pairs:
            if len(piece[3]):
                sets[owner, holder, sheet].append(piece)
    return sets, dark


def edge(points, side):
    """The line of a surface's front edge, outwards: the foremost corners near its two ends."""
    along = points[:, 0] * side
    near, far = (points[(along >= low) & (along <= high)] for low, high in ((along.min(), along.min() + .25), (along.max() - .25, along.max())))
    line = (far[far[:, 2].argmax()] - near[near[:, 2].argmax()]) * side
    return line / np.linalg.norm(line)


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
    near = tidy(*mesh)
    mid = simpler(*without_bits(near, .1), .012)
    mid = mid if len(mid[3]) else near
    far = simpler(*without_bits(mid, .35), .05)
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
        if sheet == 'skin' and not holder.startswith(('flank', 'belly', 'gear', 'leg', 'foot', 'wheel', 'blades')):
            points[part] += [m[0][np.unique(m[3])] for m in meshes]
    out = {}
    for part, all_ in points.items():
        side = -1 if part.endswith('L') else 1
        name = part[:-1] if part.startswith('wingroot') else part[:-2] if part[-2:] in ('_L', '_R') and part not in ('cockpit_R', 'fuselage_R') else part
        side = side if name != part else 1
        all_ = np.concatenate(all_) * [side, 1, 1]
        out[part] = solid((np.clip(all_, *REACH[name]) if name in REACH else all_) * [side, 1, 1])
    for part, box in BOXES.items():
        out[part] = solid(np.array([(x, y, z) for x in box[0] for y in box[1] for z in box[2]]), 1)
    return out


def model():
    sets, _ = gathered()
    movers = list(MOVERS)
    for name, (part, _, at, angle) in SURFACES.items():
        for side, s in SIDES:
            points = np.concatenate([m[0][np.unique(m[3])] for m in sets[f'{part}_{side}', f'{name}_{side}', 'skin']])
            movers.append((f'{name}_{side}', f'{part}_{side}', '', np.multiply(at, (s, 1, 1)), edge(points, s), angle))
    pieces = [(key, merge(meshes)) for key, meshes in sets.items()]
    data, total = struct.pack('<4si', b'RS68', len(pieces)), np.zeros(3, int)
    for (part, holder, sheet), (v, n, uv, t) in pieces:
        shapes = levels((v + SHIFT, n, uv, turn(v, n, t)))
        total += [len(s[3]) for s in shapes]
        data += text(part) + text(holder) + struct.pack('<B', SHEETS.index(sheet)) + b''.join(shape(*s) for s in shapes)
    data += struct.pack('<i', len(movers))
    for name, part, parent, at, line, angle in movers:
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
    source = next(f for f in sorted(os.listdir(f'{WORK}/paint')) if f.startswith(f'RH68_GearMech_{kind}'))
    image = Image.open(f'{WORK}/paint/{source}').convert('RGBA')
    if kind == 'BumpMap':                              # it comes with its x in the alpha, as the game stores it
        _, green, _, alpha = image.split()
        full = Image.new('L', image.size, 255)
        image = Image.merge('RGBA', (alpha, green, full, full))
    colour = {'BaseMap': (6, 8, 11, 255), 'BumpMap': (128, 128, 255, 255), 'MetallicGlossMap': (60, 60, 60, 215)}[kind]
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
