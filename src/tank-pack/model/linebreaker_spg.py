"""Turret of a 152 mm howitzer for the hull of the game's Linebreaker, our own design: a tall faceted house with an automatic
loader in its bustle. Heights are over the ground. Only the turret is ours."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.29
RING = (0.0, -1.30)
DECK, FLOOR, ROOF = 2.26, 2.36, 3.66
TRUNNION = (3.02, 0.10)  # height and place ahead
MUZZLE = 6.15
MG = (0.60, ROOF + 0.02, -0.95)
TURNS = dict(turret=(RING[0], DECK, RING[1]), gun=(0, *TRUNNION), barrel=(0, *TRUNNION), mg=MG, mggun=(MG[0], MG[1] + 0.33, MG[2]))
SHOTS = [(0, 0, MUZZLE - TRUNNION[1])]
FAR = dict(turret=190, gun=60, barrel=40)
SOLID = ("turret",)

SIDE = "linebreaker"
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]


def turret():
    o = [turned([(DECK - 0.06, 1.22), (DECK + 0.05, 1.22), (DECK + 0.05, 1.14), (FLOOR + 0.02, 1.14)], 28, "y", (RING[0], 0, RING[1]), cls=["steel", "steel", "dark"], name="ring")]
    o.append(hull(both([(0.62, FLOOR, 0.30), (1.30, FLOOR, -0.25), (1.38, FLOOR, -2.75), (1.10, FLOOR, -3.05),
        (0.72, 2.74, 0.62), (1.58, 2.74, -0.12), (1.68, 2.74, -2.80), (1.40, 2.74, -3.30),
        (0.62, ROOF, -0.42), (1.06, ROOF, -0.78), (1.16, ROOF, -2.75), (0.98, ROOF, -3.05)]), name="house"))  # fmt: skip
    # the loader's magazine behind, a step lower
    o.append(hull(both([(1.22, 2.58, -2.9), (1.22, 2.58, -3.92), (1.34, 2.74, -2.9), (1.34, 2.74, -4.0), (1.16, 3.40, -2.9), (1.16, 3.40, -4.0), (1.02, 3.52, -2.9), (1.02, 3.52, -3.88)]), name="magazine"))
    o.append(box(-0.34, 0.34, 2.82, 3.24, -4.06, -3.96, 0.03, name="loading door"))
    for s in (L, R):
        # thick plates bolted on the cheeks and the sides, with gaps between
        a = np.array([[0.74, 2.50, 0.68], [0.76, 2.78, 0.76], [0.66, 3.50, -0.24]])
        b = np.array([[1.46, 2.50, 0.06], [1.62, 2.78, 0.00], [1.10, 3.50, -0.58]])
        n = np.array([0.62, 0.30, 0.72])
        for i, (t, u) in enumerate(((0.0, 0.485), (0.515, 1.0))):
            q = [a * (1 - w) + b * w for w in (t, u)]
            o.append(hull([(p + n * d) * [s, 1, 1] for g in q for p in g for d in (-0.10, 0.02)], name="cheek %d" % i))
        for i, (c, d) in enumerate(((-0.20, -1.02), (-1.05, -1.87), (-1.90, -2.72))):
            o.append(hull([(x * s, y, z) for z in (c, d) for x, y in ((1.60, 2.52), (1.74, 2.56), (1.77, 2.76), (1.34, 3.48), (1.22, 3.50), (1.56, 2.70))], name="flank %d" % i))
        o += smoke_tubes(s, (1.06, 3.50, -0.52), 2, 3, 24, 13, 22, (0.078, 0.11))
        o.append(box(0.92 * s, 1.24 * s, 3.40, 3.66, -0.92, -0.56, 0.02, name="smoke block"))
        o.append(box(1.30 * s, 1.52 * s, 2.72, 3.22, -3.92, -3.24, 0.03, name="stowage box"))
        o.append(aerial(0.88 * s, 3.50, -3.66, 2.3))
        for z in (-0.95, -2.85):
            o.append(lifting_eye(0.90 * s, ROOF, z))
        o.append(box(0.08 * s, 0.92 * s, 3.51, 3.56, -3.80, -3.14, 0.012, name="blow-off"))
        o.append(pipe([(1.12 * s, 3.53, -3.16), (1.12 * s, 3.76, -3.16), (1.12 * s, 3.76, -3.94), (1.12 * s, 3.53, -3.94)], 0.016, 5, name="basket"))
    o.append(pipe([(-1.12, 3.76, -3.94), (1.12, 3.76, -3.94)], 0.016, 5, name="basket"))
    for x in (-0.56, 0, 0.56):
        o.append(pipe([(x, 3.50, -3.94), (x, 3.76, -3.94)], 0.014, 5, name="basket", share="post"))
    o.append(turned([(-0.95, 0.09), (-0.93, 0.12), (-0.05, 0.125), (-0.03, 0.09)], 8, "x", (0, 3.68, -3.70), cls="canvas", name="roll"))
    o.append(box(0.25, 0.86, 3.56, 3.78, -3.86, -3.44, 0.05, cls="canvas", name="bag"))
    o += cupola(0.60, -1.62, ROOF, 0.38)
    o += hatch(-0.56, -1.55, ROOF, 0.32)
    o += sight_box(-0.98, -0.52, ROOF - 0.05, ROOF + 0.30, -1.02, -0.56, 2)
    o += panorama(0.0, -1.95, ROOF - 0.02, ROOF + 0.52, 0.17)
    # muzzle radar's box, cooling unit
    o.append(box(-0.36, 0.36, ROOF - 0.02, ROOF + 0.16, -2.92, -2.34, 0.03, name="cooler"))
    for x in (-0.17, 0.17):
        o.append(turned([(ROOF + 0.15, 0.14), (ROOF + 0.185, 0.14), (ROOF + 0.185, 0.12), (ROOF + 0.165, 0.115), (ROOF + 0.165, 0)], 14, "y", (x, 0, -2.63), cls=["armour", "armour", "black", "grille"], name="fan", share="fan"))
    return o


def gun():
    y, z = TRUNNION
    o = [hull(both([(0.60, 2.56, 0.20), (0.60, 2.62, 0.72), (0.44, 2.74, 1.02), (0.44, 3.24, 0.96), (0.60, 3.44, 0.42), (0.60, 3.50, 0.02), (0.60, 2.9, -0.35)]), name="mantlet")]
    # cradle: recoil cylinders over and under the tube, in an armoured trough
    o.append(hull(both([(0.24, 2.72, 0.95), (0.30, 2.92, 0.95), (0.30, 3.12, 0.92), (0.20, 3.30, 0.90), (0.16, 2.84, 2.10), (0.21, 2.95, 2.10), (0.21, 3.10, 2.08), (0.14, 3.20, 2.04)]), name="cradle"))
    for x in (-0.10, 0.10):
        o.append(turned([(0.9, 0.055), (1.72, 0.055), (1.76, 0.03), (1.76, 0)], 9, at=(x, 3.29, 0), cls="steel", name="recoil", share="recoil"))
    o.append(box(-0.13, 0.13, 3.33, 3.47, 1.00, 1.34, 0.02, name="muzzle radar").paint("dark", lambda c, n: n[2] > 0.75))
    o.append(turned([(1.0, 0.045), (1.22, 0.045), (1.22, 0.028), (1.14, 0)], 8, at=(0.38, 2.92, 0), cls=["steel", "steel", "black"], name="coaxial port"))
    return o


def barrel():
    y, m = TRUNNION[0], MUZZLE
    P = [(2.05, 0.165), (2.55, 0.150), (2.58, 0.135), (3.50, 0.126), (3.53, 0.172), (3.60, 0.188), (4.16, 0.188), (4.24, 0.165), (4.27, 0.120), (m - 0.66, 0.104), (m - 0.64, 0.135), (m - 0.56, 0.135), (m - 0.56, 0.060)]
    o = [turned(P, 16, at=(0, y, 0), cls=["steel"] * 3 + ["armour"] * 6 + ["steel"] * 3, name="barrel", smooth=40)]
    # the brake: a core with two swept baffles on either side
    o.append(turned([(m - 0.60, 0.092), (m - 0.02, 0.092), (m, 0.105), (m, 0.076), (m - 0.25, 0.076), (m - 0.25, 0)], 14, at=(0, y, 0), cls=["black", "steel", "steel", "black", "black"], name="brake core"))
    for z in (m - 0.36, m - 0.02):
        o.append(hull([(x * s, y + b, z + c) for s in (L, R) for x, c in ((0.0, 0.0), (0.0, -0.10), (0.235, -0.13), (0.235, -0.19)) for b in (-0.125, 0.125)], cls="steel", name="baffle", share="baffle"))
    for b in (-0.118, 0.118):
        o.append(box(-0.10, 0.10, y + b - 0.018, y + b + 0.018, m - 0.62, m - 0.04, cls="steel", name="brake plate", share="brake plate"))
    return o


def parts():
    x, y, z = MG
    return dict(turret=turret(), gun=gun(), barrel=barrel(), mg=mg_mount(x, y, z), mggun=mg_gun(x, y + 0.33, z)), None


def face(q, want):
    """middle and direction of a piece's largest face that looks that way"""
    f = max(range(len(q.f)), key=lambda j: newell(q.v[q.f[j]]) @ np.array(want) * np.linalg.norm(np.ptp(q.v[q.f[j]], 0)))
    v = q.v[q.f[f]]
    return v.mean(0), newell(v) / np.linalg.norm(newell(v))


