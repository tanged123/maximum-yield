"""Land cruiser, our own design: 42 metres of armour on four track units, two railgun turrets, missile cells and guns all round.

Everything here is three times as coarse as on a tank, the paint too, or its sheet would be as large as a ship's."""

import numpy as np
from fittings import *
from kit import *

PIVOT = 2.60
REACH = 3.2
DECK, ROOF, TOP = 6.60, 9.30, 11.90
FORE, AFT = 11.0, -13.6  # where the turrets stand
TRUNNION, MUZZLE = 1.62, 9.4  # over the deck; ahead of the turret's middle
PODS = (10.4, -12.4)
TRACKS = (6.42, 8.16)
HALF = 0.74
CORNERS = ((3.55, 5.0), (3.55, -5.4))  # the small guns' places on the citadel, right side
LASER = (0.0, 7.05)
# where its parts turn, over the ground
TURNS = dict(turret=(0, DECK, FORE), gun=(0, DECK + TRUNNION, FORE), turret_aft=(0, DECK, AFT), gun_aft=(0, DECK + TRUNNION, AFT), radar=(0, 14.18, 1.6), laser=(LASER[0], 9.45, LASER[1] - 0.1), laser_gun=(LASER[0], 9.45, LASER[1] - 0.1))
for _i, (_x, _z) in enumerate(CORNERS):
    for _side, _s in (("L", -1), ("R", 1)):
        TURNS[f"ciws{_i}{_side}"] = (_x * _s, ROOF + 0.10, _z)
        TURNS[f"ciws{_i}{_side}_gun"] = (_x * _s, ROOF + 1.22, _z)
SHOTS = [(-0.62, 0, MUZZLE), (0.62, 0, MUZZLE)]
FAR = dict(chassis=2400, turret=190, gun=120, turret_aft=190, gun_aft=120, radar=30)
SOLID = ("turret", "gun", "turret_aft", "gun_aft")
# the hull's shapes for hits, by the middles of its faces
BLOCKS = {
    "chassis": lambda c: (c[:, 1] < DECK + 0.4) & (np.abs(c[:, 0]) < 5.3),
    "waist": lambda c: (c[:, 1] < 7.3) & (np.abs(c[:, 0]) < 7.4) & (np.abs(c[:, 2] + 0.95) < 3.6),
    "citadel": lambda c: (c[:, 1] > DECK) & (c[:, 1] < TOP) & (np.abs(c[:, 0]) < 4.4) & (np.abs(c[:, 2]) < 8.5),
}
for _i, _z in enumerate(PODS):
    for _side, _s in (("L", -1), ("R", 1)):
        BLOCKS[f"track unit {_i}{_side}"] = lambda c, z=_z, s=_s: (c[:, 0] * s > 5.4) & (np.abs(c[:, 2] - z) < 8.2)
UP, AHEAD, BACK = (0, 1, 0), (0, 0, 1), (0, 0, -1)
SIDE = "primeva"


def sym(pts):
    return [(x * s, y, z) for s in (L, R) for x, y, z in pts]


def pair(p, share=None):
    """a piece and its mirror image, on one place of the sheet"""
    p.share = share or p.share or "%s %.2f %.2f" % (p.name, *p.v.mean(0)[1:])
    return [p, p.mirrored()]


def bar(path, r=0.05, n=4, **k):
    k.setdefault("cls", "steel")
    return pipe(path, r, n, **k)


# ---- track units ----


