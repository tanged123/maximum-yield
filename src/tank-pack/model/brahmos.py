"""BrahMos coastal launcher: two sealed tubes on the game's own MSV missile truck. Only the part that tilts is ours."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.21  # the truck's zero over the ground
HINGE = (1.57, -4.91)  # y, z where the game's launcher tilts
X, Y, RAD = 0.50, 2.24, 0.43
FRONT, REAR = 2.15, -5.25


def parts():
    o = []
    for sd in (L, R):
        P = [(REAR, 0.0), (REAR, 0.36), (REAR + 0.06, 0.47), (REAR + 0.24, 0.47), (REAR + 0.25, RAD)]
        P += [(FRONT - 0.42, RAD), (FRONT - 0.41, 0.475), (FRONT - 0.14, 0.475), (FRONT - 0.10, 0.44), (FRONT - 0.04, 0.44), (FRONT, 0.36), (FRONT, 0)]
        o.append(turned(P, 14, at=(X * sd, Y, 0), cls=["steel"] + ["armour"] * 8 + ["dark", "dark"], name="tube", share="tube", smooth=35))
        for z in (-4.0, -2.75, -1.5, -0.25, 1.0):
            o.append(turned([(z - 0.05, RAD), (z - 0.045, RAD + 0.035), (z + 0.045, RAD + 0.035), (z + 0.05, RAD)], 14, at=(X * sd, Y, 0), name="hoop", share="hoop"))
            o[-1].f, o[-1].cls, o[-1].flat = o[-1].f[:-2], o[-1].cls[:-2], o[-1].flat[:-2]
        # bearers, cable duct, bolts of the front cover
        o.append(slab([(-5.0, 1.46), (1.70, 1.62), (1.70, 1.74), (-5.0, 1.74)], 0.40 * sd, 0.56 * sd, name="bearer"))
        o.append(box(0.90 * sd, 1.02 * sd, 2.10, 2.24, -4.6, 1.5, 0.02, name="duct"))
        for z in (-3.6, -1.1, 1.3):
            o.append(pipe([(0.98 * sd, 2.12, z), (1.06 * sd, 1.95, z), (0.98 * sd, 1.75, z), (0.60 * sd, 1.66, z)], 0.022, 5, cls="cable", name="cable", share="cable%d" % sd))
        o.append(box(0.60 * sd, 1.12 * sd, 1.52, 1.84, -4.72, -3.98, 0.02, name="gear box"))
    for z in (-4.0, -1.5, 1.0):
        o.append(hull([(s * x, y, z + d) for s in (L, R) for x, y in ((1.00, 1.62), (1.00, 1.76), (0.88, 2.02), (0.3, 1.62)) for d in (-0.07, 0.07)], name="saddle", share="saddle"))
    for z in (-2.75, 0.0):
        o.append(box(-0.10, 0.10, 2.10, 2.58, z - 0.16, z + 0.16, 0.02, name="clamp", share="clamp"))
    o.append(turned([(-0.75, 0.09), (0.75, 0.09)], 8, "x", (0, HINGE[0], HINGE[1]), cls="steel", name="axle"))
    return dict(gun=o), None


SIDE = "msv"


def look(p):
    coat(p, None)
    t = p.named("tube")
    z = p.P[:, 2]
    r = p.P - [X, Y, 0]
    a = np.arctan2(np.abs(p.P[:, 0]) - X, p.P[:, 1] - Y)
    q = np.where(t)[0]
    for at in (-4.7, -3.4, -2.1, -0.85, 0.4, 1.4):
        k = q[np.abs(z[q] - at) < 0.04]
        p.line(k, np.abs(z[k] - at) - 0.012)
        p.dots(k, np.hypot(z[k] - at - 0.03, ((a[k] / 2 / np.pi * 22) % 1 - 0.5) / 22 * 2 * np.pi * RAD))
    p.put((t & (np.abs(z - 1.86) < 0.06)) * 0.8, np.array([150, 38, 28]) / 255)  # red band before the cover
    p.put((t & (np.abs(z + 4.86) < 0.05)) * 0.75, p.k["pale"])
    s = 1
    n = np.array([0, 0.55, 0.0]) + [0.84 * s, 0, 0]
    for at in (X, -X):
        for s in (L, R):
            n = np.array([0.80 * s, 0.6, 0])
            c = np.array([at, Y, 0]) + n * RAD
            p.text("BRAHMOS", c + [0, 0, -0.55], n, (0, 1, 0), 0.20, "ink", only=t, depth=0.25)
            p.sign("triangle", c + [0, 0, -3.1], n, (0, 1, 0), 0.24, "ink", only=t, depth=0.2)
            p.text("NO LIFT", c + [0, 0, -3.7], n, (0, 1, 0), 0.07, "ink", only=t, depth=0.2)
    for s in (L, R):
        o = dict(only=p.named("gear box"))
        p.panel((1.12 * s, 1.68, -4.35), (s, 0, 0), (0, 1, 0), 0.62, 0.22, 0.02, bolts=0.1, **o)
        p.panel((0.86 * s, 1.84, -4.35), (0, 1, 0), (0, 0, 1), 0.40, 0.62, 0.02, bolts=0.12, **o)
        for at in np.arange(-4.2, 1.5, 0.95):
            p.seam((1.02 * s, 2.17, at), (s, 0, 0), (0, 1, 0), 0.12, along="y", only=p.named("duct"))
    p.finish(chips=1.6, dust=0.8)
