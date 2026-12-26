"""The Boscali support tank's hull, our own design: a low wedge with slanted side armour. Carries the laser and the drones."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.36
RING = (0.0, -0.55)
A, HALF = 1.36, 0.29
S = np.radians(14.5)
G = np.array([0, np.cos(S), np.sin(S)])
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
CUTS = [2.95, 1.75, 0.55, -0.65, -1.85, -3.05]
SLANT = 0.22


def on_glacis(x, z, up=0.0):
    return np.array([x, DECK - (z - 1.80) * np.tan(S), z]) + G * up


def running_gear():
    o = []
    r, y = 0.36, 0.43
    for sd in (L, R):
        for z in (2.10, 1.27, 0.44, -0.39, -1.22, -2.05):
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 2.90, 0.66, 0.26, A, HALF, "idler", 10)
        o += sprocket(sd, -2.88, 0.70, 0.29, A, HALF)
    return o, dict(path=wrap([(2.90, 0.66, 0.30), (2.10, y, r + 0.04), (-2.05, y, r + 0.04), (-2.88, 0.70, 0.33)]), x=A, half=HALF)


def body():
    o = [slab([(-3.42, 0.80), (-3.05, 0.46), (2.75, 0.46), (3.52, 0.80), (3.50, 0.92), (1.80, DECK), (-3.30, DECK), (-3.46, 1.20)], -1.05, 1.05, dens=0.9, name="tub")]
    for sd in (L, R):
        # sponsons, bevelled on top
        o.append(hull([(x * sd, y, z) for x, y, z in ((1.0, 1.08, 1.95), (1.72, 1.08, 1.95), (1.72, 1.18, 1.95), (1.50, DECK, 1.72), (1.0, DECK, 1.80), (1.0, 1.08, -3.40), (1.72, 1.08, -3.40), (1.72, 1.18, -3.40), (1.50, DECK, -3.28), (1.0, DECK, -3.28))], name="sponson"))
        o.append(hull([(x * sd, y, z) for x, y, z in ((1.05, 0.98, 1.95), (1.72, 0.98, 1.95), (1.72, 1.16, 1.95), (1.05, 1.31, 1.95), (1.05, 0.82, 3.52), (1.66, 0.82, 3.40), (1.66, 0.90, 3.40), (1.05, 0.93, 3.50), (1.05, 0.98, 3.2), (1.72, 0.98, 3.05))], name="fender"))
        o.append(slab([(3.44, 0.84), (3.47, 0.84), (3.46, 0.56), (3.43, 0.56)], 1.08 * sd, 1.64 * sd, cls="rubber", name="flap"))
        o.append(slab([(-3.36, 1.09), (-3.39, 1.09), (-3.42, 0.66), (-3.39, 0.66)], 1.08 * sd, 1.68 * sd, cls="rubber", name="flap"))
        # slanted armour plates
        for i, (a, b) in enumerate(zip(CUTS, CUTS[1:])):
            k = SLANT
            f, g = (a - 0.014, b + 0.014)
            P = [(g - k, 0.62), (f - k, 0.62), (f, 1.16), (g, 1.16)]
            if i == 0:
                P = [(g - k, 0.62), (2.55, 0.62), (3.20, 0.86), (3.02, 1.02), (2.35, 1.16), (g, 1.16)]
            if i == 4:
                P = [(-2.55, 0.62), (f - k, 0.62), (f, 1.16), (-3.38, 1.16), (-3.38, 0.98)]
            o.append(_plate(P, 1.725, 1.815, 0.03, sd, "skirt %d" % i))
        o += [box(0.52 * sd, 0.98 * sd, 0.835, 0.905, 3.46, 3.535, 0.0, cls="lamp", name="light bar"), box(1.05 * sd, 1.24 * sd, 0.835, 0.895, 3.44, 3.525, cls="amber", name="marker")]
        o += tow_eye(0.62 * sd, 0.70, 3.24, 1) + tow_eye(0.72 * sd, 0.86, -3.40, -1)
        o.append(box(1.12 * sd, 1.50 * sd, 1.20, 1.30, -3.45, -3.38, cls="red", name="tail lamp"))
        o.append(box(1.53 * sd, 1.66 * sd, 1.20, 1.30, -3.45, -3.38, cls="amber", name="tail lamp"))
        o.append(lifting_eye(0.92 * sd, DECK, 1.60))
        o.append(box(0.40 * sd, 0.92 * sd, 0.90, 1.22, -3.50, -3.42, cls="grille", name="exhaust grille"))
    # driver: a low hood with a wide window
    o.append(hull([(s * x, y, z) for s in (L, R) for x, y, z in ((0.46, 1.33, 2.02), (0.38, 1.24, 2.34), (0.40, 1.46, 1.92), (0.34, 1.40, 2.20), (0.40, 1.46, 1.50), (0.46, 1.34, 1.36))], name="driver's hood"))
    o.append(hull([(s * x, y, z) for s in (L, R) for x, y, z in ((0.31, 1.305, 2.305), (0.29, 1.375, 2.245), (0.31, 1.31, 2.32), (0.29, 1.38, 2.262))], cls="glass", name="window"))
    return o


def _plate(P, x0, x1, bevel, sd, name):
    """a thick plate whose outer face is smaller all round"""
    P = np.array(P, float)
    c = P.mean(0)
    area = np.sum(P[:, 0] * np.roll(P[:, 1], -1) - np.roll(P[:, 0], -1) * P[:, 1])
    Q = []
    for i in range(len(P)):
        a, b, e = P[i - 1], P[i], P[(i + 1) % len(P)]
        d, f = (b - a) / np.linalg.norm(b - a), (e - b) / np.linalg.norm(e - b)
        n, m = np.array([-d[1], d[0]]) * np.sign(area), np.array([-f[1], f[0]]) * np.sign(area)
        Q.append(b + (n + m) / (1 + n @ m) * bevel)
    return hull([(x0 * sd, y, z) for z, y in P] + [(x0 * sd + (x1 - bevel - x0) * sd, y, z) for z, y in P] + [(x1 * sd, y, z) for z, y in Q], name=name)


def look_hull(p, number):
    tub = p.named("tub")
    p.studs("wheel", 8, 0.47, 0.022)
    p.studs("wheel", 5, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    g = dict(only=tub)
    p.seam(on_glacis(0, 3.30), G, BACK, 2.0, 0.14, **g)
    p.panel(on_glacis(0, 2.86), G, BACK, 1.3, 0.62, 0.05, bolts=0.14, **g)
    p.panel(on_glacis(0, 2.86), G, BACK, 0.9, 0.24, 0.02, "tint", **g)
    p.hatch(on_glacis(0, 2.86), G, BACK, 0.82, 0.17, 0.08, "pale", v=True, **g)
    for s in (L, R):
        p.panel(on_glacis(0.76 * s, 2.10), G, BACK, 0.42, 0.68, 0.03, bolts=0.14, **g)
        p.panel((0.74 * s, DECK, 1.42), UP, AHEAD, 0.46, 0.60, 0.03, bolts=0.14, **g)
        for z, w in ((1.10, 1.0), (0.0, 1.0), (-1.1, 1.0), (-2.45, 1.4)):
            p.panel((1.27 * s, DECK, z), UP, AHEAD, 0.38, w, 0.03, bolts=0.16, only=p.named("sponson"))
        p.text("NO STEP", (1.27 * s, DECK, -1.1), UP, AHEAD, 0.05, only=p.named("sponson"))
        p.grille((0.66 * s, 1.06, -3.50), BACK, UP, 0.46, 0.27, 0.045, along="y", only=p.named("exhaust grille"))
        for i in range(1, 4):
            a, b = CUTS[i], CUTS[i + 1]
            o = dict(only=p.named("skirt %d" % i), depth=0.03)
            for k in (0.27, 0.73):
                p.panel((1.815 * s, 0.89, a + (b - a) * k - SLANT / 2), (s, 0, 0), UP, 0.36, 0.34, 0.03, bolts=0.13, **o)
        p.sign("chevron", (1.815 * s, 0.89, -0.05 - SLANT / 2), (s, 0, 0), UP, 0.32, "pale", only=p.named("skirt 2"), depth=0.03)
        p.text(number, (1.815 * s, 0.89, -2.55), (s, 0, 0), UP, 0.22, only=p.named("skirt 4"), depth=0.03)
        p.panel((0.52 * s, DECK, -2.72), UP, AHEAD, 0.86, 0.82, 0.03, bolts=0.14, **g)
        p.grille((0.52 * s, DECK, -2.72), UP, AHEAD, 0.68, 0.56, 0.055, **g)
    turret_shade(p, RING, DECK, 0.95, 1.5)
