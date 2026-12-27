"""The ADA-01B Adler."""
import pickle
import re

import archive
import numpy as np
import smooth
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
from seams import door, frame, hatch, teeth

NAME = 'ada01'
GROUPS = ('ADA01B_Airframe', 'ADA01B_GearOn', 'ADA01B_GearOff')
SKIN = ('ADLER_Body', 'ADLER_Body_Metal')
# These keep the mod's shape: a curve on a flap or beside it would open a gap, and the mod works out how a control surface steers from its mesh.
STILL = re.compile('wing[12]_|wingtip|slat|flap|aileron|elevator|[Rr]udder|Pylon|GearOff|Airbrake')


def parts():
    return archive.placed(pickle.load(open(f'{archive.WORK}/{NAME}/acts.pkl', 'rb')), GROUPS)


def uneven(xs, near=.004):
    """Edges where one part has a corner halfway along the edge of another. Bent, they would part, so they stay straight.
    Edges are named the way smooth.py names them: by the numbers of their two places, counted in the order of the parts."""
    places, ids = {}, []
    for x in xs:
        ids.append(np.array([places.setdefault(tuple(q), len(places)) for q in np.round(world(x) * 500).astype(int).tolist()]))
    at = np.array(list(places)) / 500
    faces = np.concatenate([i[t] for x, i in zip(xs, ids) for t in x['tris'] if x['mats'][0] in SKIN])
    edges = np.sort(np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]]), 1)
    edges, uses = np.unique(edges[edges[:, 0] != edges[:, 1]], axis=0, return_counts=True)
    rim = edges[uses == 1]
    corners = np.unique(rim)
    broken, own = set(), {tuple(e) for e in rim.tolist()}
    for a, b in rim.tolist():
        along = at[b] - at[a]
        length = np.linalg.norm(along)
        away = at[corners] - at[a]
        t = away @ along / length ** 2
        on = corners[(t > .01) & (t < .99) & (np.linalg.norm(away - t[:, None] * along, axis=1) < near)]
        if len(on):
            broken.add((a, b))
            line = [a, *on[np.argsort((at[on] - at[a]) @ along)].tolist(), b]
            broken.update(tuple(sorted(e)) for e in zip(line, line[1:]) if tuple(sorted(e)) in own)
    print(len(rim), 'open edges,', len(broken), 'kept straight')
    return broken


def world(x):
    return x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3]


def inset(xs, lies):
    """Which points of the lamps and sensor plates belong to a piece that fills an opening in the hull, instead of lying on it."""
    skin = cKDTree(np.concatenate([world(x) for x in xs if x['mats'][0] == SKIN[0]]))
    found = {}
    for k, x in enumerate(xs):
        if not lies(x):
            continue
        _, same = np.unique(np.round(x['v'] * 1000), axis=0, return_inverse=True)
        same, faces = same.ravel(), np.concatenate(x['tris'])
        links = coo_matrix((np.ones(2 * len(faces)), (same[faces[:, :2]].ravel(), same[faces[:, 1:]].ravel())), (same.max() + 1,) * 2)
        piece = connected_components(links, directed=False)[1][same]
        touching = skin.query(world(x))[0] < .004
        found[k] = (np.bincount(piece, touching) / np.bincount(piece) > .5)[piece]
    return found


def rims(xs, inner):
    """The hull's edges around those pieces, by the same numbers as in uneven."""
    places, ids = {}, []
    for x in xs:
        ids.append(np.array([places.setdefault(tuple(q), len(places)) for q in np.round(world(x) * 500).astype(int).tolist()]))
    around = {i for k, own in inner.items() for i in ids[k][own].tolist()}
    at = np.array(list(places)) / 500
    tree = cKDTree(at)
    around |= {j for i in around for j in tree.query_ball_point(at[i], .004)}
    faces = np.concatenate([i[t] for x, i in zip(xs, ids) for t in x['tris'] if x['mats'][0] in SKIN])
    edges = np.sort(np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]]), 1)
    return {(a, b) for a, b in edges.tolist() if a != b and a in around and b in around}


def shaped(xs):
    lies = lambda x: x['mats'][0] in ('ADLER_COFFIN_Eyes', 'ADLER_Lens', 'ADLER_NavLight')
    inner = inset(xs, lies)
    ys = smooth.smooth(xs, skip=lambda x: x['mats'][0] not in SKIN, still=lambda x: bool(STILL.search(x['path'])), straight=uneven(xs) | rims(xs, inner))
    ys = smooth.follow(xs, ys, lies, lambda x: x['mats'][0] == 'ADLER_Body')
    for k, stay in inner.items():
        ys[k]['v'] = np.where(stay[:, None], xs[k]['v'], ys[k]['v'])
        print(xs[k]['path'], int(stay.sum()), 'of', len(stay), 'points inset, the others move at most', round(float(np.linalg.norm(ys[k]['v'] - xs[k]['v'], axis=1).max()), 3))
    return ys


