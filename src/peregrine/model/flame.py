"""The scramjets' flame as a small stack of pictures: python3 flame.py <work> writes flame.png and flame.json there.

`light` says how brightly every point behind the exhaust glows: a flat, blue-violet jet that gathers behind the slot, with a train
of shock diamonds. The game can't march through that for each pixel, so it is cut into thin sheets in three directions: lying,
standing along the flow, and standing across it. Flame.cs shows the sheets that face the viewer and adds them up, which comes to
the same light from every side. Four moments of the turbulence make it flicker."""
import json
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

# The slot between the closed flaps, right exhaust: x and z of both ends, seen from above.
ALONG, ACROSS, MIDDLE = np.array([.850, .527]), np.array([-.527, .850]), np.array([2.2, -7.86])
LEFT, RIGHT = MIDDLE - .50 * ALONG + .455 * ACROSS, MIDDLE + 1.235 * ALONG + .690 * ACROSS
CENTRE_X, CENTRE_Z = (LEFT + RIGHT) / 2
HALF, SLOPE = (RIGHT[0] - LEFT[0]) / 2, (RIGHT[1] - LEFT[1]) / (RIGHT[0] - LEFT[0])
LENGTH = 13.1

# The box that holds it, relative to the middle of the slot, and how many sheets in x, y and z.
LOW, HIGH = np.array([-1.65, -.27, -15.4]), np.array([1.65, .42, 1.1])
CENTRE_Y = .36
SHEETS = (13, 9, 60)
PIXELS = (96, 24, 504)      # across x, y and z
FRAMES = 4
SIDE = 2048                 # of the picture, a quarter of its width for each moment


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def turbulence():
    r = np.random.RandomState(7)
    n = ndimage.gaussian_filter(r.randn(48, 48, 96), (1.1, 1.1, 2.6), mode='wrap')
    n += .3 * ndimage.gaussian_filter(r.randn(48, 48, 96), (.6, .6, 1.4), mode='wrap')
    return (n - n.mean()) / n.std()


def light(x, y, z, moment, noise):
    """Light per metre at points relative to the middle of the slot (y to its height), in red, green and blue."""
    behind = np.clip(x, -1.2 * HALF, 1.2 * HALF) * SLOPE - z     # from the slot, which is slanted
    d = np.maximum(behind, 0)
    square = smooth(d / 2.6)                                      # downstream the flow has forgotten the slant
    d = d * (1 - square) + np.maximum(-z, 0) * square
    phase = d / 1.25 * (1 + .028 * d) + .42
    wave = np.cos(2 * np.pi * phase) * np.exp(-d / 5)
    share = np.clip(d / LENGTH, 0, 1)
    wide = HALF * (.97 - .50 * smooth(d / 3.4)) * (1 + .022 * wave) * (1 - .62 * share)
    high = (.075 + .20 * smooth(d / 2.4)) * (1 + .06 * wave) * (1 - .35 * share)
    up = y - (.02 * d - .030 * x * (1 - square))
    at = np.stack([x * 9 + 8, up * 13 + 20, d * 5.2 - moment * 24.])
    rough = ndimage.map_coordinates(noise, [at[0] % 48, at[1] % 48, at[2] % 96], order=1, mode='grid-wrap')
    power = 2 + 2.2 * (1 - smooth(d / 2))
    r = np.sqrt(np.abs(x / wide) ** power + (up / high) ** 2) * (1 + .055 * rough * smooth(d / 2.5 + .15))
    life = np.exp(-(d / (LENGTH * .62)) ** 1.9) * (behind > -.30)
    saw, train = np.abs(2 * (phase % 1) - 1), np.exp(-d / 6.2)
    glow = [(np.exp(-(r / .62) ** 2) * (1 + .22 * rough * smooth(d / 3)), (.15, .31, 1.15)),
            (smooth((1.02 - (r * 1.25 + saw)) / .42) * train, (2.5, 1.85, 2.3)),                             # shock diamonds
            (np.exp(-((r * .95 - saw) / .10) ** 2) * train * (r < 1.05), (.55, .62, 1.)),                    # and the lines between them
            (np.exp(-((r - .80) / .30) ** 2) * (1 + .42 * rough), (.16, .075, .59)),
            (np.exp(-(r / 1.5) ** 2), (.027, .018, .117)),
            (np.exp(-np.maximum(behind, 0) / .45) * np.exp(-(r / .9) ** 2), (1.5, .78, .39))]                # hot gas in the slot
    total = sum(np.maximum(g, 0)[..., None] * np.array(c, np.float32) for g, c in glow)
    # It has to be dark at the sides of the box, or the sheets would show their edges.
    edge = 1.
    for v, low, high_ in ((x, LOW[0], HIGH[0]), (y, LOW[1], HIGH[1]), (z, LOW[2], HIGH[2])):
        edge = edge * smooth(np.minimum(v - low, high_ - v) / (.08 * min(1., high_ - low)))
    return (total * (life * edge)[..., None] * 2.1).astype(np.float32)


def centres(axis, count):
    return LOW[axis] + (HIGH[axis] - LOW[axis]) * (np.arange(count) + .5) / count


def sheets(moment, noise):
    """The picture of one moment, 512 wide, and where each sheet is in it: axis, place on that axis, column, row, width, height."""
    page, where = np.zeros((SIDE, SIDE // FRAMES, 3), np.float32), []
    row = 0
    nx, ny, nz = PIXELS
    x, y, z = centres(0, nx), centres(1, ny), centres(2, nz)

    def put(axis, place, column, row, values):
        h, w = values.shape[:2]
        page[row:row + h, column:column + w] = values
        where.append((axis, float(place), column, row, w, h))

    for at in centres(1, SHEETS[1]):                                         # lying: z to the right, x up
        zz, xx = np.meshgrid(z, x)
        put(1, at, 4, row, light(xx, np.full_like(xx, at), zz, moment, noise))
        row += nx
    for at in centres(0, SHEETS[0]):                                         # standing along the flow: z to the right, y up
        zz, yy = np.meshgrid(z, y)
        put(0, at, 4, row, light(np.full_like(zz, at), yy, zz, moment, noise))
        row += ny
    for i, at in enumerate(centres(2, SHEETS[2])):                           # across it: x to the right, y up
        xx, yy = np.meshgrid(x, y)
        put(2, at, 8 + (i % 5) * (nx + 4), row + i // 5 * ny, light(xx, yy, np.full_like(xx, at), moment, noise))
    assert row + SHEETS[2] // 5 * ny <= SIDE
    return page, where


if __name__ == '__main__':
    folder, noise = sys.argv[1], turbulence()
    made = [sheets(m, noise) for m in range(FRAMES)]
    page = np.concatenate([p for p, _ in made], 1)
    most = float(np.quantile(page.max(2)[page.max(2) > .01], .9995))
    Image.fromarray((np.clip(page / most, 0, 1)[::-1] ** (1 / 2.2) * 255 + .5).astype(np.uint8)).save(f'{folder}/flame.png', compress_level=1)
    json.dump(dict(most=most, sheets=made[0][1], centre=[float(CENTRE_X), CENTRE_Y, float(CENTRE_Z)], low=LOW.tolist(), high=HIGH.tolist(),
                   counts=SHEETS, side=SIDE, frames=FRAMES), open(f'{folder}/flame.json', 'w'))
    print('brightest', most, 'raw', page.max())
