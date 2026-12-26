"""Smooth skins that fair the Courier's and Bastion's gear pods and wings into the hull, for the side of growing x. All of
it wears the livery. fittings.py builds them with its own parts. x right, y forward, z up, in metres; the origin is the
aircraft's.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Vector

from shapes import MATERIALS

HULL = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../data/hull.json")))
SIDE, POD, ROOT = HULL["side"], HULL["pod"], HULL["root"]

# The fairing swells out of the hull at FRONT, is widest between the two shoulders, and ends at TAIL. The hull comes apart
# at y 10 and -9; the fairing stays inside the first and is made in two pieces for the second.
FRONT, FRONT_SHOULDER, BACK_SHOULDER, TAIL = 9.95, 5.2, -9.4, -15.9
SPLIT = -9.0
# Some liveries have an emblem on the sheet behind this line, meant for another part. The fairing mirrors the livery there.
EMBLEM = -14.4
# The new gear has its own skin below, with the wells and doors. The fairing's edge lies over it at OPEN_BELOW from the first
# number of each pair, and slopes down to nothing (CLOSED, under the pod's belly) at the second.
OPEN_FRONT, OPEN_BACK = (4.3, 5.3), (-7.3, -9.7)
OPEN_BELOW, CLOSED = 3.32, 3.0


def between(values, at):
    """Index and share for linear reading of a sorted list."""
    at = min(max(at, values[0]), values[-1])
    i = max(j for j in range(len(values) - 1) if values[j] <= at)
    return i, (at - values[i]) / (values[i + 1] - values[i])


def table(rows, i, s, j, t):
    return (rows[i][j] * (1 - t) + rows[i][j + 1] * t) * (1 - s) + (rows[i + 1][j] * (1 - t) + rows[i + 1][j + 1] * t) * s


def hull(y, z):
    """How far the hull's side stands from the middle."""
    return table(SIDE["x"], *between(SIDE["y"], y), *between(SIDE["z"], z))


def pod(y, x, z):
    """The old pod's skin seen from its middle line towards a point: its distance and the point's."""
    dx, dz = x - POD["x"], z - POD["z"]
    ring = [row + row[:1] for row in POD["r"]]
    angle = math.degrees(math.atan2(dx, dz)) % 360 / 6
    a = min(int(angle), 59)
    i, s = between(POD["y"], y)
    # the larger of the neighbours: a straight line between two spots on a bulge would run inside it
    return max(ring[i][a], ring[i][a + 1]) if s < .02 else max(ring[k][b] for k in (i, i + 1) for b in (a, a + 1)), math.hypot(dx, dz)


