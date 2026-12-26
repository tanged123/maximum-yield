"""Laser escort tank, our own design: a beam director in a yoke, warning sensors on every corner, cooling fins behind."""

from vanguard import *

HEAD = (2.36, -0.30)  # y, z of the axis the director tilts about
ROOF = 1.98
WHERE = {}


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [hull(both([(0.45, 1.44, 0.95), (1.12, 1.44, 0.30), (1.38, 1.46, -0.55), (1.20, 1.46, -1.75), (0.70, 1.46, -2.10), (0.40, 1.84, 0.66), (0.98, 1.88, 0.12), (1.18, 1.92, -0.55), (1.05, 1.94, -1.70), (0.62, 1.94, -2.02),
        (0.40, ROOF, 0.34), (0.86, ROOF, -0.08), (0.92, ROOF, -1.62)]), name="turret")]  # fmt: skip
    for sd in (L, R):
        # yoke
        o.append(hull([(x * sd, y, z) for x in (0.60, 0.86) for z, y in ((-0.98, 1.94), (0.34, 1.94), (0.02, 2.62), (-0.62, 2.62), (-0.86, 2.30), (0.20, 2.30))], name="yoke"))
        o.append(turned([(0.86 * sd, 0.20), (0.90 * sd, 0.20), (0.92 * sd, 0.15), (0.92 * sd, 0)], 10, "x", (0, *HEAD), name="hub cap", share="hub cap"))
        # slanted sensor faces on the front corners and the rear corners
        for i, (a, at) in enumerate(((42, (1.02, 1.70, 0.38)), (128, (1.22, 1.74, -1.52)))):
            w = rot("y", a * sd) @ rot("x", -16)
            o.append(box(-0.30, 0.30, -0.24, 0.24, -0.10, 0.09, 0.03, name="sensor bed %d" % i).moved(np.array(at) * [sd, 1, 1], w))
            o.append(box(-0.23, 0.23, -0.17, 0.17, 0.08, 0.105, 0.01, cls="panel", name="sensor %d" % i, share="sensor").moved(np.array(at) * [sd, 1, 1], w))
        o += smoke_tubes(sd, (1.20, 1.98, -0.42), 1, 4, 24, 12, 26, (0.05, 0.1))
        o.append(box(1.08 * sd, 1.40 * sd, 1.86, 1.96, -0.62, -0.36, 0.015, name="tube rack"))
        o.append(aerial(0.80 * sd, 1.92, -1.90, 1.6))
        # coolant hoses
        o.append(pipe([(0.40 * sd, 1.98, -1.10), (0.44 * sd, 2.14, -1.02), (0.52 * sd, 2.22, -0.86), (0.62 * sd, 2.24, -0.72)], 0.045, 6, cls="rubber", name="hose", share="hose%d" % sd))
    # cooler: a block with upright fins
    o.append(box(-0.74, 0.74, 1.94, 2.10, -1.94, -1.04, 0.02, name="cooler"))
    for i in range(13):
        x = -0.66 + i * 0.11
        o.append(slab([(-1.88, 2.08), (-1.10, 2.08), (-1.20, 2.36), (-1.82, 2.36)], x - 0.014, x + 0.014, cls="slat", name="fin", share="fin"))
    for y, z in ((2.24, -1.35), (2.24, -1.66)):
        o.append(turned([(-0.72, 0.03), (0.72, 0.03)], 6, "x", (0, y, z), cls="steel", name="rod", share="rod"))
    o += hatch(0.0, 0.42, 1.93, 0.26)[:1]
    o.append(turned([(1.34, 1.0), (1.45, 1.0)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def gun():
    """the director itself"""
    y, z = HEAD
    c = (0, y, z)
    o = [turned([(-0.52, 0.30), (-0.46, 0.42), (-0.10, 0.52), (0.30, 0.52), (0.44, 0.47), (0.46, 0.40), (0.40, 0.36), (0.36, 0)], 16, at=c, cls=["armour", "armour", "armour", "armour", "armour", "black", "lens"], name="director", smooth=30)]
    for sd in (L, R):
        o.append(turned([(0.44 * sd, 0.16), (0.61 * sd, 0.16)], 10, "x", c, cls="steel", name="pin", share="pin"))
    # tracking cameras above and below the big lens
    o.append(box(-0.20, 0.20, y + 0.46, y + 0.66, z - 0.22, z + 0.30, 0.025, name="tracker"))
    for x in (-0.095, 0.095):
        o.append(turned([(z + 0.295, 0.062), (z + 0.32, 0.062), (z + 0.32, 0.048), (z + 0.305, 0)], 8, at=(x, y + 0.56, 0), cls=["black", "black", "glass"], name="tracker lens", share="tracker lens"))
    o.append(slab([(z + 0.30, y + 0.44), (z + 0.62, y + 0.50), (z + 0.62, y + 0.47), (z + 0.30, y + 0.40)], -0.30, 0.30, name="hood"))
    o.append(box(-0.17, 0.17, y - 0.17, y + 0.17, z - 0.70, z - 0.48, 0.03, name="feed box"))
    return o


def parts():
    gear, belt = running_gear()
    return dict(chassis=body() + gear, turret=turret(), gun=gun()), belt


SIDE = "boscali"


def look(p):
    coat(p, {})
    look_hull(p, "E07")
    t = p.named("turret")
    k = p.kind("panel")
    p.put(k, np.array([58, 62, 64]) / 255, 0.45, 0.1)
    y, z = HEAD
    lens = np.where(p.kind("lens"))[0]
    r = np.hypot(p.P[lens, 0], p.P[lens, 1] - y)
    p.put(np.ones(len(lens)), np.array([30, 116, 150]) / 255, 0.96, 0.25, at=lens)
    p.put(np.clip((r - 0.24) / 0.10, 0, 1), np.array([10, 24, 40]) / 255, at=lens)
    p.put(np.clip(1 - r / 0.075, 0, 1) ** 0.3 * (r < 0.075), np.array([20, 22, 26]) / 255, 0.6, at=lens)
    for a in (0.13, 0.24):
        p.put(np.clip(1 - np.abs(r - a) / 0.012, 0, 1) * 0.6, np.array([120, 190, 205]) / 255, at=lens)
    for s in (L, R):
        yk = dict(only=p.named("yoke"))
        p.panel((0.86 * s, 2.12, -0.32), (s, 0, 0), UP, 0.80, 0.26, 0.03, bolts=0.12, **yk)
        p.sign("triangle", (0.86 * s, 2.12, -0.32), (s, 0, 0), UP, 0.18, **yk)
        n = np.array([0.93 * s, 0.36, 0])
        p.panel((1.28 * s, 1.68, -1.05), (0.955 * s, 0.29, -0.09), UP, 0.72, 0.30, 0.03, bolts=0.12, only=t)
        p.text("LASER", (1.28 * s, 1.68, -1.05), (0.955 * s, 0.29, -0.09), UP, 0.13, only=t)
        p.hatch((0.25 * s, 1.68, 0.80), (0, 0.6, 0.8), UP, 0.34, 0.14, 0.07, "ink", v=True, only=t)
        p.panel((0.32 * s, ROOF, -0.46), UP, AHEAD, 0.46, 0.9, 0.03, bolts=0.13, only=t)
    q = np.where(p.named("director") & p.kind("armour"))[0]
    for at in (-0.10, 0.30):
        p.line(q, np.abs(p.P[q, 2] - z - at + 0.03) - 0.01)
    p.put((p.named("director") & p.kind("armour") & (p.P[:, 2] > z + 0.30)) * 0.85, np.array([44, 45, 47]) / 255)
    p.finish()
    # the sensors' faces keep a fine grid
    u = np.where(k)[0]
    g = np.minimum(np.abs((p.P[u, 1] / 0.034) % 1 - 0.5), np.abs(((p.P[u, 0] + p.P[u, 2]) / 0.048) % 1 - 0.5))
    p.put((g < 0.12) * 0.4, np.array([28, 30, 32]) / 255, at=u)
