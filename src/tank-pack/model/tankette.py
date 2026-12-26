"""Robot tankette, our own design: no crew, a 30 mm gun and two missiles on a hull that fits a transport plane in pairs."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 0.68
DECK = 0.80
RING = (0.0, -0.12)
A, HALF = 0.80, 0.17
TRUNNION = (1.20, 0.02)
MUZZLE = 1.98
S = np.radians(22)
G = np.array([0, np.cos(S), np.sin(S)])
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
WHERE = {}


def on_glacis(x, z):
    return np.array([x, DECK - (z - 0.78) * np.tan(S), z])


def running_gear():
    o = []
    r, y = 0.19, 0.245
    zs = (0.98, 0.52, 0.06, -0.40, -0.86)
    for sd in (L, R):
        for z in zs:
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 1.38, 0.42, 0.14, A, HALF, "idler", 8)
        o += sprocket(sd, -1.30, 0.44, 0.17, A, HALF, 9)
    return o, dict(path=wrap([(1.38, 0.42, 0.18), (zs[0], y, r + 0.03), (zs[-1], y, r + 0.03), (-1.30, 0.44, 0.20)]), x=A, half=HALF)


def body():
    o = [slab([(-1.56, 0.44), (-1.32, 0.25), (1.30, 0.25), (1.66, 0.40), (1.64, 0.455), (0.78, DECK), (-1.48, DECK), (-1.58, 0.70)], -0.60, 0.60, name="tub")]
    for sd in (L, R):
        o.append(hull([(x * sd, y, z) for x, y, z in ((0.60, 0.665, 1.40), (0.98, 0.665, 1.30), (0.98, 0.69, 1.30), (0.60, 0.70, 1.0), (0.60, 0.665, -1.52), (1.0, 0.665, -1.52), (1.0, 0.72, -1.48), (0.86, DECK, -1.44), (0.60, DECK, -1.46), (1.0, 0.72, 0.78), (0.86, DECK, 0.66), (0.60, DECK, 0.76))], name="sponson"))
        for i, (a, b) in enumerate(((1.24, 0.36), (0.34, -0.54), (-0.56, -1.44))):
            P = [(b, 0.44), (a - 0.10, 0.44), (a, 0.54), (a, 0.70), (b, 0.70)]
            o.append(hull([(0.985 * sd, y, z) for z, y in P] + [(1.04 * sd, y * 0.88 + 0.07, z * 0.95 + (a + b) * 0.025) for z, y in P], name="skirt %d" % i, share="skirt%d" % sd if i else None))
        o.append(box(0.22 * sd, 0.48 * sd, 0.40, 0.45, 1.60, 1.675, cls="lamp", name="light bar"))
        o.append(box(0.50 * sd, 0.58 * sd, 0.40, 0.45, 1.60, 1.665, cls="amber", name="marker"))
        o.append(box(0.36 * sd, 0.54 * sd, 0.66, 0.72, -1.60, -1.55, cls="red", name="tail lamp"))
        # driving cameras on the corners
        o.append(box(0.62 * sd, 0.80 * sd, 0.70, 0.82, 0.98, 1.16, 0.015, name="camera", share="camera").paint("glass", lambda c, n: n[2] > 0.75))
        o.append(pipe([(0.40 * sd, 0.44, 1.62), (0.40 * sd, 0.42, 1.74), (0.52 * sd, 0.42, 1.74), (0.52 * sd, 0.44, 1.62)], 0.016, 5, cls="steel", name="eye", share="eye"))
        # rings for the parachute's slings
        o.append(pipe([(0.72 * sd, DECK - 0.01, -1.28), (0.72 * sd, DECK + 0.08, -1.26), (0.72 * sd, DECK + 0.08, -1.18), (0.72 * sd, DECK - 0.01, -1.16)], 0.014, 5, cls="steel", name="ring eye", share="ring eye"))
        o.append(turned([(DECK, 0.03), (DECK + 0.07, 0.028), (DECK + 0.09, 0.012), (DECK + 0.95, 0.004)], 5, "y", (0.80 * sd, 0, -1.36), cls=["armour", "black", "black"], share="aerial", name="aerial"))
    o.append(box(-0.46, 0.46, DECK - 0.01, DECK + 0.035, -1.42, -0.88, 0.012, cls="grille", name="intake"))
    o.append(box(-0.44, 0.44, 0.46, 0.64, -1.60, -1.55, 0.012, cls="grille", name="rear grille"))
    return o


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [turned([(DECK - 0.01, 0.44), (DECK + 0.05, 0.44)], 14, "y", (0, 0, RING[1]), cls="dark", name="ring")]
    o.append(hull(both([(0.20, 0.85, 0.42), (0.40, 0.85, 0.16), (0.44, 0.85, -0.42), (0.26, 0.85, -0.68), (0.17, 1.06, 0.30), (0.34, 1.08, 0.08), (0.38, 1.10, -0.40), (0.24, 1.10, -0.62)]), name="turret"))
    for sd in (L, R):
        o.append(slab([(-0.16, 1.05), (0.20, 1.05), (0.12, 1.33), (-0.08, 1.33)], 0.17 * sd, 0.23 * sd, name="arm"))
        o += smoke_tubes(sd, (0.36, 1.04, -0.30), 1, 2, 30, 24, 20, (0.05, 0.1))
    # mast with an all-round camera
    o += panorama(0.0, -0.46, 1.08, 1.62, 0.115)
    return o


def gun():
    y, z = TRUNNION
    o = [box(-0.12, 0.12, y - 0.10, y + 0.12, -0.42, 0.44, 0.02, name="receiver")]
    o.append(turned([(0.44, 0.075), (0.62, 0.065), (0.64, 0.036), (1.72, 0.030), (1.72, 0.052), (MUZZLE, 0.052), (MUZZLE, 0.022), (MUZZLE - 0.1, 0)], 9, at=(0, y, 0), cls=["armour", "gunmetal", "gunmetal", "gunmetal", "gunmetal", "black", "black"], name="barrel"))
    o.append(box(-0.52, -0.25, y - 0.13, y + 0.13, -0.30, 0.18, 0.02, name="ammunition box"))
    o.append(pipe([(-0.30, y + 0.12, -0.06), (-0.22, y + 0.17, -0.06), (-0.10, y + 0.11, -0.06)], 0.035, 5, cls="gunmetal", name="feed"))
    # two missiles in their tubes on the right
    for j in range(2):
        c = (0.36, y - 0.08 + 0.17 * j, 0)
        o.append(turned([(-0.50, 0.0), (-0.50, 0.078), (0.58, 0.078), (0.58, 0.064), (0.55, 0)], 9, at=c, cls=["dark", "armour", "armour", "dark"], share="missile tube", name="missile tube"))
    o.append(box(0.22, 0.30, y - 0.14, y + 0.15, -0.20, 0.26, 0.01, name="bracket"))
    o.append(box(-0.075, 0.075, y + 0.115, y + 0.24, 0.10, 0.40, 0.012, name="camera housing").paint("glass", lambda c, n: n[2] > 0.75))
    return o


def parts():
    gear, belt = running_gear()
    return dict(chassis=body() + gear, turret=turret(), gun=gun()), belt


SIDE = "boscali"


def look(p):
    coat(p, dict(cell=0.05, much=0.21, size=0.35) if p.scheme == "boscali" else None)
    p.studs("wheel", 6, 0.47, 0.014)
    p.studs("hub", 6, 0.75, 0.01)
    tub = p.named("tub")
    p.panel(on_glacis(0, 1.18), G, BACK, 0.94, 0.46, 0.03, bolts=0.11, only=tub)
    p.hatch(on_glacis(0, 1.42), G, BACK, 0.62, 0.10, 0.05, "pale", v=True, only=tub)
    for s in (L, R):
        for i, z in enumerate((0.80, -0.10, -1.0)):
            p.panel((1.04 * s, 0.575, z), (s, 0, 0), UP, 0.62, 0.14, 0.02, bolts=0.11, only=p.named("skirt %d" % i), depth=0.03)
        p.panel((0.73 * s, DECK, -0.40), UP, AHEAD, 0.20, 1.3, 0.02, bolts=0.13, only=p.named("sponson"))
        p.grille((0.23 * s, DECK + 0.035, -1.15), UP, AHEAD, 0.38, 0.44, 0.04, only=p.named("intake"))
        p.text("R4", (0.41 * s, 0.975, -0.13), (0.97 * s, 0.25, 0), UP, 0.13, "ink", only=p.named("turret"))
        p.panel((0.41 * s, 0.975, -0.13), (0.97 * s, 0.25, 0), UP, 0.40, 0.17, 0.02, bolts=0.09, only=p.named("turret"))
    p.grille((0, 0.55, -1.60), BACK, UP, 0.8, 0.14, 0.035, along="y", only=p.named("rear grille"))
    q = np.where(p.named("missile tube"))[0]
    for at in (-0.30, 0.35):
        p.put(np.clip(1 - np.abs(p.P[q, 2] - at) / 0.022, 0, 1) > 0, np.array([170, 130, 40]) / 255, at=q)
    turret_shade(p, RING, DECK, 0.40, 0.65)
    p.finish(low=0.25, high=0.80)

