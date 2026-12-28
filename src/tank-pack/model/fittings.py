"""Parts that several vehicles carry: wheels, hatches, sights, smoke tubes, machine guns, lamps, hooks."""

import numpy as np
from kit import box, hull, pipe, rot, slab, turned

L, R = -1, 1

# colour (0 to 255), smoothness and metal of everything that isn't painted armour
STUFF = dict(
    rubber=((38, 37, 36), 0.22, 0), dark=((46, 44, 41), 0.2, 0), black=((14, 14, 15), 0.15, 0), steel=((92, 88, 82), 0.42, 0.65),
    gunmetal=((44, 45, 49), 0.5, 0.45), cable=((70, 64, 57), 0.35, 0.5), glass=((24, 104, 124), 0.93, 0.1), pane=((34, 66, 74), 0.93, 0.1), lamp=((214, 218, 222), 0.85, 0.2),
    amber=((214, 128, 26), 0.75, 0), red=((128, 22, 18), 0.75, 0), canvas=((104, 98, 72), 0.08, 0), grille=((74, 72, 64), 0.25, 0.1),
    slat=((84, 80, 70), 0.25, 0.1), mesh=((70, 66, 58), 0.25, 0.2), wood=((112, 86, 58), 0.1, 0),
)  # fmt: skip


def coat(p, camouflage=None):
    """First coats: every kind of surface its colour, then camouflage (its settings, or the side's own) and the feel of painted steel"""
    for kind, (col, sm, me) in STUFF.items():
        p.put(p.kind(kind), np.array(col) / 255, sm, me)
    paint = p.kind("armour", "wheel")
    p.painted = np.where(paint, 1.0, np.where(p.kind("steel", "gunmetal", "slat", "grille"), 0.35, 0.0)).astype("f4")
    body = p.kind("armour")
    camouflage = p.k.get("pixels") if camouflage is None else camouflage
    if camouflage is not None:
        p.camouflage(where=body, **camouflage)
    p.armour(paint)
    p.grip(body & ~p.named("barrel", "wheel"))
    cloth = p.kind("canvas")
    p.ht += cloth * (p.noise(0.09, 51, 2.0) * 14 + p.noise(0.008, 52) * 0.5)
    p.c *= (1 - cloth * 0.35 * p.noise(0.09, 51, 2.0))[:, None]
    bark = p.kind("wood")
    p.ht += bark * p.noise(0.012, 53, 12.0) * 5
    p.c *= (1 - bark * 0.45 * p.noise(0.012, 53, 12.0))[:, None]


def turret_shade(p, ring, deck, r0, r1):
    """the soft shade that a turret throws on the deck, wherever it points"""
    d = np.hypot(p.P[:, 0] - ring[0], p.P[:, 2] - ring[1])
    on = (p.N[:, 1] > 0.7) & (np.abs(p.P[:, 1] - deck) < 0.13)
    p.ao = p.ao * np.where(on, 0.45 + 0.55 * np.clip((d - r0) / (r1 - r0), 0, 1), 1)


def road_wheel(sd, z, y, r, a, half, share="wheel", n=12):
    """a pair of discs with rubber tyres on both sides of the belt's guide teeth; a: middle of the belt"""
    P = [(a + 0.06, r * 0.55), (a + 0.06, r), (a + half * 0.8, r), (a + half * 0.84, r * 0.82), (a + half * 0.52, r * 0.62), (a + half * 0.52, r * 0.36), (a + half * 0.74, r * 0.30), (a + half * 0.74, 0)]
    C = ["dark", "rubber", "rubber", "wheel", "wheel", "wheel", "wheel"]
    Q = [(a - 0.06, r * 0.5), (a - 0.06, r), (a - half * 0.8, r), (a - half * 0.8, r * 0.5)]
    return [
        turned([(t * sd, q) for t, q in P], n, "x", (0, y, z), cls=C, share=share, name="wheel", smooth=35),
        turned([(t * sd, q) for t, q in Q], n, "x", (0, y, z), cls=["dark", "rubber", "dark"], share=share + " in", name="wheel in", smooth=35),
    ]


