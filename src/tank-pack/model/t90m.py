"""T-90M: welded turret with wedge-shaped armour in front, a cage behind, a remote machine gun."""

from t72 import *

TRUNNION = (1.73, 1.10)  # y, z of the gun's axis
ROOF = 2.12
WHERE = dict(mg=(0.50, 2.32, -0.42))  # the machine gun's foot


def _between(t, lines):
    return [np.array(a) * (1 - t) + np.array(b) * t for a, b in lines]


def wedges(sd):
    """the arrow of armour modules beside the gun: a nose edge, an upper and a lower plate"""
    lines = [((0.37, 1.60, 1.78), (1.50, 1.60, 0.72)), ((0.37, 2.06, 1.16), (1.22, 2.08, 0.24)), ((0.37, 1.40, 1.50), (1.36, 1.40, 0.50)), ((0.37, 2.02, 0.80), (1.10, 2.02, 0.10)), ((0.37, 1.42, 0.90), (1.10, 1.42, 0.20))]
    o = []
    for i, (a, b) in enumerate(((0.0, 0.33), (0.345, 0.66), (0.675, 1.0))):
        o.append(hull([p * [sd, 1, 1] for t in (a, b) for p in _between(t, lines)], name="nose %d" % i))
    return o


def turret():
    o = []
    both = lambda pts: [(x * s, y, z) for s in (L, R) for x, y, z in pts]
    o.append(hull(both([(0.35, 1.36, 1.05), (1.20, 1.36, 0.30), (1.28, 1.38, -0.55), (0.95, 1.42, -1.38), (0.35, 1.98, 0.85), (1.08, 2.03, 0.18), (1.12, 2.06, -0.55), (0.88, 2.06, -1.38),
        (0.30, ROOF, 0.35), (0.78, ROOF, -0.02), (0.80, ROOF, -1.15), (0.6, ROOF, -1.34)]), name="turret"))  # fmt: skip
    for sd in (L, R):
        o += wedges(sd)
        for i, (a, b) in enumerate(((0.16, -0.30), (-0.32, -0.78))):
            o.append(hull([(x * sd, y, z) for z in (a - 0.01, b + 0.01) for x, y in ((1.20, 1.42), (1.52, 1.46), (1.58, 1.62), (1.34, 2.07), (1.10, 2.08))], name="flank %d" % i))
        o.append(box(1.02 * sd, 1.46 * sd, 1.52, 1.98, -1.52, -0.80, 0.03, name="side bin"))
        # smoke tubes behind the wedge
        o.append(hull([(x * sd, y, z) for x, y, z in ((1.36, 2.02, 0.12), (1.36, 2.20, 0.12), (1.60, 1.78, 0.10), (1.66, 1.92, 0.06), (1.36, 2.02, -0.30), (1.36, 2.20, -0.30), (1.60, 1.78, -0.30), (1.66, 1.92, -0.30))], name="smoke block"))
        o += smoke_tubes(sd, (1.44, 2.03, 0.08), 2, 2, 30, 14, 16, (0.10, 0.11))
        o.append(aerial(0.86 * sd, 2.02, -1.22, 1.7))
        o.append(lifting_eye(0.70 * sd, ROOF - 0.02, 0.18))
    # ammunition bustle, with its lids
    o.append(box(-1.0, 1.0, 1.56, 2.07, -2.22, -1.42, 0.035, name="bustle"))
    for x in (-0.5, 0.5):
        o.append(box(x - 0.42, x + 0.42, 2.06, 2.095, -2.12, -1.52, 0.012, name="blow-off"))
    o += bars([(-1.62, -0.86), (-1.62, -2.10), (-1.28, -2.46), (1.28, -2.46), (1.62, -2.10), (1.62, -0.86)], 1.42, 1.98, 7, "turret cage")
    # sights and hatches
    o += sight_box(-0.72, -0.28, 2.02, 2.40, 0.02, 0.62)
    o += cupola(0.50, -0.42, ROOF, 0.40)
    o += hatch(-0.50, -0.42, ROOF, 0.31)
    o += panorama(0.02, -0.98, ROOF - 0.02, ROOF + 0.62, 0.17)
    o.append(turned([(ROOF - 0.04, 0.035), (ROOF + 0.42, 0.026), (ROOF + 0.42, 0.045), (ROOF + 0.54, 0.045), (ROOF + 0.56, 0)], 6, "y", (-0.62, 0, -1.12), name="wind mast"))
    o.append(turned([(1.30, 1.05), (1.38, 1.05)], 20, "y", (RING[0], 0, RING[1]), cls="dark", name="ring"))
    return o


