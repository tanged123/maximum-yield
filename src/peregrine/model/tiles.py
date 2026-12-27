"""The exhaust's heat tiles: python3 tiles.py <work> writes tiles.png, tiles_relief.png and tiles_glow.png there.

They go on the Huntsman's own exhaust lining and use its layout: u runs once round the exhaust, v from the rim (0) inwards. Each
tile is a hexagon in burnt metal that lies a little over the next one; the picture for the glow lights the gaps between them."""
import sys

import numpy as np
from PIL import Image

SIDE, COLUMNS, PITCH = 2048, 11, .105
AROUND, DEEP = 2.9, 2.0                    # metres that the picture covers
STEPS = [0, .10, .24, .36, .48, .62, .8, 1]                                                      # from the rim inwards:
METAL = np.array([(.085, .083, .084), (.12, .105, .092), (.235, .155, .085), (.25, .115, .06),   # grey, straw, bronze,
                  (.15, .065, .115), (.055, .075, .19), (.035, .05, .10), (.012, .014, .02)])    # violet, blue, soot


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def hexagons():
    """For every pixel: metres to the nearest gap, the tile's own random number, its place inwards, and where on it the pixel is."""
    at = (np.arange(SIDE) + .5) / SIDE
    v, u = np.meshgrid(at, at, indexing='ij')
    width = 1 / COLUMNS
    best, second = np.full(v.shape, 9., np.float32), np.full(v.shape, 9., np.float32)
    middle_v, across, number = np.zeros_like(best), np.zeros_like(best), np.zeros(v.shape, np.int32)
    first = np.floor(v / PITCH).astype(int)
    for down in (-1, 0, 1, 2):
        row = first + down
        shift = .5 * (row % 2)
        column = np.floor(u / width - shift + .5)
        for aside in (-1, 0, 1):
            c = column + aside
            x, y = (u - (c + shift) * width) * AROUND, (v - row * PITCH) * DEEP
            d = np.sqrt(x * x + y * y).astype(np.float32)
            nearer = d < best
            second = np.where(nearer, best, np.minimum(second, d))
            middle_v = np.where(nearer, row * PITCH, middle_v)
            across = np.where(nearer, x, across)
            number = np.where(nearer, (row * 131 + (c % COLUMNS) * 17).astype(np.int32), number)
            best = np.where(nearer, d, best)
    return (second - best) / 2, np.random.RandomState(4).rand(4096)[number % 4096], middle_v, across, v


def pictures():
    gap, random, middle, across, v = hexagons()
    depth = np.clip(middle + (random - .5) * .09, 0, 1)
    metal = np.stack([np.interp(depth, STEPS, METAL[:, i]) for i in range(3)], -1) * (.86 + .28 * random)[..., None]
    tile = smooth((gap - .0035) / .004)[..., None]
    rim = np.exp(-((gap - .014) / .006) ** 2)[..., None]
    yield 'tiles', metal * (1 + .35 * rim) * (.06 + .94 * tile), 2.2

    height = np.minimum(gap, .016) * .75 + across * .03 * (random - .5) - (v - middle) * .044
    along_v, along_u = np.gradient(height)
    x, y = np.clip(along_u * SIDE / AROUND, -.7, .7), np.clip(along_v * SIDE / DEEP, -.7, .7)
    length = np.sqrt(1 + x * x + y * y)
    yield 'tiles_relief', np.stack([.5 - x / length / 2, .5 - y / length / 2, 1 / length], -1), 1

    glow = np.exp(-(gap / .0065) ** 2) * smooth((v - .03) / .22) + .10 * np.exp(-(gap / .03) ** 2) * smooth((v - .12) / .3)
    yield 'tiles_glow', np.stack([glow, glow * (.20 + .25 * smooth((v - .2) / .5)), glow * (.03 + .10 * smooth((v - .3) / .5))], -1), 2.2


if __name__ == '__main__':
    for name, values, gamma in pictures():
        Image.fromarray((np.clip(values, 0, 1)[::-1] ** (1 / gamma) * 255 + .5).astype(np.uint8)).save(f'{sys.argv[1]}/{name}.png', compress_level=1)