def pod(zc, front):
    """one unit on the right: seven wheels, two belts, an armoured roof, skirts and the arm that holds it"""
    o = []
    zs = zc + np.linspace(-4.35, 4.35, 6)
    n = "pod" + ("F" if front else "A")
    for a in TRACKS:
        for z in zs:
            o += road_wheel(R, z, 0.98, 0.80, a, HALF, "wheel" if a == TRACKS[1] else "wheel i", 14)[: 2 if a == TRACKS[1] else 1]
        for z in (zc - 6.15, zc + 6.15):
            o += road_wheel(R, z, 1.72, 0.66, a, HALF, "idler" if a == TRACKS[1] else "idler i", 12)[: 2 if a == TRACKS[1] else 1]
    x0, x1 = 5.45, 9.02
    # the roof: a thick slab with slanted ends, and a raised block that hides the drive
    o.append(hull([(x, y, zc + z) for x in (x0, x1) for y, z in ((2.62, 7.55), (3.28, 7.75), (3.95, 6.3), (3.95, -6.3), (3.28, -7.75), (2.62, -7.55))], name="pod roof", share="pod roof"))
    o.append(hull([(x, 3.9, zc + z) for x in (5.75, 8.75) for z in (-4.4, 4.4)] + [(x, 5.0, zc + z) for x in (6.05, 8.1) for z in (-3.2, 3.2)], name="drive block", share="drive block"))
    for z in (-7.62, 7.62):
        w = 1 if z > 0 else -1
        o.append(hull([(x, y, zc + z + q * w) for x in (x0 + 0.15, x1 - 0.15) for y, q in ((2.64, -0.05), (2.64, 0.02), (1.60, 0.20), (1.60, 0.12))], cls="rubber", name="mud flap", share="mud flap %d" % w))
    # skirts: five heavy plates, hung with a gap between
    cuts = np.linspace(-6.5, 6.5, 6)
    for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
        P = [(a + 0.05, 1.62), (b - 0.05, 1.62), (b - 0.05, 3.42), (a + 0.05, 3.42)]
        if i == 0:
            P = [(a + 0.9, 1.62)] + P[1:] + [(a - 0.55, 2.75)]
        if i == 4:
            P = [P[0], (b - 0.9, 1.62), (b + 0.55, 2.75)] + P[2:]
        c = np.mean(P, 0)
        o.append(hull([(9.0, y, zc + z) for z, y in P] + [(9.32, c[1] + (y - c[1]) * 0.86, zc + c[0] + (z - c[0]) * 0.92) for z, y in P], name="skirt %d" % i, share="skirt %d" % i if i in (0, 4) else "skirt mid"))
    # what stands on the roof: a hatch, a cooling grille, lifting eyes, a ladder
    o.append(box(6.35, 7.80, 4.98, 5.14, zc - 2.6, zc + 0.4, 0.05, cls="grille", name="pod grille", share="pod grille"))
    o.append(turned([(3.93, 0.48), (4.06, 0.46), (4.12, 0.38), (4.12, 0)], 14, "y", (7.25, 0, zc + 5.35), name="hatch", share="pod hatch"))
    for z in (-5.7, 5.9):
        for x in (5.9, 8.6):
            o.append(slab([(zc + z - 0.30, 3.9), (zc + z - 0.15, 4.2), (zc + z + 0.15, 4.2), (zc + z + 0.30, 3.9)], x - 0.04, x + 0.04, name="eye", share="pod eye"))
    o.append(box(8.2, 8.95, 3.93, 4.35, zc - 5.0, zc - 3.9, 0.05, name="pod box", share="pod box"))
    o.append(box(8.2, 8.95, 3.93, 4.35, zc + 3.4, zc + 5.0, 0.05, name="pod box", share="pod box 2"))
    # lamps in front, or behind
    w = 1 if front else -1
    for x in (5.9, 8.2):
        o.append(box(x, x + 0.46, 2.86, 3.14, zc + w * 7.58, zc + w * 7.72, 0.0, cls="lamp" if front else "red", name="pod lamp", share="pod lamp" + n))
    # the arm to the hull with its two rams
    o.append(hull([(x, y, zc + z) for x, y, z in ((4.0, 2.7, -1.9), (4.0, 5.7, -1.9), (4.0, 2.7, 1.9), (4.0, 5.7, 1.9), (6.3, 3.6, -1.3), (6.3, 4.9, -1.3), (6.3, 3.6, 1.3), (6.3, 4.9, 1.3))], name="arm", share="arm"))
    o.append(turned([(-1.62, 0.0), (-1.62, 0.62), (1.62, 0.62), (1.62, 0)], 14, at=(5.55, 4.55, zc), cls="steel", name="pivot", share="pivot"))
    for z in (-2.55, 2.55):
        o.append(pipe([(4.2, 5.75, zc + z), (5.1, 5.05, zc + z)], 0.21, 8, name="ram", cls="armour", share="ram"))
        o.append(pipe([(5.0, 5.13, zc + z), (6.0, 4.35, zc + z)], 0.12, 8, cls="steel", name="rod", share="rod"))
    return o


def belts():
    path = [wrap([(c + 6.15, 1.72, 0.76), (c + 4.35, 0.98, 0.90), (c - 4.35, 0.98, 0.90), (c - 6.15, 1.72, 0.76)]) for c in PODS]
    return dict(path=path, x=TRACKS, half=HALF, scale=2.6)


# ---- the hull ----


def flank(z0, z1, name, x=(4.05, 5.25, 4.35), y=(2.4, 4.75, DECK)):
    """a block of side armour on the right"""
    a = 0.06
    return hull([(q, w, z) for z in (z0 + a, z1 - a) for q, w in ((x[0] - 0.5, y[0]), (x[0], y[0]), (x[1], y[1] - 0.35), (x[1], y[1]), (x[2], y[2] - 0.12), (x[2] - 0.6, y[2] - 0.12))], name=name)


