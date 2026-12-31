"""Writes the files that the plugin reads: python3 export.py <folder> [model] [pictures]. README.md says what it reads.

The model has its own parts. This shares them out among the T/A-30's parts and cuts the hull, the wings and the fin where the T/A-30 has a
joint. The one fin and the one engine are the left and right halves of the T/A-30's two. It also adds what the drawing leaves out: the
doors of the wheels and the strips that glow for formation flying."""
import collections, itertools, os, pickle, struct, sys
import numpy as np
from PIL import Image
from scipy.interpolate import LinearNDInterpolator
from scipy.optimize import linprog
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import ConvexHull

HERE = os.path.dirname(os.path.abspath(__file__))
for other in ('../../courier-fixes/model', '../../shared/model', '../../black-widow/model'):
    sys.path.append(os.path.join(HERE, other))
import pack  # noqa: E402
from meshes import picture, shape, simpler, text, tidy  # noqa: E402
from smooth import both, cut, merge  # noqa: E402

WORK = os.environ.get('LAWIN_WORK', '.')
SHEETS = ('skin', 'metal', 'light', 'glass', 'cabin')
MATERIALS = {'FS9_Skin': 'skin', 'FS9_Mech': 'metal', 'FS9_Cockpit': 'cabin', 'FS9_Glass': 'glass'}
SIDES = (('L', -1), ('R', 1))
WIDE = 99.

# Plain patches that are painted into the metal picture: primer for the wheel wells, the glass of lamps that are off, and the cockpit's walls.
PATCHES = {'FS9_Mech_Green': (92, 112, 74, 255), 'FS9_Lamp': (205, 208, 200, 255), 'Tub': (44, 48, 50, 255)}

# The hull, cut from the back to the front. Outside of INTAKE its middle belongs to the intakes.
HULL = ((-3.2, 'nozzle_{s}'), (.5, 'engine_{s}'), (2.4, '$'), (4.3, 'cockpit_R'), (6.6, 'cockpit_F'), (WIDE, 'nose'))
INTAKE, INTAKE_ENDS = .66, (.5, 3.1)
WING = ((1.6, 'wingroot2_{s}'), (2.9, 'wing1_{s}'), (4.0, 'wing2_{s}'), (WIDE, 'wingtip_{s}'))
FIN = 1.3
# The frame between the windscreen, which stays, and the canopy, which opens.
WINDSCREEN = 5.45

# The opening for the crew: half as wide as here at these z, from the back to the front, and the height of the floor below it.
OPENING_Z, OPENING_X = (2.5, 2.8, 3.4, 4.2, 4.9, 5.4, 5.8, 6.0, 6.12, 6.2), (.32, .34, .372, .38, .358, .323, .267, .215, .17, .1)
FLOOR = -.36

