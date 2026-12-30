"""cabin.py: what the Su-25's cockpit lacks: console equipment, throttles, stick, pedals, wall fittings. Game axes, metres.

Every piece is a list of faces with a paint: teal, dark, black, metal, red, yellow, stripe, grey, or 'panel' with its place on the panel sheet.
"""
import math
import numpy as np

SLOPE = math.atan2(.366 - .207, 3.616 - 3.062)      # the consoles rise towards the front
IDLE = .42                                          # the throttles lean back by this angle, and go forward from there
STICK = (0, .05, 3.79)                              # what the stick turns about


class Kit:
    def __init__(self):
        self.v, self.f = [], []                     # points; (corners, paint, uv or None, smooth, group)
        self.group = 'tub'                          # what moves together: tub, stick, throttle

    def add(self, pts, faces, paint, uv=None, smooth=False, at=None):
        pts = np.asarray(pts, float)
        if at is not None: pts = at(pts)
        o = len(self.v); self.v += pts.tolist()
        for i, f in enumerate(faces): self.f.append(([o + q for q in f], paint, None if uv is None else uv[i], smooth, self.group))

    def box(self, lo, hi, paint, at=None, bevel=.0, top=None):
        """A box; the upper edges are cut by bevel. top = (paint, uv corners) for its upper face."""
        (a, b, c), (d, e, g) = lo, hi; k = min(bevel, (d - a) / 2.2, (g - c) / 2.2, (e - b))
        p = [(a, b, c), (d, b, c), (d, b, g), (a, b, g), (a, e - k, c), (d, e - k, c), (d, e - k, g), (a, e - k, g),
             (a + k, e, c + k), (d - k, e, c + k), (d - k, e, g - k), (a + k, e, g - k)]
        side = [(0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        if k > 0: side += [(4, 8, 9, 5), (5, 9, 10, 6), (6, 10, 11, 7), (7, 11, 8, 4)]
        self.add(p, side + [(0, 1, 2, 3)], paint, at=at)
        self.add(p, [(8, 11, 10, 9)], top[0] if top else paint, [top[1]] if top else None, at=at)

    def lathe(self, prof, paint, at=None, n=16, caps=True):
        """prof = (radius, height) from bottom to top, about the upward axis"""
        p = [(r * math.cos(2 * math.pi * j / n), h, r * math.sin(2 * math.pi * j / n)) for r, h in prof for j in range(n)]
        m = len(prof); f = [(i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n) for i in range(m - 1) for j in range(n)]
        self.add(p, f, paint, smooth=True, at=at)
        if caps: self.add(p[(m - 1) * n:], [tuple(range(n))[::-1]], paint, at=at)

    def tube(self, path, r, paint, n=8, at=None):
        path = np.asarray(path, float); d = np.gradient(path, axis=0); d /= np.linalg.norm(d, axis=1)[:, None]
        up = np.array([0, 1, 0]) if abs(d[0][1]) < .9 else np.array([1, 0, 0]); p = []
        for c, t in zip(path, d):
            s = np.cross(up, t); s /= np.linalg.norm(s); u = np.cross(t, s); up = u
            p += [c + r * (math.cos(2 * math.pi * j / n) * s + math.sin(2 * math.pi * j / n) * u) for j in range(n)]
        m = len(path); f = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(m - 1) for j in range(n)]
        self.add(p, f, paint, smooth=True, at=at)
        self.add(p[:n], [tuple(range(n))[::-1]], paint, at=at); self.add(p[-n:], [tuple(range(n))], paint, at=at)


def place(x, y, z, pitch=0., roll=0., yaw=0.):
    """Local (right, up, forward) to the aircraft. pitch lifts the front."""
    cp, sp, cr, sr, cy, sy = math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll), math.cos(yaw), math.sin(yaw)
    P = np.array([[1, 0, 0], [0, cp, sp], [0, -sp, cp]]); R = np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]]); Y = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    M = Y @ P @ R
    return lambda p: np.asarray(p) @ M.T + (x, y, z)


def chain(outer, inner): return lambda p: outer(inner(p))


def console(side, z):
    """The middle of a console's top at z."""
    x = (.3055 if side > 0 else -.305)
    return place(x, .207 + (z - 3.062) * math.tan(SLOPE) + .0005, z, SLOPE)


