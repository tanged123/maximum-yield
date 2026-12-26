"""M1A2 Abrams. Heights are over the ground; the hull's middle is x = 0, z = 0."""

import numpy as np
from kit import *

L, R = -1, 1
DECK = 1.46  # top of the hull
RING = (0.0, 0.18)  # x, z of the turret's axis
TRUNNION = (1.93, 1.55)  # y, z of the gun's axis
WHERE = dict(mg=(0.60, 2.60, -0.18))


def running_gear():
    out = []
    wheels = [2.22, 1.36, 0.62, -0.12, -0.86, -1.60, -2.34]
    r = 0.325
    y = 0.395
    for sd in (L, R):
        for z in wheels:
            out += wheel(sd, z, y, r)
        out += wheel(sd, 3.13, 0.745, 0.30, "idler")
        out += sprocket(sd, -3.16, 0.82, 0.33)
        for z in (1.0, -1.2):
            out.append(turned([(1.18 * sd, 0.09), (1.66 * sd, 0.09)], 8, "x", (0, 1.085, z), cls="steel", share="roller", name="roller"))
    path = wrap([(3.13, 0.745, 0.34), (2.22, 0.395, 0.365), (-2.34, 0.395, 0.365), (-3.16, 0.82, 0.37)])
    return out, path


def wheel(sd, z, y, r, share="wheel"):
    a = 1.4225  # middle of the belt
    P = [(a + 0.06, r * 0.55), (a + 0.06, r), (a + 0.25, r), (a + 0.262, r * 0.82), (a + 0.17, r * 0.62), (a + 0.17, r * 0.36), (a + 0.225, r * 0.30), (a + 0.225, 0)]
    C = ["dark", "rubber", "rubber", "wheel", "wheel", "wheel", "wheel"]
    Q = [(a - 0.06, r * 0.5), (a - 0.06, r), (a - 0.25, r), (a - 0.25, r * 0.5)]
    o = [turned([(t * sd, q) for t, q in P], 12, "x", (0, y, z), cls=C, share=share, name="wheel", smooth=35)]
    o.append(turned([(t * sd, q) for t, q in Q], 12, "x", (0, y, z), cls=["dark", "rubber", "dark"], share=share + " in", name="wheel in", smooth=35))
    return o


def sprocket(sd, z, y, r):
    a = 1.4225
    o = []
    for q in (-0.2, 0.2):
        n = 11
        pts = []
        for i in range(n):
            for da, k in ((-0.3, 0.93), (-0.14, 1.12), (0.14, 1.12), (0.3, 0.93)):
                t = (i + da) / n * 2 * np.pi
                pts.append((z + np.cos(t) * r * k, y + np.sin(t) * r * k))
        o.append(slab(pts, (a + q - 0.025) * sd, (a + q + 0.025) * sd, cls="steel", share="sprocket%.1f" % q, name="sprocket"))
    o.append(turned([((a + 0.2) * sd, r * 0.62), ((a + 0.27) * sd, r * 0.55), ((a + 0.27) * sd, r * 0.3), ((a + 0.32) * sd, r * 0.25), ((a + 0.32) * sd, 0)], 12, "x", (0, y, z), cls="wheel", share="hub", name="hub"))
    return o


