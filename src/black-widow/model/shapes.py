"""Cuts the model into the pieces that hang on the aircraft's real parts, so that each can be hit, painted and lost:
python3 shapes.py writes $WIDOW_WORK/pieces.pkl"""
import pickle
import numpy as np
from archive import WORK, load, parts, poses
from smooth import cut, join, merge, refine, unit

BODY = 'yf23_00_Decal_Inst'
REST = 50          # the frame with flaps, doors and nozzles at rest, and the gear down
SIDES = (('L', -1), ('R', 1))


def sheet(material):
    if 'Canopy' in material:
        return 'canopy'
    if 'Glass' in material:
        return 'glass'
    return 'skin'


def both(mesh, name, out):
    """Hands a mesh of the left and right side to name(side)."""
    left, right = cut(mesh, 0, 0)
    for (letter, _), half in zip(SIDES, (left, right)):
        out.setdefault(name(letter), []).append(half)


def carve(mesh):
    """The hull by the KR-67's part names. Its own parts have almost the same shapes in the same places."""
    out = {}
    rest, nose = cut(mesh, 2, 8.0)
    rest, cockpit = cut(rest, 2, 5.4)
    out['nose'], out['cockpit'] = [nose], [cockpit]
    aft, fore = cut(rest, 2, .5)
    mid, far = None, None

    def rings(mesh, *widths):
        """Cuts a mesh at distances from the middle, the innermost first."""
        rings_ = []
        for width in widths:
            left, right = cut(mesh, 0, -width)
            right, beyond = cut(right, 0, width)
            rings_.append(right)
            mesh = merge([left, beyond])
        return rings_ + [mesh]

    belly, root, *wings = rings(fore, 1.05, 2.45, 4.3, 6.0)
    out['fuselage_F'] = [belly]
    under, over = cut(root, 1, -.06)
    both(under, lambda s: f'intake_{s}', out)
    both(over, lambda s: f'wingRoot_{s}', out)
    for piece, name in zip(wings, ('wing1', 'wing2', 'wingtip')):
        both(piece, lambda s: f'{name}_{s}', out)

    aft, mid = cut(aft, 2, -2.4)
    centre, bay, *wings = rings(mid, .8, 2.45, 4.3, 6.0)
    out['$'] = [centre]
    both(bay, lambda s: f'gearbay_{s}', out)
    for piece, name in zip(wings, ('wing1', 'wing2', 'wingtip')):
        both(piece, lambda s: f'{name}_{s}', out)

    spine, engine, boom, *wings = rings(aft, .75, 1.72, 2.45, 4.3)
    tail, middle = cut(spine, 2, -4.4)
    out['tail'], out['fuselage_R'] = [tail], [middle]
    nozzle, engine = cut(engine, 2, -5.6)
    both(engine, lambda s: f'engine_{s}', out)
    both(nozzle, lambda s: f'nozzle_{s}', out)
    both(boom, lambda s: f'tail_{s}', out)
    for piece, name in zip(wings, ('wing1', 'wing2')):
        both(piece, lambda s: f'{name}_{s}', out)
    return {part: merge(pieces) for part, pieces in out.items()}


def loose(mesh):
    """The connected lumps of a mesh."""
    v, n, uv, t = mesh
    _, weld = np.unique(np.round(v, 4), axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    e = weld[t]
    count = weld.max() + 1
    graph = coo_matrix((np.ones(2 * len(t)), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 2]])), (count, count))
    _, label = connected_components(graph, False)
    return [join(v, n, uv, t[label[e[:, 0]] == k]) for k in np.unique(label[e[:, 0]])]


def split_flap(mesh):
    """Upper and lower half of a flap, which opens like a book as an airbrake."""
    v, n, uv, t = mesh
    face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])[:, 1] * -1
    up = np.where(np.abs(face) > 1e-6, face > 0, n[t].mean(1)[:, 1] > 0)
    return (v, n, uv, t[up]), (v, n, uv, t[~up])


def axis(actor, name, frames):
    """Where a pivot is and the line it turns about, from two frames of the animation. Points to the right or ahead."""
    i = [p['name'] for p in actor['pivots']].index(name)
    a, b = (unit(poses(actor, f)[i][:3, :3].T).T for f in frames)
    turn = b @ a.T
    line = unit(np.array([turn[2, 1] - turn[1, 2], turn[0, 2] - turn[2, 0], turn[1, 0] - turn[0, 1]]))
    return poses(actor, REST)[i][:3, 3], line * np.sign(line[np.abs(line).argmax()])


