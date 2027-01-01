"""The liveries of the SH-52 and the MR-7: what lies on their upper, side and lower skin, and the colours of their markings.

Both aircraft are painted by position, so every scheme fits the same sheet and runs on across all parts."""
from dataclasses import dataclass, field

import numpy as np

from noise import step

BDF, PALA = "BDF", "PALA"


@dataclass(frozen=True)
class Scheme:
    """top, side and belly: a colour, or a function of the canvas that gives one for each pixel."""
    name: str
    force: str
    top: object
    side: object
    belly: object
    dark: tuple                                                      # fin tip and other dark trim
    mark: tuple                                                      # letters
    pale: tuple                                                      # letters on dark trim
    accent: tuple                                                    # the thin band on the fin, and lines round the engines
    warn: tuple = (176, 44, 36)
    numbers: tuple = field(default=("0424", "152 07"))

    def lay(self, c):
        """The canvas holds shares of top, side and belly in place of a colour. Puts the colours there."""
        rows = [np.asarray(z(c) if callable(z) else z, np.float32) for z in (self.top, self.side, self.belly)]
        c.colour = sum(share[:, None] * z for share, z in zip(c.colour.T.copy(), rows)).astype(np.float32)


ZONES = np.eye(3, dtype=np.float32)


def fields(points, cell, seed, stretch=(1, 1, 1)):
    """Number of the nearest of many scattered points: flat-sided patches that run on around corners."""
    p = points / (np.asarray(stretch) * cell)
    base = np.floor(p).astype(int)
    best, number = np.full(len(p), np.inf), np.zeros(len(p), np.int64)
    for shift in np.stack(np.meshgrid(*[(-1, 0, 1)] * 3, indexing="ij"), -1).reshape(-1, 3):
        at = base + shift
        key = (at * (73856093, 19349663, 83492791)).sum(1) ^ seed * 2654435761
        rand = lambda k: np.abs(np.sin(((key + k * 7919) % 1000003) * 12.9898) * 43758.5453) % 1
        d = ((at + np.stack([rand(1), rand(2), rand(3)], 1) - p) ** 2).sum(1)
        near = d < best
        best[near], number[near] = d[near], key[near]
    return np.abs(np.sin((number % 1000003) * 78.233) * 43758.5453) % 1


def pick(value, colours, shares):
    """The colour whose share of 0 to 1 the value falls into."""
    edges = np.cumsum(shares)[:-1] / np.sum(shares)
    return np.asarray(colours, np.float32)[np.searchsorted(edges, value)]


def splinter(colours, shares, cell=1.5, seed=3):
    return lambda c: pick(fields(c.at.astype(float), cell, seed, (1, .8, 1.5)), colours, shares)


def pixels(colours, shares, cell=.16, seed=3):
    """Squares in clumps: a coarse noise chooses the colour, a finer one breaks its edges."""
    def lay(c):
        class Middle:                                                # every pixel of a square asks for the same place
            at, face = (np.floor(c.at / cell) + .5) * cell, c.face
        value = c.grain.__func__(Middle, .11, seed, 3) + .55 * c.grain.__func__(Middle, .5, seed + 1, 2)
        order = np.quantile(value, np.cumsum(shares)[:-1] / np.sum(shares))
        return np.asarray(colours, np.float32)[np.searchsorted(order, value)]
    return lay


def blotches(colours, shares, cells=.13, seed=3, edge=.05):
    """Sprayed patches with a soft edge, each colour over the ones before."""
    def lay(c):
        out = np.tile(np.asarray(colours[0], np.float32), (len(c.at), 1))
        for i, (colour, share) in enumerate(zip(colours[1:], shares[1:])):
            n = c.grain(cells, seed + i, 3) + .06 * c.grain(1.6, seed + 9, 2)
            line = np.quantile(n, 1 - share / np.sum(shares) * 1.1)
            out += (np.asarray(colour, np.float32) - out) * step(n, line - edge, line + edge)[:, None]
        return out
    return lay


def stripes(ground, stripe, every=1.15, width=.36, seed=3):
    """Slanting brush strokes of uneven width across the hull."""
    def lay(c):
        x, y, z = c.at.T
        run = z + .55 * y + .35 * np.abs(x) + .5 * c.grain(.16, seed, 2)
        wide = width * (1 + .7 * c.grain(.2, seed + 1, 2))
        d = np.abs((run / every) % 1 - .5) * 2
        on = 1 - step(d, wide - .05, wide + .05)
        return np.asarray(ground, np.float32) + (np.asarray(stripe, np.float32) - np.asarray(ground, np.float32)) * on[:, None]
    return lay


