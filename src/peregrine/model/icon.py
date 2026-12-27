"""Draws the mark on the map: python3 icon.py <work> writes icon.png there. It is the aircraft's outline from above, white, nose up,
with the canopy as a paler patch, at the scale of the Huntsman's own mark."""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

import export

SIDE, FINE = 256, 4
METRES = 24.
CANOPY = [(0, 6.3), (.42, 5.4), (.46, 4.2), (.3, 3.1), (0, 2.5)]


def draw(work):
    size = SIDE * FINE
    mark = Image.new('L', (size, size), 0)
    pen = ImageDraw.Draw(mark)

    def pixels(x, z):
        return [(float(a / METRES + .5) * size, float(.5 - b / METRES) * size) for a, b in zip(x, z)]

    hull = np.load(f'{work}/hull.npz')
    shapes = [(hull['places'], hull['triangles'])]
    here = os.path.dirname(os.path.abspath(__file__))
    shapes += [(v, t) for part, _, v, _, _, t in export.shapes(np.load(f'{here}/parts.npz')).pieces if part[:3] not in ('cap', 'mis', 'doo')]
    for v, t in shapes:
        for corners in v[t][:, :, [0, 2]]:
            pen.polygon(pixels(*corners.T), fill=255)
    half = np.array(CANOPY)
    ring = np.concatenate([half, half[::-1] * [-1, 1]])
    pen.polygon(pixels(*ring.T), fill=150)
    alpha = mark.resize((SIDE, SIDE), Image.BOX)
    white = Image.new('L', (SIDE, SIDE), 255)
    return Image.merge('RGBA', (white, white, white, alpha))


if __name__ == '__main__':
    draw(sys.argv[1]).save(f'{sys.argv[1]}/icon.png')
