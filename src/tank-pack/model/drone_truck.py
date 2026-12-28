"""Drone truck, our own design: six axles, an armoured cab and one long box that rises, opens and lets a drone go over the cab.

The box is drawn flat and shut. Its doors, its rams and the tray with the drone's rail are parts of their own."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 1.25
TYRE = 0.66
FRONT, REAR = (6.10, 4.60), (-1.55, -3.05, -4.55, -6.05)
W, T = 1.70, 0.09  # half the box's width, its walls
Y0, Y1 = 1.60, 4.02
Z0, Z1 = -7.25, 2.95
C = 0.34
HINGE = (1.52, -7.00)
RAM = ((1.30, -5.20), (1.62, -2.10))  # its foot on the frame, its eye under the box
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
RIBS = np.linspace(Z0 + 0.10, Z1 - 0.10, 6)
# where its parts turn, over the ground: the box and the doors it carries on one hinge, the rams at their foot
TURNS = dict(gun=(0, *HINGE), door_left=(-1.715, Y0, 3.0), door_right=(1.715, Y0, 3.0), ram=(0, *RAM[0]), rod=(0, *RAM[0]), **{f"axle{i + 1}": (0, TYRE, z) for i, z in enumerate(FRONT + REAR)})
SHOTS = [(0, Y0 + 1.1 - HINGE[0], Z1 + 0.5 - HINGE[1])]  # the drone's middle as it leaves the box
FAR = dict(chassis=600, gun=160, door_left=16, door_right=16, **{f"axle{i + 1}": 48 for i in range(6)})
SOLID = ("chassis", "gun")
DOORS = ("door_left", "door_right")
# the cab's front: chin, foot of the window, top of the window
CHIN, SILL, BROW = (1.02, 7.42), (1.98, 7.30), (2.72, 6.62)


def both(pts):
    return [(x * s, y, z) for s in (L, R) for x, y, z in pts]


def across(a, b, x0, x1, i=0.0, out=0.0, thick=0.02):
    """a pane between two heights of a slanted front; i: how far in from its edges"""
    a, b = np.array([0, *a]), np.array([0, *b])
    d = (b - a) / np.linalg.norm(b - a)
    n = np.array([0, -d[2], d[1]]) if d[1] > 0 else np.array([0, d[2], -d[1]])
    n = n if n[2] > 0 else -n
    p, q = a + d * i, b - d * i
    return [(x, *(c + n * t)[1:]) for x in (x0 + i, x1 - i) for c in (p, q) for t in (out - 0.03, out + thick)]


def cab():
    k = dict(name="cab")
    o = [hull(both([(1.30, *CHIN), (1.62, 1.02, 6.98), (1.40, *SILL), (1.68, 1.98, 6.90), (1.18, *BROW), (1.36, 2.72, 6.36), (1.02, 2.98, 6.05), (1.10, 3.02, 4.10), (1.40, 2.74, 3.86), (1.68, 1.98, 3.80), (1.62, 1.02, 3.80), (1.10, 2.90, 3.80)]), **k)]
    # chin and bumper
    o.append(hull(both([(1.36, 0.72, 7.50), (1.36, 1.06, 7.56), (1.66, 0.72, 7.05), (1.66, 1.06, 7.08), (1.20, 0.58, 7.28), (1.30, 0.62, 6.95), (1.66, 1.06, 6.92), (1.66, 0.80, 6.92)]), name="bumper"))
    o.append(box(-0.70, 0.70, 0.76, 0.92, 7.40, 7.545, 0.0, cls="black", name="intake slot"))
    o.append(box(-0.34, 0.34, 0.64, 0.78, 7.38, 7.52, 0.02, name="plate"))
    for s in (L, R):
        # windscreen: two thick panes in frames, each under its brow
        o.append(hull(across(SILL, BROW, 0.07 * s if s > 0 else -1.24, 1.24 if s > 0 else -0.07, 0.0, 0.035, 0.03), name="frame", share="frame%d" % s))
        o.append(hull(across(SILL, BROW, 0.07 if s > 0 else -1.24, 1.24 if s > 0 else -0.07, 0.085, 0.055, 0.022), cls="pane", name="windscreen", share="screen%d" % s))
        o.append(hull([(x * s, y, z) for x in (0.05, 1.26) for y, z in ((2.71, 6.60), (2.80, 6.66), (2.74, 6.88), (2.70, 6.88), (2.84, 6.44))], name="brow", share="brow"))
        # doors stand a little proud of the slanted flank, with a window each
        A, B = np.array([1.68, 1.98]), np.array([1.38, 2.73])
        d = (B - A) / np.linalg.norm(B - A)
        n = np.array([d[1], -d[0]])
        for i, (a, b) in enumerate(((6.42, 5.42), (5.30, 4.30))):
            o.append(hull([((1.63 + t) * s, y, z) for t in (0.0, 0.075) for y, z in ((1.16, a), (1.16, b), (1.97, a), (1.97, b))], name="door %d" % i, share="door%d%d" % (i, s)))
            up = lambda u, t: (A + d * u + n * t)
            top = 0.70
            o.append(hull([(p[0] * s, p[1], z) for u, za, zb in ((0.03, a, b), (top, a - 0.16, b + (0.0 if i == 0 else 0.10))) for t in (-0.02, 0.045) for p in (up(u, t),) for z in (za, zb)], name="upper door %d" % i, share="updoor%d%d" % (i, s)))
            o.append(hull([(p[0] * s, p[1], z) for u, za, zb in ((0.17, a - 0.15, b + 0.13), (0.58, a - 0.25, b + (0.13 if i == 0 else 0.20))) for t in (0.0, 0.062) for p in (up(u, t),) for z in (za, zb)], cls="pane", name="side window", share="side%d%d" % (i, s)))
            o.append(pipe([(1.70 * s, 1.72, b + 0.12), (1.745 * s, 1.72, b + 0.12), (1.745 * s, 1.72, b + 0.32), (1.70 * s, 1.72, b + 0.32)], 0.014, 5, cls="steel", name="handle", share="handle"))
            o.append(pipe([(1.70 * s, 1.30, a + 0.055), (1.76 * s, 1.30, a + 0.055), (1.76 * s, 2.0, a + 0.055), (1.70 * s, 2.0, a + 0.055)], 0.014, 5, cls="steel", name="grab", share="grab"))
        # lamps and corner markers
        for j in range(2):
            o.append(box((0.86 + 0.24 * j) * s, (1.05 + 0.24 * j) * s, 1.10, 1.24, 7.30, 7.445 - 0.03 * j, 0.015, cls="lamp", name="headlamp", share="headlamp%d" % s))
        o.append(box(1.42 * s, 1.58 * s, 1.10, 1.24, 7.10, 7.27, 0.012, cls="amber", name="marker", share="marker"))
        o.append(box(0.80 * s, 1.36 * s, 1.27, 1.33, 7.30, 7.47, 0.01, name="lamp brow", share="lamp brow"))
        o += tow_eye(0.95 * s, 0.70, 7.40, 1)
        # mirrors on two arms
        o.append(box(1.80 * s, 1.98 * s, 2.02, 2.52, 6.86, 6.96, 0.02, cls="black", name="mirror", share="mirror").paint("glass", lambda c, m: m[2] < -0.8))
        for y in (2.10, 2.44):
            o.append(pipe([(1.45 * s, y, 6.70), (1.82 * s, y, 6.90)], 0.016, 5, cls="black", name="mirror arm", share="mirror arm"))
        # arches over the front wheels, steps between
        for z in FRONT:
            o.append(hull([(x * s, y, z + q) for x in (1.02, 1.67) for y, q in ((1.34, 0.72), (1.34, -0.72), (1.46, 0.48), (1.46, -0.48))], cls="dark", name="arch", share="arch"))
        o.append(box(1.10 * s, 1.64 * s, 0.62, 0.68, 3.62, 3.84, 0.0, cls="steel", name="step", share="step"))
        o.append(box(1.10 * s, 1.64 * s, 0.92, 0.98, 3.62, 3.84, 0.0, cls="steel", name="step", share="step"))
        # behind the cab: tall air filters
        o.append(turned([(1.75, 0.17), (2.62, 0.17), (2.64, 0.21), (2.86, 0.21), (2.90, 0.14), (2.90, 0)], 14, "y", (1.32 * s, 0, 3.58), cls=["armour", "armour", "grille", "armour", "armour"], name="filter", share="filter"))
        o.append(aerial(0.98 * s, 2.90, 3.98, 1.9))
        o += hatch(0.52 * s, 5.05, 3.0, 0.31, 14)[:1]
    # roof: cooling unit, a row of marker lamps, the camera ball that watches the launch
    o.append(box(-0.44, 0.44, 2.96, 3.16, 4.05, 4.62, 0.04, name="roof cooler"))
    for x in (-0.9, -0.3, 0.3, 0.9):
        o.append(box(x - 0.07, x + 0.07, 2.96, 3.03, 6.02, 6.10, 0.0, cls="amber", name="roof lamp", share="roof lamp"))
    o.append(turned([(2.98, 0.16), (3.07, 0.15), (3.08, 0.09), (3.15, 0.09)], 12, "y", (0, 0, 5.75), cls=["armour", "armour", "steel"], name="ball foot"))
    b = np.linspace(-65, 90, 7)
    o.append(turned([(3.28 + np.sin(np.radians(t)) * 0.17, max(np.cos(np.radians(t)) * 0.17, 0)) for t in b], 14, "y", (0, 0, 5.75), name="ball", smooth=50))
    o.append(box(-0.085, 0.085, 3.22, 3.36, 5.86, 5.935, 0.012, name="eye box").paint("glass", lambda c, m: m[2] > 0.8))
    return o


def frame():
    o = []
    for s in (L, R):
        o.append(slab([(-7.35, 1.02), (3.80, 1.02), (3.80, 1.36), (-7.35, 1.36)], 0.42 * s, 0.60 * s, cls="dark", name="beam", dens=0.6))
        for z in FRONT + REAR:
            o.append(pipe([(1.02 * s, TYRE, z), (0.30 * s, TYRE + 0.05, z)], 0.10, 6, cls="dark", name="axle", share="axle"))
        # one long guard over the rear wheels, its ends bent down
        zs = [(-6.98, 1.02), (-6.86, 1.36), (-0.70, 1.36), (-0.56, 1.02)]
        o.append(slab(zs + [(z + (0.05 if i < 2 else -0.05), y + (0.0 if i in (0, 3) else -0.05)) for i, (z, y) in list(enumerate(zs))[::-1]], 1.00 * s, 1.68 * s, name="guard"))
        for i, z in enumerate((-2.30, -3.80, -5.30)):
            o.append(hull([(x * s, y, z + q) for x in (1.52, 1.62) for y, q in ((1.33, 0.30), (1.33, -0.30), (1.04, 0.07), (1.04, -0.07))], name="guard web", share="guard web"))
        o.append(slab([(-7.02, 1.04), (-7.06, 1.04), (-7.10, 0.42), (-7.06, 0.42)], 1.04 * s, 1.60 * s, cls="rubber", name="flap", share="flap"))
        # between the axles: a power unit on one side, tanks and lockers on the other
        if s < 0:
            o.append(box(0.66 * s, 1.64 * s, 0.62, 1.50, 1.62, 3.30, 0.05, name="generator"))
            o.append(box(0.66 * s, 1.64 * s, 0.66, 1.50, 0.42, 1.52, 0.05, name="pump box"))
        else:
            o.append(turned([(0.98, 0.0), (1.0, 0.34), (1.06, 0.40), (3.20, 0.40), (3.26, 0.34), (3.28, 0)], 16, at=(1.20 * s, 1.02, 0), name="tank"))
            for z in (1.45, 2.80):
                o.append(turned([(z - 0.04, 0.412), (z + 0.04, 0.412)], 16, at=(1.20 * s, 1.02, 0), cls="steel", name="tank strap", share="tank strap"))
            o.append(box(0.66 * s, 1.64 * s, 0.66, 1.50, 0.02, 0.86, 0.05, name="locker"))
        # feet that carry the weight when it launches
        for z in (-0.18, -7.22) if s > 0 else (0.16, -7.22):
            o.append(box(1.12 * s, 1.42 * s, 0.72, 1.55, z - 0.15, z + 0.15, 0.03, name="jack", share="jack"))
            o.append(turned([(0.34, 0.27), (0.40, 0.27), (0.42, 0.09), (0.80, 0.09)], 10, "y", (1.27 * s, 0, z), cls=["steel", "steel", "steel"], name="foot", share="foot"))
        o += tail_lamps(s, 1.30, 1.18, -7.40)
        o += tow_eye(0.50 * s, 1.08, -7.40, -1)
        # the hinge
        o.append(slab([(-7.42, 1.30), (-6.62, 1.30), (HINGE[1] + 0.13, 1.64), (HINGE[1] - 0.13, 1.64)], 0.66 * s, 0.78 * s, cls="steel", name="hinge lug", share="lug"))
        # and where the rams stand
        o.append(slab([(RAM[0][1] - 0.22, 1.10), (RAM[0][1] + 0.22, 1.10), (RAM[0][1] + 0.08, 1.38), (RAM[0][1] - 0.08, 1.38)], 0.30 * s, 0.36 * s, cls="steel", name="ram lug", share="ram lug"))
    for z in (-6.6, -4.4, -2.0, 0.5, 2.6):
        o.append(box(-0.44, 0.44, 1.08, 1.30, z - 0.08, z + 0.08, cls="dark", name="cross beam", share="cross beam"))
    o.append(box(-1.52, 1.52, 1.02, 1.34, -7.42, -7.28, 0.02, name="rear beam"))
    # behind the cab: spare wheel lying on a tray
    o.append(turned([(1.52, 0.40), (1.52, 0.58), (1.58, 0.645), (1.68, 0.655), (1.78, 0.645), (1.84, 0.58), (1.83, 0.40), (1.75, 0.36), (1.74, 0.0)], 18, "y", (0, 0, 3.38), cls=["rubber"] * 6 + ["wheel"] * 2, name="spare", smooth=38))
    o.append(turned([(-0.78, 0.07), (0.78, 0.07)], 10, "x", (0, *HINGE), cls="steel", name="hinge bar"))
    return o


def chest():
    """the box: outer shell, inner lining, roof with its walk, ribs"""
    o = []
    i, c = W - T, C - 0.03
    k = dict(name="lining", cls="inside", dens=0.45)
    out = [(-W, Y0), (W, Y0), (W, Y1 - C), (W - C, Y1), (-W + C, Y1), (-W, Y1 - C)]
    inn = [(-i, Y0 + T), (i, Y0 + T), (i, Y1 - c), (i - c + T, Y1 - T), (-i + c - T, Y1 - T), (-i, Y1 - c)]
    for j in range(6):
        a, b, p, q = out[j], out[(j + 1) % 6], inn[j], inn[(j + 1) % 6]
        s = Piece([(*v, z) for z in (Z0, Z1) for v in (a, b, q, p)], [[0, 1, 2, 3], [4, 5, 6, 7][::-1], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], name=("floor", "wall right", "slant right", "roof", "slant left", "wall left")[j])
        m = (np.array(p) + q) / 2
        s.paint("inside", lambda x, n, m=m: np.hypot(*(x[:2] - m)) < 0.012 and abs(n[2]) < 0.5)
        o.append(s)
    o.append(hull([(x, y, z) for x, y in out for z in (Z0 - 0.06, Z0 + 0.0)], name="back"))
    for n, z in enumerate(RIBS):
        for s in (L, R):
            o.append(box((W - 0.02) * s, (W + 0.05) * s, Y0 + 0.02, Y1 - C, z - 0.07, z + 0.07, 0.015, name="rib", share="rib%d" % s))
            o.append(hull([(x * s, y, z + q) for x, y in ((W + 0.05, Y1 - C - 0.01), (W - 0.03, Y1 - C - 0.01), (W - C + 0.02, Y1 + 0.05), (W - C - 0.05, Y1 - 0.02)) for q in (-0.07, 0.07)], name="rib top", share="rib top%d" % s))
        o.append(box(-W + C - 0.02, W - C + 0.02, Y1 - 0.01, Y1 + 0.05, z - 0.07, z + 0.07, 0.012, name="rib roof", share="rib roof"))
        if 0 < n < 5:
            for s in (L, R):  # lamps inside
                o.append(box((i - 0.05) * s, (i + 0.01) * s, 3.36, 3.44, z - 0.32, z + 0.32, cls="red", name="inside lamp", share="inside lamp%d" % s))
                o.append(box((i - 0.06) * s, (i + 0.01) * s, Y0 + T, Y1 - c, z - 0.04, z + 0.04, cls="dark", name="inside rib", share="inside rib%d" % s))
    for s in (L, R):
        o.append(slab([(Z0 + 0.1, Y0 - 0.12), (Z1 - 0.5, Y0 - 0.12), (Z1 - 0.2, Y0 + 0.01), (Z0 + 0.1, Y0 + 0.01)], 0.60 * s, 0.78 * s, cls="steel", name="skid", dens=0.6))
        o.append(box((W - 0.02) * s, (W + 0.045) * s, Y0 + 0.01, Y0 + 0.17, Z0 + 0.10, Z1 - 0.10, 0.014, name="lower rail"))
        # rails that the drone's sled runs on
        o.append(box(0.40 * s, 0.50 * s, Y0 + T, Y0 + T + 0.16, Z0 + 0.3, Z1 - 0.06, cls="steel", name="track rail", dens=0.5))
        # a foot-walk along the roof with a handrail
        o.append(pipe([(1.18 * s, Y1 + 0.24, Z0 + 0.5), (1.18 * s, Y1 + 0.24, Z1 - 0.6)], 0.022, 5, name="hand rail", cls="steel", share="hand rail"))
        for z in np.linspace(Z0 + 0.52, Z1 - 0.62, 5):
            o.append(pipe([(1.18 * s, Y1 - 0.01, z), (1.18 * s, Y1 + 0.23, z)], 0.02, 5, name="rail post", cls="steel", share="rail post"))
        # frame of the mouth, with its latches
        o.append(box((W - 0.02) * s, (W + 0.07) * s, Y0, Y1 - C, Z1 - 0.10, Z1 + 0.01, 0.0, name="mouth"))
        o.append(box(0.26 * s, 0.34 * s, Y0 - 0.02 - 0.14, Y0 + 0.02, RAM[1][1] - 0.16, RAM[1][1] + 0.16, cls="steel", name="ram eye", share="ram eye"))
    # vents for the booster's blast on the roof's rear, a cooling unit on the back
    for s in (L, R):
        o.append(box(0.12 * s, 1.06 * s, Y1 + 0.0, Y1 + 0.10, RIBS[0] + 0.30, RIBS[1] - 0.35, 0.03, cls="grille", name="blast vent", share="blast vent"))
    o.append(box(-1.10, 1.10, 1.95, 3.35, Z0 - 0.30, Z0 - 0.04, 0.05, name="rear unit"))
    for s in (L, R):
        o.append(turned([(Z0 - 0.28, 0.40), (Z0 - 0.335, 0.40), (Z0 - 0.335, 0.36), (Z0 - 0.308, 0.35), (Z0 - 0.308, 0)], 18, at=(0.54 * s, 2.78, 0), cls=["armour", "armour", "black", "grille"], name="fan", share="fan"))
    return o


def door(s):
    """one leaf of the mouth; it swings about its outer edge"""
    out = [(0.012, Y0 + 0.02), (W - 0.02, Y0 + 0.02), (W - 0.02, Y1 - C - 0.01), (W - C - 0.01, Y1 - 0.02), (0.012, Y1 - 0.02)]
    a = Z1 + 0.015
    o = [hull([(x * s, y, z) for x, y in out for z in (a, a + 0.09)], name="door leaf")]
    for y in (1.92, 2.70, 3.42):
        o.append(box(0.06 * s, (W - 0.06) * s, y - 0.06, y + 0.06, a + 0.08, a + 0.15, 0.015, name="door bar", share="door bar"))
        o.append(turned([(y - 0.10, 0.045), (y + 0.10, 0.045)], 8, "y", ((W + 0.015) * s, 0, a + 0.06), cls="steel", name="hinge", share="hinge"))
    o.append(box(0.02 * s, 0.13 * s, Y0 + 0.10, Y1 - 0.12, a + 0.08, a + 0.12, 0.0, name="edge"))
    return o


def rams():
    """the two cylinders, from the frame to the box; the rods are the same line's other half"""
    (y0, z0), (y1, z1) = RAM
    d = np.array([0, y1 - 0.14 - y0, z1 - z0])
    n = np.linalg.norm(d)
    T_ = rot("x", -np.degrees(np.arctan2(d[1], d[2])))
    cylinders, rods = [], []
    for s in (L, R):
        at = (0.33 * s, y0, z0)
        cylinders.append(turned([(-0.08, 0.05), (-0.08, 0.085), (n * 0.56, 0.085), (n * 0.56, 0.055)], 12, cls=["steel", "armour", "steel"], name="ram", share="ram").moved(at, T_))
        rods.append(turned([(n * 0.5, 0.05), (n, 0.05)], 10, cls="steel", name="rod", share="rod").moved(at, T_))
    return cylinders, rods