def sprocket(sd, z, y, r, a, half, n=11):
    o = []
    for q in (-half * 0.63, half * 0.63):
        pts = []
        for i in range(n):
            for da, k in ((-0.3, 0.93), (-0.14, 1.12), (0.14, 1.12), (0.3, 0.93)):
                t = (i + da) / n * 2 * np.pi
                pts.append((z + np.cos(t) * r * k, y + np.sin(t) * r * k))
        o.append(slab(pts, (a + q - 0.025) * sd, (a + q + 0.025) * sd, cls="steel", share="sprocket%.2f" % q, name="sprocket"))
    w = half * 0.63
    o.append(turned([((a + w) * sd, r * 0.62), ((a + w + 0.07) * sd, r * 0.55), ((a + w + 0.07) * sd, r * 0.3), ((a + w + 0.12) * sd, r * 0.25), ((a + w + 0.12) * sd, 0)], 12, "x", (0, y, z), cls="wheel", share="hub", name="hub"))
    return o


def roller(sd, z, y, r, a, half):
    return turned([((a - half * 0.8) * sd, r), ((a + half * 0.8) * sd, r)], 8, "x", (0, y, z), cls="steel", share="roller", name="roller")


def truck_wheel(sd, z, y, r, x0, x1, share="truck wheel", n=20):
    """a wheel with a big tyre; x0 and x1: its inner and outer face, seen from the middle of the vehicle"""
    w, rim = x1 - x0, r * 0.60
    P = [(x0, rim), (x0, r * 0.90), (x0 + w * 0.13, r * 0.985), (x0 + w * 0.30, r), (x1 - w * 0.30, r), (x1 - w * 0.13, r * 0.985), (x1, r * 0.90), (x1 - w * 0.02, rim * 1.06),
        (x1 - w * 0.10, rim), (x1 - w * 0.30, rim * 0.90), (x1 - w * 0.24, rim * 0.56), (x1 - w * 0.10, rim * 0.50), (x1 - w * 0.02, rim * 0.36), (x1 - w * 0.02, 0)]  # fmt: skip
    C = ["rubber"] * 7 + ["wheel"] * 6
    return [
        turned([(t * sd, q) for t, q in P], n, "x", (0, y, z), cls=C, share=share, name="tyre", smooth=38),
        turned([((x0 + w * 0.25) * sd, rim), ((x0 + w * 0.3) * sd, r * 0.2), ((x0 - 0.12) * sd, r * 0.2)], 10, "x", (0, y, z), cls="dark", share=share + " in", name="wheel in"),
    ]


