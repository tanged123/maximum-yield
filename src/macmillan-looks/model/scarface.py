"""The XFA-27 Scarface. Its edges are sharp on purpose, so it only gets new paint."""
import pickle

import archive
import numpy as np
from seams import box, door, frame, hatch, teeth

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
SMOOTH = True
CAPS = False
CORNERS = False
BLUR = 11          # pixels: how soft the edges of the mod's camouflage are

# plain: its patches already have crisp edges, so its stains are evened out instead of drawn sharp
GREY = dict(grime=(.13, .135, .15), ink=(.78, .79, .80), plates=.05, dirt=.8)
WHITE = dict(plain=True, grime=(.20, .20, .19), ink=(.16, .17, .19), plates=.035, dirt=.8)
BLACK = dict(plain=True, grime=(.02, .02, .025), ink=(.55, .55, .56), plates=.06, dirt=.6)
LIVERIES = {
    'osea': ('00_color.png', GREY),
    'erusea': ('01_color.png', WHITE),
    'prototype': ('02_color.png', WHITE),
    'mage': ('03_color.png', GREY),
    'spare': ('04_color.png', GREY),
    'strider': ('05_color.png', GREY),
    'scarface': ('06_color.png', WHITE),
    'wardog': ('08_color.png', dict(GREY, plain=True)),
    'razgriz': ('09_color.png', BLACK),
}


# ---- the panels, after the mod's own drawing: how far forward, then how far out (or up, from the side), in metres ----

HULL = '^(XFA27|fuselage|cockpit|nose|tail$|intake|gearbay|wingRoot|engine|nozzle|canopy|Refuel|AirBrake|GearOff)'
WING = '^(wing1_[LR]$|[LR]_(Aileron|Spoiler))'
FIN = '^(wing1_F|tail_[LR]|[LR]_Elevator)'
CANARD = '^wing2_F'

