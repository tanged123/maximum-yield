"""The Courier's and Bastion's landing gear, one function per moving part.

Main gear: four six-wheel bogies, all from the same parts. Each part is modelled where it stands with the gear down, for
a bogie at x 0, y 0 on the ground at z 0, then moved so that its origin is the point it turns or slides about.
The numbers that the animation needs too are in LAYOUT, which export.py writes into the model file.
"""
import math

import numpy as np
from mathutils import Vector

from shapes import box, finish, hose, lathe, material, prism, sheet, tube
import bmesh

LAYOUT = dict(
    wheelRadius=.74, wheelOffset=.575, axlePitch=1.62,       # main wheels: radius, from the strut line, axle to axle
    bogieX=4.85, bogieFront=1.65, bogieRear=-4.65,           # where the four bogies stand
    axleStowed=3.85, cylinderDown=1.92, cylinderStowed=4.55,  # heights of the axles and of the cylinder's lower end
    linkY=-.27, linkTop=.10, linkFoot=.50, linkUpper=.43, linkLower=.43,   # scissor links
    trimY=.30, trimZ=.58, trimBeamY=.92, trimBeamZ=.17,      # pitch trimmer, cylinder end and beam end
    doorOuter=6.10, doorInner=3.62, doorZ=2.74, doorUpper=.64, doorLower=.60, doorOpen=34., doorLength=5.0,
    noseRadius=.67, nosePivotY=22.7, nosePivotZ=3.65, noseAxleY=23.5,
    noseInner=.36, noseOuter=.86, noseLinkTop=.80, noseLinkFoot=.42, noseLink=.40,
    noseDoorX=1.30, noseDoorZ=2.90, noseDoorBack=22.2, noseDoorSplit=24.25, noseDoorFront=26.6, noseDoorOpen=78.,
)
L = LAYOUT
POD_BOTTOM = 3.04       # the pod's own underside


def materials():
    material("white", (.60, .61, .61), .38)
    material("steel", (.33, .34, .35), .34, .85)
    material("chrome", (.78, .79, .80), .12, 1.0)
    material("rubber", (.022, .022, .024), .85)
    material("hub", (.55, .56, .56), .42, .2)
    material("dark", (.05, .05, .055), .6)
    material("brake", (.16, .13, .11), .6, .6)
    material("red", (.45, .03, .02), .5)
    material("hose", (.03, .03, .03), .5)
    material("primer", (.34, .36, .27), .6)
    material("lamp", (.9, .9, .85), .1)
    material("skin", (.13, .14, .155), .5)      # painted by the livery


# ---- wheels -----------------------------------------------------------------------------------------------------