# The piece, and the part and holder that carry it. {s} is the side.
OWNERS = {
    'Wing_Mid_{s}': ('wing1_{s}', ''), 'Flap_{s}': ('flap_{s}', 'flap_{s}'), 'Aileron_{s}': ('aileron_{s}', 'aileron_{s}'), 'TipRail_{s}': ('wingtip_{s}', ''),
    'Pylon_In_{s}': ('wing1_{s}', ''), 'Pylon_Out_{s}': ('wing2_{s}', ''), 'Fin_Fillet': ('fuselage_R', ''), 'Collar': ('tail', ''), 'Nozzle': ('tail', ''),
    'Tailplane_{s}': ('elevator_{s}', 'tail_{s}'), 'Ventral_{s}': ('hstab_{s}', ''), 'Dispenser_{s}': ('engine_{s}', ''), 'Antenna_Top': ('$', ''),
    'Antenna_Belly': ('cockpit_R', ''), 'Vane_{s}': ('nose', ''), 'Pitot': ('nose', ''), 'GunPack': ('$', ''),
    'Cockpit_Interior': ('cockpit_F', 'cabin'), 'Stick': ('cockpit_F', 'cabin'), 'Stick_WSO': ('cockpit_F', 'cabin'), 'Throttle': ('cockpit_F', 'cabin'),
    'Throttle_WSO': ('cockpit_F', 'cabin'), 'Well_Main_{s}': ('engine_{s}', ''), 'Well_Nose': ('cockpit_F', ''), 'MainDoor_{s}': ('engine_{s}', ''),
    'MainLegDoor_{s}': ('engine_{s}', 'leg_{s}'), 'MainLeg_{s}': ('engine_{s}', 'leg_{s}'), 'MainJack_{s}': ('engine_{s}', 'leg_{s}'), 'MainJack_RRod': ('engine_R', 'leg_R'), 'MainJack_RR_L': ('engine_L', 'leg_L'),
    'MainOleo_{s}': ('engine_{s}', 'foot_{s}'), 'MainWheel_{s}': ('engine_{s}', 'wheel_{s}'), 'NoseDoor_{s}': ('cockpit_F', 'gearF_{s}'), 'NoseJack': ('cockpit_F', 'leg_F'),
    'NoseJackRod': ('cockpit_F', 'leg_F'), 'NoseLeg': ('cockpit_F', 'foot_F'), 'NoseWheel': ('cockpit_F', 'wheel_F'),
}
OWNERS |= {f'Nozzle_Petal_{i:02}': ('tail', '') for i in range(1, 17)}
OWNERS = {name.replace('{s}', s): tuple(x.replace('{s}', s) for x in owner) for name, owner in OWNERS.items() for s in 'LR'}

# What turns: the holder, the part, what carries its axis, a point on it, the axis, and how far it goes.
# The model has every door shut and the legs down.
X, Z = (1, 0, 0), (0, 0, 1)
WELL = (.62, 1.03, -.66, .46)                          # of the right main wheel: least and most x, least and most z
NOSE_WELL = (0, .152, 4.197, 5.918)                    # the right half of the nose wheel's
MOVERS = [('canopy', 'cockpit_F', '', (0, .62, 2.46), X, 35), ('cabin', 'cockpit_F', '', (0, 0, 4.3), Z, 0),
          ('leg_F', 'cockpit_F', '', (0, -.62, 5.84), X, 90), ('foot_F', 'cockpit_F', '', (0, -1.85, 5.59), X, 0), ('wheel_F', 'cockpit_F', '', (0, -1.85, 5.59), X, 0)]
for side, s in SIDES:
    MOVERS += [(f'flap_{side}', f'flap_{side}', '', (1.19 * s, .327, -.978), (1.57, -.0816 * s, -.285 * s), 30),
               (f'aileron_{side}', f'aileron_{side}', '', (2.99 * s, .234, -1.271), (1.12, -.058 * s, -.203 * s), 25),
               (f'rudder_{side}', f'rudder_{side}', '', (0, .93, -4.602), (0, 1.46, -.753), 25),
               (f'tail_{side}', f'elevator_{side}', '', (.62 * s, -.05, -4.95), X, 22),
               (f'gearF_{side}', 'cockpit_F', '', (.15 * s, -.62, 5.04), Z, 92 * s), (f'bay_{side}', f'engine_{side}', '', (WELL[0] * s, -.45, -.1), Z, -95 * s),
               (f'leg_{side}', f'engine_{side}', '', (.95 * s, -.42, -.25), X, -90), (f'foot_{side}', f'engine_{side}', '', (1.42 * s, -1.73, -.6), X, 0),
               (f'wheel_{side}', f'engine_{side}', '', (1.42 * s, -1.73, -.6), X, 0)]

