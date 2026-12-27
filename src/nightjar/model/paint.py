"""Puts all of the Nightjar's paint on one sheet: python3 paint.py <folder with the author's four pictures> writes colour.png,
relief.png and gloss.png to $NIGHTJAR_WORK.

The author's coating stays as it is: it is drawn from above, nose to the right, and leaves the corners beside the nose free. There go
the paint of the fins, the inside of intakes and exhausts, and a patch of plain colour for every other material."""
import os, pickle, sys
import cv2
import numpy as np
from engines import WORK, unit

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../black-widow/model'))
from brush import rgb, step  # noqa: E402

SHEET = 4096
# Left, bottom, width and height in pixels, counted from the lower left.
FIN, INSIDE = (2700, 16, 1376, 556), (2876, 2876, 1204, 1204)
PATCH, PATCHES = 44, (2700, 640)
COATED = ('Blue titanium', 'Graphite', 'Ceramic', 'Nozzle cheeks', 'Warm nozzle liner', 'Burnished ramp', 'Oxide ramp strips', 'Nozzle trailing edge')
OURS = [('rim', (.045, .045, .05), .5, .5), ('duct end', (.002, .002, .002), .1, .9), ('jet end', (.07, .025, .012), .4, .7), ('dark', (.006, .006, .006), .1, .8)]


def on(place, uv):
    """A place in one of the smaller pictures, on the sheet."""
    left, bottom, width, height = place
    return (np.array([left, bottom]) + np.clip(uv, .002, .998) * [width, height]) / SHEET


def patch(number, count):
    """The middle of a material's patch, for any number of corners."""
    return np.tile((np.array(PATCHES) + [PATCH * (number % 30 + .5), PATCH * (number // 30 + .5)]) / SHEET, (count, 1))


def insides():
    """Hexagonal heat tiles in the exhausts, and plain dark ducts."""
    w = 1024
    v, u = np.mgrid[:w, :w] / w
    v = 1 - v                                    # 0 at the opening, 1 at the engine
    a, b = u / .5 * 3.6 / .13, v * 2.4 / .13       # in tiles
    a = np.round(a.max() / 2) * a / a.max() * 1.0
    b = b / np.sqrt(3) * 2
    # The nearest of two shifted grids of tile centres.
    q = [np.stack([a - np.round(a - f) - f, (b - 2 * np.round((b - g) / 2) - g) * np.sqrt(3) / 2], -1) for f, g in ((0, 0), (.5, 1))]
    q = np.where((np.linalg.norm(q[0], axis=-1) < np.linalg.norm(q[1], axis=-1))[..., None], q[0], q[1])
    edge = .5 - np.maximum(np.abs(q[..., 0]), np.abs(q[..., 0]) * .5 + np.abs(q[..., 1]) * np.sqrt(3) / 2)
    gap = 1 - step(.02, .07, edge)
    rng = np.random.default_rng(3).normal(size=(97, 89))
    cell = rng[(np.round((a - q[..., 0]) * 2).astype(int)) % 97, (np.round(b - q[..., 1] * 2 / np.sqrt(3)).astype(int)) % 89]
    heat = np.stack([np.interp(v, (0, .12, .35, .7, 1), k) for k in zip(rgb('a39a90'), rgb('b08f70'), rgb('9a7668'), rgb('75564a'), rgb('4a2c1c'))], -1)
    jet = heat * (1 + .07 * cell)[..., None] * (1 - .55 * gap)[..., None]
    duct = np.stack([np.interp(v, (0, .10, .5, 1), k) for k in zip(rgb('3a3d41'), rgb('2a2c2f'), rgb('151617'), rgb('060606'))], -1)
    joint = 1 - step(.002, .005, np.abs((v * 4 + .5) % 1 - .5) / 4)
    duct = duct * (1 - .4 * joint)[..., None]
    left = u < .5
    high = np.where(left, -gap * .004, -joint * .002)
    down, right = np.gradient(high * w / 3)
    return np.where(left[..., None], jet, duct), unit(np.dstack([-right, down, np.ones_like(right)])), np.where(left, .45, .1)


def srgb(x):
    x = np.asarray(x, float)
    return np.where(x < .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)


def lay(sheet, place, picture):
    """Pictures and sheets have their top row first."""
    left, bottom, width, height = place
    sheet[SHEET - bottom - height:SHEET - bottom, left:left + width] = cv2.resize(picture.astype('f4'), (width, height), interpolation=cv2.INTER_AREA)


def main(folder):
    load = lambda name: cv2.cvtColor(cv2.imread(f'{folder}/{name}.png', cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA).astype('f4') / 255
    slopes = lambda image: np.dstack([image[..., 3] * image[..., 0], image[..., 1], np.ones(image.shape[:2], 'f4')])    # x is in the alpha
    materials = pickle.load(open(f'{WORK}/author.pkl', 'rb'))[1] + OURS
    look = {name: (metal, 1 - rough) for name, _, metal, rough in materials}

    colour, relief = load('nightjar-coating')[..., :3], slopes(load('nightjar-coating-normal'))
    gloss = np.empty((SHEET, SHEET, 2), 'f4')
    gloss[:] = look['Blue titanium']
    # The corners get the coating's own grey first, so that nothing bright runs into it from afar.
    for box in ((slice(0, 1270), slice(2500, SHEET)), (slice(SHEET - 1240, SHEET), slice(2500, SHEET))):
        colour[box], relief[box] = srgb(.03), (.5, .5, 1)
    lay(colour, FIN, load('nightjar-fin-paint')[..., :3])
    lay(relief, FIN, slopes(load('nightjar-fin-normal')))
    inside, bumps, metal = insides()
    lay(colour, INSIDE, inside)
    lay(relief, INSIDE, bumps / 2 + .5)
    lay(gloss, INSIDE, np.dstack([metal, metal * .3 + .2]))
    for number, (_, linear, metal, rough) in enumerate(materials):
        x, y = np.round(patch(number, 1)[0] * SHEET - PATCH / 2).astype(int)
        box = slice(SHEET - y - PATCH, SHEET - y), slice(x, x + PATCH)
        colour[box], gloss[box] = srgb(linear), (metal, 1 - rough)

    save = lambda name, image: cv2.imwrite(f'{WORK}/{name}.png', (np.clip(image, 0, 1) * 255 + .5).astype('u1')[..., [2, 1, 0, 3][:image.shape[2]]], [cv2.IMWRITE_PNG_COMPRESSION, 1])
    save('colour', colour)
    save('relief', relief)
    small = cv2.resize(gloss, (1024, 1024), interpolation=cv2.INTER_AREA)       # metal in red, smoothness in alpha
    save('gloss', np.dstack([small[..., 0], np.ones((1024, 1024)), np.zeros((1024, 1024)), small[..., 1]]))


if __name__ == '__main__':
    main(sys.argv[1])
