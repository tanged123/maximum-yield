"""Leopard 1A5: fast, thinly armoured, 105 mm gun, spaced plates on a cast turret."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.50
RING = (0.0, 0.35)
TRUNNION = (1.90, 1.25)
ROOF = 2.32
A, HALF = 1.35, 0.275
SIDE_X = 1.62
WHERE = dict(mg=(-0.52, 2.38, -0.05))
G = np.array([0, np.cos(np.radians(28)), np.sin(np.radians(28))])


def on_glacis(x, z, up=0.0):
    return np.array([x, DECK - (z - 2.25) * np.tan(np.radians(28)), z]) + G * up


def running_gear():
    o = []
    wheels = [2.42, 1.70, 0.98, 0.26, -0.46, -1.18, -1.90]
    r, y = 0.33, 0.40
    for sd in (L, R):
        for z in wheels:
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 3.06, 0.66, 0.26, A, HALF, "idler", 10)
        o += sprocket(sd, -2.78, 0.74, 0.29, A, HALF)
        for z in (1.9, 0.6, -0.7, -1.8):
            o.append(roller(sd, z, 1.02, 0.09, A, HALF))
    return o, dict(path=wrap([(3.06, 0.66, 0.30), (2.42, y, r + 0.04), (-1.90, y, r + 0.04), (-2.78, 0.74, 0.33)]), x=A, half=HALF)


def body():
    o = [slab([(-3.32, 0.95), (-2.95, 0.46), (2.90, 0.46), (3.52, 0.825), (2.25, DECK), (-1.0, DECK), (-3.30, 1.44)], -1.04, 1.04, dens=0.9, name="tub")]
    for sd in (L, R):
        # sloped sponsons beside the engine and the turret
        o.append(hull([(x * sd, y, z) for z, d in ((2.30, 0), (-3.26, 0.05)) for x, y in ((1.0, 1.10), (1.58, 1.10), (1.62, 1.17), (1.40, DECK - d), (1.0, DECK - d))], name="sponson"))
        o.append(slab([(2.30, 1.10), (3.18, 1.08), (3.44, 0.94), (3.52, 0.78), (3.545, 0.79), (3.46, 0.97), (3.20, 1.115), (2.30, 1.17)], 1.02 * sd, SIDE_X * sd, name="fender"))
        o.append(slab([(2.25, 1.13), (3.18, 1.09), (3.42, 0.96), (3.48, 0.84), (3.40, 0.70), (2.25, 0.70)], 1.02 * sd, 1.06 * sd, name="fender wall"))
        o.append(slab([(3.52, 0.79), (3.545, 0.79), (3.56, 0.58), (3.535, 0.58)], 1.05 * sd, 1.60 * sd, cls="rubber", name="flap"))
        o.append(slab([(-3.24, 1.12), (-3.26, 1.12), (-3.30, 0.72), (-3.28, 0.72)], 1.07 * sd, 1.60 * sd, cls="rubber", name="flap"))
        # exhaust louvres on the hull's rear corners
        o.append(hull([(x * sd, y, z) for z in (-2.95, -1.95) for x, y in ((1.60, 1.19), (1.43, 1.46), (1.64, 1.215), (1.47, 1.485))], cls="grille", name="louvre"))
        o += headlamps(sd, 0.84 * sd, on_glacis(0, 2.92)[1] + 0.02, 3.02)
        o += tow_eye(0.70 * sd, 0.72, 3.38, 1) + tow_eye(0.74 * sd, 0.92, -3.28, -1)
        o += tail_lamps(sd, 1.32, 1.20, -3.28)
        for z in (1.95, -3.0):
            o.append(lifting_eye(1.12 * sd, DECK - (0.05 if z < 0 else 0), z))
        o.append(box(1.12 * sd, 1.36 * sd, DECK - 0.03, DECK + 0.085, 1.10, 1.78, 0.02, name="tool box"))
        o.append(turned([(-0.62, 0.0), (-0.62, 0.019), (0.62, 0.019), (0.62, 0)], 5, cls="wood", share="spade", name="spade").moved((1.32 * sd, DECK + 0.03, -0.95)))
        o.append(box(1.25 * sd, 1.39 * sd, DECK, DECK + 0.03, -1.90, -1.62, cls="steel", name="spade blade", share="blade%d" % sd))
        # serrated track guards
        cuts = np.linspace(2.78, -3.05, 6)
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            P = [(b + 0.01, 0.74), (b + 0.10, 0.70), ((a + b) / 2, 0.70), (a - 0.10, 0.70), (a - 0.01, 0.74), (a - 0.01, 1.165), (b + 0.01, 1.165)]
            o.append(slab(P, SIDE_X * sd, (SIDE_X + 0.05) * sd, name="skirt %d" % i))
            for z in (a - 0.2, b + 0.2):
                o.append(box((SIDE_X - 0.02) * sd, (SIDE_X + 0.068) * sd, 1.10, 1.185, z - 0.045, z + 0.045, name="hinge", share="hinge%d" % sd))
        o.append(slab([(2.80, 0.74), (3.14, 0.78), (3.38, 0.94), (3.16, 1.09), (2.80, 1.15)], SIDE_X * sd, (SIDE_X + 0.03) * sd, name="front skirt"))
    # driver, on the right
    o.append(turned([(DECK - 0.03, 0.29), (DECK + 0.045, 0.28), (DECK + 0.06, 0.22), (DECK + 0.06, 0)], 12, "y", (0.52, 0, 1.88), name="driver's hatch"))
    for a in (-34, 0, 34):
        o.append(box(-0.09, 0.09, DECK - 0.06, DECK + 0.09, 0.32, 0.42, 0.014, name="periscope", share="peri").moved((0.52, 0, 1.88), rot("y", a)).paint("glass", lambda c, n, a=a: n @ (rot("y", a) @ [0, 0, 1]) > 0.75))
    # spare track links on the glacis
    for i in range(5):
        o.append(box(-0.09, 0.09, -0.01, 0.06, -0.13, 0.13, 0.012, cls="steel", name="link", share="link").moved(on_glacis(-0.42 + i * 0.21, 2.72), rot("x", 28)))
    # engine deck
    for x in (-0.52, 0.52):
        o.append(turned([(1.40, 0.42), (1.515, 0.42), (1.53, 0.39), (1.53, 0)], 14, "y", (x, 0, -2.55), cls=["armour", "armour", "grille"], share="fan", name="fan"))
    o.append(box(-0.95, 0.95, 1.42, 1.525, -1.98, -1.25, 0.015, name="engine hatch"))
    o.append(box(-0.85, 0.85, 1.02, 1.34, -3.36, -3.26, 0.02, name="rear plate"))
    o.append(turned([(-3.30, 0.08), (-3.44, 0.08), (-3.46, 0.05), (-3.52, 0.05), (-3.52, 0)], 8, at=(0, 0.90, 0), cls="steel", name="hitch"))
    o.append(pipe([(-0.62, 1.28, -3.38), (-0.3, 1.13, -3.39), (0.3, 1.13, -3.39), (0.62, 1.28, -3.38)], 0.019, 5, cls="cable", name="cable"))
    return o


def turret():
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o = [hull(both([(0.42, 1.60, 1.42), (1.02, 1.60, 0.95), (1.20, 1.62, 0.25), (1.10, 1.64, -0.75), (0.86, 1.68, -1.40),
        (0.42, 2.02, 1.30), (1.00, 1.98, 0.85), (1.16, 2.00, 0.20), (1.02, 2.12, -0.75), (0.80, 2.18, -1.45),
        (0.42, ROOF, 0.72), (0.84, ROOF, 0.32), (0.80, ROOF, -0.75), (0.62, ROOF - 0.02, -1.45)]), name="turret")]  # fmt: skip
    for sd in (L, R):
        # spaced plates bolted round the turret
        plates = [
            ((0.50, 1.62, 1.62), (1.16, 1.62, 1.08), (1.10, 2.10, 0.92), (0.50, 2.12, 1.44)),
            ((1.19, 1.62, 1.05), (1.36, 1.62, 0.24), (1.24, 2.12, 0.18), (1.12, 2.10, 0.90)),
            ((1.365, 1.62, 0.21), (1.28, 1.64, -0.72), (1.15, 2.16, -0.72), (1.245, 2.12, 0.16)),
        ]
        for i, q in enumerate(plates):
            q = np.array(q)
            c = q.mean(0) * [0, 1, 0]
            n = newell(q)
            n = n if n @ (q.mean(0) - c) > 0 else -n
            o.append(hull([p * [sd, 1, 1] for p in list(q) + list(q - n * 0.05)], name="plate %d" % i, tol=0.02))
        o.append(box(1.14 * sd, 1.30 * sd, 1.76, 2.06, -1.16, -0.80, 0.02, name="smoke block"))
        o += smoke_tubes(sd, (1.20, 1.84, -0.80), 2, 2, 14, 16, 26, (0.11, 0.13))
        o.append(aerial(0.62 * sd, 2.24, -1.32, 1.7))
        o.append(lifting_eye(0.80 * sd, ROOF - 0.02, 0.22))
    # bustle bin and basket
    o.append(hull(both([(0.92, 1.70, -1.42), (0.82, 1.74, -2.06), (0.92, 2.20, -1.42), (0.82, 2.16, -2.06)]), name="bustle"))
    for y in (2.30, 2.42):
        o.append(pipe([(-0.86, y, -1.42), (-0.80, y, -2.02), (0.80, y, -2.02), (0.86, y, -1.42)], 0.014, 5, name="basket"))
    for x in (-0.78, 0.0, 0.78):
        o.append(pipe([(x, 2.12, -2.02), (x, 2.42, -2.02)], 0.013, 5, name="basket", share="post"))
    o.append(turned([(-0.66, 0.08), (-0.64, 0.115), (0.18, 0.115), (0.20, 0.08)], 8, "x", (0, 2.29, -1.80), cls="canvas", name="roll"))
    o.append(box(0.28, 0.70, 2.16, 2.38, -1.95, -1.62, 0.03, cls="canvas", name="bag"))
    # sights: the gunner's box on the right, the commander's all-round one
    o += sight_box(0.42, 0.94, 2.14, 2.56, 0.10, 0.82, 2)
    o += panorama(0.06, 0.12, ROOF - 0.02, ROOF + 0.44, 0.13)
    o += cupola(0.50, -0.42, ROOF, 0.40)
    o.append(turned([(ROOF - 0.03, 0.40), (ROOF + 0.05, 0.39), (ROOF + 0.05, 0.30)], 16, "y", (-0.52, 0, -0.05), name="mg ring"))
    o.append(turned([(ROOF - 0.02, 0.29), (ROOF + 0.06, 0.28), (ROOF + 0.06, 0)], 12, "y", (-0.52, 0, -0.05), name="hatch"))
    o.append(turned([(1.48, 1.0), (1.62, 1.0)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def gun():
    y, z = TRUNNION
    o = [hull([(x * s, a, b) for s in (L, R) for x, a, b in ((0.46, 1.66, 1.15), (0.46, 1.68, 1.62), (0.30, 1.74, 2.02), (0.30, 2.06, 2.00), (0.46, 2.18, 1.56), (0.46, 2.325, 0.74), (0.46, 1.70, 0.74))], name="mantlet")]
    o.append(turned([(1.98, 0.17), (2.16, 0.155), (2.20, 0.12)], 12, at=(0, y, 0), name="collar"))
    o.append(turned([(1.92, 0.04), (2.06, 0.04), (2.06, 0.024), (2.0, 0)], 8, at=(-0.23, 1.92, 0), cls=["steel", "steel", "black"], name="coaxial port"))
    return o


def barrel():
    P = [(2.06, 0.10), (3.28, 0.092), (3.31, 0.13), (3.38, 0.14), (3.92, 0.14), (3.99, 0.125), (4.02, 0.088), (5.76, 0.074), (5.76, 0.085), (5.92, 0.085), (5.92, 0.0525), (5.68, 0.0525), (5.68, 0)]
    o = [turned(P, 12, at=(0, TRUNNION[0], 0), cls=["armour"] * 9 + ["steel", "black", "black"], name="barrel", smooth=40)]
    o.append(box(-0.04, 0.04, TRUNNION[0] + 0.075, TRUNNION[0] + 0.14, 5.77, 5.90, 0.01, name="muzzle sight"))
    return o


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body() + gear, turret=turret(), gun=gun(), barrel=barrel(), mg=mg_mount(x, y, z), mggun=mg_gun(x, y + 0.33, z, 0.8)), belt


# ---- paint ----

SIDE = "boscali"
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)


def look(p):
    coat(p, {})
    tub, t = p.named("tub"), p.named("turret")
    p.studs("wheel", 10, 0.47, 0.019)
    p.studs("wheel", 5, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    g = dict(only=tub)
    p.seam(on_glacis(0, 3.22), G, BACK, 2.0, 0.14, **g)
    p.seam(on_glacis(0, 2.40), G, BACK, 2.0, 0.14, **g)
    p.panel(on_glacis(-0.62, 2.52), G, BACK, 0.5, 0.16, 0.02, "tint", **g)
    p.panel((-0.45, DECK, 1.85), UP, AHEAD, 0.95, 0.60, 0.04, bolts=0.14, **g)
    p.panel((0.52, DECK, 1.85), UP, AHEAD, 0.85, 0.68, 0.04, bolts=0.14, **g)
    for s in (L, R):
        sp = dict(only=p.named("sponson"))
        n = np.array([0.33 * s, 0.22, 0]) / np.hypot(0.33, 0.22)
        for z, w in ((1.75, 0.9), (0.70, 1.0), (-0.40, 1.0), (-1.40, 0.8)):
            p.panel((1.51 * s, 1.335, z), n, UP, w, 0.26, 0.03, bolts=0.14, **sp)
        p.sign("cross", (1.51 * s, 1.335, -0.40), n, UP, 0.18, **sp)
        p.text("FUEL", (1.51 * s, 1.335, 0.70), n, UP, 0.08, **sp)
        p.grille((1.555 * s, 1.35, -2.45), np.array([0.27 * s, 0.17, 0]) / np.hypot(0.27, 0.17), UP, 0.92, 0.25, 0.05, along="y", only=p.named("louvre"))
        for i in range(5):
            a, b = np.linspace(2.78, -3.05, 6)[[i, i + 1]]
            o = dict(only=p.named("skirt %d" % i), depth=0.03)
            x = (SIDE_X + 0.05) * s
            p.panel((x, 0.95, (a + b) / 2), (s, 0, 0), UP, a - b - 0.14, 0.32, 0.02, bolts=0.15, **o)
            p.seam((x, 0.95, (a + b) / 2), (s, 0, 0), UP, 0.32, along="y", **o)
        p.sign("chevron", ((SIDE_X + 0.05) * s, 0.95, 1.35), (s, 0, 0), UP, 0.30, "pale", only=p.named("skirt 1"), depth=0.03)
        p.panel((0.52 * s, 1.18, -3.36), BACK, UP, 0.6, 0.22, 0.02, bolts=0.12, only=p.named("rear plate"))
        p.panel((0.48 * s, 1.525, -1.615), UP, AHEAD, 0.86, 0.62, 0.03, bolts=0.13, only=p.named("engine hatch"))
    # fans: rings and spokes over the dark
    f = p.named("fan") & p.kind("grille")
    q = np.where(f)[0]
    if len(q):
        c = p.pieces[p.s.I[q[0]] // 1000].v
        cx = (c[:, 0].min() + c[:, 0].max()) / 2
        a, b = p.P[q, 0] - cx, p.P[q, 2] + 2.55
        d, u = np.hypot(a, b), np.arctan2(b, a) / 2 / np.pi * 10 % 1 - 0.5
        bar = np.clip((0.011 - np.abs(d / 0.055 % 1 - 0.5) * 0.055) / p.px[q] + 0.5, 0, 1)
        bar = np.maximum(bar, np.clip((0.010 - np.abs(u) / 10 * 2 * np.pi * d) / p.px[q] + 0.5, 0, 1))
        p.put((1 - bar) * 0.88, np.array([14, 14, 14]) / 255, 0.1, 0, at=q)
        p.ht[q] += bar * 6
    # turret plates
    for i in range(3):
        o = dict(only=p.named("plate %d" % i), depth=0.03)
        for k in np.unique(p.s.I[o["only"]] // 1000):
            v = p.pieces[k]
            s = np.sign(v.v[:, 0].mean())
            j = max(range(len(v.f)), key=lambda m: np.linalg.norm(np.cross(v.v[v.f[m]] - v.v[v.f[m]][0], np.roll(v.v[v.f[m]], -1, 0) - v.v[v.f[m]][0]).sum(0)) * (1 if newell(v.v[v.f[m]]) @ (v.v[v.f[m]].mean(0) * [1, 0, 1]) > 0 else 0))
            q = v.v[v.f[j]]
            n = newell(q)
            w = np.hypot(*(np.ptp(q, 0)[[0, 2]]))
            p.panel(q.mean(0), n, UP, w - 0.20, 0.38, 0.03, bolts=0.14, **o)
            if i == 1:
                p.text("LEOPARD", q.mean(0) + np.array([-0.03 * s, 0.10, 0]), n, UP, 0.055, **o)
            if i == 2:
                p.text("105", q.mean(0), n, UP, 0.22, **o)
    p.panel((0, 1.95, -2.06), (0, 0.06, -1), UP, 1.30, 0.30, 0.03, bolts=0.15, only=p.named("bustle"))
    p.text("105", (0.42, 1.95, -2.06), (0, 0.06, -1), UP, 0.14, only=p.named("bustle"))
    p.panel((0, ROOF, -1.02), UP, AHEAD, 1.0, 0.5, 0.04, bolts=0.14, only=t)
    p.seam((0, ROOF, -0.68), UP, AHEAD, 1.5, 0.13, only=t)
    z = p.P[:, 2]
    b = p.named("barrel") & (np.hypot(p.P[:, 0], p.P[:, 1] - TRUNNION[0]) > 0.068)
    for at in (2.5, 2.95, 3.36, 3.94, 4.45, 5.0, 5.45):
        q = np.where(b & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.018)
        p.ht[q] += (np.abs(z[q] - at) < 0.018) * 2
    p.put((b & (z > 5.75)) * 0.55, np.array([50, 46, 42]) / 255)
    turret_shade(p, RING, DECK, 0.85, 1.35)
    p.finish()