def gun():
    y, z = TRUNNION
    o = [hull([(x * s, a, b) for s in (L, R) for x, a, b in ((0.33, 1.42, 0.85), (0.33, 1.46, 1.42), (0.24, 1.55, 1.74), (0.24, 1.90, 1.72), (0.33, 2.02, 1.36), (0.33, 2.06, 0.85))], name="mantlet")]
    o.append(turned([(1.70, 0.19), (1.90, 0.17), (1.94, 0.13)], 12, at=(0, y, 0), name="collar"))
    o.append(turned([(1.68, 0.04), (1.84, 0.04), (1.84, 0.025), (1.78, 0)], 8, at=(0.19, 1.82, 0), cls=["steel", "steel", "black"], name="coaxial port"))
    return o


def parts():
    gear, belt = running_gear()
    x, y, z = WHERE["mg"]
    return dict(chassis=body("relikt", drums=False) + skirts(cage=True) + gear, turret=turret(), gun=gun(), barrel=barrel(TRUNNION[0], 1.80, 6.10), mg=mg_mount(x, y, z), mggun=mg_gun(x, y + 0.33, z)), belt


# ---- paint ----

SIDE = "primeva"


def look(p):
    coat(p, None)
    dark(p, "nose 1", "flank 1", "side block 1", "bustle")
    look_hull(p)
    t = p.named("turret")
    for s in (L, R):
        for i, (a, b) in enumerate(((0.0, 0.33), (0.345, 0.66), (0.675, 1.0))):
            v = [q for q in p.pieces if q.name == "nose %d" % i and q.v[:, 0].mean() * s > 0][0]
            for up in (1, -1):  # upper and lower plate
                f = max(range(len(v.f)), key=lambda k: (newell(v.v[v.f[k]]) @ np.array([0.55 * s, 0.6 * up, 0.6])))
                q = v.v[v.f[f]]
                n = newell(q)
                o = dict(only=p.named("nose %d" % i), depth=0.03)
                w = np.linalg.norm(q.max(0)[[0, 2]] - q.min(0)[[0, 2]]) * 0.5
                p.panel(q.mean(0), n, UP, 0.36, 0.50 if up > 0 else 0.15, 0.02, bolts=0.12, **o)
                if up > 0 and i == 2:
                    p.sign("corners", q.mean(0), n, UP, 0.2, "pale", **o)
                if up > 0 and i == 0:
                    p.hatch(q.mean(0) + np.array([0, 0.05, -0.07]), n, UP, 0.26, 0.12, 0.07, "ink", v=True, **o)
        n = np.array([0.88 * s, 0.47, 0])
        for i, z in enumerate((-0.07, -0.55)):
            p.panel((1.46 * s, 1.845, z), n, UP, 0.34, 0.38, 0.02, bolts=0.12, only=p.named("flank %d" % i))
        b = dict(only=p.named("side bin"))
        p.panel((1.46 * s, 1.75, -1.16), (s, 0, 0), UP, 0.58, 0.32, 0.02, bolts=0.13, **b)
        p.panel((1.24 * s, 1.98, -1.16), UP, AHEAD, 0.30, 0.58, 0.02, **b)
        p.text("314", (1.46 * s, 1.75, -1.16), (s, 0, 0), UP, 0.22, "pale", **b)
        p.panel((0.52 * s, ROOF, -0.42), UP, AHEAD, 0.88, 0.92, 0.05, bolts=0.15, only=t)
        o = dict(only=p.named("blow-off"))
        p.panel((0.5 * s, 2.095, -1.82), UP, AHEAD, 0.72, 0.50, 0.03, bolts=0.12, **o)
        p.sign("triangle", (0.5 * s, 2.095, -1.82), UP, AHEAD, 0.2, "pale", **o)
        p.panel((0.5 * s, 1.80, -2.22), BACK, UP, 0.86, 0.38, 0.03, bolts=0.14, only=p.named("bustle"))
        p.panel((1.0 * s, 1.80, -1.82), (s, 0, 0), UP, 0.66, 0.38, 0.03, bolts=0.14, only=p.named("bustle"))
    look_barrel(p, TRUNNION[0], (2.3, 2.75, 3.24, 3.87, 4.5, 5.2))
    p.finish(chips=1.3)


def dark(p, *names):
    """some plates in the dark grey that the side also uses"""
    p.put(p.named(*names) * p.kind("armour") * 0.55, p.k["camo"])
