"""Breakthrough tank, our own design: two 130 mm guns side by side, four tracks, a boat-shaped hull."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.72
RING = (0.0, -0.10)
INNER, OUTER, HALF = 0.92, 1.88, 0.31
TRUNNION = (2.28, 1.45)
GAP = 0.27  # half the distance between the guns
ROOF = 2.86
MUZZLE = 6.60
S = np.radians(24)
G = np.array([0, np.cos(S), np.sin(S)])
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
WHERE = dict(mg=(0.82, 3.02, -0.75))


def on_glacis(x, z, up=0.0):
    return np.array([x, DECK - (z - 2.55) * np.tan(S), z]) + G * up


def running_gear():
    o = []
    r, y = 0.38, 0.45
    zs = (2.75, 1.86, 0.97, 0.08, -0.81, -1.70, -2.59)
    for sd in (L, R):
        for a in (OUTER, INNER):
            for z in zs:
                o += road_wheel(sd, z, y, r, a, HALF, "wheel" if a == OUTER else "inner wheel", 12 if a == OUTER else 8)[: 2 if a == OUTER else 1]
            o += road_wheel(sd, 3.68, 0.84, 0.31, a, HALF, "idler" if a == OUTER else "inner idler", 10)[: 2 if a == OUTER else 1]
            o += sprocket(sd, -3.55, 0.86, 0.34, a, HALF)
    return o, dict(path=wrap([(3.68, 0.84, 0.35), (zs[0], y, r + 0.04), (zs[-1], y, r + 0.04), (-3.55, 0.86, 0.38)]), x=(INNER, OUTER), half=HALF)


def body():
    # between the tracks a keel, above them the wide boat-shaped hull
    o = [slab([(-4.0, 0.95), (-3.3, 0.55), (3.3, 0.55), (4.05, 0.92), (3.9, 1.15), (-4.0, 1.25)], -0.55, 0.55, dens=0.6, name="keel")]
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o.append(hull(both([(1.0, 1.24, 4.05), (1.95, 1.24, 3.45), (2.24, 1.24, 2.2), (2.24, 1.24, -3.5), (2.0, 1.24, -4.1),
        (0.9, 1.12, 4.12), (2.20, 1.36, 2.3), (2.20, 1.36, -3.5), (1.55, DECK, 2.05), (1.72, DECK, 1.2), (1.72, DECK, -3.55), (1.0, DECK, 2.55), (1.5, DECK, -3.9), (1.9, 1.36, -4.12), (1.0, 1.10, -4.05)]), name="tub", dens=0.85))  # fmt: skip
    for sd in (L, R):
        o.append(slab([(3.98, 1.18), (4.02, 1.18), (4.06, 0.74), (4.02, 0.74)], 0.62 * sd, 1.22 * sd, cls="rubber", name="flap"))
        # side armour: heavy blocks, with a lower rubber edge
        cuts = [3.10, 2.02, 0.94, -0.14, -1.22, -2.30, -3.38]
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            P = [(b + 0.015, 0.72), (a - 0.015, 0.72), (a - 0.015, 1.40), (b + 0.015, 1.40)]
            if i == 0:
                P = [(b + 0.015, 0.72), (a - 0.40, 0.72), (a + 0.10, 0.98), (a - 0.05, 1.30), (a - 0.45, 1.40), (b + 0.015, 1.40)]
            o.append(hull([(2.235 * sd, y, z) for z, y in P] + [(2.35 * sd, y * 0.92 + 0.085, z * 0.96 + (a + b) / 2 * 0.04) for z, y in P], name="skirt %d" % i))
            o.append(box(2.25 * sd, 2.275 * sd, 0.56, 0.74, b + 0.02, a - (0.42 if i == 0 else 0.02), cls="rubber", name="rubber edge"))
        for i, z in enumerate((1.05, 0.05, -0.95, -1.95)):
            o.append(box(1.78 * sd, 2.12 * sd, 1.46, 1.72, z - 0.46, z + 0.46, 0.03, name="fender box", share="locker"))
        o += headlamps(sd, 1.10 * sd, on_glacis(0, 3.18)[1] + 0.02, 3.30)
        o += tow_eye(0.42 * sd, 0.92, 3.86, 1) + tow_eye(0.44 * sd, 1.02, -3.92, -1)
        o += tail_lamps(sd, 1.62, 1.42, -4.06)
        o.append(lifting_eye(1.20 * sd, DECK, 2.0))
        o.append(turned([(-3.86, 0.13), (-4.22, 0.13), (-4.22, 0.10), (-4.0, 0)], 10, at=(1.05 * sd, 1.52, 0), cls=["steel", "steel", "black"], name="exhaust", share="exhaust pipe"))
        o.append(box(0.82 * sd, 1.28 * sd, 1.64, 1.70, -4.10, -3.80, 0.015, name="heat shield"))
        o.append(box(0.10 * sd, 1.42 * sd, DECK - 0.02, DECK + 0.05, -3.55, -2.35, 0.015, cls="grille", name="intake"))
        for j, z in enumerate((2.86, 3.30, 3.70)):
            for i in range((3, 2, 2)[j]):
                x = 0.23 + i * 0.44
                if j == 1 and i == 1:
                    continue
                o.append(box(-0.205, 0.205, -0.01, 0.10, -0.195, 0.195, 0.018, name="tile", share="tile").moved(on_glacis(x * sd, z), rot("x", 24)))
    o.append(turned([(DECK - 0.02, 0.30), (DECK + 0.05, 0.29), (DECK + 0.07, 0.22), (DECK + 0.07, 0)], 12, "y", (0.55, 0, 2.18), name="driver's hatch"))
    for a in (-32, 0, 32):
        o.append(box(-0.09, 0.09, DECK - 0.04, DECK + 0.10, 0.32, 0.42, 0.014, name="periscope", share="peri").moved((0.55, 0, 2.18), rot("y", a)).paint("glass", lambda c, n, a=a: n @ (rot("y", a) @ [0, 0, 1]) > 0.75))
    o.append(box(-0.95, 0.95, 1.15, 1.50, -4.14, -4.02, 0.02, name="rear plate"))
    return o


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [hull(both([(0.72, 1.82, 1.55), (1.50, 1.82, 0.85), (1.80, 1.82, -0.5), (1.66, 1.86, -1.95), (0.72, 2.55, 1.20), (1.30, 2.60, 0.60), (1.50, 2.66, -0.5), (1.42, 2.70, -2.0),
        (0.72, ROOF, 0.45), (1.12, ROOF, 0.10), (1.20, ROOF, -1.9)]), name="turret")]  # fmt: skip
    for sd in (L, R):
        lines = [((0.74, 1.98, 2.08), (1.72, 1.98, 1.12)), ((0.74, 2.56, 1.62), (1.46, 2.60, 0.72)), ((0.74, 1.80, 1.80), (1.60, 1.80, 0.90)), ((0.74, 2.50, 1.1), (1.26, 2.55, 0.5)), ((0.74, 1.82, 1.2), (1.3, 1.82, 0.6))]
        for i, (a, b) in enumerate(((0.0, 0.49), (0.51, 1.0))):
            o.append(hull([(np.array(p) * (1 - t) + np.array(q) * t) * [sd, 1, 1] for t in (a, b) for p, q in lines], name="cheek %d" % i))
        for i, (a, b) in enumerate(((0.80, 0.02), (0.0, -0.78), (-0.80, -1.58))):
            o.append(hull([(x * sd, y, z) for z in (a, b) for x, y in ((1.60, 1.84), (1.95, 1.86), (1.98, 2.02), (1.64, 2.68), (1.36, 2.70))], name="flank %d" % i))
        # missile boxes on the turret's rear flanks
        o.append(box(1.50 * sd, 1.92 * sd, 2.06, 2.62, -2.62, -1.64, 0.03, name="missile box"))
        for j in range(2):
            o.append(turned([(-1.70, 0.105), (-1.60, 0.105), (-1.60, 0.088), (-1.64, 0)], 9, at=(1.71 * sd, 2.21 + 0.26 * j, 0), cls=["steel", "steel", "dark"], share="missile mouth", name="missile mouth"))
        o += smoke_tubes(sd, (1.40, 2.72, 0.30), 2, 3, 22, 13, 20, (0.075, 0.105))
        o.append(box(1.22 * sd, 1.56 * sd, 2.62, 2.86, -0.02, 0.32, 0.02, name="smoke block"))
        o.append(aerial(1.12 * sd, 2.78, -2.36, 2.0))
        o.append(lifting_eye(0.95 * sd, ROOF, 0.12))
        o.append(box(0.10 * sd, 0.98 * sd, ROOF - 0.01, ROOF + 0.035, -1.85, -0.98 if sd < 0 else -1.20, 0.012, name="blow-off"))
    o.append(box(-1.36, 1.36, 1.98, 2.76, -2.66, -1.85, 0.04, name="bustle"))
    for y in (2.86, 3.0):
        o.append(pipe([(-1.28, y, -1.98), (-1.28, y, -2.58), (1.28, y, -2.58), (1.28, y, -1.98)], 0.015, 5, name="basket"))
    for x in (-1.28, -0.45, 0.45, 1.28):
        o.append(pipe([(x, 2.72, -2.58), (x, 3.0, -2.58)], 0.014, 5, name="basket", share="post"))
    o.append(turned([(-1.05, 0.10), (-1.03, 0.13), (-0.1, 0.135), (-0.08, 0.10)], 8, "x", (0, 2.89, -2.32), cls="canvas", name="roll"))
    o.append(box(0.15, 0.85, 2.76, 3.0, -2.50, -2.10, 0.05, cls="canvas", name="bag"))
    o += cupola(0.82, -0.75, ROOF, 0.40)
    o += hatch(-0.72, -0.55, ROOF, 0.32)
    o += sight_box(-0.98, -0.44, 2.72, 3.14, 0.02, 0.62, 2)
    o += panorama(0.10, -0.55, ROOF - 0.02, ROOF + 0.62, 0.18)
    o.append(turned([(1.70, 1.30), (1.84, 1.30)], 22, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def gun():
    y, z = TRUNNION
    o = [hull([(x * s, a, b) for s in (L, R) for x, a, b in ((0.70, 1.92, 1.15), (0.70, 1.96, 1.82), (0.56, 2.04, 2.20), (0.56, 2.50, 2.16), (0.70, 2.64, 1.70), (0.70, 2.74, 1.00))], name="mantlet")]
    for sd in (L, R):
        o.append(turned([(2.14, 0.215), (2.40, 0.20), (2.44, 0.155)], 12, at=(GAP * sd, y, 0), name="collar", share="collar"))
    o.append(turned([(2.14, 0.045), (2.34, 0.045), (2.34, 0.028), (2.26, 0)], 8, at=(0, 2.42, 0), cls=["steel", "steel", "black"], name="coaxial port"))
    return o


def barrel():
    y = TRUNNION[0]
    o = []
    m = MUZZLE
    P = [(2.30, 0.135), (3.55, 0.122), (3.58, 0.17), (3.66, 0.182), (4.30, 0.182), (4.38, 0.165), (4.41, 0.118), (m - 0.42, 0.10), (m - 0.40, 0.15), (m, 0.15), (m, 0.066), (m - 0.25, 0.066), (m - 0.25, 0)]
    for sd in (L, R):
        o.append(turned(P, 12, at=(GAP * sd, y, 0), cls=["armour"] * 8 + ["steel", "steel", "black", "black"], name="barrel", share="barrel", smooth=40))
    o.append(box(-GAP, GAP, y - 0.05, y + 0.05, 5.10, 5.24, 0.0, name="yoke"))
    return o


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body() + gear, turret=turret(), gun=gun(), barrel=barrel(), mg=mg_mount(x, y + 0.04, z), mggun=mg_gun(x, y + 0.37, z)), belt


SIDE = "primeva"


def look(p):
    coat(p, None)
    tub, t = p.named("tub"), p.named("turret")
    p.put(p.named("skirt 1", "skirt 3", "skirt 5", "cheek 1", "flank 1", "bustle") * p.kind("armour") * 0.5, p.k["camo"])
    p.studs("wheel", 12, 0.47, 0.02)
    p.studs("wheel", 6, 0.17, 0.013)
    p.studs("hub", 10, 0.75)
    for i in np.unique(p.s.I[p.named("tile")] // 1000):
        c = p.pieces[i].v
        c = c[c @ G > (c @ G).max() - 0.002].mean(0)
        p.panel(c, G, BACK, 0.33, 0.31, 0.012, bolts=0.27, only=p.named("tile"), depth=0.03)
    p.seam((0, DECK, 1.55), UP, AHEAD, 3.0, 0.15, only=tub)
    p.panel((0.55, DECK, 2.16), UP, AHEAD, 0.9, 0.72, 0.05, bolts=0.15, only=tub)
    p.panel((-0.55, DECK, 2.05), UP, AHEAD, 0.9, 0.72, 0.05, bolts=0.15, only=tub)
    p.sign("triangle", (-0.55, DECK, 2.05), UP, AHEAD, 0.26, "pale", only=tub)
    cuts = [3.10, 2.02, 0.94, -0.14, -1.22, -2.30, -3.38]
    for s in (L, R):
        for i in range(1, 6):
            z = (cuts[i] + cuts[i + 1]) / 2
            o = dict(only=p.named("skirt %d" % i), depth=0.04)
            p.panel((2.35 * s, 1.06, z), (s, 0, 0), UP, 0.86, 0.46, 0.03, bolts=0.14, **o)
            p.seam((2.35 * s, 1.06, z), (s, 0, 0), UP, 0.46, along="y", **o)
        p.text("901", (2.35 * s, 1.06, -0.68), (s, 0, 0), UP, 0.30, "pale", only=p.named("skirt 3"), depth=0.04)
        b = dict(only=p.named("fender box"))
        for z in (1.05, 0.05, -0.95, -1.95):
            p.panel((1.95 * s, 1.72, z), UP, AHEAD, 0.24, 0.76, 0.02, bolts=0.12, **b)
            for k in (-0.25, 0.25):
                p.panel((2.12 * s, 1.60, z + k), (s, 0, 0), UP, 0.08, 0.12, 0.01, "plate", **b)
        p.grille((0.76 * s, DECK + 0.05, -2.95), UP, AHEAD, 1.18, 1.06, 0.06, only=p.named("intake"))
        p.panel((0.48 * s, 1.325, -4.14), BACK, UP, 0.82, 0.26, 0.02, bolts=0.13, only=p.named("rear plate"))
        for k in range(2):
            v = [q for q in p.pieces if q.name == "cheek %d" % k and q.v[:, 0].mean() * s > 0][0]
            f = max(range(len(v.f)), key=lambda j: newell(v.v[v.f[j]]) @ np.array([0.5 * s, 0.6, 0.6]))
            q = v.v[v.f[f]]
            p.panel(q.mean(0), newell(q), UP, 0.50, 0.54, 0.03, bolts=0.14, only=p.named("cheek %d" % k), depth=0.04)
            if k == 0:
                p.hatch(q.mean(0) + np.array([0, 0.05, -0.04]), newell(q), UP, 0.36, 0.16, 0.08, "ink", v=True, only=p.named("cheek 0"), depth=0.04)
            else:
                p.sign("corners", q.mean(0), newell(q), UP, 0.24, "pale", only=p.named("cheek 1"), depth=0.04)
        n = np.array([0.66, 0.34, 0]) * [s, 1, 1] / np.hypot(0.66, 0.34)
        for k, z in enumerate((0.41, -0.39, -1.19)):
            p.panel((1.81 * s, 2.35, z), n, UP, 0.58, 0.56, 0.03, bolts=0.14, only=p.named("flank %d" % k))
        p.text("901", (1.81 * s, 2.35, -1.19), n, UP, 0.24, "pale", only=p.named("flank 2"))
        m = dict(only=p.named("missile box"))
        p.panel((1.92 * s, 2.34, -2.13), (s, 0, 0), UP, 0.8, 0.4, 0.03, bolts=0.13, **m)
        p.sign("cross", (1.92 * s, 2.34, -2.13), (s, 0, 0), UP, 0.2, "pale", **m)
        p.panel((0.68 * s, 2.37, -2.66), BACK, UP, 1.16, 0.58, 0.04, bolts=0.15, only=p.named("bustle"))
        p.panel((0.54 * s, ROOF + 0.035, -1.45), UP, AHEAD, 0.74, 0.40, 0.03, bolts=0.12, only=p.named("blow-off"))
    p.seam((0, ROOF, -0.05), UP, AHEAD, 1.9, 0.14, only=t)
    z = p.P[:, 2]
    y = np.abs(p.P[:, 0])
    b = p.named("barrel") & (np.hypot(y - GAP, p.P[:, 1] - TRUNNION[0]) > 0.08)
    for at in (2.85, 3.25, 3.64, 4.32, 4.8, 5.4, 5.9):
        q = np.where(b & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.018)
        p.ht[q] += (np.abs(z[q] - at) < 0.018) * 2
    turret_shade(p, RING, DECK, 1.2, 1.9)
    p.finish(chips=1.4)
