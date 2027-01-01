"""What the Su-25's cockpit lacks: console equipment, throttles, stick, pedals, wall fittings. Game axes, metres.

Every piece is a list of faces with a paint: teal, dark, black, metal, red, yellow, stripe, grey, or 'panel' with its place on the panel sheet.
"""
import math
import os
import sys
import numpy as np

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../shared/model'))
from cabin_kit import Kit, beside, chain, grip, knob, lamp, place, plate, switch

SLOPE = math.atan2(.366 - .207, 3.616 - 3.062)      # the consoles rise towards the front
IDLE = .42                                          # the throttles lean back by this angle, and go forward from there
STICK = (0, .05, 3.79)                              # what the stick turns about


def console(side, z):
    """The middle of a console's top at z."""
    x = (.3055 if side > 0 else -.305)
    return place(x, .207 + (z - 3.062) * math.tan(SLOPE) + .0005, z, SLOPE)


def unit(k, side, z0, z1, uv, h=.012, w=.078):
    """One instrument box let into a console, from z0 to z1. Returns where its face lies."""
    zc = (z0 + z1) / 2; c = console(side, zc); d = (z1 - z0) / 2 / math.cos(SLOPE)
    return plate(k, c, w, d, uv, h), w, d


def build(sheet):
    """sheet: name -> place on the panel sheet, as sheet() of cabin_paint.py lays it out"""
    k = Kit(); at = beside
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
    grip(k, place(0, .33, 3.74, -.2)); k.group = 'tub'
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
            k.lathe([(.0045, 0), (.0042, .0018), (.0015, .0022)], 'metal', place(s * x, y, z, math.pi / 2), 8)
    return k


def throttle():
    """What the throttles turn about."""
    return tuple(console(-1, 3.49)([[0, .012, 0]])[0])
