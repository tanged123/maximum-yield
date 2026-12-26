"""The Courier's and Bastion's engine: a high-bypass turbofan in two parts, the cowl with everything that stands still and
the fan that turns. Origin on the engine's axis in the middle of the fan, y forward. The outline follows the mod's own
engine, so that its pylons and fairings still meet it.
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

from shapes import MATERIALS, box, finish, material, prism, sheet

LAYOUT = dict(cowlFront=.74, cowlBack=-6.02, fanTip=1.385, blades=22.)
TURN = 1        # the way the mod turns the fan: from x towards z, so the blades' leading edges look that way


def materials():
    material("skin", (.13, .14, .155), .5)      # painted by the livery
    material("lip", (.62, .63, .65), .16, 1.0)
    material("liner", (.17, .175, .18), .62, .1)
    material("dark", (.03, .03, .032), .75)
    material("blade", (.30, .31, .33), .30, .9)
    material("spinner", (.035, .036, .04), .35)
    material("white", (.75, .76, .76), .45)
    material("core", (.40, .37, .33), .36, .95)
    material("hot", (.20, .165, .135), .5, .9)
    material("steel", (.33, .34, .35), .34, .85)


def ring(name, profile, mat, sides, smooth=50, inward=False):
    """A surface turned about the engine's axis through points of (y, radius); its front looks out, or in to the axis."""
    bm, rings = bmesh.new(), []
    for y, r in profile:
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / sides), y, r * math.sin(2 * math.pi * i / sides))) for i in range(sides)])
    for p, q in zip(rings, rings[1:]):
        for i in range(sides):
            bm.faces.new((p[i], p[(i + 1) % sides], q[(i + 1) % sides], q[i]))
    bm.normal_update()
    f = max(bm.faces, key=lambda f: abs(f.normal.y - 1) if inward else f.calc_area())
    c = f.calc_center_median()
    out = f.normal.dot(Vector((c.x, 0, c.z)))
    if abs(out) > 1e-6 and (out > 0) == inward:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return finish_open(bm, name, mat, smooth)


def finish_open(bm, name, mat, smooth):
    """Like finish, but keeps the faces turned as they are."""
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    mesh.materials.append(MATERIALS[mat])
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(smooth))
    return o


