"""Pereh: a missile carrier dressed up as an old gun tank. The gun is a dummy; twelve long-range missiles rise from the roof."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.58
RING = (0.0, 0.25)
A, HALF = 1.46, 0.33
SIDE_X = 1.84
ROOF = 2.46
HINGE = (2.52, -1.55)  # y, z of the launcher
TILT = 14  # how far it stands up when at rest
WHERE = dict(mg=(0.62, 2.52, 0.10))
S = np.radians(25)
G = np.array([0, np.cos(S), np.sin(S)])


def on_glacis(x, z, up=0.0):
    return np.array([x, DECK - (z - 2.05) * np.tan(S), z]) + G * up


def running_gear():
    o = []
    r, y = 0.33, 0.40
    for sd in (L, R):
        for z in (2.18, 1.34, 0.50, -0.34, -1.18, -2.02):
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 3.00, 0.80, 0.29, A, HALF, "idler", 10)
        o += sprocket(sd, -2.95, 0.80, 0.31, A, HALF)
        for z in (1.7, 0.1, -1.5):
            o.append(roller(sd, z, 1.14, 0.09, A, HALF))
    return o, dict(path=wrap([(3.00, 0.80, 0.33), (2.18, y, r + 0.04), (-2.02, y, r + 0.04), (-2.95, 0.80, 0.35)]), x=A, half=HALF)


def body():
    # a boat-shaped nose, as cast hulls of that time have
    o = [hull([(s * x, y, z) for s in (L, R) for x, y, z in (
        (0.85, 0.46, 2.35), (0.85, 0.46, -2.9), (1.08, 0.70, 2.70), (1.08, 0.70, -3.15), (0.55, 0.98, 3.50), (0.98, 0.98, 3.30), (1.08, 1.25, 2.70), (1.08, DECK, 2.05), (1.08, DECK, -3.30), (1.08, 1.0, -3.42), (0.6, 0.62, 2.80))], name="tub", dens=0.9)]  # fmt: skip
    for sd in (L, R):
        o.append(slab([(-3.40, 1.28), (3.12, 1.28), (3.44, 1.14), (3.58, 0.94), (3.605, 0.95), (3.47, 1.17), (3.14, 1.32), (-3.40, 1.32)], 1.07 * sd, SIDE_X * sd, name="fender"))
        o.append(slab([(2.0, 1.29), (3.12, 1.29), (3.44, 1.13), (3.50, 0.98), (3.30, 0.80), (2.0, 0.80)], 1.04 * sd, 1.09 * sd, name="fender wall"))
        o.append(slab([(3.575, 0.95), (3.60, 0.95), (3.61, 0.66), (3.585, 0.66)], 1.12 * sd, 1.82 * sd, cls="rubber", name="flap"))
        o.append(slab([(-3.38, 1.29), (-3.40, 1.29), (-3.44, 0.80), (-3.42, 0.80)], 1.12 * sd, 1.82 * sd, cls="rubber", name="flap"))
        ends = [2.30, 1.20, 0.10, -1.00, -2.15]
        for i, (a, b) in enumerate(zip(ends, ends[1:])):
            o.append(box(1.12 * sd, 1.80 * sd, 1.31, 1.60, b + 0.015, a - 0.015, 0.03, name="fender box %d" % i, share="locker"))
        o.append(box(1.12 * sd, 1.78 * sd, 1.31, 1.52, -3.10, -2.22, 0.03, name="exhaust box"))
        o.append(box(1.775 * sd, 1.80 * sd, 1.35, 1.48, -3.02, -2.30, cls="black", name="exhaust"))
        for i in range(6):
            o.append(slab([(-2.99 + i * 0.125, 1.35), (-2.96 + i * 0.125, 1.35), (-2.96 + i * 0.125, 1.48), (-2.99 + i * 0.125, 1.48)], 1.795 * sd, 1.82 * sd, cls="slat", share="exhaust slat", name="slat"))
        o += headlamps(sd, 0.70 * sd, on_glacis(0, 2.72)[1] + 0.02, 2.82)
        o += tow_eye(0.62 * sd, 0.80, 3.22, 1) + tow_eye(0.74 * sd, 0.94, -3.40, -1)
        o += tail_lamps(sd, 1.44, 1.20, -3.45)
        # big smooth skirts in four pieces, stepped at the ends
        cuts = [2.75, 1.30, -0.12, -1.55, -3.10]
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            P = [(b + 0.012, 0.72), (a - 0.012, 0.72), (a - 0.012, 1.30), (b + 0.012, 1.30)]
            if i == 0:
                P = [(b + 0.012, 0.72), (a - 0.32, 0.72), (a + 0.12, 0.98), (a + 0.12, 1.30), (b + 0.012, 1.30)]
            o.append(slab(P, SIDE_X * sd, (SIDE_X + 0.065) * sd, name="skirt %d" % i))
            for z in (a - 0.25, b + 0.25):
                o.append(box((SIDE_X - 0.02) * sd, (SIDE_X + 0.085) * sd, 1.22, 1.325, z - 0.05, z + 0.05, name="hinge", share="hinge%d" % sd))
        o.append(lifting_eye(0.95 * sd, DECK, 1.85))
        o.append(pipe([(1.00 * sd, DECK + 0.02, 1.5), (1.02 * sd, DECK + 0.02, -1.2), (0.98 * sd, DECK + 0.02, -2.9)], 0.019, 5, cls="cable", name="cable"))
        # tiles on the glacis
        for j, z in enumerate((2.32, 2.62)):
            for i in range(3 - j):
                o.append(box(-0.16, 0.16, -0.01, 0.085, -0.135, 0.135, 0.014, name="tile", share="tile").moved(on_glacis((0.18 + i * 0.34) * sd, z), rot("x", 25)))
    o.append(turned([(DECK - 0.02, 0.30), (DECK + 0.05, 0.29), (DECK + 0.07, 0.22), (DECK + 0.07, 0)], 12, "y", (0, 0, 1.70), name="driver's hatch"))
    for a in (-34, 0, 34):
        o.append(box(-0.09, 0.09, DECK - 0.04, DECK + 0.10, 0.32, 0.42, 0.014, name="periscope", share="peri").moved((0, 0, 1.70), rot("y", a)).paint("glass", lambda c, n, a=a: n @ (rot("y", a) @ [0, 0, 1]) > 0.75))
    o.append(box(-0.98, 0.98, 1.55, 1.62, -2.35, -1.55, 0.015, cls="grille", name="intake"))
    o.append(box(-0.98, 0.98, 1.55, 1.615, -3.22, -2.45, 0.015, name="engine hatch"))
    o.append(box(-0.86, 0.86, 1.02, 1.46, -3.47, -3.36, 0.02, cls="grille", name="rear grille"))
    o.append(turned([(-3.38, 0.08), (-3.52, 0.08), (-3.54, 0.05), (-3.60, 0.05), (-3.60, 0)], 8, at=(0, 0.86, 0), cls="steel", name="hitch"))
    return o


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [hull(both([(0.40, 1.66, 1.70), (1.30, 1.66, 0.85), (1.42, 1.66, -0.6), (1.32, 1.70, -2.35), (0.40, 2.22, 1.50), (1.18, 2.24, 0.72), (1.28, 2.30, -0.6), (1.20, 2.34, -2.40),
        (0.40, ROOF, 0.80), (0.98, ROOF, 0.35), (1.00, ROOF, -2.30)]), name="turret")]  # fmt: skip
    for sd in (L, R):
        lines = [((0.44, 1.64, 1.98), (1.50, 1.64, 1.02)), ((0.44, 2.20, 1.72), (1.34, 2.22, 0.86)), ((0.44, 1.64, 1.5), (1.32, 1.64, 0.7)), ((0.44, 2.28, 1.36), (1.18, 2.30, 0.64))]
        for i, (a, b) in enumerate(((0.0, 0.49), (0.505, 1.0))):
            o.append(hull([(np.array(p) * (1 - t) + np.array(q) * t) * [sd, 1, 1] for t in (a, b) for p, q in lines], name="cheek %d" % i))
        for i, (a, b) in enumerate(((0.92, 0.10), (0.08, -0.74))):
            o.append(hull([(x * sd, y, z) for z in (a, b) for x, y in ((1.30, 1.66), (1.56, 1.66), (1.42, 2.28), (1.20, 2.32))], name="flank %d" % i))
        # tall stowage walls hide the launcher's well
        o.append(box(1.22 * sd, 1.56 * sd, 1.72, 2.30, -2.42, -0.80, 0.03, name="side bin"))
        o.append(box(0.94 * sd, 1.10 * sd, 2.40, 2.68, -2.36, -0.62, 0.02, name="wall"))
        o.append(box(1.34 * sd, 1.50 * sd, 2.24, 2.46, 0.02, 0.36, 0.02, name="smoke block"))
        o += smoke_tubes(sd, (1.38, 2.29, 0.35), 1, 3, 16, 14, 24, (0.06, 0.1))
        o.append(aerial(1.24 * sd, 2.28, -2.26, 1.8))
        o.append(slab([(-1.72, 2.40), (-1.38, 2.40), (-1.47, 2.62), (-1.63, 2.62)], 0.80 * sd, 0.87 * sd, name="cradle"))
    o.append(box(-0.86, 0.86, 2.44, 2.475, -2.30, -0.60, cls="dark", name="well"))
    o += cupola(0.62, 0.10, ROOF, 0.38)
    o += hatch(-0.60, 0.10, ROOF, 0.31)
    o += sight_box(0.36, 0.80, 2.22, 2.62, 0.56, 1.06)
    # the guiding camera on its mast
    o.append(turned([(2.40, 0.10), (2.95, 0.085), (2.97, 0.13), (3.03, 0.13)], 8, "y", (-0.92, 0, -0.42), name="mast"))
    o.append(turned([(-0.17, 0.12), (-0.13, 0.2), (0.13, 0.2), (0.17, 0.12)], 12, "x", (-0.92, 3.20, -0.42), name="camera"))
    o.append(box(-1.02, -0.82, 3.12, 3.28, -0.25, -0.215, cls="glass", name="camera window"))
    # basket and the dummy gun
    for y in (1.80, 2.02, 2.24):
        o.append(pipe([(-1.24, y, -2.38), (-1.20, y, -2.92), (1.20, y, -2.92), (1.24, y, -2.38)], 0.015, 5, name="basket"))
    for x in (-1.16, -0.4, 0.4, 1.16):
        o.append(pipe([(x, 1.80, -2.40), (x, 1.80, -2.92), (x, 2.24, -2.92)], 0.013, 5, name="basket", share="post"))
    o.append(box(-1.16, 1.16, 1.785, 1.80, -2.90, -2.40, cls="mesh", name="basket floor"))
    o.append(turned([(-1.02, 0.10), (-1.0, 0.13), (-0.2, 0.135), (-0.18, 0.10)], 8, "x", (0, 1.94, -2.65), cls="canvas", name="roll"))
    o.append(box(-0.05, 0.50, 1.80, 2.12, -2.84, -2.46, 0.03, name="crate"))
    o.append(box(0.58, 1.10, 1.80, 2.08, -2.84, -2.46, 0.05, cls="canvas", name="bag"))
    o.append(hull(both([(0.40, 1.68, 1.40), (0.40, 1.70, 1.98), (0.26, 1.76, 2.28), (0.26, 2.08, 2.26), (0.40, 2.22, 1.86), (0.40, 2.30, 1.20)]), name="mantlet"))
    y = 1.92
    o.append(turned([(2.24, 0.16), (2.44, 0.15), (2.47, 0.105), (3.60, 0.095), (3.63, 0.13), (3.70, 0.138), (4.12, 0.138), (4.18, 0.125), (4.21, 0.088), (5.30, 0.076), (5.30, 0.088), (5.45, 0.088), (5.45, 0.052), (5.25, 0.052), (5.25, 0)], 12, at=(0, y, 0), cls=["armour"] * 11 + ["steel", "black", "black"], name="barrel", smooth=40))
    o.append(turned([(1.56, 1.02), (1.68, 1.02)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


CELLS = [(-0.555 + 0.37 * i, 0.20 + 0.29 * j) for j in range(3) for i in range(4)]
BOX = (-0.62, 1.52)  # rear and front of the box, from the hinge


def gun():
    y0, z0 = HINGE
    o = [box(-0.76, 0.76, 0.04, 0.96, BOX[0], BOX[1] - 0.05, 0.02, name="launcher")]
    for z in (BOX[1] - 0.09, 0.45, BOX[0] + 0.06):
        o.append(box(-0.795, 0.795, 0.005, 0.995, z - 0.04, z + 0.04, 0.012, name="frame", share="frame"))
    for x, y in CELLS:
        o.append(box(x - 0.15, x + 0.15, y - 0.115, y + 0.115, BOX[1] - 0.06, BOX[1] + 0.015, 0.0, name="cell", share="cell"))
        o.append(turned([(BOX[1] + 0.01, 0.10), (BOX[1] + 0.03, 0.09), (BOX[1] + 0.03, 0)], 8, at=(x, y, 0), cls="black", name="cell cap", share="cap"))
        o.append(box(x - 0.14, x + 0.14, y - 0.105, y + 0.105, BOX[0] - 0.03, BOX[0] + 0.03, cls="dark", name="cell end", share="cell end"))
    for sd in (L, R):
        o.append(slab([(-0.14, -0.05), (0.14, -0.05), (0.22, 0.12), (-0.22, 0.12)], 0.70 * sd, 0.80 * sd, name="lug"))
    return [p.moved((0, y0, z0), rot("x", -TILT)) for p in o]


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body() + gear, turret=turret(), gun=gun(), mg=mg_mount(x, y + 0.12, z), mggun=mg_gun(x, y + 0.45, z)), belt


SIDE = "boscali"
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)


def look(p):
    coat(p, {})
    p.studs("wheel", 10, 0.47, 0.019)
    p.studs("wheel", 5, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    tub, t = p.named("tub"), p.named("turret")
    for i in np.unique(p.s.I[p.named("tile")] // 1000):
        c = p.pieces[i].v
        c = c[c @ G > (c @ G).max() - 0.002].mean(0)
        p.panel(c, G, BACK, 0.27, 0.22, 0.01, bolts=0.19, only=p.named("tile"), depth=0.03)
    p.panel((0, DECK, 1.72), UP, AHEAD, 1.5, 0.62, 0.05, bolts=0.14, only=tub)
    p.grille((0, 1.24, -3.47), BACK, UP, 1.56, 0.34, 0.06, along="y", only=p.named("rear grille"))
    for s in (L, R):
        for x in (0.49,):
            p.grille((x * s, 1.62, -1.95), UP, AHEAD, 0.86, 0.68, 0.055, only=p.named("intake"))
            p.panel((x * s, 1.615, -2.835), UP, AHEAD, 0.86, 0.66, 0.03, bolts=0.13, only=p.named("engine hatch"))
        cuts = [2.75, 1.30, -0.12, -1.55, -3.10]
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            o = dict(only=p.named("skirt %d" % i), depth=0.03)
            p.panel(((SIDE_X + 0.065) * s, 1.0, (a + b) / 2 - (0.1 if i == 0 else 0)), (s, 0, 0), UP, a - b - (0.45 if i == 0 else 0.16), 0.38, 0.03, bolts=0.16, **o)
        p.sign("chevron", ((SIDE_X + 0.065) * s, 1.0, 0.59), (s, 0, 0), UP, 0.34, "pale", only=p.named("skirt 1"), depth=0.03)
        for i in range(4):
            o = dict(only=p.named("fender box %d" % i))
            z = p.P[o["only"], 2]
            if len(z) < 100:
                continue
            a, b = z.min(), z.max()
            p.panel((1.46 * s, 1.60, (a + b) / 2), UP, AHEAD, 0.54, b - a - 0.12, 0.02, bolts=0.14, **o)
            for k in (0.25, 0.75):
                p.panel((1.80 * s, 1.45, a + (b - a) * k), (s, 0, 0), UP, 0.08, 0.12, 0.01, "plate", **o)
        # turret
        for k in range(2):
            v = [q for q in p.pieces if q.name == "cheek %d" % k and q.v[:, 0].mean() * s > 0][0]
            f = max(range(len(v.f)), key=lambda j: newell(v.v[v.f[j]]) @ np.array([0.6 * s, 0.25, 0.75]))
            q = v.v[v.f[f]]
            p.panel(q.mean(0), newell(q), UP, 0.56, 0.44, 0.03, bolts=0.13, only=p.named("cheek %d" % k), depth=0.04)
            n = np.array([0.975 * s, 0.22, 0])
            z = (0.51, -0.33)[k]
            p.panel((1.49 * s, 1.97, z), n, UP, 0.62, 0.44, 0.03, bolts=0.13, only=p.named("flank %d" % k), depth=0.05)
        p.text("38", (1.49 * s, 1.97, -0.33), (0.975 * s, 0.22, 0), UP, 0.24, only=p.named("flank 1"), depth=0.05)
        b = dict(only=p.named("side bin"))
        for z in (-1.21, -2.01):
            p.panel((1.56 * s, 2.01, z), (s, 0, 0), UP, 0.68, 0.44, 0.03, bolts=0.14, **b)
        p.sign("cross", (1.56 * s, 2.01, -2.01), (s, 0, 0), UP, 0.22, **b)
        p.panel((1.39 * s, 2.30, -1.61), UP, AHEAD, 0.24, 1.48, 0.02, bolts=0.14, **b)
        p.panel((1.10 * s, 2.55, -1.49), (s, 0, 0), UP, 1.6, 0.18, 0.02, bolts=0.13, only=p.named("wall"))
        n = np.array([s, 0, 0])
        w = rot("x", -TILT)
        for z in (-0.06, 0.93):
            c = w @ np.array([0.76 * s, 0.50, z]) + [0, *HINGE]
            p.panel(c, n, w @ np.array([0, 1.0, 0]), 0.84, 0.72, 0.03, bolts=0.15, only=p.named("launcher"), depth=0.03)
        c = w @ np.array([0.76 * s, 0.62, 0.93]) + [0, *HINGE]
        p.sign("triangle", c, n, w @ np.array([0, 1.0, 0]), 0.24, only=p.named("launcher"), depth=0.03)
        c = w @ np.array([0.38 * s, 0.96, 0.45]) + [0, *HINGE]
        p.panel(c, w @ np.array([0, 1.0, 0]), AHEAD, 0.62, 1.7, 0.03, bolts=0.16, only=p.named("launcher"), depth=0.03)
    p.seam((0, ROOF, 0.55), UP, AHEAD, 1.5, 0.13, only=t)
    z = p.P[:, 2]
    b = p.named("barrel") & (np.hypot(p.P[:, 0], p.P[:, 1] - 1.92) > 0.07)
    for at in (2.8, 3.25, 3.68, 4.14, 4.6, 5.0):
        q = np.where(b & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.018)
    turret_shade(p, RING, DECK, 0.95, 1.5)
    p.finish()
