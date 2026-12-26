"""Makes the repeating skin detail that lies over every livery: panels, seams, rivets, hatches and wear.

    python skin.py <output file> [folder for the pictures]

Packs two textures for SkinDetail.cs: the shade (the shader doubles it, so middle grey leaves the livery as it is) and the
relief. The tile is TILE metres along both sides and joins up with itself.
"""
import os
import sys

import numpy as np
from PIL import Image

from pack import relief, texture, write

SIZE, TILE = 2048, 8.0
PX = SIZE / TILE                    # pixels per metre
rng = np.random.default_rng(7)
at = (np.arange(SIZE) + .5) / PX
X, Y = np.meshgrid(at, at)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def around(d):
    """A distance on a tile that joins up with itself."""
    return (d + TILE / 2) % TILE - TILE / 2


def noise(cells_x, cells_y, octaves=1, seed=0):
    """Soft periodic noise between 0 and 1."""
    r, total, weight = np.random.default_rng(seed), np.zeros((SIZE, SIZE)), 0.
    for n in range(octaves):
        cx, cy = cells_x << n, cells_y << n
        g = r.random((cy, cx))
        def line(c):
            p = np.arange(SIZE) / SIZE * c
            i = p.astype(int)
            f = p - i
            return i % c, (i + 1) % c, f * f * (3 - 2 * f)
        x0, x1, fx = line(cx)
        y0, y1, fy = line(cy)
        rows = lambda y: g[y][:, x0] * (1 - fx) + g[y][:, x1] * fx
        total += (rows(y0) * (1 - fy)[:, None] + rows(y1) * fy[:, None]) * .5 ** n
        weight += .5 ** n
    return total / weight


def inside(cx, cy, w, h, corner):
    """How far each spot lies inside a rounded rectangle, in metres; negative outside."""
    qx, qy = np.abs(around(X - cx)) - w / 2 + corner, np.abs(around(Y - cy)) - h / 2 + corner
    return -(np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - corner)


height, tint, seam, rivets = (np.zeros((SIZE, SIZE)) for _ in range(4))


def rivet_row(x0, y0, x1, y1, pitch=.052, size=.0085):
    """Countersunk heads that stand out by a hair."""
    n = max(1, round(np.hypot(x1 - x0, y1 - y0) / pitch))
    r = int(np.ceil(size * PX)) + 2
    for i in range(n):
        px, py = ((x0 + (x1 - x0) * (i + .5) / n) * PX, (y0 + (y1 - y0) * (i + .5) / n) * PX)
        ix, iy = np.arange(int(px) - r, int(px) + r + 1), np.arange(int(py) - r, int(py) + r + 1)
        d = np.hypot(ix[None, :] + .5 - px, iy[:, None] + .5 - py) / PX
        place = np.ix_(iy % SIZE, ix % SIZE)
        rivets[place] = np.maximum(rivets[place], step(size, size * .45, d))


def panels():
    """Belts of sheet round the hull, each split at its own places, as an airliner's skin is."""
    y, belts = 0., [1.25, .95, 1.55, 1.10, 1.70, 1.45]
    belts = [b * TILE / sum(belts) for b in belts]
    for b, h in enumerate(belts):
        cuts = np.sort((np.array([0., 2.6, 4.4, 6.5]) + rng.uniform(-.35, .35, 4) + b * 1.27) % TILE)
        for i, x in enumerate(cuts):
            w = (cuts[(i + 1) % 4] - x) % TILE
            d = inside(x + w / 2, y + h / 2, w, h, .012)
            on = d > 0
            height[on] += (rng.uniform(-.0002, .0002)) + .0020 * step(0, .32, d[on])     # sheet bulges between its rivets
            tilt = rng.uniform(-.0022, .0022, 2)
            height[on] += (tilt[0] * around(X - x - w / 2) + tilt[1] * around(Y - y - h / 2))[on]
            tint[on] += rng.uniform(-.07, .07)
            seam[:] = np.maximum(seam, step(.0085, .0015, np.abs(d)))
            e = .028
            rivet_row(x + e, y + e, x + w - e, y + e)
            rivet_row(x + e, y + h - e, x + w - e, y + h - e)
            rivet_row(x + e, y + e, x + e, y + h - e)
            rivet_row(x + w - e, y + e, x + w - e, y + h - e)
            # frames under the sheet
            for f in np.arange(x + .52, x + w - .3, .52):
                rivet_row(f, y + .06, f, y + h - .06, .075, .0065)
                height[:] -= .00022 * step(.05, 0, np.abs(around(X - f))) * on
        y += h


def hatch(cx, cy, w, h, corner, shade, fasteners=True):
    d = inside(cx, cy, w, h, corner)
    tint[d > 0] = tint[d > 0] * .3 + shade
    height[d > 0] -= .0006
    seam[:] = np.maximum(seam * (1 - step(0, .004, d)), step(.007, .001, np.abs(d)))
    keep = step(-.03, -.012, d)
    rivets[:] *= 1 - keep
    if fasteners:
        e = .025
        for x0, y0, x1, y1 in ((-1, -1, 1, -1), (-1, 1, 1, 1), (-1, -1, -1, 1), (1, -1, 1, 1)):
            rivet_row(cx + x0 * (w / 2 - e), cy + y0 * (h / 2 - e), cx + x1 * (w / 2 - e), cy + y1 * (h / 2 - e), .085, .011)


panels()
for spot in ((1.35, .62, .46, .34, .05, -.03), (5.35, 1.70, .30, .30, .15, .03), (3.30, 3.05, .62, .42, .06, .035), (6.95, 4.25, .36, .24, .04, -.05),
             (.85, 5.55, .52, .52, .08, .02), (4.55, 6.75, .26, .26, .13, -.04), (2.45, 7.35, .44, .26, .04, .04)):
    hatch(*spot)

cloud, speck = noise(5, 5, 4, 2), noise(160, 160, 2, 3)
collect = np.zeros_like(seam)               # and gathered along the seams
for reach in (4, 10, 22, 40):
    collect += (np.roll(seam, reach, 1) + np.roll(seam, -reach, 0) * .6 + np.roll(seam, reach, 0) * .6) / 6
value = 1 + tint
value *= 1 - .16 * (cloud - .5) - .05 * (speck - .5)
value *= 1 - .22 * np.clip(collect, 0, 1) * step(.3, .8, noise(9, 60, 2, 4))
value *= 1 - .60 * seam
value *= 1 - .13 * rivets
value *= 1 / value.mean()                   # the livery keeps its brightness
linear = np.clip(value * .5, 0, 1)
srgb = np.where(linear <= .0031308, linear * 12.92, 1.055 * linear ** (1 / 2.4) - .055)

height += -.0016 * seam + .0009 * rivets + .00035 * (cloud - .5)
gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * PX / 2
gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * PX / 2
normal = np.dstack([-gx, -gy, np.ones_like(gx)])
normal /= np.linalg.norm(normal, axis=2, keepdims=True)


def picture(a):
    """Row 0 is v = 0, so the picture is stored upside down."""
    return Image.fromarray((np.clip(a[::-1], 0, 1) * 255 + .5).astype(np.uint8))


if __name__ == "__main__":
    colour, bumps = picture(np.repeat(srgb[..., None], 3, 2)), picture(normal * .5 + .5)
    if len(sys.argv) > 2:
        colour.save(os.path.join(sys.argv[2], "skin-colour.png"))
        bumps.save(os.path.join(sys.argv[2], "skin-relief.png"))
    write(sys.argv[1], texture(colour.convert("RGBA"), 1) + relief(bumps))