def body():
    o = []
    # one long core with a raked bow; the plates hang on it
    o.append(hull(sym([(2.6, 1.9, 13.0), (4.4, 4.4, 14.6), (3.9, DECK, 15.6), (1.5, 6.75, 20.6), (0.9, 4.7, 19.4), (1.2, 2.2, 16.0), (2.6, 1.9, -17.0), (4.4, 4.4, -18.6), (3.9, DECK, -19.4), (3.2, 5.9, -20.6), (2.6, 3.0, -19.6)]), name="tub"))
    # plates of the bow
    for k, (x0, z0, x1, z1) in enumerate(((1.60, 20.15, 2.85, 17.75), (2.92, 17.62, 3.92, 15.70))):
        n = np.array([z0 - z1, 0, x1 - x0]) / np.hypot(z0 - z1, x1 - x0)
        P = [(x0, 6.62, z0), (x1, 6.52, z1), (x0 * 0.78 + 0.05, 5.15, z0 - 0.55), (x1 + 0.12, 4.85, z1 - 0.35)]
        o += pair(hull([np.array(p) + n * t for p in P for t in (-0.25, 0.16)], name="bow plate %d" % k))
    o += pair(hull([(x, y, z) for x, y, z in ((0.9, 4.6, 19.45), (1.35, 2.35, 16.4), (2.8, 2.0, 13.4), (4.35, 4.45, 14.8), (1.05, 4.75, 19.75), (1.5, 2.1, 16.6), (2.9, 1.8, 13.4), (4.55, 4.45, 14.9))], name="chin plate"))
    # flanks: over the arms they are short, between the track units they come down
    for i, (a, b) in enumerate(((14.3, 11.3), (11.3, 8.3), (8.3, 5.3))):
        p = flank(b, a, "flank up %d" % i, (4.30, 5.05, 4.25), (5.55, 6.0, DECK))
        o += pair(p) if i != 1 else [p.copy(share="number R"), p.mirrored(share="number L")]  # the number must not be mirrored
    for i, (a, b) in enumerate(((-7.2, -10.3), (-10.3, -13.4), (-13.4, -16.5), (-16.5, -18.8))):
        o += pair(flank(b, a, "flank up %d" % (i + 3), (4.30, 5.05, 4.25), (5.55, 6.0, DECK)))
    # the waist: a wide block with doors, where the crew goes in
    o += pair(hull([(x, y, z) for z, k in ((2.55, 0), (1.9, 1), (-4.45, 0), (-3.8, 1)) for x, y in ([(3.6, 2.25), (6.4, 2.25), (6.4, 5.4), (4.4, 6.9)] if not k else [(7.3, 2.45), (7.3, 5.0), (4.6, 7.15)])], name="waist"))
    for i, z in enumerate((0.95, -2.85)):
        o += pair(box(7.26, 7.42, 2.62, 4.62, z - 0.62, z + 0.62, 0.05, name="crew door", share="crew door"))
        o += pair(box(7.26, 7.72, 2.30, 2.42, z - 0.80, z + 0.80, 0.0, cls="steel", name="sill", share="door sill"))
        for x in (-0.55, 0.55):
            o += pair(bar([(7.55, 2.34, z + x), (7.55, 0.75, z + x)], 0.04, name="ladder", share="ladder"))
        for y in (0.85, 1.30, 1.75):
            o += pair(box(7.52, 7.58, y - 0.03, y + 0.03, z - 0.55, z + 0.55, cls="steel", name="rung", share="rung"))
    o += pair(box(7.24, 7.44, 2.75, 4.65, -1.80, -0.10, 0.06, cls="grille", name="waist grille"))
    # deck furniture
    for z in (3.4, 7.4, -9.5, -17.6):
        o += pair(box(3.0, 3.9, DECK - 0.05, DECK + 0.30, z - 0.62, z + 0.62, 0.06, name="deck box", share="deck box"))
    for z in (16.9, 18.4):
        o += pair(turned([(DECK, 0.40), (DECK + 0.22, 0.38), (DECK + 0.28, 0.30), (DECK + 0.28, 0)], 14, "y", (1.05, 0, z), name="hatch", share="deck hatch"))
    # wells round the turrets
    for z in (FORE, AFT):
        o.append(turned([(DECK - 0.1, 3.15), (DECK + 0.30, 3.05), (DECK + 0.30, 2.5)], 28, "y", (0, 0, z), name="barbette", share="barbette"))
    # railings
    for path in ([(3.75, 15.4), (2.55, 17.8), (1.35, 20.2)], [(4.0, 4.8), (4.0, 9.8), (4.0, 14.4)], [(3.95, -8.6), (3.95, -13.6), (3.95, -18.8)]):
        for h in (0.55, 1.05):
            o += pair(bar([(x, DECK + h, z) for x, z in path], 0.035, name="railing"))
        for (xa, za), (xb, zb) in zip(path, path[1:]):
            for t in (0.02, 0.35, 0.68):
                x, z = xa + (xb - xa) * t, za + (zb - za) * t
                o += pair(bar([(x, DECK - 0.1, z), (x, DECK + 1.05, z)], 0.035, name="rail post", share="rail post"))
    # tow hooks as large as a man, searchlights
    o += pair(slab([(19.3, 4.2), (20.15, 4.35), (20.35, 4.75), (20.1, 5.1), (19.4, 5.2)], 0.42, 0.60, cls="steel", name="tow hook"))
    o += pair(box(1.90, 2.70, 5.62, 6.0, 18.8, 19.15, 0.05, name="lamp box"))
    o += pair(box(2.0, 2.62, 5.68, 5.94, 19.1, 19.19, cls="lamp", name="headlamp"))
    o.append(box(-2.4, 2.4, 3.3, 5.6, -20.75, -19.9, 0.10, name="stern plate"))
    o += pair(box(2.6, 3.1, 5.0, 5.4, -20.72, -20.3, 0.03, cls="red", name="stern lamp"))
    return o


