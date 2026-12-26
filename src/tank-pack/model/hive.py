"""Drone tank, our own design: two honeycomb launchers of seven cells beside a sensor mast."""

from vanguard import *

HINGE = (2.12, -0.75)  # y, z about which the launchers tilt
REST = 24  # degrees up at rest
CELL = 0.245  # half the width of a cell over its flats
POD = 1.06  # sideways place of a launcher's middle
F, B = 0.66, -0.74  # front and back of a launcher, from the hinge
HEX = [(0.0, 0.0)] + [(2 * CELL * np.cos(np.radians(a)), 2 * CELL * np.sin(np.radians(a))) for a in range(30, 390, 60)]
WHERE = {}


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [hull(both([(0.40, 1.44, 0.72), (0.95, 1.44, 0.20), (1.05, 1.46, -1.30), (0.62, 1.46, -1.85), (0.34, 1.72, 0.50), (0.56, 1.80, 0.05), (0.56, 1.80, -1.30), (0.45, 1.80, -1.70)]), name="turret")]
    # the spine that carries the launchers, and the mast on it
    o.append(hull(both([(0.27, 1.70, 0.28), (0.27, 1.70, -1.56), (0.24, 2.36, -0.18), (0.24, 2.42, -0.40), (0.24, 2.42, -1.16), (0.24, 2.30, -1.44)]), name="spine"))
    for sd in (L, R):
        o.append(turned([(0.22 * sd, 0.21), (0.30 * sd, 0.21), (0.33 * sd, 0.15), (0.40 * sd, 0.15)], 10, "x", (0, *HINGE), cls=["armour", "armour", "steel"], name="hub cap", share="hub cap"))
        # flat radar faces at the foot
        w = rot("y", 38 * sd) @ rot("x", -24)
        at = np.array([0.72 * sd, 1.62, 0.44])
        o.append(box(-0.25, 0.25, -0.15, 0.15, -0.10, 0.06, 0.02, name="sensor bed").moved(at, w))
        o.append(box(-0.20, 0.20, -0.105, 0.105, 0.05, 0.075, cls="panel", name="sensor", share="sensor").moved(at, w))
        o.append(aerial(0.30 * sd, 1.78, -1.62, 1.9))
    o += panorama(0.0, -0.44, 2.40, 3.02, 0.17)
    # control link: a flat drum and four short rods
    o.append(turned([(2.40, 0.16), (2.50, 0.16), (2.52, 0.24), (2.62, 0.24), (2.64, 0.18), (2.64, 0)], 12, "y", (0, 0, -1.00), name="link"))
    for i in range(4):
        w = rot("y", 45 + 90 * i) @ [0.18, 0, 0]
        o.append(turned([(2.62, 0.016), (2.98, 0.012), (3.0, 0)], 5, "y", (w[0], 0, w[2] - 1.0), cls="black", name="rod", share="rod"))
    o.append(turned([(1.34, 0.95), (1.45, 0.95)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def pod(sd):
    o = []
    R0 = CELL * 2 / np.sqrt(3)
    six = lambda cx, cy, r, t=30: [(cx + r * np.cos(np.radians(a + t)), cy + r * np.sin(np.radians(a + t))) for a in range(0, 360, 60)]
    for i, (x, y) in enumerate(HEX):
        ring = six(x, y, R0 * 0.985)
        inner = six(x, y, R0 * 0.84)
        at = lambda P, z: [(a, b, z) for a, b in P]
        # a cell: outer skin, rim, and a lid sunk into it
        p = loft([at(ring, B), at(ring, F), at(inner, F), at(inner, F - 0.07)], caps=True, name="cell", share="cell", smooth=5)
        n = len(p.f)
        for k in range(n):
            q = p.v[p.f[k]]
            c = q.mean(0)
            p.cls[k] = "armour"
            if k in (n - 1,):
                p.cls[k] = "lid"
            p.flat[k] = ("plane", k) if k < 18 else p.flat[k]
        o.append(p)
    # belts round the bundle, and the mount
    big = [(2.86 * CELL * 1.02 * np.cos(np.radians(a)), 2.86 * CELL * 1.02 * np.sin(np.radians(a))) for a in range(0, 360, 60)]
    for z in (-0.52, 0.42):
        o.append(slab([(a, b) for a, b in _wide()], z - 0.045, z + 0.045, axis="z", name="belt band", share="belt band"))
    o.append(box(-0.80 * sd, -0.66 * sd, -0.22, 0.22, -0.30, 0.26, 0.02, name="mount"))
    return [q.moved((POD * sd, *HINGE), rot("x", -REST)) for q in o]


def _wide():
    """outline round the seven cells, a little outside"""
    from scipy.spatial import ConvexHull

    r = CELL * 2 / np.sqrt(3) + 0.03
    P = np.array([(x + r * np.cos(np.radians(a + 30)), y + r * np.sin(np.radians(a + 30))) for x, y in HEX for a in range(0, 360, 60)])
    return P[ConvexHull(P).vertices]


def gun():
    return pod(L) + pod(R)


def parts():
    gear, belt = running_gear()
    return dict(chassis=body() + gear, turret=turret(), gun=gun()), belt


SIDE = "boscali"


def look(p):
    coat(p, {})
    look_hull(p, "D11")
    p.put(p.kind("panel"), np.array([58, 62, 64]) / 255, 0.45, 0.1)
    lid = p.kind("lid")
    p.put(lid, np.array([52, 54, 56]) / 255, 0.25, 0)
    # a mark on every lid (they all share one place on the sheet)
    q = np.where(lid)[0]
    if len(q):
        i = p.s.I[q[0]] // 1000
        v = p.pieces[i]
        f = v.v[v.f[-1]]
        c, n = f.mean(0), newell(f)
        up = rot("x", -REST) @ np.array([0, 1.0, 0])
        p.sign("cross", c, n, up, 0.18, "pale", only=lid)
        p.painted = np.maximum(p.painted, lid * 1.0)
    w = rot("x", -REST)
    sp = dict(only=p.named("spine"))
    t = dict(only=p.named("turret"))
    for s in (L, R):
        p.panel((0.27 * s, 1.95, -1.28), (s, 0.05, 0), UP, 0.30, 0.34, 0.03, bolts=0.11, **sp)
        p.panel((0.81 * s, 1.62, -0.6), (0.57 * s, 0.82, 0), UP, 0.95, 0.30, 0.03, bolts=0.13, **t)
        p.text("HIVE", (0.81 * s, 1.62, -0.6), (0.57 * s, 0.82, 0), UP, 0.12, **t)
    p.hatch((0, 1.58, 0.62), (0, 0.62, 0.78), UP, 0.56, 0.15, 0.07, "ink", v=True, **t)
    b = p.named("belt band")
    p.put(b * 0.8, p.k["camo"])
    p.finish()