# ---- paint (skin.py) ----
PLAIN, RELIEF, GLOSS = 'liv_UNF_Gunmetal.png', 'airframe_normal.png', 'met_UNF_Gunmetal.png'
PIXEL = .0072          # metres on the aircraft for each of the sheet's 4096
MIDDLE = 1583.5          # the column of the sheet that the hull's upper side is mirrored about
REDRAWN = [(1206, 520, 1278, 642), (850, 1554, 922, 1674)]          # the blurred warning beside the cockpit
FITTINGS = [(2640, 400, 3060, 600)]          # bare metal among the hull's faces: x0 y0 x1 y1 on the sheet
DIRT = .7          # how strongly the dirt on the plain livery shows on all of them
DRAWINGS = []          # liveries to read the lines from together, where the plain one alone doesn't show them well
SMOOTH = True
CAPS = False
CORNERS = False
BLUR = 0
LINES = 'laid'          # what skin.py does with the mod's own lines: traced, sharpened, or laid anew from a list
LIVERIES = {
    'gunmetal': ('liv_UNF_Gunmetal.png', dict(grime=(.10, .105, .11), ink=(.80, .81, .80), plates=.085, dirt=.8)),
    'arctic': ('liv_Arctic_Splinter.png', dict(grime=(.20, .23, .26), ink=(.16, .18, .20), plates=.028, dirt=.8)),
    'woodland': ('liv_Woodland_Desert.png', dict(grime=(.11, .11, .08), ink=(.78, .77, .70), plates=.045, dirt=1.)),
    'vanquish': ('liv_Vanquish_ZOE.png', dict(grime=(.15, .05, .05), ink=(.86, .84, .80), plates=.045, dirt=.7)),
}


# ---- the seams that stay, after the mod's own drawing, in metres (seams.py) ----
BODY = 'ADA01B__|fuselage|cockpit|canopy|nose|intake|gearbay|engine|Spine|swc1'
AIR = 'wing|flap|slat|aileron|elevator'
WING = [
    [(5.7, 1.4), (4.7, 2.), (2.95, 2.9), (1.9, 3.45), (1.05, 3.95), (.4, 5.3), (-1.1, 7.75), (-3.5, 12.), (-4.85, 14.35), (-5.5, 15.7)],          # the leading edge
    [(-3.2, 12.45), (-3.55, 12.05), (-4.8, 10.05), (-5.8, 10.05)], [(.4, 5.3), (.9, 5.3)],
    [(-5.65, 9.82), (-4.6, 9.82), (-3.45, 7.7), (-4.45, 7.7)], [(-4.3, 7.42), (-3.3, 7.42), (-2.07, 5.32), (-3.05, 5.32)],          # the flaps
    [(.1, 3.95), (-.75, 5.4), (-4.1, 11.2)], [(-2.35, 9.95), (-3., 9.95)],
    [(-3.7, 3.82), (-6.25, 5.38), (-7.75, 5.38), (-8.45, 4.2)],          # the tailplane
]
UPPER = [
    [(5.75, 1.3), (6.1, 1.02), (7.95, .85), (8.15, .97)], teeth(3.62, .97, 2.3, .1, .22), teeth(1.75, .75, 3.2, .1, .22), [(1.75, .75), (3.62, .97)],
    [(-3.1, 1.75), (-1.45, 1.05), (.05, 1.4), (.25, 1.6), (.25, 2.45), (.05, 2.7), (-1.45, 2.95), (-3.1, 2.2)], teeth(-3.1, 1.75, 2.2, .1, .22),          # over the engine
    *door(-4.1, -1.1, .08, .42, .06, .17), *door(.1, .75, .05, .7, .06, .16),
]
LOWER = [
    teeth(3.65, .85, 2.65, .1, .22), [(-4.8, 1.45), (-4.3, 1.2), (-2.9, 1.), (-2., 1.), (-1.5, 1.17), (-.1, 1.17), (.1, 1.4)],
    [(.7, 1.45), (.7, 2.55), (1.5, 2.5)], [(2.8, .25), (3.4, .5), (5.2, .6), (6.8, .35), (7.4, .2)], [(-4.4, 3.3), (-3.65, 2.1), (-2.9, 2.05), (-1.4, 2.9), (-.4, 2.95)],
]
FLANK = [
    [(6.05, 1.), (6.2, .78), (7.8, .66), (9., 1.03)], [(7.8, .66), (8., .42), (8.25, .4)],          # the cockpit's hood
    [(-4.8, -.7), (-4.3, -.38), (-2., -.38), (-1.55, -.7), (-.05, -.7), (.05, -1.08), (.9, -1.08)], [(7.4, -.9), (7.1, -.58), (5.5, -.46), (5.2, -.72), (4.6, -.75), (4.3, -.88), (3.45, -.88), (2.8, -1.1)],
    [(-3.8, .52), (-1.6, .52), (-1.45, .68), (0., .68)],
]
FINS = [[(-3.42, 3.), (-4.22, 1.)], [(-1.55, 1.1), (-2.95, 2.45), (-3.6, 2.48)]]
UPPER += [
    teeth(-1.5, 1.05, 2.95, .1, .22), hatch(4.7, 1.15, .8, .42, toothed=True), hatch(2.65, 1.6, .9, .5, toothed=True),
    hatch(2.7, .38, .8, .34), hatch(.75, 2.35, .7, .4), hatch(-.7, 1.75, .8, .42, toothed=True), hatch(-2.3, 2.35, .7, .36), hatch(-5.3, .3, .8, .32),
]
LOWER += [hatch(9.4, .2, .8, .26), hatch(4.7, 1.02, .7, .3), hatch(2.6, 1.02, .7, .3), hatch(-.9, 1.32, .6, .24), hatch(-3.4, 1.28, .7, .26, toothed=True)]
FLANK += [
    hatch(11.8, -.08, .7, .26), hatch(9.7, .3, .8, .32, toothed=True), hatch(4.3, .72, .8, .32, toothed=True),
    hatch(6.2, -1., .8, .34, toothed=True), hatch(4.6, -1.22, .8, .32), hatch(3.4, -1.15, .5, .24), hatch(-.6, .42, .6, .2),
]
FINS += [hatch(-3., 2., .6, .3), hatch(-4.3, .55, .5, .22)]
WING += [          # between the spars, along the wing
    hatch(-.75, 6.3, .9, .36, 120), hatch(-2.2, 8.8, .9, .36, 120), hatch(-1.95, 6.3, .8, .34, 120, True), hatch(-3.25, 8.6, .8, .34, 120, True),
    hatch(-4.3, 11.9, .6, .3, 120), frame(-7.1, 3.9, 5.38), hatch(-6.4, 4.5, .6, .3), [(-1.1, 7.75), (-2.12, 7.75)], [(-4.12, 13.05), (-5.3, 12.6)],
]
SENSORS = [
    ('side', 'nose|cockpit|fuselage', [hatch(10.6, .02, .5, .1)]), ('side', BODY, [hatch(5.4, -.78, .42, .1)]),
    ('above', BODY, [hatch(3.3, 2.55, .42, .1, 148)]), ('below', BODY, [hatch(8.3, .2, .5, .12)]),
]
EDGES = [('above', AIR, .13), ('side', 'tail_|rudder', .1)]
LAID = [
    ('around', 'nose|cockpit', .55, [teeth(11., 0, 3.14, .12, .3), frame(12.7, 0, 3.14)]),          # the radome
    ('above', AIR, .55, WING), ('below', AIR, .55, WING), ('above', BODY, .55, UPPER + WING[:1]), ('below', BODY, .55, LOWER + WING[:1]), ('side', BODY, .55, FLANK),
    ('side', 'tail_|rudder', .55, FINS),
]