# How far the closed shapes for shots go, where a part would reach into one that it isn't joined to. They would push each other apart.
# Least and most of x (outwards), y and z. A part with a whole box has nothing of its own that is solid.
REACH = {'$': ((-.62, -.78, .6), (.62, .7, 2.3)), 'cockpit_R': ((-.62, -.75, 2.5), (.62, .5, 4.2)), 'cockpit_F': ((-.62, -.75, 4.4), (.62, .5, 6.5)), 'nose': ((-WIDE, -WIDE, 6.7), (WIDE, WIDE, 8.3)),
         'intake': ((.68, -WIDE, .6), (1.08, WIDE, 3.)), 'engine': ((.02, -.78, -3.1), (1., .5, .4)), 'nozzle': ((.02, -WIDE, -5.5), (WIDE, .5, -3.3)),
         'wingroot2': ((1.05, -WIDE, -1.9), (1.55, WIDE, .55)), 'wing1': ((1.65, .1, -1.2), (2.85, WIDE, WIDE)), 'wing2': ((2.95, .1, -1.3), (3.95, WIDE, WIDE)), 'wingtip': ((4.05, -WIDE, -WIDE), (WIDE,) * 3),
         'flap': ((1.65, -WIDE, -WIDE), (WIDE, WIDE, -1.25)), 'aileron': ((-WIDE,) * 3, (WIDE, WIDE, -1.4)), 'vstab1': ((.012, .8, -4.5), (WIDE, 1.28, WIDE)), 'vstab2': ((.012, 1.32, -4.9), (WIDE, 2.7, WIDE)),
         'rudder': ((.012, .95, -WIDE), (WIDE, 2.35, WIDE)), 'elevator': ((.75, -WIDE, -WIDE), (WIDE,) * 3)}
BOXES = {'fuselage_R': ((-.2, .2), (.5, .74), (-2.8, -.2)), 'tail': ((-.38, .38), (-.38, .38), (-5.7, -5.)), 'hstab': ((.36, .5), (-.75, -.5), (-4.7, -3.8)), 'wingroot1': ((1.15, 1.45), (.3, .38), (1.05, 1.5))}
# The T/A-30's joints. Two parts that share none must not touch.
JOINTS = """cockpit_R-$ cockpit_F-cockpit_R cockpit_F-$ nose-cockpit_F nose-cockpit_R wingroot1-cockpit_R wingroot1-engine wingroot1-wingroot2 fuselage_R-$ fuselage_R-cockpit_R tail-fuselage_R tail-$
wingroot2-$ wingroot2-engine wing1-wingroot2 wing1-wingroot1 wing1-$ wing1-engine wing1-cockpit_R wing2-wing1 wing2-wingroot2 wing2-wingroot1 wing2-engine wingtip-wing2 wingtip-wing1
aileron-wing2 aileron-wingtip aileron-wing1 flap-wing1 flap-wing2 engine-$ engine-fuselage_R intake-engine intake-$ intake-cockpit_R nozzle-engine nozzle-fuselage_R nozzle-tail hstab-nozzle hstab-hstab
vstab1-nozzle vstab1-hstab vstab1-tail vstab1-engine vstab2-vstab1 vstab2-nozzle vstab2-hstab rudder-vstab2 rudder-vstab1 rudder-hstab elevator-vstab1 elevator-nozzle elevator-hstab
elevator-vstab2 elevator-engine""".split()


def bare(part):
    return part[:-2] if part[-2:] in ('_L', '_R') and part not in ('cockpit_R', 'fuselage_R') else part


