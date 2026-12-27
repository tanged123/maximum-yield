"""The PB-22 Trident: new paint for the mod's own shapes. ../../macmillan-looks/model/skin.py paints with it."""
import os
import pickle
import re

import numpy as np
from PIL import Image
from scipy import ndimage as nd

NAME = 'trident'
WORK = os.environ['LOOKS_WORK']
SKIN = ('PB22_skin', 'PB22_skin on a wheel')
PLAIN, RELIEF, GLOSS = 'PB22_skin_b.png', 'PB22_skin_n.png', 'PB22_skin_m.png'
MIDDLE = None          # the two halves lie apart on the sheet
PIXEL = .0102          # metres
DIRT = 0.          # every livery has its own
REDRAWN, FITTINGS = [], []
DRAWINGS = ['PB22_skin_b.png', 'PB22_livery_maritime_b.png', 'PB22_livery_lowlevel_b.png']
AROUND = 13          # pixels of the mod's sheet
SMOOTH = False
BLUR = 0
LINES = 'sharpened'
FAINT = .012, .035          # how much darker than the paint a line must be: to go on, and to begin
LOOKS = {
    'grey': dict(grime=(.13, .145, .155), ink=(.72, .74, .74), plates=.06, dirt=.8),
    'maritime': dict(grime=(.13, .13, .14), ink=(.80, .81, .80), plates=.05, dirt=.8),
    'lowlevel': dict(grime=(.15, .15, .12), ink=(.12, .12, .11), plates=.04, dirt=1.),
}
LIVERIES = {name + owner: ('PB22_skin_b.png' if name + owner == 'grey' else f'PB22_livery_{name}{owner}_b.png', look) for name, look in LOOKS.items() for owner in ('', '_bdf', '_pala')}


def parts():
    out = []
    for x in pickle.load(open(f'{WORK}/{NAME}/src/geo.pkl', 'rb')):
        if x['path'].startswith('/PB22Trident') and x['active'] and SKIN[0] in x['mats']:
            wheel = 'wheel' in x['path'].split('/')[-1]
            out.append(dict(x, mats=[SKIN[1] if wheel and m == SKIN[0] else m for m in x['mats']]))
    return out


def written(file):
    """The mod's lettering, dark in most liveries, which would pass for panel lines. In the low level ones it is red, which shows where to look."""
    read = lambda name: np.asarray(Image.open(f'{WORK}/{NAME}/src/{name}').convert('RGB'), 'f4')
    a = read('PB22_livery_lowlevel_b.png')
    red = nd.binary_closing(a[..., 0] - a[..., 1:].max(2) > 38, iterations=2)
    if 'lowlevel' not in file:
        grey = read(file).mean(2)
        red = nd.binary_dilation(red, iterations=12) & (grey < .93 * nd.median_filter(grey, 31))
    red = nd.binary_dilation(red, iterations=2)
    plain = re.sub('_(bdf|pala)_b', '_b', file).replace('livery_grey', 'skin')
    if plain != file:          # the owner's emblem is what the livery has more than the plain one
        emblem = np.abs(read(file) - read(plain)).max(2) > 10
        red |= nd.binary_dilation(nd.binary_fill_holes(nd.binary_closing(nd.binary_opening(emblem), iterations=3)))
    return red


def regions(h):
    h.move = h.named('flap|slat|spoiler|elevator|rudder|[Dd]oor|hatch')
    air = h.named('wing|flap|slat|spoiler|elevator|tail|rudder|[Pp]ylon')
    fin = h.named('tail|rudder')
    h.stations = [(h.z, 2.4, .6, ~air), (np.where(fin, h.y, h.ax), 1.8, .3, air & ~h.move)]


def marks(h, colour, look, stamp, text):
    """Small stencils between the mod's own lettering."""
    colour, ink = colour.copy(), np.array(look['ink'], 'f4')
    fixed = (h.hull > .5) & ~h.move
    flank, top, body = fixed & (np.abs(h.nx) > .5), fixed & (h.ny > .6), ~h.named('wing|tail|rudder|[Pp]ylon|gear')

    def side(words, z, y, width, alpha=.75, where=body):
        stamp(h, colour, flank & where, (h.z - z) * h.side, h.y - y, text(words), width, ink, alpha)

    def above(words, x, z, width, alpha=.7):
        for one in (-1, 1):
            stamp(h, colour, top & (h.side == one), h.x - x * one, h.z - z, text(words), width, ink, alpha)

    side('DANGER INTAKE', 5.6, -.55, .62)
    side('GROUND HERE', 1.7, -.95, .36)
    side('JACK POINT', -1.4, -1.15, .32)
    side('FUEL VENT', -9.6, .35, .34)
    side('OXYGEN', 8.6, -.5, .30)
    above('NO STEP', 3.2, -1.6, .55)
    above('HOIST', 1.35, -3.4, .34)
    above('HOIST', 1.35, 1.2, .34)
    return colour