def written(file):
    """Dark lettering, which would pass for panel lines. There is none here."""
    return False


def regions(h):
    """Parts of the aircraft that are painted differently, and where its frames lie."""
    h.move = h.named('flap|slat|aileron|elevator|rudder|Airbrake|Rudder')
    h.stations = []


def marks(h, colour, look, stamp, text):
    """Small stencils, as the game's own aircraft wear them. Words only go where one side of the aircraft has the paint for itself."""
    colour, ink = colour.copy(), np.array(look['ink'], 'f4')
    own = (h.hull > .5) & ~h.shared & ~h.move
    flank, top = own & (np.abs(h.nx) > .45), own & (h.ny > .6)

    def side(words, z, y, width, alpha=.8):
        # seen from its own side, the aircraft's nose points to the right on the right and to the left on the left
        stamp(h, colour, flank, (h.z - z) * h.side, h.y - y, text(words), width, ink, alpha)

    def above(words, x, z, width, alpha=.7):
        for one in (-1, 1):
            stamp(h, colour, top & (h.side == one), h.x - x * one, h.z - z, text(words), width, ink, alpha)

    def box(x, z, wide, long, alpha=.55):
        """a dashed line around the place where the crew may stand"""
        a, b = np.abs(np.abs(h.ax - x) - wide / 2), np.abs(np.abs(h.z - z) - long / 2)
        dash = lambda v: (np.floor(v / .11) % 2 == 0)
        rim = ((a < .012) & (np.abs(h.z - z) < long / 2 + .012) & dash(h.z)) | ((b < .012) & (h.ax > x - wide / 2) & (h.ax < x + wide / 2) & dash(h.ax))
        colour[:] = colour + (ink - colour) * (alpha * (rim & top))[:, None]

    # the triangle that warns of the ejection seat
    u, v = np.abs(h.z - 5.42), h.y - 1.02
    colour = colour + (ink - colour) * (.85 * (flank & (h.z > 5) & (v < .075) & (v > -.075) & (u < (v + .075) * .62)))[:, None]
    side('RESCUE', 6.6, .62, .34)
    above('NO STEP', 4.4, -4.55, .42)
    box(4.2, -1.5, .9, 2.2)
    return colour
