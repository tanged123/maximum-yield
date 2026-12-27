"""The XFA-27 Scarface. Its edges are sharp on purpose, so it only gets new paint."""
import pickle

import archive
import numpy as np
import scipy.ndimage as nd
from PIL import Image

NAME = 'xfa27'
GROUPS = ('XFA27_Airframe', 'XFA27_GearOff')
SKIN = ('AC7_Livery_fa27_00',)


def parts():
    return archive.placed(pickle.load(open(f'{archive.WORK}/{NAME}/acts.pkl', 'rb')), GROUPS)


PLAIN, RELIEF, GLOSS = '00_color.png', 'airframe_normal.png', '00_metallic.png'
PIXEL = .0066          # metres on the aircraft for each of the sheet's 4096
MIDDLE = None
REDRAWN, FITTINGS, DRAWINGS = [], [], []
DIRT = 0.          # the plain livery has a camouflage of its own, which would show on all of them
LINES = 'laid'
BLUR = 11          # pixels: how soft the edges of the mod's camouflage are

GREY = dict(grime=(.13, .135, .15), ink=(.78, .79, .80), plates=.05, dirt=.8)
WHITE = dict(grime=(.20, .20, .19), ink=(.16, .17, .19), plates=.035, dirt=.8)
BLACK = dict(grime=(.02, .02, .025), ink=(.55, .55, .56), plates=.06, dirt=.6)
LIVERIES = {
    'osea': ('00_color.png', GREY),
    'erusea': ('01_color.png', WHITE),
    'prototype': ('02_color.png', WHITE),
    'mage': ('03_color.png', GREY),
    'spare': ('04_color.png', GREY),
    'strider': ('05_color.png', GREY),
    'scarface': ('06_color.png', WHITE),
    'wardog': ('08_color.png', GREY),
    'razgriz': ('09_color.png', BLACK),
}


# ---- the panels, after the mod's own drawing: how far forward, then how far out (or up, from the side), in metres ----

def box(z0, z1, x0, x1, cut=0.):
    """A hatch, with its corners cut off."""
    c = cut
    return [(z0 + c, x0), (z1 - c, x0), (z1, x0 + c), (z1, x1 - c), (z1 - c, x1), (z0 + c, x1), (z0, x1 - c), (z0, x0 + c), (z0 + c, x0)]


def frame(z, x0, x1):
    return [(z, x0), (z, x1)]


def teeth(z, x0, x1, deep=.075, wide=.17):
    count = round((x1 - x0) / wide)
    return [(z - deep * (i % 2), x0 + (x1 - x0) * i / count) for i in range(count + 1)]


HULL = '^(XFA27|fuselage|cockpit|nose|tail$|intake|gearbay|wingRoot|engine|nozzle|canopy|Refuel|AirBrake|GearOff)'
WING = '^(wing1_[LR]$|[LR]_(Aileron|Spoiler))'
FIN = '^(wing1_F|tail_[LR]|[LR]_Elevator)'
CANARD = '^wing2_F'

