"""Command shelter for the game's own HLT and MSV trucks, our own design: a hardened box with a satellite dish, a radome and a mast.

It stands on z = 0 and is drawn as it works: mast up, dish turned to the sky. Only the shelter is ours."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.26  # the shelter's own zero is the bed of the truck
W, Z0, Z1 = 1.26, -2.85, 2.60
Y0, Y1 = 1.44, 3.42
C = 0.20  # the slanted edge along the roof
MAST = (-0.98, 2.92)
DISH = (0.0, -1.72)
# where its parts turn, over the ground; the mast's three tubes slide straight up from inside the first
TURNS = dict(turret=(DISH[0], Y1, DISH[1]), **{part: (MAST[0], 3.62, MAST[1]) for part in ("mast1", "mast2", "mast3")}, radar=(MAST[0], 3.62 + 1.42 * 3 + 0.05, MAST[1]))
SHOTS = []
FAR = {}  # the game's trucks have no simple shape either
SOLID = ("chassis",)
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
E = np.array([0.707, 0.707, 0])


def shell():
    o = []
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o.append(hull(both([(W, Y0, Z0), (W, Y0, Z1), (W, Y1 - C, Z0), (W, Y1 - C, Z1 - 0.10), (W - C, Y1, Z0 + 0.12), (W - C, Y1, Z1 - 0.42), (W, Y1 - 0.75, Z1)]), name="shell"))
    for s in (L, R):
        o.append(slab([(Z0 - 0.02, 1.27), (Z1 + 0.62, 1.27), (Z1 + 0.62, 1.44), (Z0 - 0.02, 1.44)], 0.42 * s, 0.56 * s, cls="steel", name="bearer"))
        # corner posts stand proud, with the holes that a crane hooks into
        for z in (Z0 + 0.09, Z1 - 0.09):
            o.append(box((W - 0.05) * s, (W + 0.035) * s, Y0 - 0.02, Y1 - C - 0.02, z - 0.10, z + 0.10, 0.012, name="post", share="post%d" % s))
            o.append(box((W - 0.20) * s, (W + 0.05) * s, Y0 - 0.12, Y0 + 0.06, z - 0.13, z + 0.13, 0.02, cls="steel", name="corner", share="corner%d" % s))
        o.append(box((W - 0.04) * s, (W + 0.03) * s, Y0, Y0 + 0.12, Z0 + 0.22, Z1 - 0.22, 0.012, name="sill"))
        o.append(box((W - 0.04) * s, (W + 0.03) * s, Y1 - C - 0.16, Y1 - C - 0.04, Z0 + 0.22, Z1 - 0.26, 0.012, name="rail"))
        for z in (-0.95, 0.95):
            o.append(box((W - 0.03) * s, (W + 0.026) * s, Y0 + 0.12, Y1 - C - 0.16, z - 0.045, z + 0.045, 0.01, name="rib", share="rib%d" % s))
        # folded steps along the sill
        for i in range(2):
            o.append(box((W + 0.005) * s, (W + 0.10) * s, 1.30 - i * 0.24, 1.335 - i * 0.24, -0.42, 0.42, cls="steel", name="step", share="step%d" % s))
        for z in (-0.40, 0.40):
            o.append(box((W + 0.01) * s, (W + 0.04) * s, 1.02, 1.42, z - 0.02, z + 0.02, cls="steel", name="step arm", share="step arm%d" % s))
    # left: side door with a hood, and a rolled awning over it
    o.append(box(-W - 0.05, -W + 0.02, Y0 + 0.10, Y1 - C - 0.24, -0.42, 0.42, 0.02, name="door"))
    o.append(box(-W - 0.065, -W - 0.03, 2.62, 2.80, -0.17, 0.17, cls="glass", name="door window"))
    o.append(pipe([(-W - 0.04, 2.02, -0.30), (-W - 0.11, 2.02, -0.30), (-W - 0.11, 2.34, -0.30), (-W - 0.04, 2.34, -0.30)], 0.014, 5, cls="steel", name="handle"))
    o.append(turned([(-1.40, 0.055), (-1.39, 0.085), (1.39, 0.085), (1.40, 0.055)], 9, at=(-W - 0.09, Y1 - C - 0.02, 0), cls="canvas", name="awning"))
    for z in (-1.2, 0.0, 1.2):
        o.append(turned([(z - 0.03, 0.094), (z + 0.03, 0.094)], 9, at=(-W - 0.09, Y1 - C - 0.02, 0), cls="black", name="strap", share="strap"))
    # right: two cooling units with fans, a cable drum, cans
    for z in (-1.90, 1.80):
        o.append(box(W - 0.02, W + 0.20, 2.10, 2.95, z - 0.46, z + 0.46, 0.05, name="cooler", share="cooler"))
        for k in (-0.21, 0.21):
            o.append(turned([(W + 0.19, 0.19), (W + 0.225, 0.19), (W + 0.225, 0.165), (W + 0.205, 0.16), (W + 0.205, 0)], 16, "x", (0, 2.62, z + k), cls=["armour", "armour", "black", "grille"], name="fan", share="fan"))
    for x in (0.06, 0.24):
        o.append(turned([(W + x - 0.015, 0.27), (W + x + 0.015, 0.27)], 16, "x", (0, 1.96, 0.0), cls="steel", name="drum", share="drum"))
    o.append(turned([(W + 0.07, 0.20), (W + 0.23, 0.20)], 14, "x", (0, 1.96, 0.0), cls="black", name="cable"))
    o.append(slab([(-0.10, 1.90), (0.10, 1.90), (0.04, 2.02), (-0.04, 2.02)], W - 0.02, W + 0.29, cls="steel", name="drum arm"))
    # front: the power unit, on the truck's frame behind the cab
    o.append(box(-0.62, 1.16, 1.44, 2.62, Z1 + 0.04, Z1 + 0.62, 0.05, name="power unit"))
    o.append(turned([(2.60, 0.07), (2.74, 0.07), (2.76, 0.10), (3.02, 0.10), (3.04, 0.06), (3.16, 0.06), (3.16, 0.045), (3.05, 0)], 9, "y", (0.92, 0, Z1 + 0.30), cls=["steel"] * 6 + ["black"], name="exhaust"))
    # rear: double door, ladder, lamps
    for s in (L, R):
        o.append(box(0.02 * s, 1.02 * s, Y0 + 0.08, Y1 - 0.30, Z0 - 0.055, Z0 + 0.02, 0.02, name="rear door", share=None))
        for y in (1.75, 2.35, 2.90):
            o.append(turned([(y - 0.07, 0.03), (y + 0.07, 0.03)], 6, "y", (1.035 * s, 0, Z0 - 0.045), cls="steel", name="hinge", share="hinge"))
        o.append(pipe([(0.12 * s, 1.62, Z0 - 0.075), (0.12 * s, 3.02, Z0 - 0.075)], 0.014, 5, cls="steel", name="bolt", share="bolt"))
        o.append(box(1.06 * s, 1.18 * s, 2.98, 3.10, Z0 - 0.05, Z0 + 0.02, 0.01, cls="red", name="lamp", share="rear lamp"))
        o.append(pipe([(0.40 * s, 1.40, Z0 - 0.12), (0.40 * s, 0.78, Z0 - 0.20)], 0.018, 5, cls="steel", name="ladder", share="ladder"))
    for y in (0.84, 1.06, 1.28):
        o.append(box(-0.40, 0.40, y - 0.015, y + 0.015, Z0 - 0.22 + (y - 0.78) * 0.13, Z0 - 0.16 + (y - 0.78) * 0.13, cls="steel", name="rung", share="rung"))
    # roof: hatch, radome, flat aerials, a rack with nets, a walk
    o += hatch(-0.62, 0.72, Y1, 0.30)[:1]
    o.append(turned([(Y1 - 0.01, 0.50), (Y1 + 0.10, 0.50), (Y1 + 0.12, 0.47), (Y1 + 0.24, 0.45), (Y1 + 0.40, 0.36), (Y1 + 0.50, 0.21), (Y1 + 0.535, 0)], 20, "y", (0.42, 0, 0.70), cls=["armour", "armour", "dome", "dome", "dome", "dome"], name="radome", smooth=50))
    for x in (-0.50, 0.10, 0.70):
        o.append(box(x - 0.24, x + 0.24, Y1 + 0.05, Y1 + 0.11, 1.42, 1.98, 0.015, name="flat aerial", share="flat aerial"))
        o.append(box(x - 0.16, x + 0.16, Y1 - 0.01, Y1 + 0.06, 1.56, 1.84, cls="dark", name="foot", share="foot"))
    for s in (L, R):
        o.append(pipe([(0.98 * s, Y1 + 0.01, -2.66), (0.98 * s, Y1 + 0.15, -2.66), (0.98 * s, Y1 + 0.15, -0.55), (0.98 * s, Y1 + 0.01, -0.55)], 0.016, 5, name="roof rail", share="roof rail"))
        o.append(aerial(1.12 * s, Y1 - 0.14, 2.02, 2.6))
    for z, r in ((-0.02, 0.10), (-0.24, 0.115)):
        o.append(turned([(-0.88, r * 0.7), (-0.86, r), (0.86, r), (0.88, r * 0.7)], 8, "x", (0, Y1 + r, z), cls="canvas", name="net", share="net%.2f" % r))
    o.append(turned([(Y1 - 0.01, 0.30), (Y1 + 0.07, 0.30), (Y1 + 0.07, 0.20), (Y1 + 0.24, 0.17)], 14, "y", (DISH[0], 0, DISH[1]), cls=["armour", "armour", "steel"], name="dish foot"))
    # the mast's lowest tube, in clamps on the front wall
    x, z = MAST
    o.append(turned([(1.40, 0.13), (1.52, 0.13), (1.54, 0.105), (3.60, 0.105), (3.60, 0.125), (3.68, 0.125), (3.68, 0.085)], 12, "y", (x, 0, z), cls=["steel", "steel", "armour", "steel", "steel", "steel"], name="mast 0"))
    for y in (2.0, 3.0):
        o.append(box(x - 0.17, x + 0.17, y - 0.05, y + 0.05, Z1 - 0.06, z + 0.13, 0.015, cls="steel", name="clamp", share="clamp"))
    return o


def mast(i):
    """a tube that slides out of the one below"""
    x, z = MAST
    r = (0.085, 0.066, 0.050)[i]
    y = 3.62 + 1.42 * i
    return [turned([(y, r), (y + 1.42, r), (y + 1.42, r + 0.022), (y + 1.50, r + 0.022), (y + 1.50, r * 0.6)], 10, "y", (x, 0, z), cls=["steel", "armour", "armour", "armour"], name="mast %d" % (i + 1))]


def radar():
    """what turns on top: a flat radar with its back full of fins, and two dipoles"""
    x, z = MAST
    y = 3.62 + 1.42 * 3 + 0.05
    o = [turned([(y, 0.09), (y + 0.16, 0.09), (y + 0.18, 0.06), (y + 0.30, 0.06)], 10, "y", (x, 0, z), cls="steel", name="motor")]
    f = lambda q: q.moved(turn=rot("x", -8), about=(0, y + 0.55, z))
    o.append(f(hull([(x + a * s, y + b, z + c) for s in (L, R) for a, b, c in ((0.62, 0.27, 0.07), (0.62, 0.90, 0.07), (0.55, 0.20, 0.07), (0.55, 0.97, 0.07), (0.62, 0.27, 0.13), (0.62, 0.90, 0.13), (0.55, 0.20, 0.13), (0.55, 0.97, 0.13))], name="panel")))
    o.append(f(box(x - 0.52, x + 0.52, y + 0.26, y + 0.91, z + 0.13, z + 0.155, 0.0, cls="face", name="panel face")))
    o.append(f(box(x - 0.46, x + 0.46, y + 0.30, y + 0.86, z - 0.02, z + 0.07, 0.02, name="panel back")))
    for k in np.linspace(-0.38, 0.38, 8):
        o.append(f(box(x + k - 0.012, x + k + 0.012, y + 0.33, y + 0.83, z - 0.09, z - 0.015, cls="grille", name="fin", share="fin")))
    for s in (L, R):
        o.append(pipe([(x + 0.50 * s, y + 0.92, z + 0.09), (x + 0.50 * s, y + 1.35, z + 0.09)], 0.011, 5, cls="black", name="dipole", share="dipole"))
    return o


def dish(n=24):
    """a round dish on a fork, looking up at the sky ahead"""
    x, z = DISH
    hub = np.array([x, Y1 + 0.50, z])
    o = []
    o.append(turned([(Y1 + 0.24, 0.20), (Y1 + 0.33, 0.20)], 12, "y", (x, 0, z), cls="steel", name="turntable"))
    for s in (L, R):
        o.append(slab([(z - 0.17, Y1 + 0.32), (z + 0.17, Y1 + 0.32), (z + 0.08, Y1 + 0.60), (z - 0.08, Y1 + 0.60)], x + 0.17 * s, x + 0.24 * s, name="fork", share="fork%d" % s))
    T = rot("x", -48)
    m = lambda q: q.moved(hub, T)
    R0, depth = 1.12, 0.30
    r = np.linspace(0.16, R0, 6)
    front = [(0.10 + depth * (q / R0) ** 2, q) for q in r]
    P = [(-0.10, 0.0), (-0.10, 0.15), (0.06, 0.18)] + [(a - 0.035, q) for a, q in front[1:]] + [(front[-1][0], R0 + 0.012)] + front[::-1] + [(0.10, 0)]
    C = ["steel", "steel"] + ["armour"] * 5 + ["steel", "steel"] + ["bowl"] * 5 + ["bowl"]
    o.append(m(turned(P, n, "z", cls=C, name="dish", smooth=50)))
    for i in range(8):
        w = rot("z", i * 45 + 22.5)
        o.append(m(hull([(a, q, t) for a in (-0.014, 0.014) for q, t in ((0.17, 0.05), (0.17, -0.08), (0.62, 0.125), (0.62, 0.03), (1.02, 0.31), (1.02, 0.27))], name="dish rib", share="dish rib").moved(turn=w)))
    f = (0, 0, 0.92)
    for i in range(3):
        a = np.radians(90 + 120 * i)
        o.append(m(pipe([(np.cos(a) * 0.98, np.sin(a) * 0.98, 0.34), (np.cos(a) * 0.06, np.sin(a) * 0.06, 0.92)], 0.012, 5, cls="steel", name="strut", share=None)))
    o.append(m(turned([(0.80, 0.03), (0.86, 0.075), (0.98, 0.075), (1.02, 0.04), (1.02, 0)], 9, "z", cls=["black", "armour", "armour", "armour"], name="feed")))
    o.append(m(box(-0.20, 0.20, -0.16, 0.16, -0.30, -0.10, 0.03, name="amplifier")))
    return o


def parts():
    return dict(chassis=shell(), turret=dish(), mast1=mast(0), mast2=mast(1), mast3=mast(2), radar=radar()), None


SIDE = "hlt"


def look(p):
    coat(p)
    p.put(p.kind("dome"), p.k["pale"] * 0.80 + p.k["base"] * 0.20, 0.42)
    p.put(p.kind("bowl"), p.k["pale"] * 0.62 + p.k["base"] * 0.38, 0.40)
    p.put(p.kind("face"), np.array([58, 60, 58]) / 255, 0.35)
    p.painted = np.maximum(p.painted, p.kind("bowl", "face") * 0.4)
    sh = dict(only=p.named("shell"), depth=0.03)
    yellow = np.array([206, 150, 32]) / 255
    for s in (L, R):
        for z in (-1.82, 1.70):
            if s > 0:
                p.panel((W * s, 1.80, z), (s, 0, 0), UP, 1.36, 0.42, 0.04, bolts=0.16, **sh)
            else:
                for y in (1.92, 2.72):
                    p.panel((W * s, y, z), (s, 0, 0), UP, 1.36, 0.66, 0.04, bolts=0.16, **sh)
        p.panel((W * s, 2.60, 0), (s, 0, 0), UP, 1.4, 0.72, 0.04, bolts=0.16, **sh)
        n = E * [s, 1, 1]
        for z in (-1.9, -0.05, 1.55):
            p.panel(((W - C / 2) * s, Y1 - C / 2, z), n, AHEAD, 0.17, 1.55, 0.02, bolts=0.2, only=p.named("shell"), depth=0.03)
    p.grille((-W, 2.72, 1.70), (-1, 0, 0), UP, 0.9, 0.36, 0.05, **sh)
    p.sign("triangle", (-W, 1.94, 1.45), (-1, 0, 0), UP, 0.28, yellow, **sh)
    p.sign("triangle", (W, 2.72, 0.0), (1, 0, 0), UP, 0.30, yellow, **sh)
    p.hatch((-W, 1.70, -1.82), (-1, 0, 0), UP, 0.9, 0.13, 0.09, "ink", **sh)
    p.text("C2", (-W, 2.74, -1.82), (-1, 0, 0), UP, 0.34, "ink", **sh)
    d = dict(only=p.named("door"), depth=0.03)
    p.panel((-W - 0.05, 2.30, 0), (-1, 0, 0), UP, 0.70, 1.36, 0.06, bolts=0.15, **d)
    p.panel((-W - 0.05, 1.82, 0.04), (-1, 0, 0), UP, 0.44, 0.34, 0.03, "sunk", **d)
    for z in (-1.90, 1.80):
        c = dict(only=p.named("cooler"), depth=0.04)
        p.grille((W + 0.20, 2.25, z), (1, 0, 0), UP, 0.74, 0.16, 0.04, **c)
        p.panel((W + 0.20, 2.53, z), (1, 0, 0), UP, 0.86, 0.76, 0.03, bolts=0.14, **c)
    fans(p, 1, 2)
    u = dict(only=p.named("power unit"), depth=0.03)
    p.grille((0.27, 2.12, Z1 + 0.62), AHEAD, UP, 1.4, 0.62, 0.06, **u)
    p.panel((0.27, 1.62, Z1 + 0.62), AHEAD, UP, 1.5, 0.22, 0.02, bolts=0.13, **u)
    p.panel((1.16, 2.05, Z1 + 0.33), (1, 0, 0), UP, 0.44, 0.9, 0.03, bolts=0.14, **u)
    for s in (L, R):
        r = dict(only=p.named("rear door"), depth=0.03)
        p.panel((0.54 * s, 2.72, Z0 - 0.055), BACK, UP, 0.72, 0.62, 0.05, bolts=0.14, **r)
        p.panel((0.54 * s, 1.94, Z0 - 0.055), BACK, UP, 0.72, 0.66, 0.05, bolts=0.14, **r)
        p.hatch((0.54 * s, 1.66, Z0 - 0.055), BACK, UP, 0.66, 0.10, 0.07, yellow, **r)
    p.grille((-0.54, 2.86, Z0 - 0.055), BACK, UP, 0.5, 0.2, 0.04, only=p.named("rear door"), depth=0.03)
    p.sign("cross", (0.54, 2.74, Z0 - 0.055), BACK, UP, 0.3, "ink", only=p.named("rear door"), depth=0.03)
    t = dict(only=p.named("shell"))
    p.grip(p.named("shell"))
    for z in (-2.2, -1.1, 0.72, 1.7):
        for s in (L, R):
            p.panel((0.53 * s, Y1, z), UP, AHEAD, 0.94, 0.86, 0.04, bolts=0.17, **t)
    a = dict(only=p.named("flat aerial"))
    for x in (-0.50, 0.10, 0.70):
        p.panel((x, Y1 + 0.11, 1.70), UP, AHEAD, 0.38, 0.46, 0.03, "tint", **a)
        for k in (-0.12, 0, 0.12):
            p.seam((x + k, Y1 + 0.11, 1.70), UP, AHEAD, 0.44, along="y", **a)
    q = np.where(p.kind("face"))[0]
    x = (p.P[q, 0] - MAST[0]) / 0.065 % 1 - 0.5
    y = p.P[q, 1] / 0.065 % 1 - 0.5
    m = (np.maximum(np.abs(x), np.abs(y)) < 0.33).astype("f4")
    p.put(m * 0.5, np.array([98, 102, 98]) / 255, ht=1.5, at=q)
    # seams of the dish's petals
    q = np.where(p.kind("bowl"))[0]
    if len(q):
        T = rot("x", -48)
        P = (p.P[q] - [DISH[0], Y1 + 0.50, DISH[1]]) @ T
        r = np.hypot(P[:, 0], P[:, 1])
        t = (np.arctan2(P[:, 1], P[:, 0]) / 2 / np.pi * 12) % 1 - 0.5
        p.line(q, np.abs(t / 12 * 2 * np.pi * r), 0.004, 0.8, 0.35)
        p.line(q, np.abs(r - 0.66), 0.004, 0.8, 0.3)
    p.finish(low=1.2, high=2.6, chips=1.7, dust=0.85)