def wheel(radius, width, detail):
    """Origin at the wheel's centre, outer face towards +x. detail 0 is the closest."""
    s, h = radius / .74, width / 2
    a, b = (-h, 0, 0), (h, 0, 0)
    sides = (44, 24, 14)[detail]
    k = lambda t, r: (h + t * h, r * s)
    tyre = [k(-.62, .40), k(-.80, .42), k(-1, .545), k(-.985, .61), k(-.93, .665), k(-.83, .705), k(-.70, .728)]
    if detail == 0:
        for g in (-.46, -.155, .155, .46):
            top = .739 if abs(g) < .3 else .735
            tyre += [k(g - .045, top), k(g - .035, .722), k(g + .035, .722), k(g + .045, top)]
    tyre += [k(.70, .728), k(.83, .705), k(.93, .665), k(.985, .61), k(1, .545), k(.80, .42), k(.62, .40)]
    if detail == 2:
        tyre = [k(-.8, .3), k(-1, .55), k(-.8, .72), k(.8, .72), k(1, .55), k(.8, .42)]
    out = [lathe("tyre", a, b, tyre, "rubber", sides, smooth=50)]
    if detail == 2:
        return out + [lathe("disc", a, b, [k(.8, .42), k(.3, .3), k(.5, .1), k(.5, 0)], "hub", sides)]
    rim = [k(-.62, .405), k(-.76, .385), k(-.70, .365), k(-.3, .35), k(.30, .35), k(.60, .362), k(.74, .385), k(.76, .41), k(.60, .41)]
    disc = [k(.26, .35), k(.30, .33), k(.20, .27), k(.22, .20), k(.40, .17), k(.52, .16), k(.56, .14), k(.56, 0)]
    out += [lathe("rim", a, b, rim, "hub", sides), lathe("disc", a, b, disc, "hub", sides)]
    out.append(lathe("hubcap", a, b, [k(.54, .115), k(.72, .11), k(.80, .09), k(.82, 0)], "steel", sides // 2))
    x = h * .235
    for i in range(10):
        t = 2 * math.pi * i / 10
        y, z = .268 * s * math.cos(t), .268 * s * math.sin(t)
        out.append(tube("hole", (x - .03, y, z), (x + .018, y, z), .036 * s, "dark", 10 if detail == 0 else 5, .004))
        if detail == 0:
            t += math.pi / 10
            y, z = .205 * s * math.cos(t), .205 * s * math.sin(t)
            out.append(tube("bolt", (x, y, z), (x + .05, y, z), .015 * s, "steel", 6, .003))
    return out


# ---- main gear --------------------------------------------------------------------------------------------------

AXLE = L["wheelRadius"]


def truck():
    """Beam, axles and brakes. Origin at the pivot; it slides up with the wheels and pitches."""
    p, w, z = L["axlePitch"], L["wheelOffset"], AXLE
    top = [(-p - .20, z + .07), (-p - .10, z + .13), (-.62, z + .15), (-.30, z + .22), (.30, z + .22), (.62, z + .15), (p + .10, z + .13), (p + .20, z + .07)]
    low = [(p + .20, z - .07), (p + .10, z - .12), (.5, z - .17), (-.5, z - .17), (-p - .10, z - .12), (-p - .20, z - .07)]
    out = [prism("beam", top + low, "x", -.135, .135, "white", .028, 2)]
    for s in (-1, 1):
        out.append(prism("beam rib", [(a * .93, (b - z) * .62 + z) for a, b in top + low], "x", s * .135 - .012, s * .135 + .012, "white", .006))
    for a in (-p, 0, p):
        out.append(tube("axle", (-w - .12, a, z), (w + .12, a, z), .088, "steel", 20))
        for s in (-1, 1):
            out.append(lathe("collar", (s * .13, a, z), (s * .30, a, z), [(0, .165), (.05, .165), (.08, .13), (.17, .125), (.17, 0)], "white", 24))
            # brake pack on the wheel's inner side
            i, o = (s * (w - .28 * .95), a, z), (s * w, a, z)
            out.append(lathe("brake", i, o, [(0, .12), (0, .27), (.025, .30), (.17, .30), (.17, .1)], "brake", 24))
            for n in range(8):
                t = 2 * math.pi * n / 8
                y, h = a + .205 * math.cos(t), z + .205 * math.sin(t)
                out.append(tube("piston", (s * (w - .28 * 1.06), y, h), (s * (w - .28 * .9), y, h), .034, "steel", 8))
            if a:
                out.append(tube("brake rod", (s * .205, a, z - .20), (s * .205, math.copysign(.16, a), z - .23), .021, "steel", 8))
                out.append(hose("brake hose", [(s * .15, math.copysign(.33, a), z + .24), (s * .17, a * .55, z + .20), (s * .21, a * .86, z + .21), (s * .285, a, z + .20)], .011, "hose"))
    return out, (0, 0, z)


def foot():
    """Polished piston with the fork that holds the truck. Origin at the truck's pivot; it slides, but doesn't pitch."""
    z = AXLE
    out = [tube("pivot", (-.27, 0, z + .06), (.27, 0, z + .06), .105, "steel", 24)]
    for s in (-1, 1):
        out.append(prism("fork", [(-.17, z - .03), (.17, z - .03), (.21, z + .22), (.20, z + .48), (-.20, z + .48), (-.21, z + .22)], "x", s * .195 - .045, s * .195 + .045, "white", .02, 2))
    out.append(lathe("foot", (0, 0, z + .37), (0, 0, z + .67), [(0, .20), (0, .235), (.10, .255), (.20, .235), (.30, .20), (.30, .1)], "white", 32))
    out.append(tube("oleo", (0, 0, z + .55), (0, 0, 2.25), .165, "chrome", 36))
    out.append(tube("lug", (-.14, L["linkY"], z + L["linkFoot"]), (.14, L["linkY"], z + L["linkFoot"]), .052, "steel", 14))
    return out, (0, 0, z)


JACK = (.22, .81)


def cylinder():
    """Outer cylinder with the crosshead that rides on the jacks. Origin at its lower end."""
    z = L["cylinderDown"]
    out = [lathe("cylinder", (0, 0, z), (0, 0, z + 1.05), [(0, .15), (0, .245), (.03, .265), (.13, .265), (.16, .235), (.40, .235), (.43, .275), (.57, .275), (.61, .245), (1.05, .245), (1.05, 0)], "white", 40)]
    for i in range(12):
        t = 2 * math.pi * i / 12
        x, y = .25 * math.cos(t), .25 * math.sin(t)
        out.append(tube("gland bolt", (x, y, z - .018), (x, y, z + .02), .014, "steel", 6, .002))
    out.append(prism("crosshead", [(-.98, z + .80), (.98, z + .80), (.98, z + .94), (.34, z + 1.02), (-.34, z + 1.02), (-.98, z + .94)], "x", -.15, .15, "white", .025, 2))
    for x in (-1, 1):
        for y in (-1, 1):
            a = (x * JACK[0], y * JACK[1])
            out.append(box("arm", (x * .17, a[1], z + .87), (.16, .16, .12), "white", .015))
            out.append(lathe("nut", (*a, z + .78), (*a, z + .96), [(0, 0), (0, .07), (.02, .085), (.16, .085), (.18, .07), (.18, 0)], "steel", 16))
        for dx in (-.10, .10):
            out.append(tube("brace", (dx, x * .24, z + .30), (dx, x * .88, z + .83), .048, "white", 14))
        out.append(tube("brace foot", (-.17, x * .25, z + .29), (.17, x * .25, z + .29), .07, "steel", 16))
    y, h = L["linkY"], z + L["linkTop"]
    out.append(tube("lug", (-.14, y, h), (.14, y, h), .052, "steel", 14))
    y, h = L["trimY"], z + L["trimZ"]
    out.append(tube("trim pin", (-.12, y, h), (.12, y, h), .05, "steel", 14))
    out.append(box("data plate", (.24, 0, z + .30), (.012, .16, .11), "dark", .003))
    for x in (-.09, .09):
        out.append(hose("hose", [(x, .24, z + 1.0), (x, .285, z + .5), (x * 1.3, .30, z + .10), (x * 1.5, .27, z - .03)], .016, "hose"))
    return out, (0, 0, z)


def link(length, width):
    """One half of the scissors: origin at its lug, reaching along +z to the knee."""
    out = []
    for s in (-1, 1):
        out.append(prism("link", [(-.07, 0), (.07, 0), (.045, length), (-.045, length)], "x", s * width / 2 - .022, s * width / 2 + .022, "white", .008))
    out.append(tube("web", (-width / 2, 0, length * .5), (width / 2, 0, length * .5), .03, "white", 10))
    out.append(tube("knee", (-width * .62, 0, length), (width * .62, 0, length), .048, "steel", 14))
    return out, (0, 0, 0)


def trim_body():
    """Pitch trimmer's body: origin at its pin, reaching along +z."""
    return [tube("trim body", (0, 0, 0), (0, 0, .80), .068, "white", 16), lathe("cap", (0, 0, .76), (0, 0, .84), [(0, .05), (0, .078), (.08, .078), (.08, .03)], "steel", 16)], (0, 0, 0)


def trim_rod():
    return [tube("trim rod", (0, 0, 0), (0, 0, 1.0), .036, "chrome", 14), tube("trim pin", (-.10, 0, 0), (.10, 0, 0), .05, "steel", 14)], (0, 0, 0)


def jacks():
    """The four screws that lift the gear, fixed in the bay."""
    out = []
    for x in (-1, 1):
        for y in (-1, 1):
            a = (x * JACK[0], y * JACK[1])
            out.append(tube("screw", (*a, 2.80), (*a, 5.02), .045, "chrome", 12))
            out.append(lathe("stop", (*a, 2.76), (*a, 2.84), [(0, 0), (0, .06), (.02, .07), (.08, .07), (.08, 0)], "steel", 14))
    return out, (0, 0, 0)


# ---- pod and doors ----------------------------------------------------------------------------------------------

def smooth(t):
    t = max(0., min(1., t))
    return t * t * (3 - 2 * t)


def pod_underside():
    """Deeper underside of the starboard gear pod, open over the two bays. Origin: the aircraft's."""
    inner, outer, low = L["doorInner"], L["doorOuter"], L["doorZ"]
    # the pod's own section, and the deep one over the bays
    own = [(3.302, 3.65), (3.335, 3.45), (3.43, 3.30), (3.53, 3.20), (3.66, 3.10), (4.2, 3.035), (4.85, 3.03), (5.5, 3.035), (6.0, 3.10), (6.12, 3.17), (6.23, 3.26), (6.345, 3.45), (6.386, 3.65)]
    deep = [(3.298, 3.65), (3.315, 3.35), (3.375, 3.05), (3.47, 2.86), (inner, low), (4.2, low), (4.85, low), (5.5, low), (outer, low), (6.24, 2.86), (6.335, 3.05), (6.387, 3.35), (6.396, 3.65)]
    half = L["doorLength"] / 2
    bays = [(c - half, c + half) for c in (L["bogieRear"], L["bogieFront"])]
    back, front = bays[0][0], bays[1][1]
    # how deep: 1 over the bays, 0 flush with the pod, below 0 hidden inside it
    def depth(y):
        if y > front:
            return 1 - 1.35 * smooth((y - front) / 1.75)
        return 1 - 1.30 * smooth((back - y) / 3.9) if y < back else 1
    ys = [back - 3.9 + 3.9 * i / 14 for i in range(14)] + [back, back + .001, bays[0][1] - .001, bays[0][1], bays[1][0], bays[1][0] + .001, front - .001, front]
    ys += [front + 1.75 * i / 12 for i in range(1, 13)]
    rows = []
    for y in ys:
        k = depth(y)
        row = []
        for (ax, az), (bx, bz) in zip(own, deep):
            if k >= 0:
                x, z = ax + (bx - ax) * k, az + (bz - az) * k
            else:
                x, z = ax + (4.85 - ax) * -k * .35, az + (4.2 - az) * -k * 1.2
            row.append((x, y, z))
        rows.append(row)
    bm = bmesh.new()
    grid = [[bm.verts.new(p) for p in row] for row in rows]
    for j in range(len(ys) - 1):
        open_here = any(a < (ys[j] + ys[j + 1]) / 2 < b for a, b in bays)
        for i in range(len(own) - 1):
            if not (open_here and 4 <= i < 8):
                bm.faces.new((grid[j][i], grid[j + 1][i], grid[j + 1][i + 1], grid[j][i + 1]))
    out = [finish(bm, "underside", "skin", smooth=60, facing=(0, 0, -1))]
    for a, b in bays:
        mid, length = (a + b) / 2, b - a
        for x, side in ((inner, -1), (outer, 1)):
            out.append(box("sill", (x + side * .03, mid, low + .055), (.06, length + .1, .09), "primer", .01))
            # wall from the sill up into the pod's own bay, with frames
            out.append(sheet("wall", [[(x, a, low), (x, b, low)], [(x, a, 3.5), (x, b, 3.5)]], "primer", (-side, 0, 0)))
            for i in range(8):
                y = a + .35 + (length - .7) * i / 7
                out.append(box("frame", (x - side * .05, y, 3.10), (.10, .06, .66), "primer", .008))
        for y, side in ((a, -1), (b, 1)):
            out.append(box("sill", ((inner + outer) / 2, y + side * .03, low + .055), (outer - inner, .06, .09), "primer", .01))
            out.append(sheet("end wall", [[(inner, y, low), (outer, y, low)], [(inner, y, 3.5), (outer, y, 3.5)]], "primer", (0, -side, 0)))
    return out, (0, 0, 0)


def leaf(name, width, length, hinge_free, edge):
    """A door leaf lying shut: hinge line along y at the origin, reaching along +x, outside down."""
    t, half = .05, length / 2
    c = .16
    def reach(x):       # rounded corners at the free edge
        d = max(0., x - (width - c)) / c
        return half - (d * d * c * .8 if edge else 0)
    us = [0, width * .3, width * .6, width - c, width - c * .6, width - c * .3, width] if edge else [0, width * .5, width]
    vs = [-1 + 2 * i / 8 for i in range(9)]
    under = [[(u, v * reach(u), -t / 2) for v in vs] for u in us]
    above = [[(u, v * reach(u), t / 2) for v in vs] for u in us]
    out = [sheet(name + " skin", under, "skin", (0, 0, -1))]
    rim = [(above[0], under[0], (-1, 0, 0)), (under[-1], above[-1], (1, 0, 0)),
           ([r[0] for r in under], [r[0] for r in above], (0, -1, 0)), ([r[-1] for r in above], [r[-1] for r in under], (0, 1, 0))]
    out.append(sheet(name + " inside", above, "primer", (0, 0, 1)))
    for n, (p, q, way) in enumerate(rim):
        out.append(sheet(name + " rim", [p, q], ("skin", "red", "skin", "skin")[n], way))
    for i in range(6):
        y = -half + .22 + (length - .44) * i / 5
        out.append(box("rib", (width / 2, y, t / 2 + .025), (width - .12, .04, .05), "primer", .006))
    for u in (.09, width - .09):
        out.append(box("stringer", (u, 0, t / 2 + .02), (.05, length - .30, .04), "primer", .006))
    if hinge_free:
        for i in range(4):
            y = -half + length * (i + .5) / 4
            out.append(box("hinge", (.06, y, t / 2 + .03), (.20, .10, .07), "steel", .01))
            out.append(tube("hinge pin", (0, y - .09, t / 2 + .02), (0, y + .09, t / 2 + .02), .032, "steel", 12))
    return out, (0, 0, 0)


# ---- nose gear --------------------------------------------------------------------------------------------------

def nose_axis():
    """From the axle up the raked strut to the pivot."""
    a, b = Vector((0, L["noseAxleY"], L["noseRadius"])), Vector((0, L["nosePivotY"], L["nosePivotZ"]))
    return a, b, (b - a).normalized(), (b - a).length


def nose_strut():
    """Cylinder, trunnion and lamps, upright along +z from the axle's line. Origin at the pivot."""
    _, _, _, n = nose_axis()
    out = [lathe("cylinder", (0, 0, 1.12), (0, 0, n), [(0, .13), (0, .205), (.04, .225), (.16, .225), (.2, .195), (.45, .195), (.48, .27), (.73, .27), (.77, .21), (1.2, .21), (1.26, .26), (n - 1.12, .26), (n - 1.12, 0)], "white", 36)]
    out.append(tube("trunnion", (-.86, 0, n), (.86, 0, n), .15, "white", 28))
    for s in (-1, 1):
        out.append(lathe("trunnion cap", (s * .80, 0, n), (s * 1.0, 0, n), [(0, .17), (.04, .20), (.16, .20), (.2, .17), (.2, 0)], "steel", 24))
        out.append(tube("side brace", (s * .16, 0, 1.95), (s * .66, 0, n - .05), .055, "white", 16))
        z = 1.72
        out.append(tube("steering ram", (s * .27, -.05, z), (s * .27, .50, z), .055, "white", 16))
        out.append(tube("steering rod", (s * .27, -.22, z), (s * .27, .2, z), .032, "chrome", 12))
        z = 1.42
        out.append(tube("lamp arm", (s * .18, 0, z), (s * .36, .12, z), .025, "steel", 8))
        out.append(lathe("lamp", (s * .36, .08, z), (s * .36, .26, z), [(0, 0), (0, .05), (.05, .095), (.17, .11), (.18, .10), (.165, .095)], "steel", 20))
        out.append(lathe("lens", (s * .36, .22, z), (s * .36, .25, z), [(0, .098), (.02, .06), (.03, 0)], "lamp", 20))
    z = 1.12 + .10
    out.append(tube("lug", (-.12, -.24, z), (.12, -.24, z), .045, "steel", 14))
    return out, (0, 0, n)


def nose_fork():
    """Piston, yoke and axle, upright along +z. Origin at the axle; it steers and slides."""
    out = [tube("axle", (-1.02, 0, 0), (1.02, 0, 0), .085, "steel", 20)]
    out.append(prism("yoke", [(-.12, -.10), (.12, -.10), (.17, .25), (.22, .56), (-.22, .56), (-.17, .25)], "y", -.15, .15, "white", .03, 2))
    out.append(lathe("collar", (0, 0, .52), (0, 0, .74), [(0, .16), (0, .22), (.05, .235), (.16, .22), (.22, .17), (.22, .1)], "white", 28))
    out.append(tube("oleo", (0, 0, .6), (0, 0, 1.55), .135, "chrome", 32))
    out.append(tube("lug", (-.12, -.24, L["noseLinkFoot"] + .15), (.12, -.24, L["noseLinkFoot"] + .15), .045, "steel", 14))
    out.append(tube("tow bar", (-.13, .20, .12), (.13, .20, .12), .035, "steel", 12))
    for s in (-1, 1):
        out.append(prism("tow lug", [(.10, .06), (.23, .08), (.23, .16), (.10, .20)], "x", s * .14 - .015, s * .14 + .015, "white", .006))
    return out, (0, 0, 0)


def belly(x):
    """How much higher the nose's underside is at x than at the centre line."""
    return .03 * (x / 1.25) ** 2 * 2.6


def belly_along(y):
    """Height of the nose's underside along the centre line, as measured on the aircraft."""
    points = [(22.2, 2.745), (23.7, 2.758), (24.2, 2.765), (24.7, 2.79), (25.2, 2.803), (25.7, 2.845), (26.2, 2.90), (26.65, 2.96)]
    for (a, p), (b, q) in zip(points, points[1:]):
        if y <= b:
            return p + (q - p) * max(0., (y - a) / (b - a))
    return points[-1][1]


def nose_leaf(y0, y1):
    """Starboard nose door, shut, following the belly. Hinge at noseDoorX, reaching to the centre line."""
    w, z0, gap = L["noseDoorX"], L["noseDoorZ"], .012
    n = 9
    ys = [y0 + gap + (y1 - y0 - 2 * gap) * i / 8 for i in range(9)]
    xs = [w - (w - gap) * i / (n - 1) for i in range(n)]
    face = lambda up: [[(x, y, belly_along(y) + belly(x) + up) for y in ys] for x in xs]
    low, high = face(-.012), face(.045)
    out = [sheet("skin", low, "skin", (0, 0, -1)), sheet("inside", high, "primer", (0, 0, 1))]
    out += [sheet("rim", [low[0], high[0]], "primer", (1, 0, 0)), sheet("rim", [low[-1], high[-1]], "red", (-1, 0, 0))]
    for i in (0, -1):
        out.append(sheet("rim", [[r[i] for r in low], [r[i] for r in high]], "primer", (0, -1 if i == 0 else 1, 0)))
    length = y1 - y0
    count = max(3, round(length / .55))
    for i in range(count):
        y = y0 + .15 + (length - .30) * i / (count - 1)
        rows = [[(x, y + d, belly_along(y) + belly(x) + h) for x in xs[1:-1]] for d, h in ((-.02, .04), (-.02, .10), (.02, .10), (.02, .04))]
        out.append(sheet("rib", rows, "primer", (0, 0, 1), 30))
    for x in (w - .16, w * .5, .14):
        rows = [[(x + d, y, belly_along(y) + belly(x) + h) for y in ys[1:-1]] for d, h in ((-.025, .04), (-.025, .085), (.025, .085), (.025, .04))]
        out.append(sheet("stringer", rows, "primer", (0, 0, 1), 30))
    for f in (.2, .8):
        y = y0 + length * f
        z = belly_along(y) + belly(w)
        out.append(box("hinge", (w - .10, y, z + .10), (.22, .10, .08), "steel", .01))
        out.append(tube("hinge pin", (w, y - .09, z0 + .02), (w, y + .09, z0 + .02), .032, "steel", 12))
    return out, (w, 0, z0)


def ram_body():
    """Body of a small actuator along +z, used for the doors and the nose gear's drag strut."""
    return [tube("ram body", (0, 0, 0), (0, 0, 1), .046, "white", 12, .02)], (0, 0, 0)


def ram_rod():
    return [tube("ram rod", (0, 0, 0), (0, 0, 1), .028, "chrome", 10, .01)], (0, 0, 0)


def parts():
    """Every part by name: (builder, share of triangles kept in the distant version or None for close up only)."""
    main, nose = (L["wheelRadius"], .56), (L["noseRadius"], .42)
    return {
        "Wheel": (lambda d: (wheel(*main, d), (0, 0, 0)), "detail"),
        "NoseWheel": (lambda d: (wheel(*nose, d), (0, 0, 0)), "detail"),
        "Truck": (truck, .22), "Foot": (foot, .3), "Cylinder": (cylinder, .25), "Jacks": (jacks, None),
        "Link": (lambda: link(L["linkUpper"], .20), None), "NoseLink": (lambda: link(L["noseLink"], .16), None),
        "TrimBody": (trim_body, None), "TrimRod": (trim_rod, None),
        "Underside": (pod_underside, .6),
        "DoorUpper": (lambda: leaf("upper leaf", L["doorUpper"], L["doorLength"] - .04, True, False), .25),
        "DoorLower": (lambda: leaf("lower leaf", L["doorLower"] - .01, L["doorLength"] - .04, True, True), .25),
        "NoseStrut": (nose_strut, .3), "NoseFork": (nose_fork, .3),
        "NoseDoorBack": (lambda: nose_leaf(L["noseDoorBack"], L["noseDoorSplit"]), .3),
        "NoseDoorFront": (lambda: nose_leaf(L["noseDoorSplit"], L["noseDoorFront"]), .3),
        "RamBody": (ram_body, None), "RamRod": (ram_rod, None),
    }


def skin_place(name, p, centre):
    """Where points of the painted skin lie: metres along the aircraft, and metres across as the liveries unroll it.
    Both are packed into 0 to 1; NewGear.cs turns them into places on the livery. centre is each point's face."""
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    if name.startswith("Underside"):
        along, across = y, x + 1.196 * (z - 3.17)
    elif name.startswith("NoseDoor"):
        along, across = y, x + L["noseDoorX"] + .2555 * (z + L["noseDoorZ"])
    else:
        along, across = y, x
    return np.stack([(along + 32) / 64, across / 16], 1)