def pieces():
    """[(part, what it moves with, sheet, near mesh, far mesh)], and the hinge lines."""
    actors = load()
    air = actors['Airframe']
    out, hinges = [], {}

    def add(part, holder, sheet_, mesh, steps=1):
        if len(mesh[3]):
            out.append(dict(part=part, holder=holder, sheet=sheet_, near=refine(*mesh, steps), mid=mesh))

    for name, material, *mesh in parts(air, REST):
        kind = sheet(material)
        if name == 'Body' and material == BODY:
            # The curved patches first, the cuts after, so that both sides of a cut fit.
            coarse, fine = carve(tuple(mesh)), carve(refine(*mesh, 3))
            for part in coarse:
                out.append(dict(part=part, holder='', sheet='skin', near=fine[part], mid=coarse[part], hull=True))
        elif name == 'Body' and kind == 'canopy':
            add('cockpit', 'canopy' if 'Canopy1' in material else 'windscreen', 'canopy', tuple(mesh), 3)
        elif name == 'Body' and kind == 'glass':
            if 'HUD' in material:
                add('cockpit', 'inside', 'glass', tuple(mesh))
        elif name == 'Body':
            # The cockpit without its seat: the game brings a seat that can be ejected.
            lumps = [l for l in loose(tuple(mesh)) if not is_seat(l)]
            add('cockpit', 'inside', 'skin', merge(lumps))
        elif name in ('RefuelOff',):
            add('fuselage_F', '', 'skin', tuple(mesh))
        elif name.startswith('Front_Flap'):
            side = 'L' if name.endswith('1') else 'R'
            whole = tuple(mesh)
            low, high = cut(whole, 0, -4.3 if side == 'L' else 4.3)
            inner, outer = (high, low) if side == 'L' else (low, high)
            add(f'wing1_F{side}', 'edge', 'skin', inner)
            add(f'wing2_F{side}', 'edge', 'skin', outer)
            hinges[f'wing1_F{side}'] = hinges[f'wing2_F{side}'] = axis(air, name, (REST, 100))
        elif name.startswith('Flap'):
            side = 'L' if name.endswith('1') else 'R'
            upper, lower = split_flap(tuple(mesh))
            add(f'flap_{side}', 'upper', 'skin', upper)
            add(f'flap_{side}', 'lower', 'skin', lower)
            hinges[f'flap_{side}'] = axis(air, name, (0, REST))
        elif name.endswith('Aileron') or name.endswith('Elevator'):
            part = f"{name[2:].lower()}_{name[0]}"
            add(part, 'hinge', 'skin', tuple(mesh))
            hinges[part] = axis(air, name, (0, REST))
        elif name.startswith('Nozzle'):
            left, right = cut(tuple(mesh), 0, 0)
            for (side, _), half in zip(SIDES, (left, right)):
                add(f'nozzle_{side}', name.lower(), 'skin', half)
            hinges[name.lower()] = axis(air, name, (REST, 100))
        elif name in ('SWPCover_01', 'SWPCover_02'):
            side = 'L' if name.endswith('1') else 'R'
            add('fuselage_F', f'bay_{side}', 'skin', tuple(mesh))
            hinges[f'bay_{side}'] = axis(air, name.replace('SWP', 'Missile_'), (REST, 60))
        elif name == 'Gun_Cover':
            add('gearbay_R', 'gun', 'skin', tuple(mesh))
            hinges['gun'] = axis(air, name, (REST, 100))
        elif name.startswith('SWPCover'):
            pass        # the launchers of another game; the weapons here bring their own
        else:
            raise SystemExit(f'{name}: no place for this part')
    gear = actors['GearOn']
    for name, material, *mesh in parts(gear, REST):
        part = 'cockpit' if name in NOSE_LEG else 'gearbay_L' if leg(gear, name, material, mesh) < 0 else 'gearbay_R'
        add(part, f'gear:{name}', 'skin', tuple(mesh), 2 if name.startswith('Tire') else 1)
    return out, hinges, gear


NOSE_LEG = {'F_Suspension_01', 'F_Suspension_02', 'F_Suspension_03', 'Tire_01', *(f'LandingGear_{i:02}' for i in (1, 2, 3, 10, 11, 12, 13, 14))}


def leg(actor, name, material, mesh):
    return mesh[0][:, 0].mean()


def is_seat(lump):
    v = lump[0]
    low, high = v.min(0), v.max(0)
    return -.33 < low[0] and high[0] < .33 and low[2] > 5.72 and high[2] < 6.5 and high[2] - low[2] < .75


if __name__ == '__main__':
    out, hinges, _ = pieces()
    pickle.dump((out, hinges), open(f'{WORK}/pieces.pkl', 'wb'))
    for p in out:
        v = p['near'][0]
        print(f"{p['part']:12} {p['holder']:22} {p['sheet']:7}{len(p['near'][3]):6}{len(p['mid'][3]):6}  {np.round(v.min(0), 2)} {np.round(v.max(0), 2)}")
    for name, (at, line) in hinges.items():
        print(name, np.round(at, 3), np.round(line, 3))
    print('triangles', sum(len(p['near'][3]) for p in out), sum(len(p['mid'][3]) for p in out))
