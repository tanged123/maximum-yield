"""The J-36 Yulong: only new paint, on the mod's own shape. Its sheet also holds the bays, the landing gear and the engines, which stay as they are.
First ./run.sh yulong.py <the mod's .nobp file> reads the mod; then skin.py paints and export.py packs, as for the other aircraft."""
import os
import pickle
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

from archive import WORK
from paint import step
from seams import box, frame, hatch, teeth

NAME = 'j36'
SKIN = ('skin', 'inside')
PLAIN, RELIEF, GLOSS, SHADE = 'colour2.png', 'relief.png', 'gloss.png', 'shade.png'
PIXEL = .009          # metres on the aircraft for each of the sheet's 4096
MIDDLE = None
REDRAWN, FITTINGS, DRAWINGS = [], [], []
DIRT = 0.          # the mod's stains follow its zigzag joints, which are gone
LINES = 'laid'
SMOOTH = True
CAPS = True
CORNERS = True
BLUR = 5
GREY = dict(grime=(.10, .105, .115), plates=.045, dirt=.7)
LIVERIES = {'colour': ('colour.png', GREY), 'colour2': ('colour2.png', GREY)}          # the mod's
LIVERIES.update({          # those of the Livery Pack
    'night': ('night.png', dict(ready=True, grime=(.035, .035, .04), plates=.09, dirt=.6)),
    'jade': ('jade.png', dict(ready=True, grime=(.02, .05, .045), plates=.05, dirt=.6)),
    'desert': ('desert.png', dict(ready=True, grime=(.17, .13, .09), plates=.035, dirt=.8)),
    'arctic': ('arctic.png', dict(ready=True, grime=(.2, .21, .22), plates=.03, dirt=.8)),
})

OUTSIDE = r'^PART_(?!Nozzle)|^PIVOT_(Flap|MBombay_Gate|SBombay_Gate|LandGearGate_[LR]$|LandgearGate_F_[LR]$|FuelGate|FuelUp$|CopGate$)'
WING = '^(PART_(Wing|Leading|Elevon)|PIVOT_Flap)'
BODY = '^PART_(?!DorsalInlet|Nozzle)|^PIVOT_[MS]Bombay_Gate'


# ---- the panels, after the mod's own joints: how far forward, then how far out (or up, from the side), in metres ----

