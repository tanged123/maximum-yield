"""What the Courier and Bastion lack on the outside of the hull: a radome, window frames and posts, wipers, probes,
antennas, sensors and lights. Every part is modelled where it sits on the aircraft, x right, y forward, z up; hull.json
says where the hull is there. Parts named ...Side are for the side of growing x and are mirrored for the other one.
"""
import json
import math
import os

import bmesh
import numpy as np
from mathutils import Matrix, Vector

import fairings
from shapes import finish, lathe, material, prism, sheet, tube

LAYOUT = dict(radomeBack=31.05)
HULL = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../data/hull.json")))
ORIGIN = (0, 0, 0)


def materials():
    material("skin", (.13, .14, .155), .5)      # painted by the livery
    material("radome", (.085, .09, .096), .55)
    material("seal", (.045, .046, .048), .7)
    material("frame", (.045, .047, .05), .5, .2)
    material("steel", (.42, .43, .44), .3, .9)
    material("antenna", (.10, .105, .11), .5)
    material("glass", (.02, .022, .03), .08)
    material("redlens", (.38, .02, .015), .12)
    material("strip", (.55, .60, .42), .4)
    material("dark", (.03, .03, .032), .75)


def anchor(name):
    """A place on the hull: its point, and a frame there with z out of the hull and y as far forward as it goes."""
    v = HULL["anchors"][name]
    out = Vector(v[3:]).normalized()
    if abs(v[0]) < .06:                     # on the middle line, whatever the measured triangle leans to
        v, out = [0, *v[1:]], Vector((0, out.y, out.z)).normalized()
    ahead = (Vector((0, 1, 0)) - out * out.y).normalized()
    across = ahead.cross(out)
    return Matrix.Translation(v[:3]) @ Matrix((across, ahead, out)).transposed().to_4x4()


def at(place, *objects):
    for o in objects:                       # moves the mesh itself: join keeps the first object's own frame
        o.data.transform(place)
    return list(objects)


def smooth_round(rows):
    """Radii round the nose without the small steps of the measured triangles."""
    r = np.array(rows)
    return np.maximum((np.roll(r, 1, 1) + 2 * r + np.roll(r, -1, 1)) / 4, r)


def radome(detail):
    stations, radii = np.array(HULL["noseStations"]), smooth_round(HULL["noseRadii"])
    n, axis, tip = radii.shape[1], HULL["noseAxis"], HULL["noseTip"]
    turn = (1, 2, 2)[detail]
    keep = list(range(0, len(stations), turn))
    angles = np.radians(np.arange(0, 360, 360 / n))[::turn]

    def ring(i, proud):
        return [(r * math.sin(a), stations[i] + proud * .6, axis + r * math.cos(a)) for a, r in zip(angles, radii[i][::turn] + proud)]
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in ring(0, -.01)]] + [[bm.verts.new(p) for p in ring(i, .022)] for i in keep]
    point = bm.verts.new((0, tip + .034, axis))
    for p, q in zip(rings, rings[1:]):
        for i in range(len(p)):
            bm.faces.new((p[i], p[(i + 1) % len(p)], q[(i + 1) % len(p)], q[i]))
    for i in range(len(rings[-1])):
        bm.faces.new((rings[-1][i], rings[-1][(i + 1) % len(rings[-1])], point))
    out = [finish(bm, "radome", "radome", smooth=60, facing=(0, 1, 0))]
    if detail == 2:
        return out, ORIGIN
    # strips that lead lightning to the hull
    for k in range(8):
        i = int(round((k + .5) * n / 8)) % n
        a = 2 * math.pi * i / n
        rows = []
        for s in range(1, len(stations) - 5):
            r = radii[s][i] + .028
            c = Vector((r * math.sin(a), stations[s] + .017, axis + r * math.cos(a)))
            side = Vector((math.cos(a), 0, -math.sin(a))) * .014
            rows.append([c - side, c + side])
        out.append(sheet("strip", rows, "steel", (math.sin(a), .3, math.cos(a))))
    return out, ORIGIN