def look(p):
    coat(p)
    p.studs("loading door", 4, 0.8)
    for s in (L, R):
        for q in p.pieces:
            if q.v[:, 0].mean() * s <= 0:
                continue
            if q.name.startswith("cheek"):
                c, n = face(q, (0.5 * s, 0.5, 0.7))
                p.panel(c, n, UP, 0.36, 0.56, 0.03, bolts=0.14, only=p.named(q.name), depth=0.04)
            if q.name.startswith("flank"):
                c, n = face(q, (0.8 * s, 0.5, 0))
                p.panel(c, n, UP, 0.64, 0.58, 0.03, bolts=0.14, only=p.named(q.name), depth=0.04)
        m = dict(only=p.named("magazine"), depth=0.04)
        p.panel((1.25 * s, 3.05, -3.62), (s, 0.26, 0), UP, 0.56, 0.42, 0.03, bolts=0.13, **m)
        p.panel((0.74 * s, 3.05, -4.0), BACK, UP, 0.62, 0.52, 0.03, bolts=0.13, **m)
        p.panel((0.50 * s, 3.56, -3.47), UP, AHEAD, 0.70, 0.52, 0.03, bolts=0.12, only=p.named("blow-off"))
        p.panel((1.52 * s, 2.97, -3.58), (s, 0, 0), UP, 0.56, 0.38, 0.03, bolts=0.12, only=p.named("stowage box"))
        p.panel((0.55 * s, ROOF, -2.15), UP, AHEAD, 0.78, 0.44, 0.03, bolts=0.14, only=p.named("house"))
    p.seam((0, ROOF, -2.28), UP, AHEAD, 2.1, 0.15, only=p.named("house"))
    p.seam((0, ROOF, -1.20), UP, AHEAD, 2.1, 0.15, only=p.named("house"))
    p.panel((0, 3.03, -4.06), BACK, UP, 0.52, 0.30, 0.04, bolts=0.12, only=p.named("loading door"))
    p.hatch((0, 2.90, -4.06), BACK, UP, 0.5, 0.05, 0.05, "ink", only=p.named("loading door"))
    for x in (-1, 1):
        p.panel((0.3 * x, 2.99, 1.0), AHEAD, UP, 0.16, 0.34, 0.02, bolts=0.1, only=p.named("mantlet"))
    fans(p, 0, 2)
    z, b = p.P[:, 2], p.named("barrel")
    for at in (3.05, 3.56, 4.2, 4.75, 5.2):
        q = np.where(b & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.016)
    k = b & (z > MUZZLE - 1.2)
    p.put(k * np.clip((z - MUZZLE + 1.2) / 1.2, 0, 1) * 0.55, np.array([40, 37, 34]) / 255)
    p.finish(low=1.4, high=3.2, chips=1.4)