def axles():
    """the wheels, two and two, because the game rolls them"""
    return {f"axle{i + 1}": [p for s in (L, R) for p in truck_wheel(s, z, TYRE, TYRE, 1.02, 1.56)] for i, z in enumerate(FRONT + REAR)}


def parts():
    cylinders, rods = rams()
    return dict(chassis=cab() + frame(), gun=chest(), door_left=door(L), door_right=door(R), ram=cylinders, rod=rods, **axles()), None


SIDE = "primeva"


def look(p):
    coat(p, dict(cell=0.11, much=0.20, size=0.85))
    k = p.kind("inside")
    p.put(k, np.array([164, 166, 158]) / 255, 0.3, 0)
    # The room would be black if it only had the daylight from its mouth. The game's own hangars are lighter than that, too.
    room = k | p.named("inside rib", "inside lamp", "track rail")
    p.ao = np.where(room, 0.5 + 0.5 * p.ao, p.ao)
    p.put(p.named("inside lamp"), np.array([196, 42, 30]) / 255, 0.6)
    p.c *= (1 - k * 0.25 * p.noise(0.5, 61))[:, None]
    p.painted = np.maximum(p.painted, k * 0.6)
    p.studs("tyre", 10, 0.49, 0.017)
    tread(p, 24)
    yellow = np.array([206, 150, 32]) / 255
    # the cab
    c = dict(only=p.named("cab"), depth=0.03)
    p.grille((0, 1.56, 7.36), AHEAD, UP, 1.3, 0.50, 0.07, **c)
    for s in (L, R):
        p.panel((0.98 * s, 1.62, 7.35), AHEAD, UP, 0.42, 0.42, 0.04, bolts=0.13, **c)
        for i in range(2):
            z = (5.92, 4.80)[i]
            o = dict(only=p.named("door %d" % i), depth=0.03)
            p.panel((1.705 * s, 1.57, z), (s, 0, 0), UP, 0.86, 0.68, 0.05, bolts=0.15, **o)
        p.sign("chevron", (1.705 * s, 1.57, 4.80), (s, 0, 0), UP, 0.34, "ink", only=p.named("door 1"), depth=0.03)
        p.text("07", (1.705 * s, 1.57, 5.92), (s, 0, 0), UP, 0.26, "ink", only=p.named("door 0"), depth=0.03)
        p.hatch((1.45 * s, 0.90, 7.32), (0.72 * s, 0, 0.69), UP, 0.36, 0.26, 0.13, yellow, only=p.named("bumper"), depth=0.08)
        p.panel((0.52 * s, 3.0, 5.05), UP, AHEAD, 0.86, 1.0, 0.05, bolts=0.16, **c)
    p.seam((0, 3.0, 5.72), UP, AHEAD, 2.0, 0.14, **c)
    p.panel((0, 2.9, 6.30), (0, 0.8, 0.55), BACK, 1.7, 0.40, 0.04, bolts=0.16, only=p.named("cab"), depth=0.12)
    p.grille((0, 3.16, 4.34), UP, AHEAD, 0.68, 0.40, 0.05, only=p.named("roof cooler"), depth=0.03)
    # the frame
    for n, z, w in (("generator", 2.46, 1.44), ("pump box", 0.97, 0.90)):
        p.panel((-1.64, 1.06, z), (-1, 0, 0), UP, w, 0.66, 0.04, bolts=0.15, only=p.named(n), depth=0.03)
    p.grille((-1.64, 1.10, 2.70), (-1, 0, 0), UP, 0.8, 0.44, 0.05, only=p.named("generator"), depth=0.03)
    p.sign("triangle", (-1.64, 1.06, 2.02), (-1, 0, 0), UP, 0.26, yellow, only=p.named("generator"), depth=0.03)
    p.panel((1.64, 1.08, 0.44), (1, 0, 0), UP, 0.66, 0.62, 0.04, bolts=0.14, only=p.named("locker"), depth=0.03)
    # the box
    z = RIBS
    for s, w, g in ((L, "wall left", "slant left"), (R, "wall right", "slant right")):
        o = dict(only=p.named(w), depth=0.03)
        for i in range(5):
            m, wide = (z[i] + z[i + 1]) / 2, z[1] - z[0]
            p.panel((W * s, 2.58, m), (s, 0, 0), UP, wide - 0.34, 1.62, 0.10, bolts=0.21, **o)
            p.panel(((W - C / 2) * s, Y1 - C / 2, m), (0.707 * s, 0.707, 0), AHEAD, 0.32, wide - 0.34, 0.03, bolts=0.21, only=p.named(g), depth=0.03)
            for q in (-0.5, 0.5):
                p.panel((W * s, 1.99, m + q), (s, 0, 0), UP, 0.30, 0.20, 0.03, "sunk", **o)
        a, b, e = ((z[i] + z[i + 1]) / 2 for i in (4, 3, 0))
        p.hatch((W * s, 2.22, a), (s, 0, 0), UP, 1.4, 0.18, 0.12, yellow, **o)
        p.sign("triangle", (W * s, 2.86, a), (s, 0, 0), UP, 0.52, yellow, **o)
        p.text("07", (W * s, 2.78, e), (s, 0, 0), UP, 0.62, "ink", **o)
        p.grille((W * s, 2.72, b), (s, 0, 0), UP, 0.9, 0.5, 0.07, **o)
        d = dict(only=p.named("door leaf"), depth=0.03)
        for y, h in ((2.31, 0.50), (3.06, 0.44)):
            p.panel((0.88 * s, y, Z1 + 0.105), AHEAD, UP, 1.34, h, 0.05, bolts=0.17, **d)
        p.hatch((0.88 * s, 1.75, Z1 + 0.105), AHEAD, UP, 1.40, 0.16, 0.12, yellow, **d)
        q = np.where(p.named("edge") & (p.N[:, 2] > 0.8))[0]
        t = (p.P[q, 1] / 0.22 + np.abs(p.P[q, 0]) / 0.22) % 1
        p.put((t < 0.5) * 0.8, yellow, at=q)
        p.put((t >= 0.5) * 0.8, p.k["ink"], at=q)
        p.panel((0.54 * s, 2.12, Z0 - 0.30), BACK, UP, 0.9, 0.24, 0.03, bolts=0.12, only=p.named("rear unit"), depth=0.03)
    t = dict(only=p.named("roof"), depth=0.03)
    for i in range(5):
        for x in (-0.64, 0.64):
            p.panel((x, Y1, (z[i] + z[i + 1]) / 2), UP, AHEAD, 1.0, z[1] - z[0] - 0.34, 0.05, bolts=0.2, **t)
    for x in (-0.66, 0.66):
        p.sign("cross", (x, Y1, (z[2] + z[3]) / 2), UP, AHEAD, 0.5, "ink", **t)
    v = dict(only=p.named("blast vent"), depth=0.03)
    for s in (L, R):
        p.grille((0.59 * s, Y1 + 0.10, (RIBS[0] + RIBS[1]) / 2 - 0.02), UP, AHEAD, 0.8, 1.2, 0.08, **v)
    fans(p, 0, 1)
    p.finish(low=0.2, high=1.5, chips=1.6, dust=0.95)
