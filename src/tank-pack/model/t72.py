"""The hull of the T-72 family, and the Soviet 125 mm gun. Used by the T-72B3, the T-90M and the TOS-1A."""

import numpy as np
from fittings import *
from kit import *

DECK = 1.30
RING = (0.0, 0.12)
A, HALF = 1.395, 0.29  # middle and half width of the belt
SLOPE = 19.3  # of the glacis, degrees
GLACIS = np.array([0, np.cos(np.radians(SLOPE)), np.sin(np.radians(SLOPE))])
SIDE = 1.80


def on_glacis(x, z, up=0.0):
    return np.array([x, 1.30 - (z - 1.95) * np.tan(np.radians(SLOPE)), z]) + GLACIS * up


def running_gear():
    o = []
    wheels = [2.08, 1.24, 0.40, -0.44, -1.28, -2.12]
    r, y = 0.375, 0.445
    for sd in (L, R):
        for z in wheels:
            o += road_wheel(sd, z, y, r, A, HALF)
        o += road_wheel(sd, 2.92, 0.70, 0.26, A, HALF, "idler", 10)
        o += sprocket(sd, -2.92, 0.76, 0.30, A, HALF)
        for z in (1.5, 0.0, -1.6):
            o.append(roller(sd, z, 1.00, 0.10, A, HALF))
    return o, dict(path=wrap([(2.92, 0.70, 0.30), (2.08, y, r + 0.04), (-2.12, y, r + 0.04), (-2.92, 0.76, 0.34)]), x=A, half=HALF)