def island():
    """citadel, bridge, stacks and mast"""
    o = [hull(sym([(4.25, DECK - 0.1, 6.6), (3.6, DECK - 0.1, 8.4), (4.25, DECK - 0.1, -7.6), (3.5, DECK - 0.1, -8.3), (3.55, ROOF, 5.4), (2.9, ROOF, 6.5), (3.55, ROOF, -6.8), (3.0, ROOF, -7.3)]), name="citadel")]
    for i, (a, b) in enumerate(((4.7, 2.0), (1.8, -0.9), (-1.1, -3.8), (-4.0, -6.7))):
        n = np.array([2.8, 0.7]) / np.hypot(2.8, 0.7)
        P = [(4.12, 7.1), (3.68, 8.95)]
        o += pair(hull([(x + n[0] * t, y + n[1] * t, z) for x, y in P for t in (-0.1, 0.17) for z in ((a, b) if t < 0 else (a - 0.12, b + 0.12))], name="citadel plate %d" % i, share="citadel plate"))
    # the bridge: a wedge with one band of windows
    o.append(hull(sym([(2.55, ROOF - 0.05, 4.9), (2.0, ROOF - 0.05, 5.9), (2.55, ROOF - 0.05, 0.2), (2.75, 10.55, 5.3), (2.1, 10.55, 6.35), (2.75, 10.55, 0.0), (2.35, 11.35, 4.8), (1.8, 11.35, 5.7), (2.35, 11.35, 0.2), (1.9, TOP - 0.1, 3.9), (1.9, TOP - 0.1, 0.5), (1.4, TOP - 0.1, 4.6)]), name="bridge"))
    A, B = 10.62, 11.27
    t = (B - 10.55) / 0.8
    s0 = (A - 10.55) / 0.8
    lerp = lambda p, q, k: tuple(np.array(p) * (1 - k) + np.array(q) * k)
    low = [(2.1, 6.35), (2.75, 5.3), (2.75, 0.0)]
    high = [(1.8, 5.7), (2.35, 4.8), (2.35, 0.2)]
    for i, w in enumerate((-1.36, -0.02, 1.32)):  # in front
        a, b = lerp(low[0], high[0], s0), lerp(low[0], high[0], t)
        o.append(hull([(w + x, y, z + d) for y, (_, z) in ((A, a), (B, b)) for x in ((0.06, 1.26) if y == A else (0.10, 1.22)) for d in (-0.05, 0.05)], cls="pane", name="bridge window", share="bridge window").moved((-0.64, 0, 0)))
    for j, cells in ((0, 1), (1, 3)):
        for c in range(cells):
            f0, f1 = (c + 0.10) / cells if cells == 1 else (c + 0.06) / 4.6, (c + 0.90) / cells if cells == 1 else (c + 0.94) / 4.6
            P = []
            for y, k in ((A, s0), (B, t)):
                p, q = lerp(low[j], high[j], k), lerp(low[j + 1], high[j + 1], k)
                n = np.array([p[1] - q[1], q[0] - p[0]])
                n = n / np.linalg.norm(n)
                P += [(*(np.array(lerp(p, q, f)) + n * d)[:1], y, (np.array(lerp(p, q, f)) + n * d)[1]) for f in (f0, f1) for d in (-0.05, 0.05)]
            o += pair(hull(P, cls="pane", name="bridge window"))
    o.append(hull(sym([(1.75, 11.33, 5.65), (1.95, 11.43, 6.45), (2.4, 11.33, 4.75), (2.6, 11.43, 5.25), (1.75, 11.45, 5.6), (1.95, 11.50, 6.45), (2.4, 11.45, 4.7), (2.6, 11.50, 5.25)]), name="visor"))
    # stacks, leaning back
    o += pair(hull([(x, y, z) for x0, x1, y, a, b in ((1.0, 2.3, ROOF - 0.1, -1.2, -3.0), (1.15, 2.1, 12.2, -2.0, -3.4)) for x in (x0, x1) for z in (a, b)], name="stack"))
    o += pair(box(1.10, 2.15, 12.15, 12.42, -3.48, -1.92, 0.05, cls="steel", name="stack rim"))
    for z in (-2.35, -3.05):
        o += pair(turned([(12.40, 0.27), (12.72, 0.25), (12.72, 0.19), (12.5, 0)], 10, "y", (1.62, 0, z), cls=["steel", "steel", "black"], name="stack pipe", share="stack pipe"))
    # the mast: a closed tower with radar faces on its slants
    q = lambda r, y, z: [(np.cos(a) * r, y, z + np.sin(a) * r) for a in np.radians(np.arange(8) * 45 + 22.5)]
    o.append(hull(q(1.45, TOP - 0.2, 1.9) + q(0.85, 14.1, 1.6), name="mast"))
    for i, a in enumerate((45, -45)):
        o += pair(box(-0.42, 0.42, -0.62, 0.62, 0.0, 0.09, 0.0, cls="face", name="radar face").moved(turn=rot("x", -15)).moved((0, 13.0, 1.13), None).moved((0, 0, 1.75), rot("y", a), (0, 0, 0)), "radar face %d" % i)
    o.append(box(-0.9, 0.9, 14.05, 14.18, 0.8, 2.4, 0.03, name="mast table"))
    for x, z in ((1.7, 0.9),):
        o += pair(turned([(TOP - 0.15, 0.30), (12.25, 0.28)] + [(12.55 + np.sin(np.radians(v)) * 0.42, max(np.cos(np.radians(v)) * 0.42, 0)) for v in np.linspace(-40, 90, 6)], 14, "y", (x, 0, z), cls=["steel"] * 2 + ["dome"] * 5, name="dome", smooth=50, share="dome"))
    for x, z, h in ((2.2, 3.3, 3.4), (0.75, 0.75, 1.9)):
        y = TOP - 0.3 if z > 2 else 14.1
        o += pair(turned([(y, 0.09), (y + 0.5, 0.08), (y + 0.52, 0.045), (y + h, 0.02)], 5, "y", (x, 0, z), cls=["armour", "black", "black"], name="aerial"))
    # missile cells, sunk in a thick block behind the stacks
    o.append(box(-2.3, 2.3, ROOF - 0.05, ROOF + 0.42, -6.75, -3.95, 0.08, name="cell block"))
    for i in range(6):
        for j in range(4):
            x, z = -1.80 + i * 0.72, -6.36 + j * 0.67  # LandCruiser in Build.LandCruiser.cs launches from here
            o.append(box(x - 0.29, x + 0.29, ROOF + 0.40, ROOF + 0.49, z - 0.27, z + 0.27, 0.02, name="cell", share="cell"))
    # platforms of the small guns, with an armoured foot
    for x, z in CORNERS:
        o += pair(turned([(8.1, 0.35), (ROOF - 0.12, 1.12), (ROOF + 0.10, 1.12), (ROOF + 0.10, 0.6)], 14, "y", (x, 0, z), name="platform", share="platform"))
    # smoke launchers under the bridge, a railing on the citadel, the laser's foot
    for i in range(3):
        o += pair(turned([(0, 0.13), (0.62, 0.13), (0.62, 0.10), (0.35, 0)], 8, cls=["armour", "armour", "black"], name="smoke tube", share="big tube").moved((2.55 + i * 0.02, ROOF + 0.28, 3.9 - i * 0.42), rot("y", 55 + i * 9) @ rot("x", -28)))
    for h in (0.5, 0.95):
        o += pair(bar([(3.3, ROOF + h, 3.6), (3.3, ROOF + h, -3.9)], 0.03, name="railing"))
    for z in (3.6, 1.6, -0.4, -2.3, -3.9):
        o += pair(bar([(3.3, ROOF - 0.05, z), (3.3, ROOF + 0.95, z)], 0.03, name="rail post", share="rail post i"))
    o.append(hull(sym([(1.15, DECK + 0.1, 8.2), (1.15, 8.55, 7.4), (0.9, 8.55, 6.4), (1.3, 8.0, 6.4)]), name="laser foot"))
    o += pair(box(4.02, 4.2, 6.66, 7.95, 5.0, 6.0, 0.04, name="island door").moved((-0.05, 0, 0), rot("z", 9), (4.0, 6.66, 5.5)))
    return o