def hull_parts():
    o = []
    tub = [(-3.62, 0.70), (-3.30, 0.46), (2.75, 0.46), (3.62, 0.80), (3.93, 1.05), (3.80, 1.155), (1.98, 1.42), (1.98, 1.30), (-3.90, 1.30), (-3.93, 1.02)]
    o.append(slab(tub, -1.09, 1.09, dens=0.8, name="tub"))
    # deck and sponsons
    o.append(slab([(-1.62, 1.12), (2.0, 1.12), (2.0, 1.415), (1.45, DECK), (-1.62, DECK)], -1.80, 1.80, name="deck"))
    o.append(hull([(x * s, y, z) for s in (L, R) for x, y, z in (
        (1.80, 1.12, -3.86), (1.80, 1.12, -1.62), (1.80, 1.50, -1.62), (1.80, 1.50, -3.80), (1.62, 1.565, -1.66), (1.62, 1.565, -3.76))], name="engine deck"))
    # front fenders beside the glacis
    for sd in (L, R):
        f = [(2.0, 1.12), (3.35, 1.02), (3.60, 0.86), (3.66, 0.88), (3.50, 1.09), (3.30, 1.175), (2.0, 1.375)]
        o.append(slab(f, 1.09 * sd, 1.80 * sd, name="fender"))
        o.append(slab([(3.60, 0.86), (3.66, 0.88), (3.70, 0.62), (3.665, 0.61)], 1.14 * sd, 1.78 * sd, cls="rubber", name="flap"))
        o.append(slab([(-3.88, 1.12), (-3.90, 1.12), (-3.93, 0.66), (-3.905, 0.66)], 1.14 * sd, 1.78 * sd, cls="rubber", name="flap"))
        # headlights in their guards
        x = 1.38 * sd
        o.append(box(x - 0.17, x + 0.17, 1.13, 1.30, 3.02, 3.24, 0.025, name="lamp box"))
        for i, c in ((-0.085, "lamp"), (0.085, "lamp")):
            o.append(turned([(3.235, 0.066), (3.262, 0.066), (3.262, 0.052), (3.25, 0)], 8, at=(x + i, 1.215, 0), cls=["black", "black", c], share="lamp", name="lamp"))
        o.append(box(x + 0.20 * sd, x + 0.28 * sd, 1.13, 1.215, 3.10, 3.22, cls="amber", name="marker"))
        g = [(x - 0.235 * sd, 1.13, 3.30), (x - 0.235 * sd, 1.34, 3.27), (x + 0.31 * sd, 1.34, 3.27), (x + 0.31 * sd, 1.13, 3.30)]
        o.append(pipe(g, 0.014, 5, name="guard"))
        # tow eyes, front and rear
        for z, y in ((3.80, 0.86), (-3.95, 0.86)):
            w = 1 if z > 0 else -1
            o.append(slab([(z - 0.12 * w, y - 0.10), (z + 0.13 * w, y - 0.05), (z + 0.17 * w, y + 0.02), (z + 0.13 * w, y + 0.09), (z - 0.06 * w, y + 0.12)], 0.70 * sd, 0.77 * sd, name="eye"))
            o.append(pipe([(0.735 * sd + 0.055, y, z + 0.10 * w), (0.735 * sd + 0.06, y - 0.12, z + 0.13 * w), (0.735 * sd, y - 0.18, z + 0.14 * w), (0.735 * sd - 0.06, y - 0.12, z + 0.13 * w), (0.735 * sd - 0.055, y, z + 0.10 * w)], 0.017, 5, cls="steel", name="shackle"))
    # driver
    o.append(hull([(x, y, z) for x, y, z in ((-0.42, 1.36, 2.02), (0.42, 1.36, 2.02), (0.30, 1.30, 2.60), (-0.30, 1.30, 2.60), (-0.40, 1.445, 2.02), (0.40, 1.445, 2.02), (0.25, 1.40, 2.46), (-0.25, 1.40, 2.46))], name="driver's hatch"))
    for a in (-32, 0, 32):
        o.append(box(-0.095, 0.095, 1.36, 1.50, 2.44, 2.56, 0.018, name="periscope", share="peri").moved(turn=rot("y", a), about=(0, 0, 2.12)).paint("glass", lambda c, n: abs(n[1]) < 0.3 and n[2] > 0.75))
    o.append(turned([(1.40, 1.13), (1.505, 1.13)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    for sd in (L, R):
        o.append(turned([(DECK - 0.01, 0.10), (DECK + 0.022, 0.10), (DECK + 0.03, 0.085)], 8, "y", (1.52 * sd, 0, 1.35), share="cap", name="filler"))
        o.append(turned([(1.55, 0.10), (1.587, 0.10), (1.595, 0.085)], 8, "y", (1.40 * sd, 0, -1.95), share="cap", name="filler"))
        for z in (1.72, -3.55):
            y = 1.44 if z > 0 else 1.555
            o.append(slab([(z - 0.10, y - 0.02), (z - 0.055, y + 0.075), (z + 0.055, y + 0.075), (z + 0.10, y - 0.02)], 1.20 * sd, 1.225 * sd, name="lifting eye", share="eye"))
    # air intakes on the engine deck: raised frames with slats
    for x in (-0.95, 0.0, 0.95):
        o.append(box(x - 0.42, x + 0.42, 1.55, 1.60, -3.05, -2.30, 0.015, cls="grille", name="intake"))
    o.append(box(-1.40, 1.40, 1.55, 1.585, -3.62, -3.20, 0.012, name="hatch"))
    # rear: exhaust with upright slats, lights, telephone box
    y0, y1 = 0.985, 1.485
    o.append(box(-1.22, 1.22, 1.29, 1.555, -3.90, -3.70, name="rear"))
    o.append(box(-1.15, 1.15, y0, y1, -3.925, -3.90, cls="black", name="exhaust"))
    for a in ((-1.20, 1.20, y1, y1 + 0.06), (-1.20, 1.20, y0 - 0.06, y0), (-1.22, -1.15, y0 - 0.06, y1 + 0.06), (1.15, 1.22, y0 - 0.06, y1 + 0.06), (-0.045, 0.045, y0, y1)):
        o.append(box(a[0], a[1], a[2], a[3], -4.0, -3.89, name="frame"))
    for i in range(32):
        x = (-1.135 if i < 16 else 0.06) + i % 16 * 0.0675
        o.append(hull([(x + dx, y, z) for y in (y0, y1) for dx, z in ((-0.004, -3.90), (0.008, -3.90), (0.024, -3.99), (0.012, -3.99))], cls="slat", share="slat", name="slat"))
    for sd in (L, R):
        o.append(box(1.30 * sd, 1.72 * sd, 1.20, 1.36, -3.93, -3.84, 0.015, name="lamp bed"))
        o.append(box(1.33 * sd, 1.50 * sd, 1.235, 1.325, -3.955, -3.92, cls="red", name="tail lamp"))
        o.append(box(1.54 * sd, 1.68 * sd, 1.235, 1.325, -3.955, -3.92, cls="amber", name="tail lamp"))
    o.append(box(1.28, 1.60, 0.80, 1.10, -4.02, -3.88, 0.02, name="telephone"))
    o.append(turned([(-3.93, 0.085), (-4.03, 0.085), (-4.05, 0.05), (-4.12, 0.05), (-4.12, 0)], 8, at=(0, 0.80, 0), cls="steel", name="hitch"))
    # tow cable along the left of the engine deck
    o.append(pipe([(-1.66, 1.46, 0.9), (-1.70, 1.485, 0.6), (-1.70, 1.485, -1.45), (-1.66, 1.555, -1.75), (-1.55, 1.59, -2.1), (-1.55, 1.59, -3.3)], 0.019, 5, cls="cable", name="cable"))
    return o + skirts()


def skirts():
    o = []
    cuts = [3.30, 2.42, 1.52, 0.62, -0.28, -1.18, -2.08, -3.60]
    top = 1.43
    for sd in (L, R):
        for i in range(7):
            a, b = cuts[i] - 0.012, cuts[i + 1] + 0.012
            thick = 0.085 if i < 3 else 0.05
            y = 0.67
            t = top - 0.05 if i == 0 else top
            P = [(a, y), (b, y), (b, t), (a, t)]
            if i == 0:
                P = [(3.05, y), (b, y), (b, 1.33), (2.80, 1.28), (3.34, 1.17), (3.34, 0.92)]
            if i == 6:
                P = [(a, y), (-2.45, y), (-2.72, 0.98), (-3.60, 1.06), (-3.80, 1.14), (-3.80, 1.47), (a, 1.47)]
            x = 1.812
            s = slab(P, x * sd, (x + thick) * sd, name="skirt %d" % i)
            # the outer face is drawn in a little: a bevel all round
            v = s.v
            m = len(P)
            c = v[m:].mean(0)
            q = v[m:].copy()
            for k in range(m):
                p0, p1, p2 = q[k - 1], q[k], q[(k + 1) % m]
                e1 = (p0 - p1) / np.linalg.norm(p0 - p1)
                e2 = (p2 - p1) / np.linalg.norm(p2 - p1)
                h = e1 + e2
                if np.linalg.norm(h) > 1e-3:
                    h /= np.linalg.norm(h)
                    g = 0.018 / max(np.sin(np.arccos(np.clip(e1 @ e2, -1, 1)) / 2), 0.3)
                    d = h * g
                    v[m + k] = p1 + (d if np.cross(e2, e1) @ [sd, 0, 0] * 1 and _inside(P, p1 + d * 0.5) else -d)
            o.append(s)
            if i not in (0, 6):
                for z in (a - 0.14, b + 0.14):  # hinges
                    o.append(box((x + 0.01) * sd, (x + thick + 0.022) * sd, 1.35, 1.455, z - 0.055, z + 0.055, name="hinge", share="hinge%d%d" % (sd, i < 3)))
    return o


def _inside(P, p):
    z, y = p[2], p[1]
    c = False
    for i in range(len(P)):
        (a, b), (e, f) = P[i - 1], P[i]
        if (b > y) != (f > y) and z < (e - a) * (y - b) / (f - b) + a:
            c = not c
    return c


def turret():
    o = []
    roof = 2.40
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    # body: bottom, belt and roof outline
    o.append(hull(both([
        (0.55, 1.53, 1.52), (1.50, 1.53, 1.05), (1.60, 1.56, 0.60), (1.52, 1.60, -0.80), (1.36, 1.72, -2.30),
        (0.55, 2.13, 1.42), (1.33, 2.15, 0.95), (1.38, 2.31, 0.35), (1.33, 2.35, -0.80), (1.20, 2.35, -2.32),
        (0.55, roof, 0.62), (1.05, roof, 0.40), (1.05, roof, -2.20), (0.5, roof, -2.34)]), name="turret"))
    a, b, c = (np.array(q) for q in ((0.47, 1.52, 2.16), (0.47, 2.18, 1.98), (1.72, 1.52, 1.20)))
    n = np.cross(b - a, c - a)
    top = (1.55, 2.20)
    corner = (*top, a[2] - (n[0] * (top[0] - a[0]) + n[1] * (top[1] - a[1])) / n[2])
    for sd in (L, R):
        # the big front plates
        o.append(hull([(x * sd, y, z) for x, y, z in (
            (0.47, 1.52, 2.16), (0.47, 2.18, 1.98), (0.47, 1.52, 1.0), (0.47, 2.398, 0.64),
            (1.72, 1.52, 1.20), corner, (1.74, 1.55, 0.62), (1.56, 2.29, 0.50), (1.05, 2.398, 0.40))], name="cheek"))
        # side armour behind them
        o.append(hull([(x * sd, y, z) for x, y, z in (
            (1.735, 1.55, 0.60), (1.55, 2.295, 0.50), (1.665, 1.60, -0.95), (1.48, 2.30, -0.98), (1.2, 1.55, 0.6), (1.2, 2.32, 0.5), (1.2, 1.6, -0.95), (1.2, 2.33, -0.98))], name="side"))
        # stowage boxes at the rear half
        o.append(box(1.38 * sd, 1.70 * sd, 1.80, 2.20, -2.20, -1.02, 0.03, name="stowage"))
        # smoke launchers: a block with six tubes
        b = hull([(x * sd, y, z) for x, y, z in ((1.60, 1.80, 0.42), (1.60, 2.10, 0.42), (1.84, 1.80, 0.30), (1.82, 2.10, 0.24), (1.60, 1.80, 0.02), (1.60, 2.10, 0.02), (1.80, 1.80, 0.02), (1.78, 2.10, 0.02))], name="smoke block")
        o.append(b)
        for j in range(2):
            for i in range(3):
                w = rot("y", sd * (18 + 14 * i)) @ rot("x", -22)
                c = np.array([(1.655 + 0.065 * i) * sd, 1.875 + 0.135 * j, 0.33 - 0.03 * i])
                o.append(turned([(0.0, 0.047), (0.17, 0.047), (0.17, 0.034), (0.10, 0)], 7, cls=["armour", "armour", "black"], share="tube", name="smoke tube").moved(c, w))
    # commander's hatch, right
    o.append(turned([(roof - 0.02, 0.46), (roof + 0.10, 0.43), (roof + 0.10, 0.30)], 16, "y", (0.60, 0, -0.18), name="cupola"))
    for i in range(8):
        a = i * 45 + 22.5
        o.append(box(-0.075, 0.075, roof + 0.06, roof + 0.175, 0.30, 0.40, 0.014, share="cup", name="cupola window").moved((0.60, 0, -0.18), rot("y", a)).paint("glass", lambda c, n, a=a: n @ (rot("y", a) @ [0, 0, 1]) > 0.75))
    o.append(turned([(roof + 0.08, 0.285), (roof + 0.17, 0.27), (roof + 0.20, 0.18), (roof + 0.20, 0)], 12, "y", (0.60, 0, -0.18), name="hatch"))
    # loader's hatch, left
    o.append(turned([(roof - 0.02, 0.36), (roof + 0.055, 0.35), (roof + 0.075, 0.30), (roof + 0.075, 0)], 14, "y", (-0.58, 0, -0.15), name="hatch"))
    o.append(box(-0.68, -0.48, roof + 0.06, roof + 0.155, 0.0, 0.10, 0.012, name="periscope").paint("glass", lambda c, n: n[2] > 0.75))
    # gunner's sight box, right front of the roof
    o.append(hull([(x, y, z) for x in (0.28, 0.92) for y, z in ((2.30, 1.18), (2.52, 1.12), (2.555, 1.0), (2.555, 0.55), (2.44, 0.42), (2.30, 0.42))], name="sight box"))
    for a, b in ((0.325, 0.565), (0.60, 0.875)):
        o.append(hull([(x, y, z) for x in (a, b) for y, z in ((2.355, 1.175), (2.50, 1.135), (2.36, 1.19), (2.495, 1.15))], cls="glass", name="sight window"))
    # commander's own sight, left front
    o.append(turned([(2.27, 0.25), (2.40, 0.25), (2.42, 0.20), (2.47, 0.20), (2.47, 0.235), (2.80, 0.235), (2.83, 0.205), (2.83, 0)], 12, "y", (-0.80, 0, 0.72), name="panorama sight"))
    o.append(hull([(x, y, z) for x in (-0.93, -0.67) for y, z in ((2.53, 0.93), (2.77, 0.93), (2.53, 0.975), (2.77, 0.955))], name="sight brow"))
    o.append(box(-0.905, -0.695, 2.555, 2.735, 0.96, 0.982, cls="glass", name="sight window"))
    # blow-off panels over the ammunition, crosswind mast, aerials
    for sd in (L, R):
        o.append(box(0.06 * sd, 0.92 * sd, roof - 0.01, roof + 0.028, -2.08, -1.08, 0.012, name="blow-off"))
        o.append(turned([(2.30, 0.055), (2.42, 0.05), (2.46, 0.022), (2.58, 0.022), (2.60, 0.009), (3.9, 0.005)], 5, "y", (1.12 * sd, 0, -2.22), cls=["armour", "black", "black", "black", "black"], share="aerial", name="aerial"))
        o.append(slab([(-0.58, roof - 0.02), (-0.54, roof + 0.07), (-0.44, roof + 0.07), (-0.40, roof - 0.02)], 0.96 * sd, 0.985 * sd, name="lifting eye", share="turret eye"))
    o.append(turned([(2.38, 0.035), (2.70, 0.028), (2.70, 0.045), (2.82, 0.045), (2.84, 0)], 6, "y", (0, 0, -2.18), name="wind mast"))
    # basket at the rear
    z0, z1 = -2.32, -2.98
    for y, r in ((1.80, 0.018), (2.03, 0.014), (2.26, 0.018)):
        o.append(pipe([(-1.30, y, z0 + 0.05), (-1.34, y, z1 + 0.10), (-1.24, y, z1), (1.24, y, z1), (1.34, y, z1 + 0.10), (1.30, y, z0 + 0.05)], r, 5, name="basket"))
    for x in (-1.24, -0.62, 0.0, 0.62, 1.24):
        o.append(pipe([(x, 1.80, z0), (x, 1.80, z1), (x, 2.26, z1)], 0.014, 5, name="basket", share="post"))
    o.append(box(-1.22, 1.22, 1.785, 1.80, z1 + 0.02, z0, cls="mesh", name="basket floor"))
    # what the crew keeps there
    o.append(turned([(-1.12, 0.10), (-1.10, 0.13), (-0.28, 0.135), (-0.26, 0.10)], 8, "x", (0, 1.935, -2.62), cls="canvas", name="roll"))
    o.append(box(-0.16, 0.44, 1.80, 2.16, -2.86, -2.42, 0.03, name="crate"))
    o.append(box(0.52, 1.16, 1.80, 2.08, -2.84, -2.40, 0.05, cls="canvas", name="bag"))
    o.append(box(-1.15, -0.30, 2.07, 2.22, -2.80, -2.45, 0.055, cls="canvas", name="bag"))
    return o


def gun():
    """everything that moves up and down with the gun"""
    y, z = TRUNNION
    o = [hull([(x * s, a, b) for s in (L, R) for x, a, b in (
        (0.445, 1.60, 1.20), (0.445, 1.62, 1.95), (0.36, 1.72, 2.32), (0.36, 2.06, 2.30), (0.445, 2.24, 1.90), (0.445, 2.30, 1.40), (0.445, 2.30, 1.20))], name="mantlet")]
    o.append(turned([(2.22, 0.20), (2.42, 0.185), (2.46, 0.145)], 12, at=(0, y, 0), name="collar"))
    o.append(turned([(2.20, 0.045), (2.38, 0.045), (2.38, 0.028), (2.30, 0)], 8, at=(0.27, 2.02, 0), cls=["steel", "steel", "black"], name="coaxial port"))
    return o


def barrel():
    y, z = TRUNNION
    P = [(2.30, 0.118), (3.52, 0.110), (3.55, 0.158), (3.62, 0.168), (4.28, 0.168), (4.36, 0.150), (4.39, 0.106), (5.62, 0.092), (5.62, 0.104), (5.80, 0.104), (5.80, 0.062), (5.55, 0.060), (5.55, 0)]
    o = [turned(P, 12, at=(0, y, 0), cls=["armour"] * 9 + ["steel", "black", "black"], name="barrel", smooth=40)]
    o.append(box(-0.045, 0.045, y + 0.09, y + 0.165, 5.62, 5.79, 0.012, name="muzzle sight"))
    return o


def mg_mount():
    """the commander's remote gun: the part that turns"""
    c = (0.60, 0, -0.18)
    o = [turned([(2.60, 0.16), (2.66, 0.15), (2.68, 0.11), (2.74, 0.11)], 10, "y", c, name="mg foot")]
    o.append(hull([(0.60 + x, y, -0.18 + z) for x, y, z in ((-0.17, 2.73, -0.13), (0.17, 2.73, -0.13), (0.17, 2.73, 0.13), (-0.17, 2.73, 0.13), (-0.17, 2.77, -0.13), (0.17, 2.77, -0.13), (0.17, 2.77, 0.13), (-0.17, 2.77, 0.13))], name="mg table"))
    for sd in (L, R):
        o.append(slab([(-0.28, 2.76), (-0.06, 2.76), (-0.10, 2.98), (-0.24, 2.98)], 0.60 + 0.125 * sd, 0.60 + 0.165 * sd, name="mg arm"))
    return o


def mg_gun():
    x, y, z = 0.60, 2.93, -0.18
    o = [box(x - 0.055, x + 0.055, y - 0.07, y + 0.075, z - 0.46, z + 0.26, 0.012, cls="gunmetal", name="receiver")]
    o.append(turned([(z + 0.26, 0.036), (z + 0.56, 0.036), (z + 0.57, 0.020), (z + 1.12, 0.018), (z + 1.12, 0.028), (z + 1.22, 0.028), (z + 1.22, 0.012), (z + 1.17, 0)], 7, at=(x, y + 0.01, 0), cls="gunmetal", name="mg barrel"))
    o.append(box(x - 0.34, x - 0.17, y - 0.12, y + 0.10, z - 0.20, z + 0.17, 0.015, name="ammunition box"))
    o.append(pipe([(x - 0.24, y + 0.10, z), (x - 0.20, y + 0.15, z), (x - 0.10, y + 0.14, z), (x - 0.04, y + 0.07, z)], 0.028, 5, cls="gunmetal", name="feed"))
    o.append(hull([(x + a, y + b, z + c) for a in (0.17, 0.35) for b, c in ((-0.12, -0.14), (0.11, -0.14), (0.13, 0.20), (-0.12, 0.20))], name="mg sight"))
    o.append(box(x + 0.195, x + 0.325, y - 0.085, y + 0.09, z + 0.195, z + 0.21, cls="glass", name="mg window"))
    return o


def parts():
    gear, path = running_gear()
    P = dict(chassis=hull_parts() + gear, turret=turret(), gun=gun(), barrel=barrel(), mg=mg_mount(), mggun=mg_gun())
    return P, dict(path=path, x=1.4225, half=0.3175)


# ---- paint ----

SIDE = "boscali"


def look(p):
    k = p.k
    for kinds, col, sm, me in (
        (("rubber",), (38, 37, 36), 0.22, 0), (("dark",), (46, 44, 41), 0.2, 0), (("black",), (14, 14, 15), 0.15, 0), (("steel",), (92, 88, 82), 0.42, 0.65),
        (("gunmetal",), (44, 45, 49), 0.5, 0.45), (("cable",), (70, 64, 57), 0.35, 0.5), (("glass",), (24, 104, 124), 0.93, 0.1), (("lamp",), (214, 218, 222), 0.85, 0.2),
        (("amber",), (214, 128, 26), 0.75, 0), (("red",), (128, 22, 18), 0.75, 0), (("canvas",), (104, 98, 72), 0.08, 0), (("grille", "slat"), (96, 86, 73), 0.25, 0.1), (("mesh",), (70, 66, 58), 0.25, 0.2),
    ):  # fmt: skip
        p.put(p.kind(*kinds), np.array(col) / 255, sm, me)
    paint = p.kind("armour", "wheel")
    p.painted = np.where(paint, 1.0, np.where(p.kind("steel", "gunmetal", "slat"), 0.35, 0.0)).astype("f4")
    body = p.kind("armour")
    if "pixels" in p.k:
        p.camouflage(where=body)
    p.armour(paint)
    p.grip(body & ~p.named("barrel", "wheel"))
    cloth = p.kind("canvas")
    p.ht += cloth * (p.noise(0.09, 51, 2.0) * 14 + p.noise(0.008, 52) * 0.5)
    p.c *= (1 - cloth * 0.35 * p.noise(0.09, 51, 2.0))[:, None]

    _hull(p)
    _turret(p)

    # turning gear
    p.studs("wheel", 10, 0.47, 0.019)
    p.studs("wheel", 5, 0.17, 0.012)
    p.studs("hub", 10, 0.75)
    # soft shade that the turret throws on the deck
    d = np.hypot(p.P[:, 0] - RING[0], p.P[:, 2] - RING[1])
    p.ao = p.ao * np.where((p.N[:, 1] > 0.7) & (p.P[:, 1] < 1.6) & (p.P[:, 1] > 1.3), 0.45 + 0.55 * np.clip((d - 0.95) / 0.75, 0, 1), 1)
    p.finish()


UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)


def _hull(p):
    gl = np.array([0, 0.9896, 0.1441])
    on = lambda x, z: (x, 1.42 - (z - 1.98) * 0.1456, z)
    tub = p.named("tub")
    g = dict(only=tub)
    # glacis: driver's hatch surround, two armour plates, a row of warning stripes
    p.panel(on(0, 2.30), gl, BACK, 1.15, 0.72, 0.05, bolts=0.115, **g)
    for s in (L, R):
        p.panel(on(0.80 * s, 2.62), gl, BACK, 0.40, 1.02, 0.03, bolts=0.17, **g)
        p.panel(on(0.62 * s, 3.45), gl, BACK, 0.72, 0.30, 0.03, "tint", **g)
        p.hatch(on(0.62 * s, 3.45), gl, BACK, 0.60, 0.17, 0.075, "pale", v=True, **g)
        p.text("NO STEP", on(0.80 * s, 2.24), gl, BACK, 0.05, **g)
        # sponson decks beside the turret
        f = np.array([0, 0.997, 0.077])
        p.panel((1.45 * s, 1.43, 1.62), f, BACK, 0.55, 0.42, 0.03, bolts=0.11, only=p.named("deck"))
        p.panel((1.46 * s, DECK, 0.72), UP, AHEAD, 0.50, 0.95, 0.03, "plate", bolts=0.16, only=p.named("deck"))
        p.panel((1.46 * s, DECK, -0.55), UP, AHEAD, 0.50, 1.10, 0.03, bolts=0.16, only=p.named("deck"))
        p.sign("triangle", (1.46 * s, DECK, 0.95), UP, AHEAD, 0.17, only=p.named("deck"))
        p.text("FUEL", (1.52 * s, DECK, 1.19), UP, AHEAD, 0.05, only=p.named("deck"))
        # fenders
        p.panel((1.45 * s, 1.28, 2.55), (0, 0.988, 0.153), BACK, 0.52, 0.62, 0.03, bolts=0.12, only=p.named("fender"))
        # rear face
        p.panel((0.62 * s, 0.86, -3.93), BACK, UP, 0.7, 0.17, 0.02, bolts=0.1, only=tub)
    p.seam((0, 1.10, 3.87), (0, 0.63, 0.78), UP, 2.0, 0.16, **g)
    p.seam(on(0, 3.12), gl, BACK, 2.1, 0.14, **g)
    # engine deck
    e = p.named("engine deck")
    for x in (-0.95, 0, 0.95):
        p.grille((x, 1.60, -2.675), UP, AHEAD, 0.74, 0.66, 0.055, only=p.kind("grille"))
        p.panel((x, 1.565, -2.675), UP, AHEAD, 0.90, 0.86, 0.03, only=e)
        p.panel((x, 1.565, -1.93), UP, AHEAD, 0.86, 0.42, 0.03, bolts=0.14, only=e)
    h = p.named("hatch")
    for x in (-0.7, 0.7):
        p.panel((x, 1.585, -3.41), UP, AHEAD, 1.26, 0.34, 0.03, bolts=0.12, only=h)
    p.text("HOT", (0.7, 1.585, -3.41), UP, AHEAD, 0.09, only=h)
    p.text("21", (1.0, 0.86, -3.93), BACK, UP, 0.11, "pale", only=tub)
    # skirts
    cuts = [3.30, 2.42, 1.52, 0.62, -0.28, -1.18, -2.08, -3.60]
    for s in (L, R):
        side = (s, 0, 0)
        for i in range(7):
            x = (1.812 + (0.085 if i < 3 else 0.05)) * s
            a, b = cuts[i], cuts[i + 1]
            o = dict(only=p.named("skirt %d" % i), depth=0.03)
            if 0 < i < 6:
                p.panel((x, 1.04, (a + b) / 2), side, UP, a - b - 0.13, 0.62, 0.025, "cut", bolts=0.155, **o)
                q, u, v = p.at((x, 0.74, (a + b) / 2), side, UP, a - b, 0.13, **o)
                m = np.clip((0.775 - p.P[q, 1]) / 0.004, 0, 1)
                p.put(m * 0.8, np.array([52, 49, 45]) / 255, 0.2, at=q)  # rubber lip
                p.wear[q] -= m
            if i == 0:
                p.seam((x, 1.0, 2.60), side, UP, 0.5, 0.12, "y", **o)
            if i == 6:
                p.panel((x, 1.27, -2.95), side, UP, 1.35, 0.27, 0.03, bolts=0.15, **o)
                p.sign("cross", (x, 1.27, -3.45), side, UP, 0.15, **o)
        p.sign("chevron", (1.898 * s, 1.09, 1.07), side, UP, 0.42, "pale", only=p.named("skirt 2"), depth=0.03)
        p.text("B21", (1.863 * s, 1.09, -0.73), side, UP, 0.22, only=p.named("skirt 4"), depth=0.03)


def _turret(p):
    a, b, c = (np.array(q) for q in ((0.47, 1.52, 2.16), (0.47, 2.18, 1.98), (1.72, 1.52, 1.20)))
    n = np.cross(b - a, c - a)
    n /= np.linalg.norm(n)
    n *= np.sign(n[2])
    t = p.named("turret")
    for s in (L, R):
        m = np.array([s, 1, 1])
        mid = (a * 0.12 + b * 0.42 + c * 0.46) * m
        o = dict(only=p.named("cheek"), depth=0.05)
        p.panel(mid, n * m, UP, 1.24, 0.50, 0.04, bolts=0.155, **o)
        p.sign("corners", mid + np.array([0.30 * s, 0.04, -0.23]), n * m, UP, 0.15, **o)
        # turret side: name, number, chevron
        w = np.array([0.9705, 0.241, 0.0]) * m
        q = dict(only=p.named("side"), depth=0.09)
        p.panel((1.62 * s, 1.93, -0.36), w, UP, 0.98, 0.52, 0.04, bolts=0.14, **q)
        p.text("21", (1.60 * s, 1.93, -0.52), w, UP, 0.24, **q)
        p.text("ABRAMS", (1.57 * s, 2.235, -0.45), w, UP, 0.055, **q)
        # stowage boxes
        v = dict(only=p.named("stowage"), depth=0.04)
        p.panel((1.70 * s, 2.00, -1.33), (s, 0, 0), UP, 0.50, 0.29, 0.02, bolts=0.13, **v)
        p.panel((1.70 * s, 2.00, -1.89), (s, 0, 0), UP, 0.50, 0.29, 0.02, bolts=0.13, **v)
        p.sign("cross", (1.70 * s, 2.00, -1.89), (s, 0, 0), UP, 0.16, **v)
        p.panel((1.54 * s, 2.20, -1.61), UP, AHEAD, 0.24, 1.08, 0.02, **v)
    # roof
    r = dict(only=t, depth=0.06)
    p.panel((-0.52, 2.40, -0.30), UP, AHEAD, 0.86, 1.02, 0.05, bolts=0.16, **r)
    p.panel((0.60, 2.40, -0.18), UP, AHEAD, 1.02, 1.02, 0.05, bolts=0.16, only=t, depth=0.06)
    p.seam((0, 2.40, -0.92), UP, AHEAD, 2.05, 0.13, **r)
    for x in (-0.52, 0.52):
        p.panel((x, 2.42, -1.55), UP, AHEAD, 0.80, 0.94, 0.04, bolts=0.13, only=p.named("blow-off"), depth=0.07)
        p.sign("triangle", (x, 2.42, -1.55), UP, AHEAD, 0.2, only=p.named("blow-off"), depth=0.07)
    p.text("NO STEP", (0, 2.40, 0.42), UP, AHEAD, 0.05, **r)
    # gun: bands on the thermal sleeve
    z = p.P[:, 2]
    y = p.named("barrel") & (np.hypot(p.P[:, 0], p.P[:, 1] - TRUNNION[0]) > 0.08)
    for at in (2.75, 3.15, 3.60, 4.30, 4.75, 5.15):
        q = np.where(y & (np.abs(z - at) < 0.03))[0]
        p.line(q, np.abs(z[q] - at) - 0.018)
        p.ht[q] += (np.abs(z[q] - at) < 0.018) * 2
    q = y & (z > 5.62)
    p.put(q * 0.55, np.array([50, 46, 42]) / 255)  # soot