def body(era="kontakt", drums=True):
    o = [slab([(-3.30, 0.72), (-2.95, 0.46), (2.72, 0.46), (3.38, 0.80), (1.95, DECK), (-1.40, DECK), (-3.30, 1.25)], -1.07, 1.07, dens=0.9, name="tub")]
    for sd in (L, R):
        o.append(slab([(-3.28, 1.13), (3.05, 1.13), (3.42, 0.98), (3.58, 0.80), (3.60, 0.82), (3.45, 1.01), (3.06, 1.17), (-3.28, 1.17)], 1.07 * sd, SIDE * sd, name="fender"))
        o.append(slab([(1.95, 1.13), (3.05, 1.13), (3.42, 0.98), (3.50, 0.88), (3.38, 0.74), (1.95, 0.74)], 1.05 * sd, 1.09 * sd, name="fender wall"))
        o.append(slab([(3.575, 0.81), (3.60, 0.81), (3.61, 0.58), (3.585, 0.58)], 1.10 * sd, 1.78 * sd, cls="rubber", name="flap"))
        o.append(slab([(-3.26, 1.14), (-3.28, 1.14), (-3.33, 0.70), (-3.31, 0.70)], 1.10 * sd, 1.78 * sd, cls="rubber", name="flap"))
        # boxes and tanks along the fenders
        ends = [2.45, 1.52, 0.60, -0.32, -1.24] if sd > 0 else [2.45, 1.30, 0.15, -1.00]
        for i, (a, b) in enumerate(zip(ends, ends[1:])):
            o.append(box(1.12 * sd, 1.77 * sd, 1.16, 1.375, b + 0.015, a - 0.015, 0.03, name="fender box %d" % (i + (0 if sd > 0 else 4)), share=("tank" if sd > 0 else "locker")))
        o += headlamps(sd, 0.80 * sd, on_glacis(0, 2.92)[1] + 0.03, 3.02)
        o += tow_eye(0.72 * sd, 0.74, 3.30, 1) + tow_eye(0.80 * sd, 0.80, -3.28, -1)
        o += tail_lamps(sd, 1.42, 1.06, -3.33)
        o.append(lifting_eye(0.98 * sd, 1.30, 1.75))
        # clip that holds the cable
        o.append(pipe([(1.00 * sd, 1.33, 1.6), (1.02 * sd, 1.335, -1.2), (0.98 * sd, 1.32, -1.7), (0.92 * sd, 1.29, -2.4)], 0.019, 5, cls="cable", name="cable"))
    # exhaust on the left fender
    o.append(box(-1.78, -1.10, 1.15, 1.36, -2.05, -1.28, 0.03, name="exhaust box"))
    o.append(box(-1.815, -1.775, 1.185, 1.325, -1.98, -1.36, cls="black", name="exhaust"))
    for i in range(5):
        o.append(slab([(-1.95 + i * 0.125, 1.19), (-1.92 + i * 0.125, 1.19), (-1.92 + i * 0.125, 1.32), (-1.95 + i * 0.125, 1.32)], -1.84, -1.81, cls="slat", share="exhaust slat", name="slat"))
    # driver
    o.append(turned([(1.27, 0.27), (1.345, 0.26), (1.36, 0.2), (1.36, 0)], 12, "y", (0, 0, 1.60), name="driver's hatch"))
    o.append(box(-0.13, 0.13, 1.28, 1.42, 1.90, 2.02, 0.018, name="periscope").paint("glass", lambda c, n: n[2] > 0.75))
    # splash board on the glacis
    for sd in (L, R):
        o.append(hull([on_glacis(x * sd, z + dz, u) for x, z in ((0.0, 2.18), (0.95, 2.02)) for dz in (0, 0.03) for u in (-0.01, 0.07)], name="splash board"))
    # armour tiles on the glacis
    t = rot("x", SLOPE)
    if era == "kontakt":
        for j, z in enumerate((2.42, 2.76)):
            for i in range(6):
                x = -0.80 + i * 0.32
                if j == 1 and i in (0, 5):
                    continue
                o.append(box(-0.15, 0.15, -0.01, 0.075, -0.155, 0.155, 0.012, name="tile", share="glacis tile").moved(on_glacis(x, z), t))
    else:
        for i in range(4):
            x = -0.78 + i * 0.52
            for j, z in enumerate((2.40, 2.77)):
                if j == 1 and i in (0, 3):
                    continue
                w = hull([(a, y, b) for a in (-0.25, 0.25) for y, b in ((-0.02, 0.19), (0.05, 0.19), (0.16, -0.12), (0.16, -0.17), (-0.02, -0.17))], name="wedge", share="glacis wedge")
                o.append(w.moved(on_glacis(x, z), t))
    # engine deck
    o.append(box(-0.98, 0.98, 1.24, 1.325, -2.02, -1.45, 0.015, name="engine hatch"))
    o.append(hull([(x, y, z) for x in (-0.98, 0.98) for y, z in ((1.22, -2.92), (1.22, -2.10), (1.31, -2.10), (1.285, -2.92))], cls="grille", name="intake"))
    o.append(box(-0.98, 0.98, 1.20, 1.285, -3.26, -2.97, 0.012, name="rear hatch"))
    # the log for getting out of mud, and drums
    o.append(turned([(-1.15, 0.0), (-1.15, 0.105), (1.15, 0.115), (1.15, 0.0)], 8, "x", (0, 0.98, -3.46), cls="wood", name="log"))
    for x in (-0.75, 0.75):
        o.append(slab([(-3.30, 0.90), (-3.60, 0.90), (-3.60, 0.86), (-3.30, 0.80)], x - 0.02, x + 0.02, name="bracket", share="bracket"))
        o.append(box(x - 0.03, x + 0.03, 0.86, 1.10, -3.60, -3.575, cls="steel", name="strap", share="strap"))
    if drums:
        for sd in (L, R):
            o.append(turned([(0.10 * sd, 0.0), (0.10 * sd, 0.24), (0.14 * sd, 0.27), (0.94 * sd, 0.27), (0.98 * sd, 0.24), (0.98 * sd, 0.0)], 12, "x", (0, 1.42, -3.56), share="drum", name="drum"))
            for x in (0.3, 0.78):
                o.append(slab([(-3.26, 1.18), (-3.26, 1.24), (-3.62, 1.17), (-3.40, 1.12)], (x - 0.02) * sd, (x + 0.02) * sd, name="bracket", share="drum bracket"))
    return o