def cowl(detail):
    sides = (80, 40, 20)[detail]
    out = [
        # the intake's lip, from the throat round the front to the outside
        ring("lip out", [(.735, 1.468), (.715, 1.497), (.66, 1.528), (.56, 1.555), (.40, 1.575)], "lip", sides),
        ring("lip in", [(.735, 1.468), (.725, 1.450), (.68, 1.430), (.58, 1.412), (.45, 1.403)], "lip", sides, inward=True),
        ring("cowl", [(.40, 1.575), (.10, 1.590), (-.60, 1.606), (-1.40, 1.612), (-2.10, 1.610), (-3.00, 1.588), (-4.10, 1.548), (-5.20, 1.470), (-6.02, 1.392)], "skin", sides),
        ring("intake", [(.45, 1.403), (.10, 1.408), (-.35, 1.412), (-1.15, 1.40)], "liner", sides, inward=True),
        ring("cowl edge", [(-6.02, 1.392), (-6.03, 1.386), (-6.02, 1.380)], "core", sides),
        ring("bypass outside", [(-6.02, 1.380), (-5.40, 1.400), (-4.70, 1.405)], "liner", sides, inward=True),
        ring("core cowl", [(-4.70, 1.14), (-5.60, 1.135), (-6.20, 1.075), (-6.80, .965), (-7.32, .845)], "core", sides),
        ring("core edge", [(-7.32, .845), (-7.33, .838), (-7.32, .830)], "hot", sides),
        ring("core nozzle", [(-7.32, .830), (-6.90, .845), (-6.50, .85)], "hot", sides, inward=True),
        ring("plug", [(-6.50, .53), (-7.10, .515), (-7.60, .44), (-8.10, .31), (-8.55, .17), (-8.82, .07), (-8.88, .004)], "hot", sides // 2),
    ]
    # what one sees at the bottom of the openings
    out.append(ring("behind the vanes", [(-1.15, 1.40), (-1.15, .02)], "dark", sides, inward=False))
    out.append(ring("bypass end", [(-4.70, 1.405), (-4.70, 1.14)], "dark", sides))
    out.append(ring("turbine", [(-6.50, .85), (-6.50, .53)], "dark", sides))
    for o, y in ((out[-3], 1), (out[-2], -1), (out[-1], -1)):
        face(o, (0, y, 0))
    if detail == 2:
        return out, (0, 0, 0)
    # vanes behind the fan, in the bypass and in front of the turbine
    out.append(vanes("vanes", 40 if detail == 0 else 24, .45, 1.40, -.62, .34, .40, "liner"))
    out.append(vanes("struts", 10, 1.13, 1.405, -5.05, .45, .0, "steel"))
    out.append(vanes("turbine vanes", 36 if detail == 0 else 18, .52, .85, -6.62, .16, .6, "hot"))
    # a strake on the outboard shoulder, that keeps the air on the wing
    strake = prism("strake", [(-1.05, 1.55), (-1.95, 1.55), (-2.05, 1.86), (-1.75, 1.87)], "x", -.012, .012, "skin", .004)
    strake.matrix_world = Matrix.Rotation(math.radians(52), 4, "Y")
    out.append(strake)
    if detail == 0:
        # latches along the bottom, drain mast, and hinge fairings of the reverser
        for y in (-.9, -1.7, -2.5, -3.3):
            out.append(box("latch", (0, y, -1.606 + max(0, -y - 2.1) * .018), (.10, .26, .03), "steel", .008))
        out.append(prism("mast", [(-3.70, -1.55), (-3.95, -1.55), (-4.05, -1.80), (-3.92, -1.80)], "x", -.018, .018, "steel", .005))
        for a in (25, 155, 205, 335):
            bump = prism("fairing", [(-2.55, 1.58), (-2.75, 1.635), (-3.35, 1.625), (-3.75, 1.55)], "x", -.055, .055, "skin", .02, 2)
            bump.matrix_world = Matrix.Rotation(math.radians(a), 4, "Y")
            out.append(bump)
    return out, (0, 0, 0)


def face(o, way):
    """Turns a flat ring so that its front looks the given way."""
    m = o.data
    m.update()
    if sum(p.normal.dot(Vector(way)) * p.area for p in m.polygons) < 0:
        m.flip_normals()


def blade_points(r, chord, stagger, sweep, thickness, across):
    """Points round one blade section at radius r: first the front side, then back along the other."""
    n = len(across)
    side = []
    for up in (1, -1):
        for t in (across if up > 0 else across[::-1]):
            along = (t - .5) * chord
            thick = thickness * math.sin(math.pi * min(max(t * .92 + .04, 0), 1)) ** .7
            camber = .10 * chord * (1 - (2 * t - 1) ** 2)
            a, b = along, camber + up * thick / 2
            y = -(a * math.cos(stagger) - b * math.sin(stagger)) - sweep
            round_ = (a * math.sin(stagger) + b * math.cos(stagger)) * -TURN
            side.append((r, y, round_ / r))
    return side


def vanes(name, count, hub, tip, y, chord, stagger, mat):
    bm = bmesh.new()
    across = [0, .5, 1]
    for k in range(count):
        rows = []
        for r in (hub, tip):
            rows.append([bm.verts.new(polar(p, y, 2 * math.pi * k / count)) for p in blade_points(r, chord, -stagger, 0, .025, across)])
        skin_blade(bm, rows)
    return finish(bm, name, mat, smooth=50)


def polar(p, y, turn):
    r, along, a = p
    return (r * math.cos(a + turn), y + along, r * math.sin(a + turn))


def skin_blade(bm, rows):
    for p, q in zip(rows, rows[1:]):
        n = len(p)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((p[i], p[j], q[j], q[i]))
    bm.faces.new(rows[-1])


def fan(detail):
    sides = (48, 28, 14)[detail]
    count, tip = int(LAYOUT["blades"]), LAYOUT["fanTip"]
    radii = ([.40, .56, .76, .98, 1.18, 1.30, tip], [.40, .72, 1.08, tip], [.40, tip])[detail]
    across = ([0, .12, .35, .65, .88, 1], [0, .5, 1], [0, 1])[detail]
    bm = bmesh.new()
    for k in range(count):
        rows = []
        for r in radii:
            t = (r - .40) / (tip - .40)
            chord = .30 + .20 * math.sin(math.pi * min(t * .75 + .08, 1))
            stagger = math.radians(24 + 39 * t ** .85)
            sweep = .05 * math.sin(math.pi * t) + .13 * t ** 3
            rows.append([bm.verts.new(polar(p, 0, 2 * math.pi * k / count)) for p in blade_points(r, chord, stagger, sweep, .030 - .018 * t, across)])
        skin_blade(bm, rows)
    out = [finish(bm, "blades", "blade", smooth=55)]
    nose = [(.60, .004), (.585, .06), (.54, .135), (.46, .215), (.35, .295), (.22, .36), (.08, .405), (-.22, .425)]
    out.append(ring("spinner", nose, "spinner", sides))
    if detail < 2:
        # the white swirl that warns people that the engine is turning
        def on(t):
            i = min(int(t * 5), 4)
            f = t * 5 - i
            return nose[i][0] * (1 - f) + nose[i + 1][0] * f, nose[i][1] * (1 - f) + nose[i + 1][1] * f
        rows = []
        steps = 40 if detail == 0 else 16
        for i in range(steps + 1):
            t = .10 + .80 * i / steps
            wide = .16 * math.sin(math.pi * i / steps) ** .6 + .004
            row = []
            for s in (-1, 1):
                y, r = on(min(max(t + s * wide * .5, .02), .98))
                a = TURN * 2 * math.pi * 1.0 * i / steps
                row.append(((r + .008) * math.cos(a), y + .006, (r + .008) * math.sin(a)))
            rows.append(row)
        out.append(sheet("swirl", rows, "white", (0, 1, 0)))
    return out, (0, 0, 0)


def parts():
    return {"Cowl": (cowl, "detail"), "Fan": (fan, "detail")}


def skin_place(name, p, centre):
    """Round the cowl from the top, clockwise seen from behind, and metres along it."""
    turn = lambda q: ((math.pi / 2 - np.arctan2(q[:, 2], q[:, 0])) % (2 * math.pi)) / (2 * math.pi)
    a, c = turn(p), turn(centre)
    a = np.where(a - c > .5, a - 1, np.where(c - a > .5, a + 1, a))      # the seam is at the top
    return np.stack([a, (p[:, 1] + 32) / 64], 1)
