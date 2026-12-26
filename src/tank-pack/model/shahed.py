"""Shahed truck: five long-range drones on rails in an open box, on the game's own MSV truck. Only the part that tilts is ours."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.21
HINGE = (1.57, -4.91)
W, Z0, Z1 = 1.27, -4.55, 0.30
Y0, STEP = 1.72, 0.46
TIERS = 5
Y1 = Y0 + TIERS * STEP + 0.06


def drone(y, zc):
    """a plain flying wing with a round body, as it lies on its rails"""
    k = dict(cls="drone")
    o = [hull([(s * x, y + h, zc + z) for s in (L, R) for x, z, t in ((0.12, 1.15, 0.05), (1.16, -1.05, 0.02), (1.16, -1.42, 0.012), (0.12, -1.50, 0.03)) for h in (-t, t)], name="drone wing", share="drone wing", **k)]
    o.append(turned([(1.78, 0.0), (1.72, 0.07), (1.50, 0.125), (1.05, 0.155), (-1.2, 0.155), (-1.62, 0.12), (-1.62, 0)], 8, at=(0, y + 0.02, zc), name="drone body", share="drone body", **k))
    for s in (L, R):
        o.append(slab([(zc - 1.02, y), (zc - 1.45, y + 0.16), (zc - 1.58, y + 0.16), (zc - 1.45, y - 0.09)], 1.15 * s, 1.17 * s, name="drone fin", share="drone fin", **k))
    return o


def parts():
    o = []
    for s in (L, R):
        o.append(slab([(-5.0, 1.46), (Z1, 1.54), (Z1, 1.70), (-5.0, 1.70)], 0.42 * s, 0.58 * s, name="bearer"))
        # side walls: a frame with sunk plates and windows between the posts
        for z in np.linspace(Z0 + 0.05, Z1 - 0.05, 5):
            o.append(box((W - 0.03) * s, (W + 0.05) * s, Y0, Y1, z - 0.05, z + 0.05, name="post", share="post%d" % s))
        for y in (Y0 + 0.05, Y1 - 0.05):
            o.append(box((W - 0.03) * s, (W + 0.045) * s, y - 0.05, y + 0.05, Z0, Z1, name="sill"))
        o.append(box((W - 0.02) * s, (W + 0.015) * s, Y0 + 0.1, Y0 + 1.42, Z0 + 0.1, Z1 - 0.1, name="wall"))
        z = np.linspace(Z0 + 0.10, Z1 - 0.10, 5)
        for a, b in zip(z, z[1:]):
            o.append(pipe([(W * s, Y0 + 1.42, a), (W * s, Y1 - 0.09, b)], 0.02, 5, name="brace", share="brace"))
        # doors, folded back
        o.append(box((W + 0.05) * s, (W + 0.085) * s, Y0 + 0.02, Y1 - 0.02, Z1 - 1.22, Z1 - 0.02, 0.01, name="door"))
        for y in (Y0 + 0.3, Y1 - 0.3):
            o.append(turned([(y - 0.07, 0.028), (y + 0.07, 0.028)], 6, "y", ((W + 0.06) * s, 0, Z1 + 0.01), cls="steel", name="hinge", share="hinge"))
        for i in range(TIERS):
            y = Y0 + 0.06 + STEP * i
            o.append(slab([(Z0 + 0.1, y), (Z1 + 0.04, y), (Z1 + 0.04, y + 0.045), (Z0 + 0.1, y + 0.045)], 0.30 * s, 0.36 * s, cls="steel", name="rail", share="rail"))
    o.append(box(-W, W, Y0 - 0.06, Y0, Z0, Z1, name="floor"))
    o.append(box(-W - 0.03, W + 0.03, Y1, Y1 + 0.05, Z0, Z1, 0.015, name="roof"))
    o.append(box(-W, W, Y0, Y1, Z0, Z0 + 0.04, name="rear wall"))
    for i in range(TIERS):
        y = Y0 + 0.06 + STEP * i
        o.append(box(-W + 0.03, W - 0.03, y - 0.045, y - 0.004, Z1 - 0.10, Z1 - 0.02, name="cross bar", share="cross bar"))
        o += drone(y + 0.215, Z1 - 1.86)
    o.append(box(-0.5, 0.5, 1.90, 2.75, Z0 - 0.26, Z0, 0.03, name="power unit"))
    o.append(turned([(-0.75, 0.09), (0.75, 0.09)], 8, "x", (0, HINGE[0], HINGE[1]), cls="steel", name="axle"))
    return dict(gun=o), None


SIDE = "msv"


def look(p):
    coat(p, None)
    d = p.kind("drone")
    p.put(d, np.array([176, 178, 174]) / 255, 0.35, 0)
    p.put((d & p.named("drone body") & (p.P[:, 2] > Z1 - 0.40)) * 0.9, np.array([40, 41, 43]) / 255, 0.4)
    q = np.where(p.named("drone wing"))[0]
    for x in (0.45, 0.80):
        p.line(q, np.abs(np.abs(p.P[q, 0]) - x), 0.005, 0.8, 0.45)
    for s in (L, R):
        w = dict(only=p.named("wall"), depth=0.03)
        z = np.linspace(Z0 + 0.10, Z1 - 0.10, 5)
        for i, (a, b) in enumerate(zip(z, z[1:])):
            for y in (Y0 + 0.42, Y0 + 1.08):
                p.panel(((W + 0.015) * s, y, (a + b) / 2), (s, 0, 0), (0, 1, 0), 0.92, 0.52, 0.03, bolts=0.13, **w)
        p.sign("triangle", ((W + 0.015) * s, Y0 + 1.08, (z[1] + z[2]) / 2), (s, 0, 0), (0, 1, 0), 0.26, "ink", **w)
        p.text("5 x 136", ((W + 0.015) * s, Y0 + 0.42, (z[1] + z[2]) / 2), (s, 0, 0), (0, 1, 0), 0.14, "ink", **w)
        o = dict(only=p.named("door"), depth=0.03)
        p.panel(((W + 0.085) * s, (Y0 + Y1) / 2, Z1 - 0.62), (s, 0, 0), (0, 1, 0), 1.02, Y1 - Y0 - 0.22, 0.04, bolts=0.16, **o)
        p.hatch(((W + 0.085) * s, Y0 + 0.32, Z1 - 0.62), (s, 0, 0), (0, 1, 0), 0.9, 0.16, 0.09, "pale", **o)
        p.text("07", ((W + 0.085) * s, Y0 + 1.45, Z1 - 0.62), (s, 0, 0), (0, 1, 0), 0.42, "ink", **o)
    r = dict(only=p.named("roof"))
    for z in (-3.7, -2.1, -0.55):
        for x in (-0.62, 0.62):
            p.panel((x, Y1 + 0.05, z), (0, 1, 0), (0, 0, 1), 1.1, 1.36, 0.04, bolts=0.17, **r)
    p.sign("cross", (0.62, Y1 + 0.05, -2.1), (0, 1, 0), (0, 0, 1), 0.4, "ink", **r)
    u = dict(only=p.named("power unit"))
    p.grille((0, 2.45, Z0 - 0.26), (0, 0, -1), (0, 1, 0), 0.8, 0.34, 0.05, **u)
    p.panel((0, 2.08, Z0 - 0.26), (0, 0, -1), (0, 1, 0), 0.8, 0.24, 0.02, bolts=0.1, **u)
    p.finish(chips=1.6, dust=0.8)
