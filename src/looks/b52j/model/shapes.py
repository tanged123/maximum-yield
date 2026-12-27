"""Rounds the B-52J's parts. Writes b52.pkl (the painted parts, placed on the aircraft, for prep.py) and shapes.pkl (every changed mesh, for export.py)."""

import pickle
import re

import numpy as np
from scipy.spatial import cKDTree

from load import WORK
from refine import refine

# far-off versions, frames that show through damage, the cockpit's inside, and small parts that are fine as they are
LEAVE = re.compile(
    r'_LoD|_struct|innerShell|^cp_|bombBay|throttle|needle|wellBox|^mfd|seat|console|yoke|pedal|adi|navlight|lamp|outDoor|hsabPylon|tailgun|_rack|tlink'
)
SMALL = re.compile(r'(outDoor|hsabPylon|tailgun)(?!.*_LoD$)')
ROUND = re.compile(r'Skin|Tyre|Gear|Engine')


def read():
    return [pickle.load(open(f'{WORK}/{n}.pkl', 'rb')) for n in ('tree', 'mesh')]


def flown(materials):
    """The mod holds the aircraft twice, with other axes in each: as the game flies it, and as it was drawn, which is never used."""
    return any(m and m.startswith('B52_B52_') for m in materials)


def placed(place, mesh):
    """The mesh's points on the aircraft: place, direction and place on the sheet."""
    _, points, normals, sheet, _ = mesh
    turn = place[:3, :3]
    n = normals @ np.linalg.inv(turn)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    return np.concatenate([points @ turn.T + place[:3, 3], n, sheet if sheet is not None else np.zeros((len(points), 2))], 1).astype('f4')


def whole(t):
    return t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]


def unstray(v, t):
    """Some of the mod's faces reach across half of its sheet. They get the colour of the nearest sound face instead."""
    points, sheet = v[t][:, :, :3], v[t][:, :, 6:8]
    sides = lambda q: np.linalg.norm(q - np.roll(q, 1, 1), axis=2)
    dots = sides(sheet) * 8192 / np.maximum(sides(points), 0.004)  # a metre
    bad = ((sides(sheet) > 0.004) & ((dots > 2600) | ((dots > 1000) & (sides(sheet) > 0.06)))).any(1)
    if not bad.any() or bad.all():
        return v, t
    good = np.flatnonzero(~bad)
    where = lambda i: np.concatenate([points[i].mean(1), 1.5 * v[t[i]][:, :, 3:6].mean(1)], 1)
    near = good[cKDTree(where(good)).query(where(np.flatnonzero(bad)))[1]]
    more = v[t[bad]].reshape(-1, 8).copy()
    more[:, 6:8] = np.repeat(sheet[near].mean(1), 3, 0)
    t = t.copy()
    t[bad] = len(v) + np.arange(len(more)).reshape(-1, 3)
    return np.concatenate([v, more]).astype('f4'), t


def main():
    tree, meshes = read()
    parts, small = {}, {}
    for path, _, place, i, materials, _ in tree:
        name = meshes[i][0]
        if path.split('/')[1] != 'B52' or not flown(materials):
            continue
        if SMALL.match(name):
            small.setdefault('leaf_' + name, (placed(place, meshes[i]), meshes[i][4][0], None, None))
        elif not LEAVE.search(name) and any(m and ROUND.search(m) for m in materials):
            parts.setdefault(name, (place, meshes[i], materials))
    before = {f'{n}#{j}': (placed(place, mesh), whole(t)) for n, (place, mesh, _) in parts.items() for j, t in enumerate(mesh[4])}
    # the cockpit's glass stays flat: rounder, it would leave gaps to its frame
    after = refine(before, lambda n: n == 'cockpit#1', least=0.002, shortest=0.02)
    skin, changed = small, {}
    for n, (place, mesh, materials) in parts.items():
        pieces = []
        for j in range(len(mesh[4])):
            v, t = after[f'{n}#{j}'][:2]
            if 'Skin' in (materials[j] or '') and len(t):
                v, t = unstray(v, t)
                skin['fin' if n == 'tail' else n if n not in skin else f'{n}#{j}'] = (v, t, None, None)
            pieces.append((v, t))
        if any(len(t) != len(before[f'{n}#{j}'][1]) or t is not after[f'{n}#{j}'][1] for j, (_, t) in enumerate(pieces)):
            changed[n] = (place, pieces)
            old, new = (
                np.concatenate([x[f'{n}#{j}'][0][x[f'{n}#{j}'][1]].reshape(-1, 8) for j in range(len(mesh[4]))])[:, :3] for x in (before, after)
            )
            grown = max(np.abs(old.min(0) - new.min(0)).max(), np.abs(old.max(0) - new.max(0)).max())
            assert grown < 0.12, f'{n} changed its outline by {grown:.2f} m'
    print(
        len(changed),
        'of',
        len(parts),
        'meshes changed,',
        sum(len(x[1]) for x in before.values()),
        'faces before,',
        sum(len(x[1]) for x in after.values()),
        'after',
    )
    pickle.dump(skin, open(f'{WORK}/b52.pkl', 'wb'))
    pickle.dump(changed, open(f'{WORK}/shapes.pkl', 'wb'))


if __name__ == '__main__':
    main()
