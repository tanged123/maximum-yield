"""T-72B3: the old cast turret with explosive tiles in front, drums and a log at the back."""

from t72 import *

TRUNNION = (1.70, 1.05)
ROOF = 2.06
WHERE = dict(mg=(0.50, 2.26, -0.30))
BLOCKS = (2.62, 1.86, 1.10)


def tiles(sd):
    """clam-shell tiles round the front of the turret, a gap for the sight on the left"""
    o = []
    for i, (a, w) in enumerate(((25, 0.25), (47, 0.27), (69, 0.27))):
        P = [(x, y, z) for x in (-w, w) for y, z in ((1.58, 1.66), (1.62, 1.68), (2.00, 1.20), (1.90, 1.02), (1.46, 1.44), (1.46, 1.20))]
        o.append(hull(P, name="shell %d" % i).moved((0, 0, RING[1]), rot("y", a * sd)))
    return o


def turret():
    n = 16
    P = []
    for y, rx, rz in ((1.34, 1.12, 1.16), (1.52, 1.26, 1.30), (1.72, 1.20, 1.24), (1.92, 0.98, 1.02), (ROOF, 0.66, 0.68)):
        for i in range(n):
            t = (i + 0.5) / n * 2 * np.pi
            P.append((np.sin(t) * rx, y, np.cos(t) * rz + RING[1] - 0.06))
    o = [hull(P, name="turret", smooth=33)]
    for sd in (L, R):
        o += tiles(sd)
        for i, (a, x0, x1, z) in enumerate(((102, -0.36, 0.36, 1.38), (138, -0.42, 0.42, 1.40))):
            o.append(box(x0, x1, 1.52, 1.90, z - 0.26, z + 0.14, 0.03, name="bin %d" % i).moved((0, 0, RING[1]), rot("y", a * sd)))
        o += smoke_tubes(sd, (1.22, 1.93, 0.30), 1, 4, 24, 5, 24, (0.085, 0.1))
        o.append(box(1.12 * sd, 1.52 * sd, 1.86, 1.95, 0.02, 0.32, name="tube rack"))
        o.append(lifting_eye(0.62 * sd, 1.96, 0.45))
    o.append(turned([(-0.62, 0), (-0.62, 0.115), (0.62, 0.115), (0.62, 0)], 10, "x", (0, 1.72, -1.52), name="snorkel"))
    for x in (-0.4, 0.4):
        o.append(box(x - 0.025, x + 0.025, 1.58, 1.86, -1.655, -1.20, cls="steel", name="strap", share="snorkel strap"))
    o += sight_box(-0.80, -0.42, 1.88, 2.30, 0.10, 0.66)
    o += cupola(0.50, -0.30, ROOF, 0.38)
    o += hatch(-0.46, -0.32, ROOF, 0.30)
    o.append(turned([(1.98, 0.035), (2.38, 0.026), (2.38, 0.045), (2.50, 0.045), (2.52, 0)], 6, "y", (0.0, 0, -0.62), name="wind mast"))
    o.append(aerial(-0.72, 1.88, -0.72, 1.7))
    o.append(turned([(1.30, 1.05), (1.36, 1.05)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def gun():
    y, z = TRUNNION
    o = [hull([(x * s, a, b) for s in (L, R) for x, a, b in ((0.27, 1.44, 0.90), (0.27, 1.48, 1.36), (0.19, 1.56, 1.62), (0.19, 1.84, 1.60), (0.27, 1.93, 1.30), (0.27, 1.95, 0.90))], cls="canvas", name="mantlet")]
    o.append(turned([(1.58, 0.18), (1.80, 0.16), (1.84, 0.13)], 12, at=(0, y, 0), name="collar"))
    return o


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body("kontakt", drums=True) + skirts(BLOCKS) + gear, turret=turret(), gun=gun(), barrel=barrel(TRUNNION[0], 1.70, 6.05), mg=mg_mount(x, y, z), mggun=mg_gun(x, y + 0.33, z)), belt


# ---- paint ----

SIDE = "primeva"


def look(p):
    # an older coat: broad brushed patches of dark grey over the green
    coat(p, dict(cell=0.004, much=0.33, size=1.1))
    look_hull(p, BLOCKS)
    for s in (L, R):
        for i, a in enumerate((25, 47, 69)):
            w = rot("y", a * s)
            n = w @ np.array([0, 0.48, 0.38]) / np.hypot(0.48, 0.38)
            c = w @ np.array([0, 1.81, 1.44]) + [0, 0, RING[1]]
            o = dict(only=p.named("shell %d" % i), depth=0.05)
            for k in (-0.125, 0.125):
                p.panel(c + w @ np.array([k, 0, 0]), n, UP, 0.21, 0.44, 0.015, bolts=0.12, **o)
        for i, a in enumerate((102, 138)):
            w = rot("y", a * s)
            o = dict(only=p.named("bin %d" % i), depth=0.05)
            c = w @ np.array([0, 1.71, (1.38, 1.40)[i] + 0.14]) + [0, 0, RING[1]]
            p.panel(c, w @ np.array([0, 0, 1.0]), UP, 0.58, 0.28, 0.02, bolts=0.13, **o)
            if i:
                p.text("072", c, w @ np.array([0, 0, 1.0]), UP, 0.17, "pale", **o)
    p.seam((0, 2.06, -0.62), UP, AHEAD, 0.9, 0.13, only=p.named("turret"))
    look_barrel(p, TRUNNION[0], (2.2, 2.65, 3.14, 3.77, 4.4, 5.1))
    p.finish(chips=1.6, dust=1.15)