def mix(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def bezier(points, n):
    out = []
    for k in range(n + 1):
        t = k / n
        w = ((1 - t) ** 3, 3 * t * (1 - t) ** 2, 3 * t * t * (1 - t), t ** 3)
        out.append((sum(a * p[0] for a, p in zip(w, points)), sum(a * p[1] for a, p in zip(w, points))))
    return out


def section(y, n):
    """The fairing's outline across the aircraft at y, as (x, z) from its upper edge on the hull round to its lower edge."""
    s = (y - FRONT_SHOULDER) / (FRONT - FRONT_SHOULDER) if y > FRONT_SHOULDER else (BACK_SHOULDER - y) / (BACK_SHOULDER - TAIL) if y < BACK_SHOULDER else 0
    s = min(max(s, 0), .999)
    height, width = math.sqrt(1 - s ** 2.2), 1 - s ** 2.1
    tip = 5.15 if y > 0 else 5.45
    # behind the wing the Bastion has a turret above the pod
    tight = smooth((-4 - y) / 4.5)
    top = mix(tip, mix(6.95, 5.98, tight), height)
    low = mix(tip, 3.62, height)
    middle = mix(tip, 4.40, height)
    side = hull(y, middle) + (6.44 - hull(y, middle)) * width
    bottom = low - .575 * width * height
    lean = (hull(y, top) - hull(y, top - .1)) / .1
    drop = top - middle
    # a wide cove where there is room for it, and a tighter one under the turret
    hug, stand = mix(.42, .12, tight), mix(.48, .72, tight)
    upper = bezier([(hull(y, top), top), (hull(y, top) - lean * drop * hug, top - drop * hug), (side, middle + drop * stand), (side, middle)], n)
    inner = hull(y, low)
    centre = (side + inner) / 2
    lower = []
    for k in range(1, n + 1):               # a rounded box, flat below and closing to the hull inside
        a = math.pi * .5 * k / n
        lower.append((centre + (side - centre) * math.cos(a) ** .5, middle + (bottom - middle) * math.sin(a) ** .5))
    under = bezier([(centre, bottom), (mix(centre, inner, .55), bottom), (inner + .12 * width, mix(bottom, low, .35)), (inner, low)], n // 2)[1:]
    out = []
    points = upper + lower + under
    # where the new gear's own skin comes out from under the fairing, stand a little further off it
    clear = max(1 - smooth(abs(y - sum(ends) / 2) / 1.6) for ends in (OPEN_FRONT, OPEN_BACK)) * .03
    for i, (x, z) in enumerate(points):
        edge = min(i, len(points) - 1 - i)
        proud = (-.02, .0, .012, .022)[min(edge, 3)] + (clear if z < 4.2 and edge > 2 else 0)
        if edge > 1 and z < 5.95 and -12.4 < y < 7.4:   # never inside the old pod
            old, own = pod(y, x, z)
            grow = (old + proud) / max(own, .2)
            # what the hull hides of the pod doesn't matter
            if 0 < old < 1.95 and grow > 1 and POD["x"] + (x - POD["x"]) * grow > hull(y, z) + .05:
                x, z = POD["x"] + (x - POD["x"]) * grow, POD["z"] + (z - POD["z"]) * grow
        elif edge <= 1:
            x += proud
        out.append((x, z))
    return out


def skin(name, rows, places, facing, keep=None):
    """A painted surface through rows of points, with its own place on the livery: metres along the aircraft and up the hull's side."""
    bm = bmesh.new()
    layer = bm.loops.layers.uv.new("livery")
    grid = [[bm.verts.new(p) for p in row] for row in rows]
    for j in range(len(rows) - 1):
        for i in range(len(rows[0]) - 1):
            corners = ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))
            if keep is not None and not keep(j, i):
                continue
            face = bm.faces.new([grid[a][b] for a, b in corners])
            for loop, (a, b) in zip(face.loops, corners):
                y, up = places[a][b]
                loop[layer].uv = ((y + 32) / 64, (up + 8) / 32)
    outwards = Vector(facing)
    if sum(f.normal.dot(outwards) * f.calc_area() for f in (bm.normal_update() or bm.faces)) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    mesh.materials.append(MATERIALS["skin"])
    mesh.shade_smooth()
    return o


def girth(points):
    out = [0.0]
    for a, b in zip(points, points[1:]):
        out.append(out[-1] + math.dist(a, b))
    return out


def opening(y):
    """How high the fairing's edge stands over the new gear's own skin. It slopes away at both ends, where that skin begins."""
    past = max((y - OPEN_FRONT[0]) / (OPEN_FRONT[1] - OPEN_FRONT[0]), (OPEN_BACK[0] - y) / (OPEN_BACK[0] - OPEN_BACK[1]), 0)
    return None if past >= 1 else mix(OPEN_BELOW, CLOSED, past)