def skirts(blocks=(2.62, 1.86, 1.10, 0.34), cage=False):
    """armour blocks from the front, then rubber sheets, then (cage) bars beside the engine"""
    o = []
    ends = list(blocks)
    end = -1.62 if cage else -3.0
    n = 2 if cage else 3
    for sd in (L, R):
        for i, (a, b) in enumerate(zip(ends, ends[1:])):
            P = [(b + 0.012, 0.66), (a - 0.012, 0.66), (a - 0.012, 1.17), (b + 0.012, 1.17)]
            o.append(hull([((SIDE + d) * sd, y + (e if y < 1 else -e), z) for z, y in P for d, e in ((0.0, 0), (0.09, 0.0), (0.125, 0.05))], name="side block %d" % i, share="side block%d" % sd if i else None))
        c = np.linspace(ends[-1], end, n + 1)
        for i, (a, b) in enumerate(zip(c, c[1:])):
            o.append(slab([(b + 0.01, 0.70), (a - 0.01, 0.70), (a - 0.01, 1.18), (b + 0.01, 1.18)], SIDE * sd, (SIDE + 0.028) * sd, name="sheet %d" % i))
        o.append(slab([(ends[0] + 0.01, 0.74), (3.15, 0.80), (3.36, 0.95), (3.02, 1.15), (ends[0] + 0.01, 1.17)], SIDE * sd, (SIDE + 0.028) * sd, name="front sheet"))
        if cage:
            o += bars([(1.84 * sd, end - 0.02), (1.84 * sd, -3.34)], 0.72, 1.24, 7, "cage")
    return o


def bars(path, y0, y1, n, share):
    """a cage of flat bars against shaped charges. path: corners seen from above (x, z)"""
    o = []
    for k, ((xa, za), (xb, zb)) in enumerate(zip(path, path[1:])):
        d = np.array([xb - xa, zb - za])
        ln = np.hypot(*d)
        d /= ln
        q = np.array([-d[1], d[0]])
        for i in range(n):
            y = y0 + (y1 - y0) * i / (n - 1)
            P = [(xa + d[0] * t + q[0] * w, yy, za + d[1] * t + q[1] * w) for t in (0, ln) for w in (-0.022, 0.022) for yy in (y - 0.006, y + 0.006)]
            o.append(hull(P, cls="slat", share="%s %.2f" % (share, ln), name="bar"))
        for t in np.linspace(0.03, ln - 0.03, max(2, int(round(ln / 0.6)) + 1)):
            c = np.array([xa, za]) + d * t
            P = [(c[0] + d[0] * u + q[0] * w, y, c[1] + d[1] * u + q[1] * w) for u in (-0.015, 0.015) for w in (-0.032, -0.02) for y in (y0 - 0.02, y1 + 0.02)]
            o.append(hull(P, name="bar post", share=share + " post"))
    return o


def barrel(y, z0, muzzle, bore=0.0625):
    """125 mm smoothbore with sleeve and fume extractor"""
    P = [(z0, 0.125), (z0 + 1.35, 0.108), (z0 + 1.38, 0.145), (z0 + 1.45, 0.155), (z0 + 1.98, 0.155), (z0 + 2.05, 0.14), (z0 + 2.08, 0.102), (muzzle - 0.16, 0.088), (muzzle - 0.16, 0.10), (muzzle, 0.10), (muzzle, bore), (muzzle - 0.25, bore), (muzzle - 0.25, 0)]
    return [turned(P, 12, at=(0, y, 0), cls=["armour"] * 9 + ["steel", "black", "black"], name="barrel", smooth=40)]


# ---- paint ----

UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)


