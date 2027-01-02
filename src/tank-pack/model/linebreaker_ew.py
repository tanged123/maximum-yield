"""Jammer for the roof of the game's Linebreaker carrier, our own design: two flat transmitters on a turntable with a listening mast
between them, and a power unit behind. Heights are over the ground. Only what stands on the roof is ours."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.29
ROOF = 2.67
AT = (0.0, -1.25)  # where the turntable stands

SIDE = "linebreaker"
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
LEAN = -10
PIVOT_Y = ROOF + 1.22
T = rot("x", LEAN)
TILT = -LEAN  # export.py lays the panels upright again; the plugin tilts them
TURNS = dict(turret=(AT[0], ROOF + 0.16, AT[1]), gun=(0, PIVOT_Y, AT[1]))
SHOTS = []
FAR = dict(chassis=60, turret=60, gun=90)
SOLID = ("gun",)
PANELS = [(s, 0.84, 0.66, 0.62) for s in (-1, 1)]  # side, its middle, half width, half height


def chassis():
    """what stays on the roof"""
    o = [turned([(ROOF - 0.03, 0.78), (ROOF + 0.08, 0.78), (ROOF + 0.10, 0.70), (ROOF + 0.16, 0.70)], 26, "y", (0, 0, AT[1]), cls=["armour", "armour", "steel"], name="foot")]
    o.append(box(-1.16, 1.16, ROOF - 0.03, ROOF + 0.60, -3.02, -2.28, 0.06, name="power unit"))
    for x in (-0.72, 0.0):
        o.append(turned([(ROOF + 0.59, 0.27), (ROOF + 0.64, 0.27), (ROOF + 0.64, 0.24), (ROOF + 0.61, 0.23), (ROOF + 0.61, 0)], 18, "y", (x, 0, -2.65), cls=["armour", "armour", "black", "grille"], name="fan", share="fan"))
    o.append(turned([(ROOF + 0.58, 0.075), (ROOF + 0.70, 0.075), (ROOF + 0.72, 0.10), (ROOF + 0.98, 0.10), (ROOF + 1.0, 0.06), (ROOF + 1.12, 0.06), (ROOF + 1.12, 0.045), (ROOF + 1.0, 0)], 10, "y", (0.78, 0, -2.56), cls=["steel"] * 6 + ["black"], name="exhaust"))
    for s in (L, R):
        o.append(pipe([(0.30 * s, ROOF + 0.14, -2.30), (0.30 * s, ROOF + 0.10, -2.05), (0.22 * s, ROOF + 0.14, -1.90)], 0.035, 7, cls="cable", name="cable", share="cable%d" % s))
        o.append(box(0.86 * s, 1.16 * s, ROOF - 0.02, ROOF + 0.24, -2.20, -1.72, 0.03, name="box", share="box"))
        o.append(aerial(1.06 * s, ROOF + 0.52, -2.90, 2.4))
    return o


def turret():
    x, z = AT
    o = [turned([(ROOF + 0.16, 0.66), (ROOF + 0.24, 0.66), (ROOF + 0.27, 0.58)], 24, "y", (x, 0, z), cls="steel", name="turntable")]
    o.append(hull([(a * s, ROOF + b, z + c) for s in (L, R) for a, b, c in ((0.46, 0.22, 0.42), (0.46, 0.22, -0.46), (0.40, 0.72, 0.28), (0.40, 0.72, -0.44), (0.24, 1.02, 0.10), (0.24, 1.02, -0.34))], name="pedestal"))
    o.append(turned([(-1.50, 0.05), (-1.50, 0.085), (1.50, 0.085), (1.50, 0.05)], 12, "x", (0, PIVOT_Y, z), cls="steel", name="axle"))
    for s in (L, R):
        o.append(slab([(z - 0.20, ROOF + 0.60), (z + 0.16, ROOF + 0.60), (z + 0.13, PIVOT_Y + 0.12), (z - 0.13, PIVOT_Y + 0.12)], 0.05 * s, 0.13 * s, name="arm", share="arm%d" % s))
    # the listening mast
    y = PIVOT_Y + 0.05
    o.append(turned([(ROOF + 0.9, 0.11), (y + 0.55, 0.095), (y + 0.57, 0.15), (y + 0.66, 0.15), (y + 0.66, 0.10), (y + 0.72, 0.10)], 12, "y", (x, 0, z), cls=["armour", "steel", "steel", "steel", "steel"], name="mast"))
    o.append(turned([(y + 0.70, 0.235), (y + 0.74, 0.27), (y + 1.02, 0.27), (y + 1.06, 0.25), (y + 1.10, 0.25), (y + 1.14, 0.22), (y + 1.34, 0.20), (y + 1.44, 0.11), (y + 1.46, 0)], 20, "y", (x, 0, z), cls=["armour", "face", "armour", "armour", "armour", "dome", "dome", "dome"], name="listener", smooth=40))
    for i in range(8):
        a = np.radians(i * 45 + 22.5)
        o.append(box(-0.012, 0.012, y + 0.735, y + 1.025, 0.255, 0.30, name="guard", share="guard").moved((x, 0, z), rot("y", i * 45 + 22.5)))
    return o


def panels():
    """the two transmitters, which tilt together"""
    o = []
    z = AT[1]
    m = lambda q: q.moved((0, PIVOT_Y, z), T)
    for s, c, w, h in PANELS:
        x0, x1 = (c - w) * s, (c + w) * s
        o.append(m(hull([(c * s + a * i, b * j, d) for i in (L, R) for j in (L, R) for a, b, d in ((w, h - 0.07, 0.07), (w - 0.07, h, 0.07), (w, h - 0.07, 0.22), (w - 0.07, h, 0.22), (w - 0.06, h - 0.08, 0.27))], name="panel", share="panel")))
        o.append(m(box(c * s - w + 0.10, c * s + w - 0.10, -h + 0.12, h - 0.12, 0.262, 0.290, cls="face", name="panel face", share="panel face")))
        o.append(m(box(c * s - w + 0.09, c * s + w - 0.09, -h + 0.10, h - 0.10, -0.06, 0.08, 0.03, name="panel back", share="panel back")))
        for k in np.linspace(-w + 0.16, w - 0.16, 11):
            o.append(m(box(c * s + k - 0.012, c * s + k + 0.012, 0.02, h - 0.14, -0.17, -0.05, cls="grille", name="fin", share="fin")))
        o.append(m(box(c * s - 0.40, c * s + 0.40, -h + 0.14, -0.06, -0.20, -0.05, 0.03, name="amplifier", share="amplifier")))
        # a second, lower band: a row of horns under the brow
        o.append(m(box(c * s - w + 0.04, c * s + w - 0.04, h - 0.01, h + 0.20, 0.00, 0.24, 0.03, name="horn box", share="horn box")))
        for k in (-0.42, -0.14, 0.14, 0.42):
            o.append(m(box(c * s + k - 0.105, c * s + k + 0.105, h + 0.03, h + 0.16, 0.235, 0.255, cls="face", name="horn", share="horn")))
        o.append(m(pipe([(c * s, -0.20, -0.20), (c * s, -0.45, -0.34), (0.42 * s, -0.66, -0.30), (0.30 * s, -0.72, -0.24)], 0.03, 7, cls="cable", name="cable", share="feed%d" % s)))
    return o


def parts():
    return dict(chassis=chassis(), turret=turret(), gun=panels()), None


def look(p):
    coat(p)
    p.put(p.kind("dome"), p.k["pale"] * 0.80 + p.k["base"] * 0.20, 0.42)
    p.put(p.kind("face"), np.array([50, 52, 50]) / 255, 0.35)
    p.painted = np.maximum(p.painted, p.kind("face") * 0.4)
    fans(p, 0, 2)
    z = AT[1]
    N, V = T @ [0, 0, 1], T @ [0, 1, 0]
    # the cells of the transmitters
    q = np.where(p.named("panel face"))[0]
    P = (p.P[q] - [0, PIVOT_Y, z]) @ T
    a, b = P[:, 0] / 0.095 % 1 - 0.5, P[:, 1] / 0.095 % 1 - 0.5
    p.put((np.maximum(np.abs(a), np.abs(b)) < 0.36) * 0.55, np.array([92, 96, 90]) / 255, ht=2.0, at=q)
    for s, c, w, h in PANELS:
        m = lambda x, y, d: np.array([0, PIVOT_Y, z]) + T @ [x, y, d]
        p.panel(m(c * s, 0, 0.29), N, V, 2 * w - 0.24, 2 * h - 0.28, 0.02, only=p.named("panel face"), depth=0.03)
        p.seam(m(c * s, 0, 0.29), N, V, 2 * w - 0.24, only=p.named("panel face"), depth=0.03)
        p.seam(m(c * s, 0, 0.29), N, V, 2 * h - 0.28, along="y", only=p.named("panel face"), depth=0.03)
        p.panel(m(c * s, -0.27, -0.20), -N, V, 0.66, 0.24, 0.02, bolts=0.12, only=p.named("amplifier"), depth=0.04)
        p.panel(m((c + w) * s, 0, 0.145), (s, 0, 0), V, 0.10, 0.9, 0.01, bolts=0.12, only=p.named("panel"), depth=0.03)
        p.sign("triangle", m(c * s - 0.28, 0.33, -0.06), -N, V, 0.18, np.array([206, 150, 32]) / 255, only=p.named("panel back"), depth=0.04)
        u = dict(only=p.named("power unit"), depth=0.03)
        p.grille((1.16 * s, ROOF + 0.30, -2.65), (s, 0, 0), UP, 0.52, 0.34, 0.05, **u)
        p.panel((0.56 * s, ROOF + 0.28, -3.02), BACK, UP, 0.92, 0.40, 0.03, bolts=0.14, **u)
        p.panel((1.01 * s, ROOF + 0.24, -1.96), UP, AHEAD, 0.22, 0.38, 0.02, bolts=0.1, only=p.named("box"))
        p.panel((0, ROOF + 0.47, z), (s, 0.1, 0), UP, 0.50, 0.34, 0.03, bolts=0.12, only=p.named("pedestal"), depth=0.5)
    p.seam((0, ROOF + 0.60, -2.65), UP, AHEAD, 0.7, 0.12, along="y", only=p.named("power unit"))
    p.finish(low=1.6, high=3.4, chips=1.3, dust=0.9)