UPPER = [
    [(10.97, 0), (10.72, .19), (10.79, .24), (10.45, .41), (9., .5), (8., .51), (7.1, .45), (6.62, .19)],          # the canopy
    frame(6.28, 0, .97), [(5.6, 1.03), (7.2, .93), (8.3, .87)], teeth(3.97, 0, 1.38), *door(4.32, 4.85, .5, 1.05, .06, .18),
    [(3.97, .82), (2.65, .82), (2., .55), (1.85, .47)], frame(2.66, .82, 2.72), box(1.78, 2.24, 1.02, 1.34, .02),
    [(-3.2, .84), (-.95, .82), (.2, .78), (.62, .78), (1.02, .3), (1.35, .3), (1.85, .47)], frame(.62, .78, 2.1), teeth(-.95, 0, 2.1),
    *door(-.4, .34, 1.12, 1.84, .06, .18), *[box(z, z + .28, .34, .78, .02) for z in (-1.46, -2.5, -3.53)], teeth(-3.2, .95, 2.05),
]
LOWER = [
    [(5.6, 1.03), (8.62, .85), (8.62, .57), (5.6, .8), (5.6, 1.03)], [(5.6, .8), (5.45, .5), (5.45, 0)], [(6.55, .7), (6.45, .62), (5.9, .65), (5.75, .45)],
    teeth(8.42, 0, .42), teeth(2.37, 0, 1.7), [(3.55, 1.55), (2.75, 1.35), (2.75, 1.2), (3.25, .75), (3.85, .65), (3.97, .4)], frame(3.75, 0, .65),
    [(1.4, .28), (3.97, .28)], teeth(.5, 0, 1.85), [(-1.78, .75), (.5, .55)], [(-1.78, 1.62), (.5, 1.47)], teeth(-1.78, 0, 1.9),
    [(-3.2, 1.18), (-3.2, 1.72), (-3.55, 1.6), (-3.55, 1.35), (-3.2, 1.2)],
]
FLANK = [
    box(10.05, 11., -.2, -.05, .02), [(5.6, .95), (5.6, .2), (5.45, -.56)], frame(6.28, .2, .95), [(4.85, .15), (4.15, .17), (3.4, -.55)],
    frame(2.37, -.72, .25), frame(.5, -.6, .25), box(-1.5, -.75, -.08, .1, .02),
]
SPARS = [
    [(1.18, 3.02), (-1.1, 6.1), (-2.3, 7.7), (-2.58, 8.25)], [(.4, 2.2), (-.3, 3.5), (-1.9, 6.4), (-2.72, 8.1)],
    [(-.62, 4.02), (-.92, 3.88)], [(-1.57, 5.77), (-1.88, 5.62)], [(-1.9, 6.4), (-1.42, 6.55)],
]
FINS = [
    [(-1.9, .96), (-3.25, .95), (-3.5, .78), (-4.4, .72)], [(-4.65, 3.05), (-5.52, 3.05)], [(-3.55, .8), (-5.15, 3.05)], [(-2.5, .95), (-4.25, 2.6), (-4.7, 3.05)],
    [(-1.8, -1.05), (-2.25, -1.25), (-4.3, -1.34)],
]
NOSE = [(4.85, 2.72), (7.15, .95)], [(4.66, 2.47), (6., 1.36), (5.65, 1.1)], hatch(5.95, 1.72, .5, .18, 142)
UPPER += [
    hatch(3.2, .42, .7, .32), hatch(3.25, 1.62, .9, .4, toothed=True), hatch(-1.75, 1.45, .8, .42, toothed=True), hatch(6.7, .68, .5, .2), hatch(12., .15, .5, .18),
]
LOWER += [
    hatch(7.5, .3, .8, .32, toothed=True), hatch(4.6, .5, .6, .3), hatch(3.05, .52, .6, .28), hatch(1.45, .75, .8, .36, toothed=True), hatch(1.4, 1.6, .7, .32),
    hatch(-.6, 1.08, .9, .4, toothed=True), hatch(-2.5, 1.3, .7, .34),
]
FLANK += [
    hatch(9.6, -.42, .6, .2), hatch(7.4, -.32, .8, .28), hatch(1.6, -.3, .8, .3, toothed=True),
    hatch(.0, -.35, .6, .26), hatch(12.2, -.38, .5, .18),
]
SPARS += [hatch(-.35, 4.35, .8, .34, 126, True), hatch(-1.35, 5.95, .6, .24, 126), hatch(-1.4, 4.5, .6, .26, 118)]
FINS += [hatch(-3.55, 1.55, .6, .26, 52), hatch(-3.1, -1.2, .6, .16)]
SENSORS = [
    ('side', HULL, [hatch(8.1, .04, .45, .09), hatch(1.95, .1, .4, .08), hatch(12.75, -.1, .32, .07)]),
    ('below', HULL, [hatch(9.7, .12, .45, .12)]),
]
EDGES = [('above', WING + '|' + CANARD, .1), ('side', FIN, .09)]
LAID = [
    ('around', '^nose', .55, [teeth(13., 0, 3.14, .1, .4)]),          # the radome
    ('above', HULL, .55, UPPER), ('below', HULL, .55, LOWER), ('side', HULL, .55, FLANK), ('side', FIN, .55, FINS),
    ('above', WING, .55, SPARS), ('below', WING, .55, SPARS), ('above', CANARD, .55, NOSE), ('below', CANARD, .55, NOSE),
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
    return archive.marked(NAME, file, MARKED)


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

    def above(words, x, z, width, alpha=.65):
        for one in (-1, 1):
            stamp(h, colour, top & (h.side == one), h.x - x * one, h.z - z, text(words), width, ink, alpha)

    side('DANGER INTAKE', 5.15, -.12, .42)
    side('OXYGEN', 8.95, -.12, .20)
    above('NO STEP', 1.75, 1.1, .36)
    return colour