UPPER = [
    [(9.95, .1), (9.3, .78), (8.4, 1.0), (6.9, 1.3), (6.35, 1.05), (6.1, .6), (6.1, 0)],          # around the canopy
    [(8.1, 1.17), (8.1, 1.95)], [(6.9, 1.3), (6.75, 2.1), (6.1, 2.25)], [(6.1, .6), (5.15, .75), (5.15, 1.95)],
    frame(5.15, 1.95, 3.05), [(5.15, 1.95), (2.6, 2.25), (-7.95, 2.25)],
    frame(2.75, 2.25, 3.35), frame(2.75, 3.35, 3.95), [(2.75, 3.35), (.65, 3.35)], teeth(.65, 1.15, 2.25, .1, .22), frame(.65, 2.25, 4.75), frame(-1.6, 1.0, 2.25),
    teeth(-3.65, 0, 2.25, .1, .25), frame(-5.25, 1.05, 2.25), [(-3.65, 1.05), (-7.95, 1.05)],
    frame(-1.4, 2.25, 5.75), frame(-4.1, 2.25, 7.85), teeth(-6.9, 2.25, 4., .12, .29), frame(-6.9, 4., 10.1), [(-1.4, 4.), (-6.9, 4.)], [(-4.1, 5.95), (-6.9, 5.95)],
    [(-6.9, 3.1), (-8.45, 3.1)], *[[(-6.9, x), (-z, x)] for x, z in ((4.8, 8.2), (6.35, 7.9), (7.8, 7.5))],
    *[hatch(z, x, long, wide) for z, x, long, wide in ((5.6, 1.1, .56, .36), (.08, 2.52, .56, .36), (-.72, 4.13, .56, .4), (-.93, 1.31, .54, .36), (-.93, 1.66, .54, .36), (-5.78, 1.63, .66, .42), (-7.12, 1.7, .92, .4))],
    hatch(4.1, 2.75, .8, .34, toothed=True), hatch(-2.55, 1.62, .9, .5, toothed=True), hatch(-2.7, 3.1, .9, .42), hatch(-5.4, 4.95, .9, .42, toothed=True),
    hatch(-5.5, 3.1, .7, .36), hatch(-3., 5.1, .7, .34), hatch(-7.4, 5.5, .5, .5),
]
SCOOP = [teeth(.65, 0, 1.4, .1, .24), frame(-1.6, 0, 1.4), hatch(1.6, .55, .7, .3, toothed=True)]
LOWER = [
    teeth(4.2, 0, 1.25), [(4.2, 1.25), (2.1, 1.25)], teeth(2.1, 1.25, 2.2), teeth(-2.5, 0, 2.2),
    [(4.2, .47), (-2.5, .47)], [(4.2, 1.27), (-2.5, 1.27)], [(2.1, 1.62), (-2.5, 1.62)], [(2.1, 2.2), (-2.5, 2.2)],
    [(-2.5, 1.0), (-7.5, 1.0)], [(-2.5, 1.75), (-4.2, 1.75), (-4.55, 2.3), (-7.5, 2.3)], teeth(-7.5, 0, 3.05),
    frame(2.75, 2.9, 3.95), frame(.6, 3.35, 4.8), [(1.3, 3.35), (-6.3, 3.35), (-6.6, 3.1), (-8.45, 3.1)],
    frame(-1.2, 3.35, 5.6), frame(-3.9, 3.35, 7.75), teeth(-6.4, 3.35, 4.8, .12, .29), frame(-6.4, 4.8, 9.75), [(-1.2, 5.65), (-3.9, 5.65)], [(-3.9, 7.85), (-7.4, 7.85)],
    *[[(-6.4, x), (-z, x)] for x, z in ((4.8, 8.2), (6.35, 7.9))],
    [(10.4, .3), (9.35, .3)], [(9.35, 0), (9.35, .35), (9.1, .5)], [(8.1, .55), (7.15, .55)], teeth(7.15, .45, 2.0),
    hatch(3.2, 1.9, .8, .36, toothed=True), hatch(-3.4, .5, .9, .4, toothed=True), hatch(-5.4, .5, .8, .36), hatch(-5.6, 1.65, 1., .46, toothed=True),
    hatch(-3.4, 2.75, .7, .32), hatch(-.2, 4.1, .7, .34), hatch(-2.6, 4.5, .9, .42, toothed=True), hatch(-5.2, 4.6, .8, .36), hatch(-5.2, 6.4, .7, .32),
]
SENSORS = [
    ('below', '^PART_', [hatch(9.0, .0, .5, .2), hatch(-3.2, 1.4, .42, .14)]),
]
EDGES = [('above', '^(PART|PIVOT_Flap)', .11)]
LAID = [('above', BODY + '|^PIVOT_Flap', .6, UPPER), ('above', '^PART_DorsalInlet', .6, SCOOP), ('below', '^(PART_(?!Nozzle)|PIVOT_[MS]Bombay_Gate|PIVOT_Flap)', .6, LOWER)]


def parts():
    """All parts, without the few faces that show a speck of the sheet stretched or shrunk: they would claim its place for somewhere else."""
    found = pickle.load(open(f'{WORK}/{NAME}/parts.pkl', 'rb'))
    for x in found:
        for i, faces in enumerate(x['tris']):
            if x['mats'][i] == SKIN[0]:
                place, sheet = (x['v'] @ x['m'][:3, :3].T)[faces], x['uv'][faces]
                wide = np.linalg.norm(np.cross(place[:, 1] - place[:, 0], place[:, 2] - place[:, 0]), axis=1)
                (a, b), (c, d) = (sheet[:, 1] - sheet[:, 0]).T, (sheet[:, 2] - sheet[:, 0]).T
                scale = np.sqrt(wide / np.maximum(np.abs(a * d - b * c), 1e-12)) / (4096 * PIXEL)
                x['tris'][i] = faces[(scale > .6) & (scale < 1.6)]
    return found


def shaped(old):
    return old


def written(file):
    """The lettering, whole: from its bright middle out to where it fades into the paint."""
    tone = np.asarray(Image.open(f'{WORK}/{NAME}/src/{file}').convert('L'), 'f4')
    brighter = tone > nd.median_filter(tone, 15) + 7
    return nd.binary_dilation(nd.binary_dilation(tone > 138, iterations=3) & brighter)


