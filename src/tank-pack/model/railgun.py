"""Railgun tank destroyer, our own design: no turret. Two long rails down the middle of a low wedge; it aims with its whole body."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.18
RING = (0.0, -0.60)
A, HALF = 1.46, 0.31
TRUNNION = (1.42, -0.60)
MUZZLE = 5.35
S = np.radians(11.5)
G = np.array([0, np.cos(S), np.sin(S)])
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
WHERE = dict(mg=(-0.98, 1.62, -1.05))


def on_glacis(x, z, up=0.0):
    return np.array([x, DECK - (z - 1.55) * np.tan(S), z]) + G * up


def running_gear():
    o = []
    r, y = 0.31, 0.38
    for sd in (L, R):
        for z in (2.36, 1.64, 0.92, 0.20, -0.52, -1.24, -1.96):
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 2.98, 0.48, 0.20, A, HALF, "idler", 10)
        o += sprocket(sd, -2.74, 0.64, 0.27, A, HALF)
    return o, dict(path=wrap([(2.98, 0.48, 0.24), (2.36, y, r + 0.04), (-1.96, y, r + 0.04), (-2.74, 0.64, 0.31)]), x=A, half=HALF)


def body():
    o = [slab([(-3.42, 0.70), (-3.05, 0.40), (2.90, 0.40), (3.72, 0.70), (3.70, 0.745), (1.55, DECK), (-3.30, DECK), (-3.46, 1.02)], -1.12, 1.12, dens=0.9, name="tub")]
    for sd in (L, R):
        # the raised shoulders on both sides of the gun's trench
        o.append(hull([(x * sd, y, z) for x, y, z in (
            (0.42, 1.10, 1.70), (1.30, 1.10, 1.50), (0.42, 1.62, 0.35), (0.95, 1.62, 0.20), (0.42, 1.68, -0.4), (0.95, 1.68, -0.4), (0.42, 1.64, -1.75), (0.95, 1.64, -1.75), (0.42, 1.10, -1.85), (1.42, 1.10, -1.85), (1.42, 1.10, 0.5))], name="shoulder"))  # fmt: skip
        # long side pods, knife-edged in plan
        o.append(hull([(x * sd, y, z) for x, y, z in (
            (1.12, 0.82, 1.55), (1.80, 0.94, 1.55), (1.80, 1.02, 1.55), (1.45, DECK, 1.40), (1.12, DECK, 1.55), (1.12, 0.94, -3.36), (1.80, 0.94, -3.36), (1.80, 1.02, -3.36), (1.45, DECK, -3.28), (1.12, DECK, -3.30))], name="sponson"))  # fmt: skip
        o.append(hull([(x * sd, y, z) for x, y, z in ((1.12, 0.86, 1.55), (1.80, 0.94, 1.55), (1.80, 1.02, 1.55), (1.45, DECK, 1.45), (1.12, DECK, 1.55), (1.12, 0.70, 3.66), (1.62, 0.70, 3.42), (1.62, 0.76, 3.42), (1.12, 0.76, 3.66))], name="fender"))
        # side skirts: long overlapping blades
        cuts = [2.90, 1.65, 0.40, -0.85, -2.10, -3.30]
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            P = [(b - 0.10, 0.50), (a - 0.34, 0.50), (a - 0.05, 0.72), (a - 0.05, 1.00), (b - 0.02, 1.00)]
            if i == 4:
                P = [(-2.55, 0.50), (a - 0.34, 0.50), (a - 0.05, 0.72), (a - 0.05, 1.00), (-3.34, 1.00), (-3.34, 0.86)]
            if i == 0:
                P = [(b - 0.10, 0.50), (2.52, 0.50), (3.08, 0.70), (3.02, 0.84), (2.4, 0.94), (b - 0.02, 1.00)]
            o.append(hull([((1.805 + d) * sd, y, z) for z, y in P for d in (0.0, 0.045)] + [((1.805 + 0.085) * sd, y * 0.9 + 0.077, z + (0.04 if z < np.mean([q[0] for q in P]) else -0.04)) for z, y in P], name="skirt %d" % i))
        # bank of capacitors along the rear, finned
        for i in range(4):
            z = -1.98 - i * 0.31
            o.append(turned([(DECK - 0.02, 0.135), (DECK + 0.32, 0.135), (DECK + 0.36, 0.10), (DECK + 0.36, 0.05), (DECK + 0.41, 0.05), (DECK + 0.41, 0)], 10, "y", (0.72 * sd, 0, z), cls=["coil", "coil", "armour", "steel", "steel"], name="capacitor", share="capacitor"))
        o.append(pipe([(0.72 * sd, DECK + 0.40, -1.98), (0.72 * sd, DECK + 0.44, -2.45), (0.72 * sd, DECK + 0.40, -2.91)], 0.022, 5, cls="cable", name="bus bar", share="bus bar"))
        o.append(box(1.00 * sd, 1.42 * sd, DECK - 0.02, DECK + 0.24, -3.10, -1.95, 0.03, name="converter"))
        # spades that dig in before a shot
        o.append(slab([(-3.30, 0.98), (-3.78, 0.62), (-3.80, 0.42), (-3.70, 0.40), (-3.34, 0.74)], 0.84 * sd, 0.96 * sd, name="spade arm"))
        o.append(turned([(-0.02, 0.10), (0.16, 0.10)], 8, cls="steel", share="pivot", name="pivot").moved((0.90 * sd, 0.92, -3.40)))
        o += [box(0.60 * sd, 1.02 * sd, 0.70, 0.755, 3.665, 3.735, cls="lamp", name="light bar"), box(1.08 * sd, 1.26 * sd, 0.70, 0.75, 3.60, 3.70, cls="amber", name="marker")]
        o += tow_eye(0.78 * sd, 0.62, 3.40, 1)
        o.append(box(1.16 * sd, 1.48 * sd, 1.03, 1.12, -3.42, -3.34, cls="red", name="tail lamp"))
        o.append(box(1.51 * sd, 1.66 * sd, 1.03, 1.12, -3.42, -3.34, cls="amber", name="tail lamp"))
        o.append(aerial(1.32 * sd, 1.10, -1.72, 1.7))
        # tiles on the glacis, in two rows
        for j, z in enumerate((2.0, 2.42, 2.84)):
            for i in range(2):
                o.append(box(-0.17, 0.17, -0.01, 0.07, -0.19, 0.19, 0.016, name="tile", share="tile").moved(on_glacis((0.62 + i * 0.37) * sd, z), rot("x", 11.5)))
    # blade under the nose: it props the hull while aiming
    o.append(hull([(s * x, y, z) for s in (L, R) for x, y, z in ((1.30, 0.62, 3.66), (1.30, 0.40, 3.84), (1.30, 0.24, 3.80), (1.30, 0.40, 3.70))], cls="steel", name="blade"))
    o.append(box(-0.60, 0.60, DECK - 0.02, DECK + 0.10, -3.26, -1.98, 0.02, cls="grille", name="intake"))
    o.append(box(-1.0, 1.0, 0.76, 0.98, -3.47, -3.40, 0.015, cls="grille", name="rear grille"))
    # crew: commander's hatch right, a remote gun left
    o += hatch(0.70, -0.95, 1.66, 0.26)
    o += sight_box(0.52, 0.90, 1.56, 1.88, -0.42, 0.10)
    o += smoke_tubes(R, (1.18, 1.44, -1.10), 1, 4, 50, 9, 24, (0.03, 0.1), "tube") + smoke_tubes(L, (1.18, 1.44, -1.40), 1, 4, 50, 9, 24, (0.03, 0.1), "tube")
    return o


def turret():
    """the gun's cradle: it swings a few degrees in the trench"""
    y, z = TRUNNION
    o = [turned([(DECK - 0.02, 0.40), (DECK + 0.06, 0.40)], 14, "y", (0, 0, z), cls="dark", name="ring")]
    for sd in (L, R):
        o.append(slab([(z - 0.30, DECK), (z + 0.30, DECK), (z + 0.16, y + 0.16), (z - 0.16, y + 0.16)], 0.30 * sd, 0.38 * sd, name="cradle"))
    return o