def tread(p, blocks=22):
    """a tyre's pattern: blocks that meet in a V over the middle, and a ring on its flank"""
    for i in np.unique(p.s.I[p.named("tyre")] // 1000):
        q = np.where((p.s.I // 1000 == i) & p.kind("rubber"))[0]
        if not len(q):
            continue
        v = p.pieces[i].v
        lo, hi = v.min(0), v.max(0)
        c, r = (lo + hi) / 2, (hi[2] - lo[2]) / 2
        a, b = p.P[q, 1] - c[1], p.P[q, 2] - c[2]
        d, x = np.hypot(a, b) / r, (p.P[q, 0] - c[0]) / (hi[0] - lo[0]) * 2
        t = np.arctan2(a, b) / 2 / np.pi * blocks
        far = d > 0.86
        cut = np.abs((t + np.abs(x) * 0.55 + (x > 0) * 0.5) % 1 - 0.5) < 0.17
        gap = (cut | ((np.abs(x) < 0.05) & (d > 0.97))) & far
        p.ht[q] -= gap * 9.0
        p.c[q] *= np.where(gap, 0.55, np.where(far, 1.18, 1.0))[:, None]
        ring = (np.abs(d - 0.70) < 0.012) | (np.abs(d - 0.80) < 0.008)
        p.ht[q] += ring * 2.0
        p.c[q] *= np.where(ring, 1.25, 1.0)[:, None]


def fans(p, i, j, blades=7):
    """blades and a guard on every piece called fan; i and j: the two axes it lies in"""
    for n in np.unique(p.s.I[p.named("fan")] // 1000):
        q = np.where((p.s.I // 1000 == n) & p.kind("grille"))[0]
        v = p.pieces[n].v
        m = (v.max(0) + v.min(0)) / 2
        a, b = p.P[q, i] - m[i], p.P[q, j] - m[j]
        r = np.hypot(a, b)
        t = (np.arctan2(a, b) / 2 / np.pi * blades + r * 3) % 1
        p.put(((t < 0.45) & (r > 0.05)) * 0.85, np.array([12, 12, 12]) / 255, at=q)
        p.put((np.abs((r / 0.028) % 1 - 0.5) < 0.13) * 0.8, np.array([96, 94, 86]) / 255, at=q)


def smoke_tubes(sd, at, rows, cols, first=18, fan=14, up=22, gap=(0.065, 0.135), share="tube"):
    """at: the innermost lowest tube's root; the columns fan outward"""
    o = []
    for j in range(rows):
        for i in range(cols):
            w = rot("y", sd * (first + fan * i)) @ rot("x", -up)
            c = np.array([(at[0] + gap[0] * i) * sd, at[1] + gap[1] * j, at[2] - 0.03 * i])
            o.append(turned([(0.0, 0.047), (0.17, 0.047), (0.17, 0.034), (0.10, 0)], 7, cls=["armour", "armour", "black"], share=share, name="smoke tube").moved(c, w))
    return o


def cupola(x, z, roof, r=0.42, windows=8, n=16):
    k = r / 0.46
    o = [turned([(roof - 0.02, r), (roof + 0.10, r * 0.93), (roof + 0.10, r * 0.65)], n, "y", (x, 0, z), name="cupola")]
    for i in range(windows):
        a = (i + 0.5) * 360 / windows
        f = rot("y", a) @ [0, 0, 1]
        o.append(box(-0.075, 0.075, roof + 0.06, roof + 0.175, 0.30 * k, 0.40 * k, 0.014, share="cup", name="cupola window").moved((x, 0, z), rot("y", a)).paint("glass", lambda c, n, f=f: n @ f > 0.75))
    o.append(turned([(roof + 0.08, r * 0.62), (roof + 0.17, r * 0.59), (roof + 0.20, r * 0.4), (roof + 0.20, 0)], 12, "y", (x, 0, z), name="hatch"))
    return o


def hatch(x, z, roof, r=0.33, n=14):
    return [
        turned([(roof - 0.02, r), (roof + 0.055, r * 0.97), (roof + 0.075, r * 0.83), (roof + 0.075, 0)], n, "y", (x, 0, z), name="hatch"),
        box(x - 0.10, x + 0.10, roof + 0.06, roof + 0.155, z + r * 0.45, z + r * 0.45 + 0.10, 0.012, name="periscope").paint("glass", lambda c, n: n[2] > 0.75),
    ]


def panorama(x, z, y0, y1, r=0.2):
    """a camera that looks all round, on a neck; for modern tanks"""
    h = y0 + (y1 - y0) * 0.36
    w = r * 0.55
    return [
        turned([(y0, r * 1.05), (h - 0.06, r * 1.05), (h - 0.04, r * 0.85), (h, r * 0.85), (h, r), (y1 - 0.03, r), (y1, r * 0.87), (y1, 0)], 12, "y", (x, 0, z), name="panorama sight"),
        hull([(x + a, y, z + b) for a in (-w, w) for y, b in ((h + 0.05, r * 0.9), (y1 - 0.06, r * 0.9), (h + 0.05, r * 1.09), (y1 - 0.06, r * 1.02))], name="sight brow"),
        box(x - w * 0.82, x + w * 0.82, h + 0.075, y1 - 0.09, z + r * 1.03, z + r * 1.12, cls="glass", name="sight window"),
    ]


def periscope_head(x, z, y0, y1, r=0.1):
    """the commander's sight of a Cold War tank: a small turning head"""
    return [
        turned([(y0, r * 1.5), (y0 + 0.05, r * 1.4), (y0 + 0.06, r), (y1 - 0.05, r), (y1, r * 0.6), (y1, 0)], 10, "y", (x, 0, z), name="periscope head"),
        box(x - r * 0.6, x + r * 0.6, y0 + 0.10, y1 - 0.07, z + r * 0.8, z + r * 1.08, cls="glass", name="sight window"),
    ]


def sight_box(x0, x1, y0, y1, z0, z1, windows=1):
    o = [hull([(x, y, z) for x in (x0, x1) for y, z in ((y0, z1), (y1 - 0.04, z1 - 0.05), (y1, z1 - 0.16), (y1, z0 + 0.12), (y1 - 0.12, z0), (y0, z0))], name="sight box")]
    w = (x1 - x0 - 0.06) / windows
    for i in range(windows):
        a, b = x0 + 0.03 + w * i + 0.015, x0 + 0.03 + w * (i + 1) - 0.015
        s = 0.05 / max(y1 - 0.04 - y0, 0.1)
        o.append(hull([(x, y, z1 - (y - y0) * s + d) for x in (a, b) for y in (y0 + 0.06, y1 - 0.07) for d in (-0.02, 0.014)], cls="glass", name="sight window"))
    return o


def aerial(x, y, z, h=1.5, share="aerial"):
    return turned([(y, 0.055), (y + 0.12, 0.05), (y + 0.16, 0.022), (y + 0.28, 0.022), (y + 0.30, 0.009), (y + h, 0.005)], 5, "y", (x, 0, z), cls=["armour", "black", "black", "black", "black"], share=share, name="aerial")


def mg_mount(x, y, z):
    """the turning part of a remote machine gun; y is the roof it stands on"""
    o = [turned([(y, 0.16), (y + 0.06, 0.15), (y + 0.08, 0.11), (y + 0.14, 0.11)], 10, "y", (x, 0, z), name="mg foot")]
    o.append(box(x - 0.17, x + 0.17, y + 0.13, y + 0.17, z - 0.13, z + 0.13, name="mg table"))
    for sd in (L, R):
        o.append(slab([(z - 0.10, y + 0.16), (z + 0.12, y + 0.16), (z + 0.08, y + 0.38), (z - 0.06, y + 0.38)], x + 0.125 * sd, x + 0.165 * sd, name="mg arm"))
    return o


def mg_gun(x, y, z, long=1.0):
    """the part that also tilts, about (y, z)"""
    o = [box(x - 0.055, x + 0.055, y - 0.07, y + 0.075, z - 0.46, z + 0.26, 0.012, cls="gunmetal", name="receiver")]
    e = z + 0.57 + 0.55 * long
    o.append(turned([(z + 0.26, 0.036), (z + 0.56, 0.036), (z + 0.57, 0.020), (e, 0.018), (e, 0.028), (e + 0.1, 0.028), (e + 0.1, 0.012), (e + 0.05, 0)], 7, at=(x, y + 0.01, 0), cls="gunmetal", name="mg barrel"))
    o.append(box(x - 0.34, x - 0.17, y - 0.12, y + 0.10, z - 0.20, z + 0.17, 0.015, name="ammunition box"))
    o.append(pipe([(x - 0.24, y + 0.10, z), (x - 0.20, y + 0.15, z), (x - 0.10, y + 0.14, z), (x - 0.04, y + 0.07, z)], 0.028, 5, cls="gunmetal", name="feed"))
    o.append(hull([(x + a, y + b, z + c) for a in (0.17, 0.35) for b, c in ((-0.12, -0.14), (0.11, -0.14), (0.13, 0.20), (-0.12, 0.20))], name="mg sight"))
    o.append(box(x + 0.195, x + 0.325, y - 0.085, y + 0.09, z + 0.195, z + 0.21, cls="glass", name="mg window"))
    return o


def pintle(x, y, z):
    """the turning part of a machine gun that a crewman holds; y is the roof it stands on"""
    o = [turned([(y, 0.10), (y + 0.05, 0.09), (y + 0.07, 0.045), (y + 0.21, 0.04)], 8, "y", (x, 0, z), cls="steel", name="mg foot")]
    o.append(box(x - 0.09, x + 0.09, y + 0.20, y + 0.23, z - 0.05, z + 0.05, cls="steel", name="mg table"))
    for sd in (L, R):
        o.append(slab([(z - 0.045, y + 0.21), (z + 0.045, y + 0.21), (z + 0.03, y + 0.35), (z - 0.03, y + 0.35)], x + 0.062 * sd, x + 0.088 * sd, cls="steel", name="mg arm"))
    return o


def crew_gun(x, y, z, long=1.0):
    """the part that also tilts, about (y, z): grips and open sights, no camera"""
    o = [box(x - 0.045, x + 0.045, y - 0.06, y + 0.06, z - 0.40, z + 0.26, 0.012, cls="gunmetal", name="receiver")]
    e = z + 0.57 + 0.55 * long
    o.append(turned([(z + 0.26, 0.034), (z + 0.56, 0.034), (z + 0.57, 0.020), (e, 0.018), (e, 0.028), (e + 0.1, 0.028), (e + 0.1, 0.012), (e + 0.05, 0)], 7, at=(x, y + 0.01, 0), cls="gunmetal", name="mg barrel"))
    o.append(box(x - 0.25, x - 0.07, y - 0.13, y + 0.05, z - 0.13, z + 0.13, 0.015, name="ammunition box"))
    o.append(pipe([(x - 0.16, y + 0.05, z), (x - 0.12, y + 0.095, z), (x - 0.03, y + 0.055, z)], 0.022, 5, cls="gunmetal", name="feed"))
    for sd in (L, R):
        o.append(pipe([(x + 0.03 * sd, y - 0.03, z - 0.39), (x + 0.07 * sd, y - 0.04, z - 0.47), (x + 0.07 * sd, y + 0.09, z - 0.50)], 0.014, 5, cls="black", name="grip"))
    o.append(box(x - 0.012, x + 0.012, y + 0.055, y + 0.12, z - 0.16, z - 0.135, cls="gunmetal", name="rear sight"))
    o.append(box(x - 0.008, x + 0.008, y + 0.035, y + 0.11, z + 0.50, z + 0.52, cls="gunmetal", name="front sight"))
    return o


def headlamps(sd, x, y, z, guard=True):
    """two lamps in a box; y is the plate they stand on, z their front"""
    o = [box(x - 0.17, x + 0.17, y - 0.02, y + 0.17, z - 0.22, z, 0.025, name="lamp box")]
    for i in (-0.085, 0.085):
        o.append(turned([(z - 0.005, 0.066), (z + 0.022, 0.066), (z + 0.022, 0.052), (z + 0.01, 0)], 8, at=(x + i, y + 0.085, 0), cls=["black", "black", "lamp"], share="lamp", name="lamp"))
    o.append(box(x + 0.20 * sd, x + 0.28 * sd, y - 0.02, y + 0.085, z - 0.14, z - 0.02, cls="amber", name="marker"))
    if guard:
        g = [(x - 0.235 * sd, y - 0.03, z + 0.07), (x - 0.235 * sd, y + 0.21, z + 0.03), (x + 0.31 * sd, y + 0.21, z + 0.03), (x + 0.31 * sd, y - 0.03, z + 0.07)]
        o.append(pipe(g, 0.014, 5, name="guard"))
    return o


def tail_lamps(sd, x, y, z):
    w = 0.19
    return [
        box((x - w) * sd, (x + w) * sd, y - 0.075, y + 0.075, z - 0.03, z + 0.05, 0.015, name="lamp bed"),
        box((x - w + 0.03) * sd, (x - 0.01) * sd, y - 0.045, y + 0.045, z - 0.055, z - 0.02, cls="red", name="tail lamp"),
        box((x + 0.02) * sd, (x + w - 0.03) * sd, y - 0.045, y + 0.045, z - 0.055, z - 0.02, cls="amber", name="tail lamp"),
    ]


def tow_eye(x, y, z, w):
    """w: 1 looks ahead, -1 back"""
    return [
        slab([(z - 0.12 * w, y - 0.10), (z + 0.13 * w, y - 0.05), (z + 0.17 * w, y + 0.02), (z + 0.13 * w, y + 0.09), (z - 0.06 * w, y + 0.12)], x - 0.035, x + 0.035, name="eye"),
        pipe([(x + 0.055, y, z + 0.10 * w), (x + 0.06, y - 0.12, z + 0.13 * w), (x, y - 0.18, z + 0.14 * w), (x - 0.06, y - 0.12, z + 0.13 * w), (x - 0.055, y, z + 0.10 * w)], 0.017, 5, cls="steel", name="shackle"),
    ]


def lifting_eye(x, y, z):
    return slab([(z - 0.10, y - 0.02), (z - 0.055, y + 0.075), (z + 0.055, y + 0.075), (z + 0.10, y - 0.02)], x - 0.0125, x + 0.0125, name="lifting eye", share="lifting eye")