# ---- weapons ----


def turret(z, w):
    """w: 1 looks ahead, -1 back"""
    y = DECK + 0.32
    P = sym([(1.3, y, 3.0), (2.55, y, 1.6), (2.95, y, -0.9), (2.45, y, -2.75), (1.1, y + 1.95, 1.0), (1.75, y + 2.05, 0.4), (2.1, y + 2.10, -1.0), (1.8, y + 2.05, -2.4), (1.3, y + 0.75, 3.35), (2.75, y + 0.75, 1.75), (3.1, y + 0.75, -0.9), (2.55, y + 0.75, -2.95)])
    o = [hull(P, name="turret")]
    o += pair(hull([(x, y + h, q) for x, h, q in ((1.35, 0.15, 3.35), (2.75, 0.15, 2.0), (1.4, 0.85, 3.65), (2.95, 0.85, 2.05), (1.2, 1.80, 1.5), (1.85, 1.9, 0.95), (1.35, 0.15, 2.9), (2.6, 0.15, 1.6), (1.2, 1.7, 1.0), (1.8, 1.8, 0.5))], name="turret cheek"), "turret cheek")
    for i, (a, b) in enumerate(((1.35, -0.55), (-0.70, -2.55))):
        o += pair(hull([(x, y + h, q) for q in (a, b) for x, h in ((2.8, 0.18), (3.28, 0.75), (2.25, 1.98), (2.95, 0.18), (3.1, 0.75), (2.1, 1.9))], name="turret flank %d" % i), "turret flank %d" % i)
    o.append(box(-1.7, 1.7, y + 0.25, y + 1.65, -3.7, -2.6, 0.12, name="capacitors"))
    for x in (-1.15, -0.38, 0.38, 1.15):
        o.append(box(x - 0.28, x + 0.28, y + 1.6, y + 1.8, -3.55, -2.75, 0.04, cls="grille", name="fins", share="fins"))
    o += [q for q in sight_box(-2.0, -1.0, y + 1.95, y + 2.75, -1.6, -0.3, 1)]
    o.append(turned([(y + 2.0, 0.50), (y + 2.2, 0.47), (y + 2.28, 0.36), (y + 2.28, 0)], 14, "y", (0.9, 0, -1.4), name="hatch", share="turret hatch"))
    for i in range(3):
        o += pair(turned([(0, 0.12), (0.55, 0.12), (0.55, 0.09), (0.3, 0)], 8, cls=["armour", "armour", "black"], name="smoke tube", share="turret tube").moved((2.55 - i * 0.02, y + 1.72, 0.2 - i * 0.40), rot("y", 40 + 12 * i) @ rot("x", -25)), "turret tube %d" % i)
    o += pair(turned([(y + 1.9, 0.08), (y + 2.3, 0.07), (y + 2.32, 0.04), (y + 5.0, 0.02)], 5, "y", (1.5, 0, -2.2), cls=["armour", "black", "black"], name="aerial"), "turret aerial")
    return [q.moved((0, 0, z), rot("y", 0 if w > 0 else 180)) for q in o]


