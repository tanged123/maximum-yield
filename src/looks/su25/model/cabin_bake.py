"""Puts the Su-25's cockpit together, paints it and packs it:  SU25_WORK=<work folder> python3 cabin_bake.py <folder of the .bin files>

The shell is the mod's own tub, panel and frames as extract.py read them. cabin.py adds the equipment, and ../../../shared/model/cabin_painter.py
paints all of it.
"""
import os, pickle, sys
import numpy as np
from PIL import Image
import cabin, cabin_paint
import forms
import cabin_painter

WORK = os.environ['SU25_WORK'] + '/'


def shell():
    """The mod's own shapes that make the cockpit's inside, in the aircraft's axes, with equal points joined."""
    points, faces = [], []
    _, O = pickle.load(open(WORK + 'su25.pkl', 'rb'))
    wanted = ('/Su25/Su25Exterior/Su-25_root/Cockpit',) + tuple('/Su25/fuselage_F/cockpit/Su25Cockpit/' + n for n in ('Cockpit_root/Panel', 'Cockpit_root/Hub', 'FrontArchInner_Interior', 'CanopyArchInner_Interior'))
    for x in O:
        if x['path'] not in wanted: continue
        w = x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3]
        u, i = np.unique(w.round(5), axis=0, return_inverse=True); i = i.ravel(); o = len(points); points += u.tolist()
        for t in np.concatenate(x['tris']):
            if len(set(i[t])) == 3: faces.append([o + int(q) for q in i[t]])
    return points, faces


def main(out):
    sheet, sizes, unit = cabin_paint.sheet(), {}, cabin.unit
    def measured(k, side, z0, z1, uv, *more): face, w, d = unit(k, side, z0, z1, uv, *more); sizes[next(n for n, q in sheet.items() if q == uv)] = (w, d); return face, w, d
    cabin.unit = measured
    try: kit = cabin.build(sheet)
    finally: cabin.unit = unit
    pivots = {'stick': cabin.STICK, 'throttle': cabin.throttle()}; print('pivots, the same in Cabin.cs:', {a: np.round(b, 4).tolist() for a, b in pivots.items()})
    made = list(cabin_painter.models(cabin_painter.bake(kit, WORK + 'cabin.png', 2048, shell()), pivots)); cabin_paint.paint(sizes).save(WORK + 'cabin_labels.png')
    os.makedirs(out, exist_ok=True); to = lambda f: os.path.join(out, f)
    forms.pack.write(to('cabin.bin'), forms.models(made))
    forms.pack.write(to('cabin_paint.bin'), forms.picture(Image.open(WORK + 'cabin.png').convert('RGBA'))); forms.pack.write(to('cabin_labels.bin'), forms.picture(Image.open(WORK + 'cabin_labels.png').convert('RGBA')))


if __name__ == '__main__': main(sys.argv[1])