UPPER = [
    frame(13., 0, .36), frame(11.53, 0, .44), [(10.97, 0), (10.72, .19), (10.79, .24), (10.45, .41), (9., .5), (8., .51), (7.1, .45), (6.62, .19)],
    *[frame(z, .53, .86) for z in (7.2, 7.47, 7.75, 8.02, 8.25, 8.62)], [(5.6, 1.03), (7.2, .93), (8.3, .87)],
    frame(6.28, 0, .97), frame(5.6, 0, 1.03), [(3.97, .18), (6.6, .18)], box(5.78, 6.02, .42, .74, .02), box(6.3, 6.57, .38, .58, .02),
    frame(5.18, .18, 1.25), box(4.32, 4.8, .5, 1.05, .08), frame(3.97, 0, 1.38),
    [(3.97, .82), (2.65, .82), (2., .55), (1.85, .47)], [(3.97, .42), (3.5, .53), (1.85, .47)], frame(2.66, .82, 2.72), frame(3.18, .82, 2.1),
    [(2.66, 1.64), (3.18, 1.64)], box(1.48, 1.8, 1.68, 1.97, .02), box(1.55, 1.73, 1.75, 1.9), box(1.78, 2.24, 1.02, 1.34, .02),
    frame(.62, .78, 2.1), [(-3.2, .84), (-.95, .82), (.2, .78), (.62, .78), (1.02, .3), (1.35, .3), (1.85, .47)],
    [(.2, .78), (-.18, .3), (-.5, .3), (-.5, 0)], frame(-.18, 0, .3), frame(1.02, 0, .3), frame(1.35, 0, .3),
    box(-.4, .34, 1.12, 1.84, .02), box(-.32, -.14, 1.24, 1.7, .02), box(.02, .18, 1.36, 1.6, .02), teeth(-.95, 0, 2.1),
    *[box(z, z + .28, .34, .78, .02) for z in (-.8, -1.46, -1.98, -2.5, -3.01, -3.53, -3.98)],
    box(-2.72, -2.3, 1.2, 1.72, .06), frame(-3.2, .95, 2.05), [(-4.7, 1.28), (-4.37, 1.28), (-4.37, 1.66), (-4.7, 1.66)],
]
LOWER = [
    frame(12.98, 0, .32), frame(11.42, 0, .3), [(5.6, 1.03), (8.62, .85), (8.62, .57), (5.6, .8), (5.6, 1.03)], [(6.28, .75), (6.28, .98)],
    [(5.6, .8), (5.45, .5), (5.45, 0)], [(6.55, .7), (6.45, .62), (5.9, .65), (5.75, .45)], [(7., .67), (6.87, .45)], frame(8.42, 0, .42),
    frame(2.37, 0, 1.7), [(2., 1.71), (2.55, 1.71)], [(1.75, .92), (3.15, .92)], [(3.55, 1.55), (2.75, 1.35), (2.75, 1.2), (3.25, .75), (3.85, .65), (3.97, .4)],
    frame(3.75, 0, .65), frame(1.52, .28, 1.6), [(1.4, .28), (3.97, .28)], frame(.5, 0, 1.85), [(-1.78, .75), (.5, .55)], [(-1.78, 1.62), (.5, 1.47)],
    frame(-1.78, 0, 1.9), frame(-2.27, 0, .7), [(-2.5, 0), (-2.5, .22), (-4.45, .22), (-4.45, 0)],
    [(-3.2, 1.18), (-3.2, 1.72), (-3.55, 1.6), (-3.55, 1.35), (-3.2, 1.2)], [(-3.55, 1.35), (-4.25, 1.36), (-4.32, 1.42), (-4.32, 1.52), (-4.25, 1.58), (-3.55, 1.58)],
]
FLANK = [
    [(13.03, -.1), (12.95, -.6)], [(11.53, .22), (11.41, -.62)], box(10.05, 11., -.2, -.05, .02), box(10.22, 10.45, -.43, -.22, .02), [(10.72, -.38), (11., -.38)],
    [(5.6, .95), (5.6, .2), (5.45, -.56)], [(8.62, .05), (8.42, -.56)], frame(6.28, .2, .95),
    [(4.85, .15), (4.15, .17), (3.4, -.55)], [(4.8, .12), (3.75, -.45), (3.3, -.7)], frame(2.37, -.72, .25), frame(.5, -.6, .25), frame(-1.55, -.15, .3),
    box(-1.5, -.75, -.08, .1, .02), frame(-3.2, -.6, .35),
]
SPARS = [
    [(1.18, 3.02), (-1.1, 6.1), (-2.3, 7.7), (-2.58, 8.25)], [(.4, 2.2), (-.3, 3.5), (-1.9, 6.4), (-2.2, 6.2), (-.8, 3.3), (.05, 2.1)],
    [(-.62, 4.02), (-.92, 3.88)], [(-1.57, 5.77), (-1.88, 5.62)], [(-1.9, 6.4), (-2.72, 8.1)],
]
RIBS = [
    [(-.2, 3.3), (.72, 3.7)], [(-.45, 3.78), (.35, 4.13)], [(-.72, 4.27), (0., 4.6)], [(-1., 4.77), (-.36, 5.1)], [(-1.25, 5.23), (-.7, 5.55)], [(-1.52, 5.72), (-1.05, 6.03)],
    [(-1.9, 6.4), (-1.42, 6.55)], [(-2.18, 6.95), (-1.78, 7.05)], [(-2.45, 7.5), (-2.15, 7.52)],
]
FINS = [
    [(-1.9, .96), (-3.25, .95), (-3.5, .78), (-4.4, .72)], [(-4.65, 3.05), (-5.52, 3.05)], [(-3.55, .8), (-5.15, 3.05)], [(-2.5, .95), (-4.25, 2.6), (-4.7, 3.05)],
    [(-2.95, 1.42), (-3.95, 1.36)], [(-3.45, 1.88), (-4.27, 1.82)], [(-3.93, 2.32), (-4.6, 2.28)], [(-1.8, -1.05), (-2.25, -1.25), (-4.3, -1.34)],
]
LOUVRES = [[(-4.42 - .52 * (y - .75), y), (-4. - .69 * (y - .75), y)] for y in np.arange(.9, 2.95, .135)]
LAID = [
    ('above', HULL, .55, UPPER), ('below', HULL, .55, LOWER), ('side', HULL, .55, FLANK),
    ('above', WING, .55, SPARS), ('below', WING, .55, SPARS), ('above', WING, .3, RIBS), ('below', WING, .3, RIBS),
    ('above', CANARD, .55, [[(4.85, 2.72), (7.15, .95)], [(4.66, 2.47), (6., 1.36), (5.65, 1.1)]]),
    ('below', CANARD, .55, [[(4.85, 2.72), (7.15, .95)], [(4.66, 2.47), (6., 1.36), (5.65, 1.1)]]),
    ('side', FIN, .55, FINS), ('side', FIN, .25, LOUVRES),
]