def guns(z, w):
    """two railguns: a pair of rails each, held apart by coils"""
    y = DECK + TRUNNION
    o = [hull([(x, y + h, q) for x in (-1.15, 1.15) for h, q in ((-0.72, 2.6), (-0.60, 3.55), (0.30, 3.60), (0.62, 2.9), (0.80, 1.2), (-0.72, 1.6))], name="mantlet")]
    for s in (L, R):
        x = 0.62 * s
        for h in (-0.19, 0.19):
            o.append(box(x - 0.17, x + 0.17, y + h - 0.085, y + h + 0.085, 3.0, MUZZLE, 0.0, cls="gunmetal", name="rail", share="rail"))
        o.append(box(x - 0.09, x + 0.09, y - 0.12, y + 0.12, 3.0, MUZZLE - 0.5, 0.0, cls="black", name="bore", share="bore"))
        o.append(hull([(x + a, y + b, q) for a in (-0.36, 0.36) for b in (-0.40, 0.40) for q in (3.4, 4.6)] + [(x + a, y + b, q) for a in (-0.27, 0.27) for b in (-0.33, 0.33) for q in (3.3, 5.0)], name="breech", share="breech"))
        for q in np.linspace(5.55, MUZZLE - 0.75, 5):
            o.append(hull([(x + a, y + b, q + c) for a, b in ((0.30, 0.22), (0.30, -0.22), (-0.30, 0.22), (-0.30, -0.22), (0.17, 0.36), (0.17, -0.36), (-0.17, 0.36), (-0.17, -0.36)) for c in (-0.16, 0.16)], name="coil", share="coil"))
        o.append(hull([(x + a, y + b, q) for a in (-0.27, 0.27) for b in (-0.34, 0.34) for q in (MUZZLE - 0.36, MUZZLE - 0.05)], cls="steel", name="muzzle", share="muzzle"))
        o.append(bar([(x, y + 0.42, 4.6), (x, y + 0.46, 5.5), (x, y + 0.40, MUZZLE - 0.7)], 0.05, 5, cls="cable", name="cable", share="gun cable"))
    return [q.moved((0, 0, z), rot("y", 0 if w > 0 else 180)) for q in o]


def ciws(x, z, s):
    y = ROOF + 0.10
    o = [turned([(y, 0.72), (y + 0.22, 0.70), (y + 0.24, 0.55), (y + 0.40, 0.55)], 14, "y", name="ciws foot", share="ciws foot")]
    o.append(hull(sym([(0.50, y + 0.38, 0.55), (0.62, y + 0.38, -0.70), (0.50, y + 0.72, 0.62), (0.62, y + 0.72, -0.78), (0.40, y + 0.80, 0.4), (0.50, y + 0.85, -0.6)]), name="ciws table", share="ciws table"))
    for q in (L, R):
        o.append(slab([(-0.42, y + 0.7), (0.34, y + 0.7), (0.22, y + 1.55), (-0.30, y + 1.55)], 0.36 * q, 0.56 * q, name="ciws arm", share="ciws arm %d" % q))
    o.append(turned([(y + 1.5, 0.34), (y + 1.62, 0.36), (y + 2.05, 0.36), (y + 2.24, 0.26), (y + 2.32, 0.0)], 14, "y", (0, 0, -0.22), cls=["steel", "dome", "dome", "dome"], name="ciws dome", smooth=50, share="ciws dome"))
    o.append(box(-0.37, 0.37, y + 1.42, y + 1.54, -0.55, 0.15, 0.02, name="ciws bridge", share="ciws bridge"))
    return [p.moved((x * s, 0, z)) for p in o]