def band(name, points, mat, inner, outer, height, closed):
    """A flat strip with sloping sides laid along points of the glass."""
    p, k = np.array(points)[:, :3], np.array(points)[:, 3:]
    k /= np.linalg.norm(k, axis=1, keepdims=True)
    ahead = np.roll(p, -1, 0) - np.roll(p, 1, 0)
    if not closed:
        ahead[0], ahead[-1] = p[1] - p[0], p[-1] - p[-2]
    ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
    side = np.cross(ahead, k)
    if closed and np.sum((p - p.mean(0)) * side) < 0:
        side = -side
    slope = height * .8
    section = [(-inner, -.012), (-inner + slope, height), (outer - slope, height), (outer, -.012)]
    rows = [p + side * s + k * h for s, h in section]
    rows = [np.vstack([r, r[:1]]) if closed else r for r in rows]
    bm = bmesh.new()
    n = len(p)
    grid = [[bm.verts.new(v) for v in r[:n]] for r in rows]
    for a, b in zip(grid, grid[1:]):
        for i in range(n if closed else n - 1):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    return finish(bm, name, mat, smooth=30, facing=k.mean(0))


def mirrored(points):
    return [[-x, y, z, -a, b, c] for x, y, z, a, b, c in points]


def windows(detail):
    glass, step = HULL["glass"], (1, 2, 5)[detail]
    out = [band("front", glass["front"][::step], "frame", .035, .07, .016, True)]
    for flip in (list, mirrored):
        out.append(band("side", flip(glass["side"])[::step], "frame", .035, .07, .016, True))
    middle, *others = HULL["posts"]
    out.append(band("post", middle, "frame", .05, .05, .026, False))
    for post in others:
        for flip in (list, mirrored):
            out.append(band("post", flip(post), "frame", .04, .04, .024, False))
    if detail < 2:
        for flip in (list, mirrored):
            line = flip(HULL["wiper"])
            out.append(band("blade", line, "seal", .012, .012, .035, False))
            a, b = (Vector(line[i][:3]) + Vector(line[i][3:]) * .045 for i in (0, len(line) // 2))
            out.append(tube("arm", a, b, .013, "dark", 8))
            root = Vector(line[0][3:])
            out.append(tube("pivot", a - root * .05, a + root * .02, .03, "dark", 12))
    return out, ORIGIN


def blade_antenna(name, place, height, chord, mat="antenna"):
    fin = prism(name, [(chord * .5, -.02), (-chord * .5, -.02), (-chord * .72, height), (-chord * .22, height)], "x", -.018, .018, mat, .012, 2)
    foot = prism(name, [(-.05, -chord * .62), (.05, -chord * .62), (.05, chord * .62), (-.05, chord * .62)], "z", -.02, .008, mat, .004)
    return at(place, fin, foot)


def top(detail):
    out = []
    if detail < 2:
        out += blade_antenna("blade", anchor("top1"), .36, .34) + blade_antenna("blade", anchor("top2"), .30, .30)
    # satellite dome: a long low drop
    long, wide, high = 1.5, .56, .34
    rows, across = (24, 14, 8)[detail], (20, 12, 8)[detail]
    grid = []
    for i in range(rows + 1):
        t = i / rows
        s = math.sin(math.pi * t ** .72) ** .6 if 0 < t < 1 else 0
        grid.append([(-wide * s * math.cos(math.pi * j / across), long * (1 - 2 * t), high * s * math.sin(math.pi * j / across) ** .8 - .03) for j in range(across + 1)])
    bm = bmesh.new()
    made = [[bm.verts.new(p) for p in row] for row in grid]
    for p, q in zip(made, made[1:]):
        for j in range(across):
            bm.faces.new((p[j], p[j + 1], q[j + 1], q[j]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    out += at(anchor("satcom"), finish(bm, "satcom", "radome", smooth=60, facing=(0, 0, 1)))
    if detail < 2:
        out += beacon("beacon")
        place = anchor("slip")
        out += at(place, prism("slipway", [(-.34, -.70), (.34, -.70), (.26, .70), (-.26, .70)], "z", -.03, .016, "frame", .01),
                  prism("well", [(-.20, -.46), (.20, -.46), (.15, .52), (-.15, .52)], "z", .0, .019, "dark", .004),
                  tube("socket", (0, -.30, .0), (0, -.30, .024), .085, "steel", 16))
    return out, ORIGIN


def beacon(name):
    place = anchor(name)
    return at(place, lathe("base", (0, 0, -.02), (0, 0, 1), [(0, .11), (.035, .10), (.04, 0)], "antenna", 20),
              lathe("lens", (0, 0, .02), (0, 0, 1), [(0, .075), (.05, .07), (.085, .045), (.10, 0)], "redlens", 16))


def belly(detail):
    if detail == 2:
        detail = 1
    out = blade_antenna("blade", anchor("belly2"), .30, .30)
    left, right = anchor("belly1"), anchor("belly1").copy()
    right.translation.x = -right.translation.x
    out += blade_antenna("blade", left, .24, .26) + blade_antenna("blade", right, .24, .26)
    return out, ORIGIN


def nose_side(detail):
    out, sides = [], (12, 8, 6)[detail]
    for name in ("pitotHigh", "pitotLow"):
        place = anchor(name)
        # the tube looks straight ahead, whatever way the hull slopes there
        fin = prism("mast", [(.09, -.03), (-.09, -.03), (-.03, .17), (.05, .17)], "x", -.012, .012, "antenna", .006)
        out += at(place, fin)
        head = place @ Vector((0, .01, .17))
        out.append(lathe("tube", head - Vector((0, .07, 0)), head + Vector((0, 1, 0)), [(0, 0), (0, .012), (.05, .017), (.22, .015), (.36, .009), (.36, .004), (.30, .004), (.30, 0)], "steel", sides))
    if detail < 2:
        place = anchor("vane")
        out += at(place, lathe("vane plate", (0, 0, -.01), (0, 0, 1), [(0, .085), (.018, .08), (.018, 0)], "steel", 20),
                  prism("vane", [(.03, .015), (-.09, .015), (-.13, .12), (-.03, .12)], "x", -.006, .006, "dark", .003))
    return out, ORIGIN


def sensor(place, size, detail):
    """A missile warning eye or jammer turret: a dark ball in a faired collar."""
    sides = (28, 16, 10)[detail]
    return at(place, lathe("collar", (0, 0, -.06), (0, 0, 1), [(0, size * 1.45), (.06, size * 1.40), (.06 + size * .45, size * 1.12), (.06 + size * .5, size * 1.04), (.06 + size * .38, size * .98)], "antenna", sides),
              lathe("eye", (0, 0, size * .30), (0, 0, 1), [(size * t, size * .97 * math.sqrt(max(0, 1 - t * t))) for t in (0, .3, .55, .75, .9, .97, 1)], "glass", sides))


def light_strip(name):
    """A dim green strip for flying in formation at night."""
    return at(anchor(name), prism("strip frame", [(-.075, -.62), (.075, -.62), (.075, .62), (-.075, .62)], "z", -.02, .008, "frame", .004),
              prism("strip", [(-.05, -.59), (.05, -.59), (.05, .59), (-.05, .59)], "z", -.01, .012, "strip", .003))


def front_side(detail):
    out = sensor(anchor("maw"), .13, detail)
    if detail < 2:
        out += light_strip("formation")
    return out, ORIGIN


def rear_side(detail):
    return sensor(anchor("ear"), .20, detail) + [sheet("ramp seal", fairings.ramp_seal(-15.2, -18.0, (8, 4, 2)[detail]), "seal", (.5, 0, -.8))], ORIGIN


def tail_side(detail):
    """The seal beside the cargo ramp and a light strip."""
    return [sheet("ramp seal", fairings.ramp_seal(-18.0, -24.78, (14, 7, 3)[detail]), "seal", (.5, 0, -.8))] + (light_strip("tailStrip") if detail < 2 else []), ORIGIN


def parts():
    return {"Radome": (radome, "detail"), "Windows": (windows, "detail"), "Top": (top, "detail"), "Belly": (belly, "detail"),
            "NoseSide": (nose_side, "detail"), "FrontSide": (front_side, "detail"), "RearSide": (rear_side, "detail"), "TailSide": (tail_side, "detail"), **fairings.parts()}