def switch(k, at, up=True, guard=None, tall=.017):
    k.lathe([(.0062, 0), (.0062, .003), (.004, .0045)], 'metal', at, 6)
    a = chain(at, place(0, .003, 0, .42 if up else -.42)); k.lathe([(.0016, 0), (.0021, tall * .7), (.0028, tall), (.0018, tall + .002)], 'metal', a, 8)
    if guard: k.box((-.008, .002, -.013), (.008, .016, .013), guard, at, .003)


def knob(k, at, r=.011, h=.014, paint='black'):
    k.lathe([(r * 1.25, 0), (r * 1.25, .002), (r, .003), (r * .93, h), (r * .75, h + .0015)], paint, at, 18); k.box((-.0012, h, 0), (.0012, h + .0024, r * .9), 'white', at)


def lamp(k, at, paint): k.lathe([(.0065, 0), (.0065, .003), (.0052, .0045), (.0045, .008), (.002, .0098)], paint, at, 12)


def screws(k, at, w, d):
    for x in (-w, w):
        for z in (-d, d): k.lathe([(.0036, 0), (.0034, .0012)], 'metal', chain(at, place(x, 0, z)), 8)


def unit(k, side, z0, z1, uv, h=.012, w=.078):
    """One instrument box let into a console, from z0 to z1. Returns where its face lies."""
    zc = (z0 + z1) / 2; c = console(side, zc); d = (z1 - z0) / 2 / math.cos(SLOPE)
    u0, v0, u1, v1 = uv
    k.box((-w, -.002, -d), (w, h, d), 'dark', c, .0025, ('panel', [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]))
    face = chain(c, place(0, h, 0)); screws(k, face, w - .008, d - .008); return face, w, d