def ciws_gun(x, z, s):
    y = ROOF + 1.22
    o = [box(-0.27, 0.27, y - 0.22, y + 0.24, -0.62, 0.52, 0.05, name="ciws cradle", share="ciws cradle")]
    o.append(turned([(0.5, 0.17), (0.75, 0.17), (0.77, 0.12), (2.05, 0.11), (2.05, 0.14), (2.30, 0.14), (2.30, 0.05), (2.1, 0)], 10, at=(0, y, 0), cls=["steel", "steel", "gunmetal", "steel", "steel", "black", "black"], name="ciws barrel", share="ciws barrel"))
    o.append(box(-0.20, 0.20, y + 0.22, y + 0.46, -0.05, 0.42, 0.03, name="ciws eye", share="ciws eye").paint("glass", lambda c, n: n[2] > 0.8))
    return [p.moved((x * s, 0, z)) for p in o]


def laser():
    """its fork, and the head that tilts in it"""
    y = 8.53
    o = [turned([(y, 0.72), (y + 0.16, 0.70), (y + 0.18, 0.5), (y + 0.3, 0.5)], 16, "y", name="laser foot ring", cls=["armour", "steel", "steel"])]
    for q in (L, R):
        o.append(slab([(-0.36, y + 0.25), (0.36, y + 0.25), (0.22, y + 1.15), (-0.22, y + 1.15)], 0.52 * q, 0.68 * q, name="laser arm", share="laser arm %d" % q))
    c = y + 0.92
    head = turned([(-0.55, 0.0), (-0.55, 0.34), (-0.40, 0.44), (0.42, 0.46), (0.62, 0.46), (0.62, 0.36), (0.52, 0.33), (0.52, 0)], 16, at=(0, c, 0), cls=["armour"] * 4 + ["steel", "black", "glass"], name="laser head")
    return [[p.moved((LASER[0], 0, LASER[1] - 0.1)) for p in q] for q in (o, [head])]


def radar():
    y = 14.18
    o = [turned([(y, 0.22), (y + 0.35, 0.20)], 10, "y", (0, 0, 1.6), cls="steel", name="radar foot")]
    o.append(hull([(x, y + h, 1.6 + q) for x, h, q in ((1.55, 0.45, 0.16), (1.55, 1.05, 0.02), (-1.55, 0.45, 0.16), (-1.55, 1.05, 0.02), (1.3, 0.32, 0.18), (1.3, 1.16, 0.0), (-1.3, 0.32, 0.18), (-1.3, 1.16, 0.0), (1.2, 0.4, -0.1), (1.2, 0.95, -0.2), (-1.2, 0.4, -0.1), (-1.2, 0.95, -0.2))], name="radar panel"))
    n = np.array([0, 0.225, 0.974])
    o.append(hull([np.array((x, y + h, 1.6 + 0.16 - (h - 0.45) * 0.233)) + n * t for x in (-1.4, 1.4) for h in (0.44, 1.04) for t in (0.0, 0.05)], cls="face", name="radar front"))
    return o


def parts():
    o = body() + island()
    for i, z in enumerate(PODS):
        for p in pod(z, i == 0):
            o += pair(p, (p.share or p.name) + "~")
    d = dict(chassis=o, turret=turret(FORE, 1), gun=guns(FORE, 1), turret_aft=turret(AFT, -1), gun_aft=guns(AFT, -1), radar=radar())
    d["laser"], d["laser_gun"] = laser()
    for i, (x, z) in enumerate(CORNERS):
        for s in (L, R):
            d["ciws%d%s" % (i, "LR"[s > 0])] = ciws(x, z, s)
            d["ciws%d%s_gun" % (i, "LR"[s > 0])] = ciws_gun(x, z, s)
    return d, belts()


def face(p, name, way, up, share=1.0, **k):
    """marks every flat face of the pieces of that name that looks a certain way: gives middle, direction, width, height"""
    way = np.asarray(way, float)
    for q in p.pieces:
        if q.name != name:
            continue
        for f in q.f:
            v = q.v[f]
            n = newell(v)
            if n @ way < 0.8:
                continue
            r = np.cross(n, up)
            r /= np.linalg.norm(r)
            u = np.cross(r, n)
            c = (v @ r).max() + (v @ r).min(), (v @ u).max() + (v @ u).min()
            yield r * c[0] / 2 + u * c[1] / 2 + n * (v[0] @ n), n, np.ptp(v @ r), np.ptp(v @ u)


