"""The submarines' paint: rubber tiles, weld lines, the waterline, slime and salt, and the boat's name, number and draught marks."""
import numpy as np

from livery import Canvas, box, words
from noise import blur, cloud, step

PALE, SLOT, STEEL = (176, 175, 170), (15, 17, 18), (112, 116, 118)
TILE = 1.15, .62                                                     # along and around


def paint(boat, pieces, bodies, painted, size):
    c = Canvas(pieces, bodies, painted, size, (("SternPlane_1", 0) if boat.CROSS else ("SternPlane_X", 0),))
    x, y, z = c.at.T
    side = np.where(x > 0, 1., -1.)
    hull = c.of(c.skin, "hull")
    starts = lambda *names: c.of(c.part, *names)
    sail, house, fin = starts("Sail") & ~starts("SailPlane"), starts("Sail_MastHouse"), starts("SternPlane", "BowPlane", "SailPlane")
    c.wear, c.lines, c.heads = c.grain(.5, 11), np.zeros(len(x), np.float32), np.zeros(len(x), np.float32)
    broad, fine = c.grain(.09, 12, 4), c.grain(3., 13, 3)
    around = np.nan_to_num(c.around, nan=0)
    down = np.abs(around)
    pick = lambda on, d: np.where(on, d, np.nan)
    pixel = 1 / c.scale
    thin, wide = 1.1 * pixel, 1.7 * pixel
    front, back = boat.FRONT, bodies["hull"].z0
    top, bottom = boat.LINE                                          # the band at the waterline

    # Colours.
    c.colour[:] = boat.TOP
    wave = .05 * broad
    c.tint(1 - step(y, bottom - pixel, bottom + pixel), boat.LOW)
    c.tint((step(y, bottom - pixel, bottom + pixel) * (1 - step(y, top - pixel, top + pixel))), boat.BAND)
    deck = hull & (c.face[:, 1] > .5) & (y > top)
    c.tint(np.where(deck, step(c.face[:, 1] + .3 * wave, .8, .83) * .8, 0), boat.DECK)
    low, high = boat.STRIPE
    c.tint(np.where(sail & ~house & (y > low) & (y < high), 1., 0), boat.ACCENT)
    c.tint(np.where(starts("SternPlane_1") & boat.CROSS & (y > boat.RUDDER) & (y < boat.RUDDER + .35), 1., 0), boat.ACCENT)
    c.tint(np.where(house, .5, 0), boat.DECK)
    c.tint(np.where(starts("TowedArrayPod"), .5, 0), boat.DECK)
    c.tint(np.where(hull, step(z, front - pixel, front + pixel) * .45, 0), (38, 41, 43))     # the sonar dome

    # Rubber tiles in staggered rows: each has its own shade, a few were replaced, and some came off.
    tiled = hull & (z < front) & (z > back + 6) | sail & ~house
    run = np.where(hull, around, y - bottom)
    row = np.floor(run / TILE[1])
    ahead = z / TILE[0] + .5 * (row % 2)
    col = np.floor(ahead)
    r = np.random.default_rng(boat.SEED).random((3, 257, 251))
    tile = lambda k: r[k, (row * 7 + side * 3).astype(int) % 257, (col + 400).astype(int) % 251]
    c.seam(pick(tiled, (run / TILE[1] - np.round(run / TILE[1])) * TILE[1]), thin, .5)
    c.seam(pick(tiled, (ahead - np.round(ahead)) * TILE[0]), thin, .5)
    c.colour *= np.where(tiled, 1 + .09 * (tile(0) - .5) + .10 * (tile(1) > .965), 1)[:, None]
    gone = tiled & (tile(2) > .9965) & hull
    c.tint(gone * .55, (88, 80, 70))
    c.height -= gone * .8

    # Weld lines round the pressure hull, access plates and slots.
    for k, f in enumerate(np.arange(np.ceil(back) + 1.5, front, 4.6)):
        c.seam(pick(hull, z - f), wide, .9 if k % 3 else 1.3)
    c.seam(pick(hull, z - front), wide * 1.4, 1.8)
    for s in (.3, .62):
        c.seam(pick(hull & (z > back + 3) & (z < front), down - s * np.interp(z, bodies["hull"].zs, bodies["hull"].arc[:, -1]) / 2), wide, .8)
    long = front - back
    plates = np.random.default_rng(boat.SEED + 1)
    for i in range(int(long / 3.2)):
        z0, s0, w, h = plates.uniform(back + 8, front - 3), plates.uniform(1.6, 9), plates.uniform(.5, 1.3), plates.uniform(.4, .8)
        on = hull if i % 2 else hull & (side == (1 if i % 4 else -1))
        d = pick(on, box(z - z0, down - s0, w, h, .09))
        c.seam(d, thin, 1.2)
        c.colour[np.nan_to_num(d, nan=9) < 0] *= .95
    flood = hull & (np.abs(y - boat.FLOOD) < .11) & (z > back + 14) & (z < front - 8)
    slot = flood & (np.abs(z % 1.5 - .75) < .42) & (np.abs(z % 12 - 6) < 4.6)
    c.height -= slot * 1.5
    drain = sail & ~house & (np.abs(y - boat.DRAIN) < .1) & (np.abs(z % .9 - .45) < .3)
    c.height -= drain * 1.2

    # The bridge: windows round the front of the sail, a door and hand rails.
    base, head = boat.SAIL[0], boat.SAIL[1]
    glass = sail & ~house & (np.abs(y - (high + (boat.SAIL[2] - .22 - high) * .45)) < .13) & (z > head[1] + .55 * (head[0] - head[1]))
    frame = np.where(np.abs(c.face[:, 2]) > .6, x, z) % .62
    c.tint(np.where(glass & (frame > .07), 1., 0), (28, 44, 50))
    shiny = glass & (frame > .07)
    for z0, y0, w, h in boat.PANELS:
        d = pick(sail & ~house, box(z - z0, y - y0, w, h, .2))
        c.seam(d, wide, 1.6)
        c.tint(np.where(np.nan_to_num(d, nan=9) < 0, .6, 0), (54, 58, 60))
    for f in np.arange(base[1] + 1, base[0], 2.4):
        c.seam(pick(sail & ~house, z - f), thin, .9)

    # Wear: slime at the waterline, salt above it, rust from the slots, streaks down the sides.
    dirt = blur(c.image(c.lines), 5)[c.here] * 2
    c.tint(np.clip(c.lines, 0, 1) * .5, (14, 15, 15))
    rain = cloud(512, 512, (3, 70), 22, 4)
    run = rain[(y * 26).astype(int) % 512, (z * 34).astype(int) % 512]
    steep = np.clip(1.15 - np.abs(c.face[:, 1]), 0, 1)
    c.tint(np.clip((run - .3) * .24, 0, .15) * steep, (20, 22, 22))
    c.tint(np.clip((-run - .5) * .2, 0, .1) * steep, (150, 152, 148))
    edge = top + .25 * broad
    slime = np.exp(-(np.maximum(edge - y, 0) / 1.1) ** 2) * (y < edge) * np.clip(.55 + .5 * c.wear + .4 * run, 0, 1)
    c.tint(np.where(hull | fin, slime * .32, 0), (62, 68, 48))
    salt = np.exp(-((y - edge - .12) / .16) ** 2) * np.clip(.5 + .8 * c.wear, 0, 1)
    c.tint(np.where(hull | fin, salt * .22, 0), (158, 160, 154))
    under = np.clip(boat.FLOOD - y, 0, 9)
    rust = hull & (np.abs(z % 12 - 6) < 4.7) & (z > back + 14) & (z < front - 8) & (y < boat.FLOOD)
    c.tint(np.where(rust, np.exp(-under / 1.1) * np.clip(run + .25, 0, .7) * .55, 0), (92, 60, 38))
    c.tint(np.where(hull & (y < 1.6), .25, 0), (30, 26, 25))
    c.colour *= (1 + .07 * broad + .035 * fine)[:, None]

    c.tint((slot | drain) * 1., SLOT)

    # Markings read from left to right on both sides.
    sail_mid = (base[0] + base[1] + head[0] + head[1]) / 4
    for sign in (1, -1):
        mine, along, height = side == sign, z * sign, -y
        put = lambda what, on, z0, y0, h, **k: c.decal(what, on & mine, along, height, (z0 * sign, -y0), h, **k)
        z0, y0, h = boat.NUMBER_AT
        put(words(boat.NUMBER, PALE), sail & ~house, z0, y0, h)
        z0, y0, h = boat.TITLE_AT
        spot = hull & mine & (np.abs(z - z0) < .5) & (np.abs(y - y0) < .1)
        c.decal(words(boat.NAME.upper(), PALE), hull & mine, along, down, (z0 * sign, np.median(down[spot])), h)
        for z0 in boat.DRAUGHT:
            for metre in range(int(bottom) - 3, int(top + .3) + 1):
                put(words(str(metre), PALE), hull, z0, metre + .15, .34)
                for part, w in ((0, .42), (.5, .22)):
                    c.tint(np.where(hull & mine & (np.abs(y - metre - part) < .035) & (np.abs(z - z0 + .55) < w / 2), .85, 0), PALE)
        for z0 in boat.ESCAPE:                                       # a white frame round each escape hatch shows divers where it is
            ring = np.abs(np.hypot(z - z0, around) - 1.05)
            c.tint(np.where(hull & mine & (ring < .05) & (np.abs(np.arctan2(around, z - z0) * 8 / np.pi % 2 - 1) > .35), .8, 0), PALE)

    # Surface.
    c.gloss[:] = .30 + .05 * broad + .05 * fine + .10 * np.where(y < bottom, 1, 0) - .08 * deck
    c.gloss -= .08 * np.clip(dirt, 0, 1) + .1 * c.lines
    c.gloss[shiny] = .85
    c.metal[:] = .03
    worn = np.clip((c.wear - .95) * 2.5, 0, 1) * np.clip(c.lines, 0, 1)
    c.tint(worn * .5, STEEL)
    c.metal += worn * .4
    c.shade = np.clip(.35 + .7 * c.open, 0, 1) * (1 - .35 * c.lines)
    c.colour *= np.clip(.62 + .42 * c.open, 0, 1)[:, None]
    c.height += .05 * fine
    return c
