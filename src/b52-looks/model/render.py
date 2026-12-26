"""Draws the B-52J outside the game: render.py <livery, or old:<the mod's picture>> <views> <folder>"""

import pickle
import re
import sys

from load import WORK
from scene import add, ground, mat, reset, shot
from shapes import flown, placed, read

VIEWS = {  # camera, what it looks at, field of view; across, up, along
    'game': ((-24, 1.5, 38), (-5, 0.6, 1), 54),
    'eng': ((-19, -1.5, 22), (-13.5, -0.4, 8), 36),
    'nose': ((-10.5, 1.6, 34.5), (-0.4, -0.4, 20), 42),
    'rear': ((-26, 9, -36), (-1, 1.5, -3), 48),
    'top': ((-26, 22, 24), (-4, 0, 1), 52),
    'over': ((-36, 20, -33), (-1, 0, -1), 50),
    'gear': ((-9, -2.2, 19), (-0.5, -2.4, 9), 40),
}
HIDDEN = re.compile(r'_LoD|_struct|innerShell|^cp_|bombBay|throttle|needle')
COLOURS = {
    'Tyre': (0.03, 0.03, 0.03),
    'GearDark': (0.08, 0.08, 0.08),
    'GearMetal': (0.5, 0.5, 0.5),
    'GearChrome': (0.7, 0.7, 0.7),
    'GearRim': (0.6, 0.6, 0.6),
    'EngineDuct': (0.12, 0.12, 0.13),
    'EngineMetal': (0.35, 0.33, 0.31),
    'Glass': (0.02, 0.03, 0.03),
}


def build(skin, new):
    tree, meshes = read()
    changed = pickle.load(open(f'{WORK}/shapes.pkl', 'rb')) if new else {}
    made = {'Skin': skin}
    for path, active, place, i, materials, shown in tree:
        name, last = meshes[i][0], path.split('/')[-1]
        if path.split('/')[1] != 'B52' or not (active and shown) or not flown(materials) or HIDDEN.search(last) or HIDDEN.search(name):
            continue
        pieces = changed[name][1] if name in changed else [(placed(place, meshes[i]), t) for t in meshes[i][4]]
        for j, (v, t) in enumerate(pieces):
            q = ((materials[j] if j < len(materials) else None) or 'Glass').replace('B52_', '')
            if q.startswith('CP_') or q in ('StructMetal', 'StructPrimer'):
                continue
            if q not in made:
                colour = next((c for k, c in COLOURS.items() if k in q), (0.5, 0.5, 0.5))
                made[q] = mat(q, colour, rough=0.08 if q == 'Glass' else 0.5, metal=0.8 if 'Metal' in q or 'Chrome' in q else 0)
            add(f'{last}{j}', v, t, made[q])
    ground(-3.83)


if __name__ == '__main__':
    livery, views, to = sys.argv[1:4]
    reset()
    old = livery.startswith('old:')
    if old:
        livery = livery[4:]
        build(mat('skin', img=f'{WORK}/{livery}.png'), False)
    else:
        build(mat('skin', img=f'{WORK}/b52_{livery}.png', normal=f'{WORK}/b52_nrm.png', mask=f'{WORK}/b52_msk.png'), True)
    for view in views.split(','):
        shot(*VIEWS[view], f'{to}/{livery}_{view}.jpg')