def cut(outline, places, height):
    """Draws the points below a height up to it, on their own side of the lowest one, and says between which two the gap is."""
    low = min(range(len(outline)), key=lambda i: outline[i][1])
    if height is None or outline[low][1] >= height:
        return outline, places, None
    def crossing(steps):
        for i, j in steps:
            (ax, az), (bx, bz) = outline[i], outline[j]
            if az >= height > bz:
                t = (az - height) / (az - bz)
                return (mix(ax, bx, t), height), mix(places[i], places[j], t)
    outer = crossing([(i, i + 1) for i in range(low)])
    inner = crossing([(i, i - 1) for i in range(len(outline) - 1, low, -1)])
    new = [(p, g) if p[1] >= height else outer if i <= low else inner for i, (p, g) in enumerate(zip(outline, places))]
    return [p for p, _ in new], [g for _, g in new], low


def pod_fairing(front, back, detail):
    n = (12, 8, 4)[detail]
    size = (.42, .8, 1.5)[detail]
    ys = [front]
    for stop in (*OPEN_FRONT[::-1], *OPEN_BACK, back):
        if back <= stop < ys[-1]:
            slope = any(max(ends) >= ys[-1] and stop >= min(ends) for ends in (OPEN_FRONT, OPEN_BACK))
            count = max(1, round((ys[-1] - stop) / (size * .4 if slope else size)))
            ys += [mix(ys[-1], stop, k / count) for k in range(1, count + 1)]
    if front == FRONT:                      # the round tips need closer steps
        ys[1:1] = [front - .06, front - .2]
    if back == TAIL:
        ys[-1:-1] = [back + .2, back + .06]
    ys = sorted(set(round(y, 3) for y in ys), reverse=True)
    rows, places, gaps = [], [], []
    for y in ys:
        outline = section(y, n)
        outline, up, gap = cut(outline, [outline[0][1] - g for g in girth(outline)], opening(y))
        rows.append([(x, y, z) for x, z in outline])
        places.append([(max(y, 2 * EMBLEM - y), u) for u in up])
        gaps.append(gap)
    keep = lambda j, i: gaps[j] is None or gaps[j + 1] is None or i not in range(min(gaps[j:j + 2]), max(gaps[j:j + 2]) + 1)
    return [skin("pod fairing", rows, places, (1, 0, 0), keep)], (0, 0, 0)


def wing_fillet(detail):
    """A cove along the lower corner of wing and hull that grows into a cuff round the leading edge."""
    across = (9, 6, 3)[detail]
    outer, inner = ROOT["ring"]
    last = max(i for i, (y, z) in enumerate(inner) if i > 50 and y > 9.15)
    picks = range(1, last + 1, (1, 2, 4)[detail])
    rows, places = [], []
    for i in picks:
        (ay, az), (by, bz) = inner[max(i - 1, 0)], inner[i + 1]
        length = math.hypot(by - ay, bz - az)
        ny, nz = (bz - az) / length, -(by - ay) / length       # away from the wing, seen from the side
        y, z = inner[i]
        front = smooth((y - 4) / 5.5)
        reach = mix(.80, 1.9, front) * smooth((y + 8.9) / 3) * (1 - smooth((i - last + 14) / 14) * .93)
        hy, hz = y + ny * reach, z + nz * reach
        hx = hull(hy, hz) - .012
        eps = .05
        hug = Vector((hull(hy - ny * eps, hz - nz * eps) - hull(hy, hz), -ny * eps, -nz * eps)).normalized()
        wing = Vector((5.2, outer[i][0] + ny * .008, outer[i][1] + nz * .008))
        along = Vector((5.2 - 4.85, outer[i][0] - y, outer[i][1] - z)).normalized()
        start = Vector((hx, hy, hz))
        far = (wing - start).length
        a, b, c, d = start, start + hug * far * .45, wing - along * far * .45, wing
        row = []
        for k in range(across + 1):
            t = k / across
            row.append(a * (1 - t) ** 3 + b * 3 * t * (1 - t) ** 2 + c * 3 * t * t * (1 - t) + d * t ** 3)
        rows.append(row)
        places.append([(hy - ny * g, hz - nz * g) for g in girth(row)])
    return [skin("wing fillet", rows, places, (1, .3, -1))], (0, 0, 0)