def gun():
    """two rails in a split square housing with field coils round it"""
    y, z = TRUNNION
    o = [hull([(s * x, y + h, zz) for s in (L, R) for x, h, zz in ((0.27, -0.20, 0.55), (0.27, 0.22, 0.55), (0.20, 0.30, 0.50), (0.20, -0.20, -1.45), (0.27, 0.10, -1.45), (0.20, 0.27, -1.40), (0.27, -0.20, -1.40))], name="breech")]
    for sd in (L, R):
        # each rail: a long bar, chamfered outside, with the slot between them
        o.append(hull([(x * sd, y + h, zz) for zz, k in ((0.50, 1.0), (MUZZLE, 0.78)) for x, h in ((0.032, -0.12 * k), (0.032, 0.12 * k), (0.10 * k + 0.03, 0.12 * k), (0.15 * k + 0.03, 0.06 * k), (0.15 * k + 0.03, -0.06 * k), (0.10 * k + 0.03, -0.12 * k))], name="rail"))
        o.append(box(0.0, 0.034 * sd, y - 0.03, y + 0.03, 0.52, MUZZLE - 0.04, cls="copper", name="conductor"))
        o.append(pipe([(0.20 * sd, y + 0.20, -1.2), (0.24 * sd, y + 0.27, -0.9), (0.24 * sd, y + 0.27, 0.2), (0.17 * sd, y + 0.16, 0.62), (0.17 * sd, y + 0.13, 1.0)], 0.03, 6, cls="cable", name="feed", share="feed%d" % sd))
    for i, zz in enumerate((0.95, 1.55, 2.15, 2.75, 3.35, 3.95, 4.55)):
        k = 1.0 - 0.22 * (zz - 0.5) / (MUZZLE - 0.5)
        P = [(a * (0.24 * k) + 0.0, y + b * (0.20 * k)) for a, b in ((-1, -0.55), (-0.62, -1), (0.62, -1), (1, -0.55), (1, 0.55), (0.62, 1), (-0.62, 1), (-1, 0.55))]
        o.append(slab(P, zz - 0.075, zz + 0.075, axis="z", cls="armour" if i % 2 == 0 else "coil", name="coil"))
    k = 0.80
    P = [(a * 0.20, y + b * 0.165) for a, b in ((-1, -0.55), (-0.62, -1), (0.62, -1), (1, -0.55), (1, 0.55), (0.62, 1), (-0.62, 1), (-1, 0.55))]
    o.append(slab(P, MUZZLE - 0.32, MUZZLE - 0.06, axis="z", name="muzzle"))
    return o


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body() + gear, turret=turret(), gun=gun(), mg=mg_mount(x, y, z), mggun=mg_gun(x, y + 0.33, z)), belt


