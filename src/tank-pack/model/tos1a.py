"""TOS-1A: twenty-four short-range rockets with fuel-air warheads on a T-72 hull."""

from t72 import *

TRUNNION = (1.66, -1.25)
WHERE = {}
BLOCKS = (2.62, 1.86, 1.10)
Y0, Y1, Z0, Z1, WIDE = 1.66, 2.60, -1.75, 2.00, 1.20
TUBES = [(-1.032 + i * 0.295, Y0 + 0.165 + j * 0.305) for j in range(3) for i in range(8)]


def turret():
    o = [turned([(1.28, 1.12), (1.44, 1.12), (1.50, 1.02), (1.50, 0)], 18, "y", (RING[0], 0, RING[1]), name="turntable")]
    for sd in (L, R):
        o.append(slab([(-1.55, 1.46), (-0.60, 1.46), (-1.02, 1.80), (-1.42, 1.80)], 0.52 * sd, 0.62 * sd, name="cradle"))
        o.append(turned([(-0.55, 0.055), (0.55, 0.055)], 7, cls="steel", share="ram", name="ram").moved((0.40 * sd, 1.57, 0.35), rot("x", 2)))
    # crew's sight on the left, looking past the box
    o.append(box(-1.62, -1.24, 1.40, 1.98, 0.10, 0.72, 0.03, name="sight post"))
    o += sight_box(-1.62, -1.26, 1.96, 2.30, 0.12, 0.68)
    o.append(box(-1.40, -0.60, 1.38, 1.50, 0.16, 0.66, name="arm"))
    o.append(aerial(1.02, 1.44, 0.72, 1.9))
    return o


def gun():
    """the box of tubes, which tilts about its rear"""
    o = [box(-WIDE, WIDE, Y0, Y1, Z0, Z1 - 0.10, 0.02, name="launcher")]
    for z in (Z1 - 0.10, 0.75, -0.40, Z0 + 0.05):  # frames
        o.append(box(-WIDE - 0.045, WIDE + 0.045, Y0 - 0.045, Y1 + 0.045, z - 0.05, z + 0.05, 0.015, name="frame", share="frame"))
    for x, y in TUBES:
        o.append(turned([(Z1 - 0.06, 0.132), (Z1 + 0.07, 0.132), (Z1 + 0.07, 0.112), (Z1 - 0.045, 0.112), (Z1 - 0.045, 0)], 10, at=(x, y, 0), cls=["armour", "armour", "black", "black"], share="tube mouth", name="tube mouth"))
        o.append(turned([(Z0 + 0.01, 0.12), (Z0 - 0.05, 0.11), (Z0 - 0.05, 0)], 8, at=(x, y, 0), cls=["steel", "dark"], share="tube end", name="tube end"))
    for sd in (L, R):
        for z in (-0.95, 0.2, 1.3):
            o.append(pipe([((WIDE - 0.01) * sd, 2.05, z - 0.2), ((WIDE + 0.06) * sd, 2.05, z - 0.17), ((WIDE + 0.06) * sd, 2.05, z + 0.17), ((WIDE - 0.01) * sd, 2.05, z + 0.2)], 0.013, 5, name="handle", share="handle%d" % sd))
        o.append(slab([(-1.45, 1.50), (-1.05, 1.50), (-0.95, 1.68), (-1.55, 1.68)], 0.38 * sd, 0.48 * sd, name="lug"))
    return o


def outriggers():
    o = []
    for sd in (L, R):
        o.append(slab([(-3.30, 1.02), (-3.62, 0.70), (-3.62, 0.56), (-3.50, 0.56), (-3.30, 0.78)], 1.22 * sd, 1.34 * sd, name="outrigger"))
        o.append(box(1.12 * sd, 1.44 * sd, 0.50, 0.56, -3.74, -3.40, 0.012, cls="steel", name="foot"))
    return o


def parts():
    gear, belt = running_gear()
    return dict(chassis=body("kontakt", drums=False) + skirts(BLOCKS) + outriggers() + gear, turret=turret(), gun=gun()), belt


# ---- paint ----

SIDE = "primeva"


def look(p):
    coat(p, None)
    look_hull(p, BLOCKS)
    b = p.named("launcher")
    p.put((p.named("launcher") & (p.P[:, 2] > 0.80)) * 0.5, p.k["camo"])
    for s in (L, R):
        o = dict(only=b, depth=0.04)
        for z, w in ((-1.03, 1.04), (0.175, 0.98), (1.30, 0.94)):
            for y in (1.89, 2.36):
                p.panel((WIDE * s, y, z), (s, 0, 0), UP, w, 0.40, 0.02, bolts=0.15, **o)
        p.sign("triangle", (WIDE * s, 2.36, -0.92), (s, 0, 0), UP, 0.26, "pale", **o)
        p.text("DANGER", (WIDE * s, 1.89, -1.05), (s, 0, 0), UP, 0.13, "pale", **o)
        p.text("TOS-1A", (WIDE * s, 2.36, 0.20), (s, 0, 0), UP, 0.15, "ink", **o)
        p.hatch((WIDE * s, 1.89, 1.62), (s, 0, 0), UP, 0.22, 0.34, 0.09, "pale", **o)
        for z, w in ((-1.03, 1.04), (0.175, 0.98), (1.30, 0.94)):
            p.panel((0.59 * s, Y1, z), UP, AHEAD, 1.06, w, 0.03, bolts=0.16, **o)
        p.sign("cross", (0.59 * s, Y1, 0.175), UP, AHEAD, 0.3, "ink", **o)
    # smoke of the rockets round the mouths and the rear
    z = p.P[:, 2]
    soot = np.clip((z - Z1 + 0.30) / 0.3, 0, 1) + np.clip((Z0 + 0.25 - z) / 0.25, 0, 1)
    soot = soot * (p.P[:, 1] > 1.6) * p.named("launcher", "frame", "tube mouth", "tube end")
    p.put(np.clip(soot * (0.3 + 0.7 * p.noise(0.12, 61)), 0, 0.7), np.array([44, 42, 40]) / 255, 0.1)
    p.finish(chips=1.6)