def along(rows, y):
    """Reads rows of (y, x, z), sorted from front to back, at y."""
    i = next((k for k in range(1, len(rows) - 1) if rows[k][0] <= y), len(rows) - 1)
    a, b = rows[i - 1], rows[i]
    t = (y - a[0]) / (b[0] - a[0])
    return mix(a[1], b[1], t), mix(a[2], b[2], t)


def strake(detail):
    """The fin beside the ramp that keeps the air under the tail steady, canted outwards from the hull's lower corner."""
    front, back, height, thick = -19.1, -24.5, .82, .045
    dx, dz = .82, -.57                      # the way it stands off the hull
    count = (22, 10, 4)[detail]
    out = []
    for side in (1, -1):
        rows, places = [], []
        for k in range(count + 1):
            s = k / count
            y = mix(front, back, s)
            x, z = along(HULL["ramp"]["corner"], y)
            tall = height * min(1, s / .55) + .02
            body = thick * min(1, 4 * s + .15, 6 * (1 - s) + .1)
            row = []
            for share, wide in ((-.12 / tall, 1), (0, 1), (.55, .7), (1, 0)):
                # the trailing edge leans back
                row.append((x + dx * tall * share - dz * body * wide * side, y - .35 * max(share, 0) * tall * s, z + dz * tall * share + dx * body * wide * side))
            rows.append(row)
            places.append([(p[1], z - .3 * max(share, 0)) for p, share in zip(row, (0, 0, .55, 1))])
        out.append(skin("strake", rows, places, (-dz * side, 0, dx * side)))
    return out


def blisters(detail):
    """Fairings over the ramp's locks, along the hull's edge."""
    out = []
    for y in (-18.9, -20.2, -21.5, -22.8, -24.1):
        half, wide, tall = .32, .075, .075
        rows, places = [], []
        steps, across = ((12, 8), (6, 4), (0, 0))[detail]
        for k in range(steps + 1):
            s = k / steps
            fat = max(math.sin(math.pi * s ** .75), 0) ** .7 + .01
            at = y + half * (1 - 2 * s)
            (rx, rz), (cx, cz) = along(HULL["ramp"]["rim"], at), along(HULL["ramp"]["corner"], at)
            length = math.hypot(cx - rx, cz - rz)
            tx, tz = (cx - rx) / length, (cz - rz) / length
            row = []
            for i in range(across + 1):
                a = math.pi * i / across
                w, h = .20 - math.cos(a) * wide * fat, math.sin(a) * tall * fat - .012
                row.append((rx + tx * w + tz * h, at, rz + tz * w - tx * h))
            rows.append(row)
            places.append([(at, p[2]) for p in row])
        out.append(skin("blister", rows, places, (.5, 0, -.8)))
    return out


def ramp_seal(front, back, count):
    """Rows of points for the rubber lip along the hull's edge."""
    rows = []
    for k in range(count + 1):
        y = mix(front, back, k / count)
        (rx, rz), (cx, cz) = along(HULL["ramp"]["rim"], y), along(HULL["ramp"]["corner"], y)
        length = math.hypot(cx - rx, cz - rz)
        tx, tz = (cx - rx) / length, (cz - rz) / length
        rows.append([(rx + tx * w + tz * h, y, rz + tz * w - tx * h) for w, h in ((-.01, -.02), (0, .016), (.02, .024), (.085, .024), (.105, .016), (.115, -.02))])
    return rows


def parts():
    return {"TailSkinSide": (lambda d: (strake(d) + (blisters(d) if d < 2 else []), (0, 0, 0)), "detail"), "PodSide": (lambda d: pod_fairing(FRONT, SPLIT, d), "detail"), "PodTailSide": (lambda d: pod_fairing(SPLIT, TAIL, d), "detail"),
            "WingRootSide": (wing_fillet, "detail")}