def turn(v, n, t):
    """Triangles clockwise as seen from outside, as the game wants them."""
    facing = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    return np.where(((facing * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)


def spare(meshes, size=2048, need=20):
    """The middles of patches of the metal picture that no triangle uses, one for each of PATCHES."""
    used = np.zeros((size // 8, size // 8), bool)
    for _, _, uv, t in meshes:
        c = np.floor(uv[t] % 1 * (size // 8)).astype(int).clip(0, size // 8 - 1)
        for low, high in zip(c.min(1), c.max(1)):
            used[max(low[1] - 1, 0):high[1] + 2, max(low[0] - 1, 0):high[0] + 2] = True
    n, found = need // 4, []
    for y in range(0, size // 8 - n):
        for x in range(0, size // 8 - n):
            if not used[y:y + n, x:x + n].any():
                used[y:y + n, x:x + n] = True
                found.append(np.array([(x + n / 2) / (size // 8), (y + n / 2) / (size // 8)]))
                if len(found) == len(PATCHES):
                    return dict(zip(PATCHES, found))
    raise SystemExit('no room for the plain patches on the metal picture')


def outwards(mesh, ends, side):
    """The mesh cut along the span: a list of what lies up to each end, counted from the middle."""
    v, n, uv, t = mesh
    left, out = (v * (side, 1, 1), n, uv, t), []
    for end, part in ends:
        piece, left = cut(left, 0, end) if end != WIDE else (left, None)
        if len(piece[3]):
            out.append((part, (piece[0] * (side, 1, 1), *piece[1:])))
    return out


def along(mesh, side):
    """The hull shared out among its parts."""
    out, left = [], mesh
    for end, part in HULL:
        piece, left = cut(left, 2, end) if end != WIDE else (left, None)
        if len(piece[3]):
            out.append((part, piece))
    back, front = INTAKE_ENDS
    shared = []
    for part, piece in out:
        if part not in ('$', 'cockpit_R'):
            shared.append((part, piece))
            continue
        ahead = None
        if part == 'cockpit_R':
            piece, ahead = cut(piece, 2, front)
        shared += outwards(piece, ((INTAKE, part), (WIDE, 'intake_{s}')), side)
        if ahead is not None and len(ahead[3]):
            shared.append((part, ahead))
    return shared


def halves(mesh):
    """The left and the right half, named by side."""
    return zip('LR', cut(mesh, 0, 0))


def opened(hull, side):
    """Half the hull without the skin over the cockpit, and the walls and the floor that show in its place."""
    left, whole = hull, []
    for axis, at, keep_low in ((2, OPENING_Z[0], True), (2, OPENING_Z[-1], False), (1, 0, True)):
        low, high = cut(left, axis, at)
        whole.append(low if keep_low else high)
        left = high if keep_low else low
    # Counted from the opening's curved edge, so that the cut along it is a straight one.
    v = left[0] * (side, 1, 1)
    v[:, 0] -= np.interp(v[:, 2], OPENING_Z, OPENING_X)
    lid, beside = cut((v, *left[1:]), 0, 0)

    def back(mesh):
        v = mesh[0].copy()
        v[:, 0] = (v[:, 0] + np.interp(v[:, 2], OPENING_Z, OPENING_X)) * side
        return v, *mesh[1:]
    lid = back(lid)
    places, weld = np.unique(lid[0].round(4), axis=0, return_inverse=True)
    t = weld.reshape(-1)[lid[3]]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
    edges = np.sort(np.concatenate([t[:, :2], t[:, 1:], t[:, ::2]]), 1)
    edges, uses = np.unique(edges, axis=0, return_counts=True)
    rim = edges[(uses == 1) & (np.abs(places[edges][:, :, 0]).max(1) > .002)]
    a, b = places[rim[:, 0]], places[rim[:, 1]]
    inwards = np.cross(b - a, (0, 1, 0))
    inwards *= np.where((inwards * ((0, 0, 4.4) - (a + b) / 2)).sum(1) < 0, -1, 1)[:, None] / np.linalg.norm(inwards, axis=1, keepdims=True).clip(1e-9)
    i, down = 4 * np.arange(len(rim))[:, None], (1, 0, 1)
    walls = (np.stack([a, b, b * down + (0, FLOOR, 0), a * down + (0, FLOOR, 0)], 1).reshape(-1, 3), np.repeat(inwards, 4, 0), None,
             np.concatenate([i + (0, 1, 2), i + (0, 2, 3)]))
    floor = (places * down + (0, FLOOR, 0), np.tile((0., 1., 0.), (len(places), 1)), None, t)
    return merge([*whole, back(beside)]), walls, floor


def door(hull, side, well):
    """The door that shuts a well, or half of it: the hull's own skin across the hole, painted in the tone of the skin beside it."""
    v, n = hull[0] * (side, 1, 1), hull[1]
    x0, x1, z0, z1 = well
    around = (n[:, 1] < -.3) & (v[:, 0] > x0 - .12) & (v[:, 0] < x1 + .06) & (v[:, 2] > z0 - .25) & (v[:, 2] < z1 + .25) & (v[:, 1] < -.2)
    x, z = np.meshgrid(np.linspace(x0 + .003, x1 - .003, 9), np.linspace(z0 + .003, z1 - .003, 9), indexing='ij')
    if x0:
        y = LinearNDInterpolator(v[around][:, [0, 2]], v[around][:, 1])(x, z)
    else:
        # The belly is round, and there is no skin on the middle line to go by.
        def terms(x, z):
            return np.stack([x**0, z, z**2, z**3, x**2, x**2 * z], -1)
        level = (n[:, 1] < -.9) & (v[:, 1] < -.55) & (v[:, 0] > x1 + .01) & (v[:, 0] < x1 + .2) & (v[:, 2] > z0 - .1) & (v[:, 2] < z1 + .1)
        y = terms(x, z) @ np.linalg.lstsq(terms(v[level, 0], v[level, 2]), v[level, 1], rcond=None)[0]
    outer = np.stack([x, y, z], -1).reshape(-1, 3)
    if np.isnan(outer).any():
        raise SystemExit('the hull has no skin around a well')
    # One tone all over: that of the skin beside the hole, away from its lines and hatches.
    paint = np.asarray(Image.open(f'{WORK}/paint/colour.png').convert('RGB'))
    beside = hull[2][around]
    tones = paint[((1 - beside[:, 1]) * len(paint)).astype(int) % len(paint), (beside[:, 0] * len(paint)).astype(int) % len(paint)].astype(float)
    uv = np.tile(beside[np.argmin(np.abs(tones - np.median(tones, 0)).sum(1))], (81, 1))
    i = np.arange(81).reshape(9, 9)
    t = np.concatenate([np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:]], -1).reshape(-1, 3), np.stack([i[:-1, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 3)])
    down = np.tile((0., -1., 0.), (81, 1))
    mirror = np.array((side, 1, 1))
    return (outer * mirror, down, uv, t), ((outer + (0, .014, 0)) * mirror, -down, None, t)


def strip(skins, place, size, side):
    """A strip that glows for formation flying, laid on the skin on one side. While it is off it has the paint of what is under it."""
    v, n, uv, _ = skins
    outward = n[:, 0] * side > .5
    y, z = np.meshgrid(place[0] + np.linspace(-.5, .5, 3) * size[0], place[1] + np.linspace(-.5, .5, 9) * size[1], indexing='ij')
    x = LinearNDInterpolator(v[outward][:, 1:], v[outward][:, 0])(y, z)
    if np.isnan(x).any():
        raise SystemExit(f'no skin under the strip at {place}')
    near = np.argmin(np.linalg.norm(v - (x[1, 4], *place), axis=1) + 9 * ~outward)
    i = np.arange(27).reshape(3, 9)
    t = np.concatenate([np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:]], -1).reshape(-1, 3), np.stack([i[:-1, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 3)])
    return np.stack([x + .004 * side, y, z], -1).reshape(-1, 3), np.tile((float(side), 0., 0.), (27, 1)), np.tile(uv[near], (27, 1)), t


def bulb(at, uv, size=(.035, .035, .09)):
    """A small lamp, longer than wide."""
    a, b = np.meshgrid(np.linspace(0, np.pi, 7), np.linspace(0, 2 * np.pi, 13), indexing='ij')
    n = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a)], -1).reshape(-1, 3)
    i = np.arange(91).reshape(7, 13)
    t = np.concatenate([np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:]], -1).reshape(-1, 3), np.stack([i[:-1, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 3)])
    return n * size + at, n, np.tile(uv, (91, 1)), t


def gathered():
    """All meshes by part, holder and sheet, and where the plain patches lie on the metal picture."""
    new, rest, _ = pickle.load(open(f'{WORK}/flat.pkl', 'rb'))
    patches = spare([m[2:] for m in rest if m[1] == 'FS9_Mech'])
    sets, seen, skins = collections.defaultdict(list), set(), collections.defaultdict(list)
    for name, material, v, n, uv, t in new + rest:
        uv = np.tile(patches[material], (len(v), 1)) if material in PATCHES else np.asarray(uv, float)
        sheet = 'metal' if material in PATCHES else MATERIALS.get(material)
        name = {'Flank1': 'Hull_R', 'Flank2': 'Hull_L'}.get(name, name)
        if name.startswith('NoseDoor_'):                   # they lie too deep in the hull and wear the paint of its back
            seen.add(name)
            continue
        mesh, letter = (np.array(v, float), np.asarray(n, float), uv, np.asarray(t)), name[-1]
        side = -1 if letter == 'L' else 1
        seen.add(name)
        if name.startswith('Hull_'):
            mesh, *tub = opened(mesh, side)
            pairs = [(part, '', piece) for part, piece in along(mesh, side)]
            skins[letter].append(mesh)
            for wall in tub:
                wall = (*wall[:2], np.tile(patches['Tub'], (len(wall[0]), 1)), wall[3])
                for part, piece in along(wall, side):
                    sets[part, '', 'metal'].append(piece)
        elif name in ('Wing_L', 'Wing_R'):
            pairs = [(part, '', piece) for part, piece in outwards(mesh, WING, side)]
        elif name in ('Fin', 'Fin_Cap', 'Rudder'):
            pairs = []
            for letter, half in halves(mesh):
                if name == 'Fin':
                    skins['fin_' + letter].append(half)
                    pairs += [(part + letter, '', piece) for part, piece in zip(('vstab1_', 'vstab2_'), cut(half, 1, FIN))]
                else:
                    pairs.append((f'vstab2_{letter}', '', half) if name == 'Fin_Cap' else (f'rudder_{letter}', f'rudder_{letter}', half))
        elif name in ('Canopy_Glass', 'Canopy_Frames'):
            pairs = [('cockpit_F', holder, both(piece)) for holder, piece in zip(('canopy', ''), cut(mesh, 2, WINDSCREEN + .012))]
        elif name in OWNERS:
            pairs = [(*OWNERS[name], both(mesh) if sheet == 'cabin' else mesh)]
        else:
            raise SystemExit(f'nothing carries {name}')
        for part, holder, piece in pairs:
            if len(piece[3]):
                sets[part.replace('{s}', letter), holder, sheet].append(piece)
    missing = set(OWNERS) - seen
    if missing:
        raise SystemExit(f'the model has no {sorted(missing)}')
    strips = []
    for letter, side in SIDES:
        hull, fin = merge(skins[letter]), merge(skins['fin_' + letter])
        for part, holder, well in ((f'engine_{letter}', f'bay_{letter}', WELL), ('cockpit_F', f'gearF_{letter}', NOSE_WELL)):
            painted, inside = door(hull, side, well)
            sets[part, holder, 'skin'].append(painted)
            sets[part, holder, 'metal'].append((*inside[:2], np.tile(patches['FS9_Mech_Green'], (len(inside[0]), 1)), inside[3]))
        strips.append(strip(hull, (.08, 6.1), (.05, .55), side))
        sets[f'vstab2_{letter}', '', 'light'].append(strip(fin, (2., -4.35), (.05, .42), side))
        sets[f'wingtip_{letter}', '', 'light'].append(bulb((4.40 * side, .166, .05), fin[2][0]))
    sets['cockpit_F', '', 'light'] = strips
    return sets, patches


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
    near = simpler(*tidy(*mesh), .0015, True)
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
        if sheet == 'skin' and bare(part) not in BOXES and not holder.startswith(('canopy', 'leg', 'gear', 'bay')):
            points[part] += [m[0][np.unique(m[3])] for m in meshes]
    out = {}
    for part, all_ in points.items():
        name = bare(part)
        side = [-1 if part.endswith('_L') else 1, 1, 1]
        all_ = np.concatenate(all_) * side
        out[part] = solid(np.clip(all_, *REACH[name]) * side)
    for name, box in BOXES.items():
        for part in [name] if name in ('tail', 'fuselage_R') else [f'{name}_{s}' for s in 'LR']:
            out[part] = solid(np.array([(x * (-1 if part.endswith('_L') else 1), y, z) for x in box[0] for y in box[1] for z in box[2]]), 1)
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
    sets, _ = gathered()
    pieces = [(key, merge(meshes)) for key, meshes in sets.items()]
    data, total = struct.pack('<4si', b'FS9B', len(pieces)), np.zeros(3, int)
    for (part, holder, sheet), (v, n, uv, t) in pieces:
        shapes = levels((v, n, uv, turn(v, n, t)))
        total += [len(s[3]) for s in shapes]
        data += text(part) + text(holder) + struct.pack('<B', SHEETS.index(sheet)) + b''.join(shape(*s) for s in shapes)
    data += struct.pack('<i', len(MOVERS))
    for name, part, parent, at, line, angle in MOVERS:
        data += text(name) + text(part) + text(parent) + np.r_[at, np.divide(line, np.linalg.norm(line)), angle].astype('<f4').tobytes()
    closed = solids(sets)
    data += struct.pack('<i', len(closed))
    for part, (v, t) in closed.items():
        data += text(part) + struct.pack('<ii', len(v), t.size) + v.astype('<f4').tobytes() + t.astype('<u2').tobytes()
    print(len(pieces), 'pieces with', total, 'triangles,', len(closed), 'solids:', *sorted(closed))
    return data


def sheet(kind, which, patches=None):
    """One of the author's sheets at half its size, with the plain patches painted in. Theirs come with the normal's x in the alpha, as
    the game stores it."""
    source = 'mech.png' if (kind, which) == ('Mech', 'Basecolor') else next(f for f in sorted(os.listdir(f'{WORK}/paint')) if f.startswith(f'FS9_{kind}_{which}'))
    image = Image.open(f'{WORK}/paint/{source}').convert('RGBA')
    if which == 'Normal':
        _, green, _, alpha = image.split()
        full = Image.new('L', image.size, 255)
        image = Image.merge('RGBA', (alpha, green, full, full))
    for name, place in (patches or {}).items():
        x, y = int(place[0] * image.width), int((1 - place[1]) * image.height)
        colour = {'Basecolor': PATCHES[name], 'Normal': (128, 128, 255, 255), 'Metallic': (10, 10, 10, 90)}[which]
        image.paste(colour, (x - 16, y - 16, x + 16, y + 16))
    return image.resize((1024, 1024), Image.LANCZOS)


if __name__ == '__main__':
    folder, which = sys.argv[1], sys.argv[2:] or ['model', 'pictures']
    os.makedirs(folder, exist_ok=True)
    if 'model' in which:
        pack.write(f'{folder}/shapes.bin', model())
    if 'pictures' in which:
        def load(name):
            return Image.open(f'{WORK}/paint/{name}.png').convert('RGBA')
        pack.write(f'{folder}/colour.bin', picture(load('colour')))
        pack.write(f'{folder}/relief.bin', pack.relief(load('relief').resize((2048, 2048), Image.BOX)))
        pack.write(f'{folder}/gloss.bin', picture(load('gloss').resize((1024, 1024), Image.BOX)))
        for name, kind, plain in (('metal', 'Mech', gathered()[1]), ('cabin', 'Cockpit', None)):
            pack.write(f'{folder}/{name}-colour.bin', picture(sheet(kind, 'Basecolor', plain)))
            pack.write(f'{folder}/{name}-relief.bin', pack.relief(sheet(kind, 'Normal', plain)))
            pack.write(f'{folder}/{name}-gloss.bin', picture(sheet(kind, 'Metallic', plain)))