# Where the squadrons have their numbers, letters and badges on the mod's sheet: left, top, right, bottom in pixels.
MARKED = [
    (1135, 199, 1306, 362),          # the numbers and the arrows on the nose
    (1112, 372, 1326, 525),          # the badges below the cockpit
    (245, 365, 311, 479),          # the air force on the intakes
    (704, 365, 765, 479),
    (178, 1178, 311, 1306),          # the wings' upper sides
    (836, 1229, 918, 1311),
    (1530, 217, 1612, 293),          # the lower side
    (20, 727, 191, 923),          # the fins
    (319, 1594, 523, 1785),
]


def written(file):
    """The squadrons' numbers, letters and badges, whole: what stands out from the paint around it at these places."""
    a = np.asarray(Image.open(f'{archive.WORK}/{NAME}/src/{file}').convert('RGB'), 'f4')
    hull = np.load(f'{archive.WORK}/{NAME}/map.npz')['hull'].reshape(2048, 2, 2048, 2).all((1, 3))
    found = np.zeros(hull.shape, bool)
    for left, top, right, bottom in MARKED:
        place = np.s_[top:bottom, left:right]
        around = np.median(a[place][hull[place]], axis=0)
        differs = (np.abs(a[place] - around).max(2) > 20) & hull[place]
        blots, count = nd.label(nd.binary_closing(differs, iterations=2), np.ones((3, 3)))
        large = np.bincount(blots.ravel(), minlength=count + 1) > 25          # smaller ones are specks of dirt
        large[0] = False
        found[place] |= nd.binary_fill_holes(large[blots])
    return nd.binary_dilation(found)


def regions(h):
    h.move = h.named(WING + '|' + FIN + '|' + CANARD + '|AirBrake|[Nn]ozzle')
    h.stations = []
    h.old = .8 * (h.named(WING) * np.clip((3.4 - h.ax) / .3, 0, 1))          # the rubbed paint where the wing swings into the hull


def marks(h, colour, look, stamp, text):
    """Small stencils between the mod's own marks."""
    colour, ink = colour.copy(), np.array(look['ink'], 'f4')
    fixed = (h.hull > .5) & h.named(HULL) & ~h.shared
    flank, top = fixed & (np.abs(h.nx) > .6), fixed & (h.ny > .6)

    def side(words, z, y, width, alpha=.75):
        stamp(h, colour, flank, (h.z - z) * h.side, h.y - y, text(words), width, ink, alpha)

    def above(words, x, z, width, alpha=.65, where=top):
        for one in (-1, 1):
            stamp(h, colour, where & (h.side == one), h.x - x * one, h.z - z, text(words), width, ink, alpha)

    side('DANGER INTAKE', 5.15, -.12, .42)
    side('GROUND HERE', 9.3, -.3, .30)
    side('PITOT', 12.35, -.2, .16)
    side('OXYGEN', 8.95, -.12, .20)
    above('NO STEP', 1.75, 1.1, .36)
    above('HOIST', .62, 3.7, .2)
    above('FUEL', 1.45, 2.92, .2)
    above('NO STEP', 6.55, -1.75, .36, where=(h.hull > .5) & h.named('^wing1_[LR]$') & (h.ny > .6))
    return colour