def look(p):
    p.scale = 3.0
    coat(p, dict(cell=0.50, much=0.24, size=3.4))
    p.put(p.kind("dome"), p.k["pale"] * 0.75 + p.k["base"] * 0.25, 0.4)
    p.put(p.kind("face"), np.array([58, 60, 58]) / 255, 0.35)
    p.painted = np.maximum(p.painted, p.kind("dome", "face") * 0.4)
    yellow = np.array([206, 150, 32]) / 255
    p.studs("wheel", 12, 0.47, 0.05, 5)
    b = dict(bolts=0.42)
    on = lambda n, d=0.06: dict(only=p.named(n), depth=d)
    # deck: a grid of plates, and stripes round the guns
    for z in np.arange(-18.0, 16.0, 3.0):
        for x in (-2.0, 2.0):
            p.panel((x, DECK, z), UP, AHEAD, 3.6, 2.7, 0.15, bolts=0.5, **on("tub", 0.2))
    q = np.where(p.named("barbette") & (p.N[:, 1] > 0.3))[0]
    p.put(((np.arctan2(p.P[q, 0], p.P[q, 2] - np.where(p.P[q, 2] > 0, FORE, AFT)) * 14 / np.pi) % 1 < 0.5) * 0.7, yellow, at=q)
    for q in p.pieces:  # one frame on each main face of the armour
        w = q.name.split()[0]
        if q.name in ("citadel", "tub", "bridge", "mast", "turret", "platform") or w not in ("flank", "skirt", "bow", "chin", "waist", "citadel", "turret", "drive", "arm", "stack", "pod", "cell", "mantlet", "capacitors", "deck", "stern", "laser", "breech", "crew", "island"):
            continue
        if w == "stack" and q.name != "stack" or q.name in ("pod grille", "pod lamp") or q.name.startswith("turret hatch"):
            continue
        for f in q.f:
            v = q.v[f]
            n = newell(v)
            up = UP if abs(n[1]) < 0.85 else AHEAD
            r = np.cross(n, up)
            r /= np.linalg.norm(r)
            u = np.cross(r, n)
            a, h = np.ptp(v @ r), np.ptp(v @ u)
            if min(a, h) < 0.42:
                continue
            c = v.mean(0)
            i = 0.13 if min(a, h) < 1.2 else 0.22
            if len(f) == 4:
                p.panel(c, n, up, a * 0.94 - 2 * i, h * 0.94 - 2 * i, 0.08, bolts=0.42 if min(a, h) > 0.9 else 0, **on(q.name))
    for s in (L, R):
        for c, n, w, h in face(p, "flank up 1", (0.7 * s, 0.7, 0), UP):
            p.text("31", c, n, UP, 0.55, "pale", **on("flank up 1"))
        for c, n, w, h in face(p, "waist", (s, 0, 0), UP):
            p.panel(c, n, UP, w - 0.5, h - 0.4, 0.15, bolts=0.45, **on("waist"))
        for c, n, w, h in face(p, "waist grille", (s, 0, 0), UP):
            p.grille(c, n, UP, w - 0.25, h - 0.25, 0.16, **on("waist grille"))
        for c, n, w, h in face(p, "crew door", (s, 0, 0), UP):
            p.panel(c, n, UP, w - 0.24, h - 0.3, 0.15, "sunk", **on("crew door"))
            p.hatch(c - np.array([0, h / 2 - 0.16, 0]), n, UP, w - 0.1, 0.2, 0.2, yellow, **on("crew door"))
    for c, n, w, h in face(p, "pod grille", UP, AHEAD):
        p.grille(c, n, AHEAD, w - 0.2, h - 0.2, 0.17, **on("pod grille"))
    for c, n, w, h in face(p, "fins", UP, AHEAD):
        p.grille(c, n, AHEAD, w - 0.1, h - 0.1, 0.12, along="y", **on("fins"))
    for c, n, w, h in face(p, "cell", UP, AHEAD):
        p.hatch(c + np.array([0, 0, -0.17]), n, AHEAD, 0.4, 0.08, 0.1, yellow, **on("cell"))
    for x in (-1.2, 1.2):
        p.panel((x, ROOF, -1.0), UP, AHEAD, 2.0, 4.0, 0.15, bolts=0.5, **on("citadel"))
        p.panel((x * 0.75, TOP - 0.1, 2.0), UP, AHEAD, 1.5, 2.6, 0.12, bolts=0.4, **on("bridge", 0.1))
    for c, n, w, h in face(p, "bridge", (0, -0.45, 0.89), UP):
        p.hatch(c, n, UP, 1.8, 0.4, 0.3, "ink", v=True, **on("bridge"))
    for c, n, w, h in face(p, "turret", UP, AHEAD):
        p.panel(c, n, AHEAD, w * 0.6, h * 0.7, 0.15, bolts=0.4, **on("turret"))
    q = np.where(p.kind("face"))[0]
    a, t = p.u[q] / 0.17 % 1 - 0.5, p.v[q] / 0.17 % 1 - 0.5
    p.put((np.maximum(np.abs(a), np.abs(t)) < 0.33) * 0.5, np.array([98, 102, 98]) / 255, ht=1.5, at=q)
    # soot on the stacks
    k = p.named("stack", "stack rim", "stack pipe")
    p.put(k * np.clip((p.P[:, 1] - 10.8) / 2.0, 0, 1) * 0.75, np.array([30, 28, 27]) / 255, 0.1)
    p.finish(low=0.8, high=5.5, chips=1.3, dust=0.9)