def build(sheet):
    """sheet: name -> place on the panel sheet, as sheet() of cabin_paint.py lays it out"""
    k = Kit(); at = lambda f, x, z: chain(f, place(x, 0, z))
    # left console, from the back: oxygen, radio, trim, throttles, engine start
    f, w, d = unit(k, -1, 3.075, 3.165, sheet['oxygen'])
    k.lathe([(.024, 0), (.024, .006), (.02, .009), (.026, .02), (.026, .027), (.018, .03)], 'red', at(f, -.03, 0), 20); lamp(k, at(f, .045, .02), 'green'); knob(k, at(f, .045, -.016), .009)
    f, w, d = unit(k, -1, 3.172, 3.292, sheet['radio'])
    knob(k, at(f, -.045, -.026)); knob(k, at(f, 0, -.026)); knob(k, at(f, .045, -.026)); switch(k, at(f, -.05, .028)); switch(k, at(f, .05, .028), False)
    f, w, d = unit(k, -1, 3.299, 3.392, sheet['trim'])
    for i, x in enumerate((-.05, -.025, 0, .025, .05)): switch(k, at(f, x, -.012), i % 2 == 0)
    for i, x in enumerate((-.05, -.025, 0, .025, .05)): lamp(k, at(f, x, .024), ('green', 'green', 'amber', 'green', 'red')[i])
    # throttle quadrant: a curved housing with two slots and two levers
    c = console(-1, 3.49); n = 9; prof = [(-.088 + .176 * i / (n - 1), .052 * math.sin(math.pi * i / (n - 1)) ** .7 if 0 < i < n - 1 else 0) for i in range(n)]
    p = [(x, y, z) for x in (-.052, .052) for z, y in prof]
    k.add(p, [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)], 'dark', smooth=True, at=c); k.add(p, [tuple(range(n))[::-1], tuple(range(n, 2 * n))], 'dark', at=c)
    for x in (-.021, .021):
        k.group = 'tub'; q = [(x + s, y + .0008, z) for s in (-.0045, .0045) for z, y in prof[1:-1]]; m = n - 2
        k.add(q, [(i, i + 1, m + i + 1, m + i) for i in range(m - 1)], 'black', smooth=True, at=c)
        k.group = 'throttle'; a = chain(c, place(x, .012, 0, IDLE)); k.box((-.0035, 0, -.007), (.0035, .105, .007), 'metal', a)
        s = 1 if x > 0 else -1; k.lathe([(.013, -.024), (.0165, -.02), (.0175, 0), (.0165, .02), (.013, .024)], 'black', chain(a, place(s * .006, .112, 0, 0, math.pi / 2)), 16)
        k.lathe([(.013, 0), (.013, .001)], 'black', chain(a, place(s * .006 - .024, .112, 0, 0, math.pi / 2)), 16)
    k.lathe([(.006, 0), (.006, .004), (.004, .006)], 'red', chain(c, chain(place(-.021, .012, 0, IDLE), place(-.006, .1295, 0))), 10); k.group = 'tub'
    k.box((-.078, 0, -.07), (-.06, .01, .07), 'dark', c, .002); a = chain(c, place(-.069, .006, .03, .5)); k.box((-.003, 0, -.004), (.003, .055, .004), 'metal', a); k.box((-.011, .05, -.007), (.011, .064, .007), 'grey', a, .003)   # flaps
    f, w, d = unit(k, -1, 3.588, 3.7, sheet['start'])
    for i, x in enumerate((-.052, -.018, .018, .052)): switch(k, at(f, x, -.02), i > 1, 'red' if i in (0, 3) else None)
    for i, x in enumerate((-.052, -.026, 0, .026, .052)): lamp(k, at(f, x, .03), ('amber', 'green', 'green', 'green', 'red')[i])
    # right console: circuit breakers in rows, electric supply, navigation, lights
    f, w, d = unit(k, 1, 3.075, 3.2, sheet['breakers2'])
    for r in range(3):
        for i in range(6): switch(k, at(f, -.0575 + .023 * i, -.038 + .036 * r), (i * 5 + r) % 7 != 0, tall=.012)
    f, w, d = unit(k, 1, 3.207, 3.375, sheet['breakers'])
    for r in range(4):
        for i in range(6): switch(k, at(f, -.0575 + .023 * i, -.058 + .038 * r), (i * 3 + r) % 11 != 0, tall=.012)
    f, w, d = unit(k, 1, 3.382, 3.482, sheet['supply'])
    for i, x in enumerate((-.05, -.017, .017, .05)): switch(k, at(f, x, -.018), True, 'red' if i == 3 else None)
    for i, x in enumerate((-.05, -.017, .017, .05)): lamp(k, at(f, x, .027), ('green', 'green', 'amber', 'red')[i])
    f, w, d = unit(k, 1, 3.489, 3.6, sheet['nav']); knob(k, at(f, -.045, -.022), .013); knob(k, at(f, .045, -.022), .013)
    for x in (-.016, 0, .016): k.box((x - .0055, 0, -.029), (x + .0055, .0045, -.017), 'grey', f, .0015)
    f, w, d = unit(k, 1, 3.607, 3.7, sheet['lights'])
    for i, x in enumerate((-.05, -.017, .017, .05)): knob(k, at(f, x, -.004), .009, .012)
    # stick with its boot, and the pedals
    k.lathe([(.075, 0), (.075, .006), (.066, .014), (.069, .022), (.054, .03), (.057, .038), (.042, .047), (.045, .055), (.03, .066), (.032, .073), (.0175, .086)], 'rubber', place(0, -.008, 3.79), 28, False)
    k.group = 'stick'; k.tube([(0, .06, 3.79), (0, .16, 3.785), (0, .26, 3.765), (0, .33, 3.74)], .0135, 'metal', 14)
    g = place(0, .33, 3.74, -.2); k.lathe([(.017, -.006), (.02, 0), (.0195, .012), (.0165, .02), (.0185, .04), (.0175, .058), (.019, .078), (.0165, .094), (.021, .105), (.0245, .116), (.0245, .134), (.02, .143), (.01, .147)], 'black', g, 20)
    k.box((-.0215, .104, -.016), (.0215, .137, .024), 'black', g, .006); k.lathe([(.0058, 0), (.0058, .004), (.0035, .006)], 'red', chain(g, place(-.009, .1455, -.006)), 12)
    k.lathe([(.0045, 0), (.006, .003), (.006, .006)], 'grey', chain(g, place(.009, .1455, -.002)), 10); k.box((-.0045, .085, .018), (.0045, .115, .031), 'red', g, .003); k.box((-.004, .02, .02), (.004, .098, .026), 'metal', g, .002); k.group = 'tub'
    for x in (-.115, .115):
        a = place(x, .085, 4.1, 0); k.box((-.045, -.012, -.055), (.045, 0, .055), 'metal', chain(a, place(0, .035, 0, .95)), .003)
        for i in range(5): k.box((-.04, 0, -.044 + .02 * i), (.04, .0035, -.037 + .02 * i), 'black', chain(a, place(0, .035, 0, .95)))
        k.tube([(x, .1, 4.13), (x, .05, 4.2), (x, -.005, 4.24)], .009, 'metal'); k.box((x - .016, -.008, 3.8), (x + .016, .002, 4.2), 'metal', bevel=.002)
    # under the panel: gear handle, emergency handle, a row of warning lamps
    a = place(-.262, .605, 3.872, 0, 0, -.22); k.box((-.017, -.052, -.012), (.017, .052, .012), 'dark', a, .003); k.box((-.0035, -.022, -.05), (.0035, -.014, -.008), 'metal', a); k.lathe([(.013, -.004), (.0155, 0), (.013, .004)], 'red', chain(a, place(0, -.018, -.055, 0, math.pi / 2)), 18)
    a = place(.265, .47, 3.873, 0, 0, .22); k.box((-.024, -.013, -.02), (.024, .013, .006), 'stripe', a, .003); k.tube([(-.02, 0, -.018), (-.02, 0, -.045), (.02, 0, -.045), (.02, 0, -.018)], .004, 'yellow', 8, a)
    for i in range(6): k.box((-.075 + .0255 * i, .4745, 3.892), (-.053 + .0255 * i, .4865, 3.902), ('amber', 'amber', 'red', 'green', 'amber', 'red')[i])
    # walls: frames, rails with rivets, looms, pipes, map case, lamps, canopy lever
    for s in (-1, 1):
        x = s * .399
        for z in (3.02, 3.3, 3.58): k.box((min(x, x - s * .011), .2, z - .012), (max(x, x - s * .011), .585, z + .012), 'teal', bevel=0)
        for z in np.arange(2.98, 3.84, .035):
            for y in (.565,): k.lathe([(.0032, 0), (.0026, .001), (.001, .0016)], 'teal', place(x - s * .0005, y, z, 0, s * math.pi / 2), 6)
        for z in (3.02, 3.3, 3.58):
            for y in np.arange(.31, .55, .03): k.lathe([(.0032, 0), (.0026, .001), (.001, .0016)], 'teal', place(x - s * .011, y, z, 0, s * math.pi / 2), 6)
        zz = np.linspace(2.98, 3.84, 16); k.tube([(x - s * .021, .533 + .003 * math.sin(9 * z), z) for z in zz], .0075, 'black'); k.tube([(x - s * .019, .513 + .003 * math.sin(7 * z + 1), z) for z in zz], .005, 'grey'); k.tube([(x - s * .018, .499, z) for z in zz], .0038, 'metal')
        for z in np.arange(3.08, 3.8, .14): k.box((min(x, x - s * .031), .492, z - .006), (max(x, x - s * .031), .545, z + .006), 'metal', bevel=0)
        a = place(x - s * .03, .575, 3.72, -.5, 0, -s * .5); k.lathe([(.012, -.03), (.0135, -.026), (.0135, .012), (.016, .016), (.016, .026), (.011, .03)], 'black', chain(a, place(0, 0, 0, math.pi / 2)), 14)
    k.box((-.392, .34, 3.1), (-.366, .47, 3.27), 'dark', bevel=.004); k.box((-.388, .43, 3.115), (-.37, .483, 3.255), 'paper')
    k.box((.366, .395, 3.33), (.395, .475, 3.44), 'dark', bevel=.003); k.box((.3625, .407, 3.345), (.3665, .463, 3.425), 'grey')
    a = place(.372, .455, 3.62, 0, 0, 0); k.lathe([(.017, -.006), (.017, .006)], 'metal', chain(a, place(0, 0, 0, 0, math.pi / 2)), 16); k.box((-.005, -.006, -.095), (.005, .006, .01), 'stripe', a, .002); k.lathe([(.009, -.014), (.0105, 0), (.009, .014)], 'red', chain(a, place(0, 0, -.1, 0, math.pi / 2)), 14)
    # edge of the coaming over the panel, and bolts round the panel's own plates
    for s in (-1, 1):
        for y, z, x in [(.77, 3.899, .172), (.65, 3.899, .172), (.65, 3.868, .308), (.55, 3.868, .308), (.455, 3.868, .308), (.455, 3.898, .172), (.55, 3.898, .172)]:
            k.lathe([(.0045, 0), (.0042, .0018), (.0015, .0022)], 'metal', place(s * x, y, z - .0015, -math.pi / 2), 8)
    return k


def throttle():
    """What the throttles turn about."""
    return tuple(console(-1, 3.49)([[0, .012, 0]])[0])