def regions(h):
    """Only the outer paint is ours: what is grey to blue and lies open. Primer is beige, the bays and engines are brown,
    and the sensor windows a strong blue."""
    colour, shade = (np.asarray(Image.open(f'{WORK}/{NAME}/src/{name}.png').convert('RGB'), 'f4') / 255 for name in ('colour2', 'shade'))
    blue = colour[..., 2] - colour[..., 0]
    cool = (blue >= -.012) & (blue < .13) & (colour.mean(2) < .55)
    cool = nd.binary_opening(nd.binary_closing(cool, iterations=2), iterations=2) | written('colour2.png')
    open_ = nd.minimum_filter(nd.maximum_filter(shade[..., 0], 17), 17)
    ours = nd.gaussian_filter((cool & (open_ > .3)).astype('f4'), 1)
    skin = nd.maximum_filter(np.load(f'{WORK}/{NAME}/map.npz')['hull'], 19)          # skin.py's own test for fittings takes specks of the paint for some
    ours = step(.35, .65, ours[tuple(a // 2 for a in h.at)])
    h.hull = (skin[h.at] * ours).astype('f4')
    lamps = nd.gaussian_filter(((np.abs(blue) > .13) | (colour.mean(2) > .55)).astype('f4'), .7)          # and windows; the dull covers wear the livery
    h.fittings = (skin[h.at] * (1 - ours) * step(.3, .7, lamps[tuple(a // 2 for a in h.at)])).astype('f4')
    h.lines = np.load(f'{WORK}/{NAME}/art.npz')['lines'][h.at].astype('f4') * h.hull
    h.move = np.zeros(len(h.x), bool)
    h.stations = []


def marks(h, colour, look, stamp, text):
    return colour


def read(file):
    """The parts and pictures of the mod, for the other scripts."""
    import re

    import UnityPy
    from UnityPy.helpers.MeshHelper import MeshHandler

    data = open(file, 'rb').read()
    objects = {o.path_id: o for o in UnityPy.load(data[data.find(b'UnityFS'):]).objects}
    os.makedirs(f'{WORK}/{NAME}/src', exist_ok=True)

    def world(pid):
        t = objects[pid].read()
        x, y, z, w = (getattr(t.m_LocalRotation, a) for a in 'xyzw')
        turn = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        m = np.eye(4)
        m[:3, :3] = turn * [t.m_LocalScale.x, t.m_LocalScale.y, t.m_LocalScale.z]
        m[:3, 3] = t.m_LocalPosition.x, t.m_LocalPosition.y, t.m_LocalPosition.z
        return world(t.m_Father.path_id) @ m if t.m_Father.path_id in objects else m

    found = []
    for o in objects.values():
        if o.type.name == 'Texture2D':
            t = o.read()
            name = {'J36_Skin_BaseColor_2K': 'colour', 'J36_Skin_Mix2_BaseColor_2K': 'colour2', 'J36_Skin_AO_2K': 'shade',
                    'J36_Skin_MetallicSmoothness_2K': 'gloss', 'J36_Skin_BaseNormal_2K': 'relief'}.get(t.m_Name)
            if name:
                image = t.image.convert('RGBA')
                if name == 'relief':          # sideways slopes are in the last channel, red is full
                    red, green, blue, last = image.split()
                    image = Image.merge('RGB', (last, green, blue))
                image.save(f'{WORK}/{NAME}/src/{name}.png')
        if o.type.name != 'GameObject':
            continue
        g = o.read()
        has = {objects[c.component.path_id].type.name: objects[c.component.path_id] for c in g.m_Component if c.component.path_id in objects}
        if not {'MeshRenderer', 'MeshFilter', 'Transform'} <= set(has) or 'Pylon' in g.m_Name:
            continue
        materials = [objects[p.path_id].read().m_Name if p.path_id in objects else '' for p in has['MeshRenderer'].read().m_Materials]
        mesh = has['MeshFilter'].read().m_Mesh.path_id
        if mesh not in objects or not any(m.startswith('J36_Skin') for m in materials):
            continue
        shape = MeshHandler(objects[mesh].read())
        shape.process()
        table = lambda a, n: np.array(a, 'f4').reshape(len(shape.m_Vertices), -1)[:, :n]
        path = g.m_Name.split('__')[0]
        kind = SKIN[0] if re.search(OUTSIDE, path) else SKIN[1]
        found.append(dict(group='', path=path, m=world(has['Transform'].path_id), v=table(shape.m_Vertices, 3), n=table(shape.m_Normals, 3), uv=table(shape.m_UV0, 2),
                          tris=[np.array(t, int).reshape(-1, 3) for t in shape.get_triangles()], mats=[kind if m.startswith('J36_Skin') else '' for m in materials]))
    pickle.dump(found, open(f'{WORK}/{NAME}/parts.pkl', 'wb'))
    print(len(found), 'parts')


if __name__ == '__main__':
    read(sys.argv[1])