def hexagons(colours, shares, size=.42, seed=3):
    """Six-sided tiles, laid from above and from the side."""
    def lay(c):
        x, y, z = c.at.T.astype(float)
        flat = np.abs(c.face[:, 1]) > .62
        u, v = z / size, np.where(flat, x, y) / size
        r = np.stack([u, v], 1)
        s = np.array([1, 3 ** .5])
        a, b = np.round(r / s), np.floor(r / s) + .5
        near = ((r - a * s) ** 2).sum(1) < ((r - b * s) ** 2).sum(1)
        tile = np.where(near[:, None], a, b)
        class Middle:
            at, face = np.zeros((len(x), 3), np.float32), c.face
        middle = tile * s * size
        Middle.at[:, 2], Middle.at[:, 1], Middle.at[:, 0] = middle[:, 0], np.where(flat, 0, middle[:, 1]), np.where(flat, middle[:, 1], 0)
        value = c.grain.__func__(Middle, .14, seed, 2) + .6 * (fields(np.dstack([tile[:, 0], tile[:, 1], flat])[0] * 2., 1e-3, seed) - .5)
        order = np.quantile(value, np.cumsum(shares)[:-1] / np.sum(shares))
        return np.asarray(colours, np.float32)[np.searchsorted(order, value)]
    return lay


ANGLER = Scheme("Sea Gray", BDF, (112, 123, 133), (143, 152, 160), (70, 79, 88), (47, 52, 59), (44, 50, 58), (206, 212, 216), (38, 84, 158), (168, 40, 34))
SKUA = Scheme("Charcoal", PALA, (58, 64, 71), (72, 79, 87), (88, 96, 104), (30, 33, 37), (188, 194, 198), (188, 194, 198), (176, 44, 36))

_sand = stripes((184, 161, 125), (128, 99, 70))
_wood = blotches([(98, 104, 72), (62, 76, 52), (88, 72, 54)], (.45, .32, .2))
_pixel = pixels([(48, 57, 43), (72, 87, 58), (102, 111, 74), (128, 127, 93)], (.2, .36, .28, .16))
_dune = blotches([(188, 166, 130), (146, 118, 84), (112, 88, 64)], (.5, .34, .14), cells=.09)
_hex = hexagons([(52, 70, 94), (72, 93, 118), (94, 116, 139), (120, 140, 158)], (.24, .32, .28, .16))
_navy = splinter([(44, 58, 76), (72, 91, 110), (106, 124, 139)], (.36, .36, .28))

ANGLERS = (
    Scheme("PALA Navy", PALA, (42, 56, 73), (74, 93, 111), (118, 132, 144), (30, 38, 48), (196, 204, 210), (196, 204, 210), (176, 44, 36)),
    Scheme("PALA Black", PALA, (33, 35, 38), (38, 40, 44), (43, 46, 50), (24, 26, 28), (104, 109, 114), (104, 109, 114), (104, 40, 36), (120, 48, 42)),
    Scheme("PALA Desert Stripe", PALA, _sand, _sand, (176, 162, 136), (74, 60, 46), (62, 50, 40), (206, 190, 160), (164, 48, 38)),
    Scheme("BDF Temperate", BDF, _wood, _wood, (112, 116, 104), (44, 50, 38), (30, 34, 28), (190, 194, 176), (38, 84, 158), (168, 48, 38)))
SKUAS = (
    Scheme("BDF Matte Gray", BDF, (108, 117, 124), (132, 141, 148), (160, 167, 172), (62, 69, 76), (44, 50, 58), (206, 212, 216), (38, 84, 158)),
    Scheme("BDF Pixel Green", BDF, _pixel, _pixel, (120, 126, 112), (40, 47, 36), (196, 200, 182), (196, 200, 182), (38, 84, 158)),
    Scheme("BDF Navy Hex", BDF, _hex, _hex, (142, 155, 166), (36, 48, 66), (214, 220, 224), (214, 220, 224), (62, 138, 72)),
    Scheme("PALA Desert Camo", PALA, _dune, _dune, (178, 166, 142), (78, 62, 48), (58, 47, 38), (208, 192, 162), (170, 48, 38)),
    Scheme("PALA Navy Splinter", PALA, _navy, _navy, (120, 135, 147), (30, 40, 53), (200, 208, 213), (200, 208, 213), (176, 44, 36)))