SIDE = "primeva"


def look(p):
    coat(p, None)
    p.put(p.kind("coil"), np.array([52, 54, 56]) / 255, 0.4, 0.35)
    p.put(p.kind("copper"), np.array([150, 88, 52]) / 255, 0.6, 0.85)
    p.put(p.named("skirt 1", "skirt 3") * 0.55, p.k["camo"])
    p.studs("wheel", 10, 0.47, 0.019)
    p.studs("wheel", 5, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    tub = p.named("tub")
    for i in np.unique(p.s.I[p.named("tile")] // 1000):
        c = p.pieces[i].v
        c = c[c @ G > (c @ G).max() - 0.002].mean(0)
        p.panel(c, G, BACK, 0.28, 0.32, 0.01, bolts=0.24, only=p.named("tile"), depth=0.03)
    p.panel(on_glacis(0, 2.6), G, BACK, 0.62, 1.5, 0.04, "tint", only=tub)
    p.hatch(on_glacis(0, 3.20), G, BACK, 0.52, 0.18, 0.08, "pale", v=True, only=tub)
    p.sign("arrow", on_glacis(0, 2.5), G, BACK, 0.34, "pale", only=tub)
    for s in (L, R):
        sh = dict(only=p.named("shoulder"))
        p.panel((0.69 * s, 1.665, -0.98), UP, AHEAD, 0.44, 0.9, 0.03, bolts=0.13, **sh)
        n = np.array([0.56, 0.40, 0]) * [s, 1, 1] / np.hypot(0.56, 0.40)
        p.panel((1.19 * s, 1.38, -0.50), n, UP, 1.5, 0.46, 0.04, bolts=0.15, depth=0.2, **sh)
        p.text("X-90", (1.19 * s, 1.38, -0.55), n, UP, 0.22, "pale", depth=0.2, **sh)
        p.sign("triangle", (1.19 * s, 1.38, 0.12), n, UP, 0.18, "pale", depth=0.2, **sh)
        p.hatch((0.72 * s, 1.36, 1.02), (0, 0.86, 0.50), BACK, 0.42, 0.14, 0.07, "ink", v=True, depth=0.2, **sh)
        for i in range(1, 4):
            a, b = (2.90, 1.65, 0.40, -0.85, -2.10)[i : i + 2]
            p.panel((1.89 * s, 0.76, (a + b) / 2 - 0.13), (s, 0, 0), UP, 0.72, 0.28, 0.03, bolts=0.14, only=p.named("skirt %d" % i), depth=0.05)
        c = dict(only=p.named("converter"))
        p.panel((1.21 * s, DECK + 0.24, -2.52), UP, AHEAD, 0.30, 0.98, 0.02, bolts=0.13, **c)
        p.grille((1.42 * s, DECK + 0.11, -2.52), (s, 0, 0), UP, 0.98, 0.15, 0.05, along="y", **c)
        for z in (0.9, -0.3, -1.4):
            p.panel((1.62 * s, 1.10, z), (0.42 * s, 0.91, 0), AHEAD, 0.26, 0.95, 0.02, bolts=0.16, only=p.named("sponson"))
        p.grille((0.30 * s, DECK + 0.10, -2.62), UP, AHEAD, 0.52, 1.14, 0.055, only=p.named("intake"))
    p.grille((0, 0.87, -3.47), BACK, UP, 1.84, 0.17, 0.05, along="y", only=p.named("rear grille"))
    # windings on capacitors and coils
    q = np.where(p.kind("coil") & p.named("capacitor"))[0]
    t = np.abs((p.P[q, 1] / 0.035) % 1 - 0.5)
    p.ht[q] += (t > 0.2) * 2.5
    p.put((t < 0.2) * 0.7, np.array([20, 20, 21]) / 255, at=q)
    # scorch at the muzzle
    z = p.P[:, 2]
    m = np.clip((z - MUZZLE + 0.7) / 0.7, 0, 1) * p.named("rail", "muzzle")
    p.put(m * 0.6, np.array([44, 42, 46]) / 255, 0.3)
    p.finish(chips=1.4)