def look_hull(p, blocks=(2.62, 1.86, 1.10, 0.34)):
    tub = p.named("tub")
    p.studs("wheel", 12, 0.47, 0.019)
    p.studs("wheel", 6, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    p.seam(on_glacis(0, 3.10), GLACIS, BACK, 2.0, 0.14, only=tub)
    p.seam((0, 0.63, 3.05), (0, -0.46, 0.89), UP, 2.0, only=tub)
    for s in (L, R):
        f = p.named("fender")
        p.panel((1.44 * s, 1.17, 2.76), UP, AHEAD, 0.50, 0.42, 0.03, bolts=0.12, only=f)
        p.hatch((1.44 * s, 1.17, -2.55), UP, AHEAD, 0.46, 0.16, 0.075, "pale", v=True, only=f)
        p.panel((1.44 * s, 1.17, -2.65), UP, AHEAD, 0.56, 0.95, 0.03, bolts=0.14, only=f)
        p.panel((0.68 * s, 1.30, 1.45), UP, AHEAD, 0.55, 0.70, 0.04, bolts=0.14, only=tub)
        x = SIDE + 0.125
        for i, (a, b) in enumerate(zip(blocks, blocks[1:])):
            o = dict(only=p.named("side block %d" % i), depth=0.03)
            p.panel((x * s, 0.915, (a + b) / 2), (s, 0, 0), UP, a - b - 0.12, 0.31, 0.02, bolts=0.12, **o)
            p.seam((x * s, 0.915, (a + b) / 2), (s, 0, 0), UP, 0.31, along="y", **o)
        for i in range(3):
            q = p.named("sheet %d" % i, "front sheet")
            p.put(q * 0.35, np.array([52, 50, 46]) / 255, 0.2)
        # fender boxes: lids, latches, straps
        for i in range(8):
            o = dict(only=p.named("fender box %d" % i))
            z = p.P[o["only"], 2]
            if len(z) < 100:
                continue
            a, b = z.min(), z.max()
            p.panel((1.445 * s, 1.375, (a + b) / 2), UP, AHEAD, 0.52, b - a - 0.12, 0.02, bolts=0.13, **o)
            for t in (0.25, 0.75):
                p.panel((1.77 * s, 1.27, a + (b - a) * t), (s, 0, 0), UP, 0.07, 0.10, 0.01, "plate", **o)
    p.text("FUEL", (1.445, 1.375, 2.0), UP, AHEAD, 0.07, only=p.named("fender box 0"))
    p.sign("triangle", (-1.445, 1.375, 1.875), UP, AHEAD, 0.22, only=p.named("fender box 4"))
    for x in (-0.49, 0.49):
        p.panel((x, 1.325, -1.735), UP, AHEAD, 0.88, 0.46, 0.03, bolts=0.12, only=p.named("engine hatch"))
        p.grille((x, 1.297, -2.51), (0, 1, -0.03), AHEAD, 0.88, 0.70, 0.055, only=p.kind("grille"))
        p.panel((x, 1.285, -3.115), UP, AHEAD, 0.88, 0.20, 0.02, bolts=0.12, only=p.named("rear hatch"))
        p.panel((x, 1.05, -3.30), BACK, UP, 0.80, 0.25, 0.02, bolts=0.12, only=tub)
    p.sign("cross", (0.49, 1.325, -1.735), UP, AHEAD, 0.2, only=p.named("engine hatch"))
    # tiles: a bolt in every corner
    t = p.named("tile")
    if t.any():
        for i in np.unique(p.s.I[t] // 1000):
            c = p.pieces[i].v
            c = c[c @ GLACIS > (c @ GLACIS).max() - 0.002].mean(0)
            p.panel(c, GLACIS, BACK, 0.25, 0.26, 0.01, bolts=0.21, only=t, depth=0.03)
    for i in np.unique(p.s.I[p.named("wedge")] // 1000):
        v = p.pieces[i].v
        lo, hi = v[v[:, 2] > v[:, 2].max() - 0.05], v[v[:, 1] > v[:, 1].max() - 0.03]
        c = (lo[lo[:, 1] > lo[:, 1].mean()].mean(0) + hi.mean(0)) / 2
        n = rot("x", SLOPE) @ np.array([0, 0.31, 0.11]) / np.hypot(0.31, 0.11)
        p.panel(c, n, BACK, 0.42, 0.24, 0.015, bolts=0.13, only=p.named("wedge"), depth=0.06)
    d = p.named("drum")
    if d.any():
        x = np.abs(p.P[:, 0])
        for at in (0.38, 0.70):
            q = np.where(d & (np.abs(x - at) < 0.05))[0]
            p.ht[q] += np.clip(1 - np.abs(x[q] - at) / 0.02, 0, 1) * 6
            p.line(q, np.abs(x[q] - at) - 0.024, k=0.3)
    turret_shade(p, RING, DECK, 0.9, 1.5)


def look_barrel(p, y, bands):
    z = p.P[:, 2]
    b = p.named("barrel") & (np.hypot(p.P[:, 0], p.P[:, 1] - y) > 0.08)
    for at in bands:
        q = np.where(b & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.018)
        p.ht[q] += (np.abs(z[q] - at) < 0.018) * 2
    p.put((b & (z > z[b].max() - 0.18)) * 0.55, np.array([46, 44, 42]) / 255)
