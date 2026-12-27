"""Makes b52j.looks: new models and paint for the bombs and missiles of the B-52J.

    python3 -I stratofortress.py <the mod's .nobp file> <output folder> [groups]

From the mod it takes only how large the old models are. Takes about three minutes. Needs what fulcrum.py needs.
The AGM-154, GBU-12 and GBU-31 keep the mod's own models, which have proper paint.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import own
from arms import *  # noqa: F403 - the names of one small painting language
from weapons import agm158

PLUS = 0, 90, 180, 270
OLIVE, DRAB = (.27, .29, .19), (.21, .225, .155)
HULL, SHADE = (.52, .54, .56), (.36, .375, .39)
LIGHT = (.68, .69, .69)
STENCIL = (.70, .57, .20)        # the lettering on olive
SEEKER = (.05, .05, .06)

# Each old model: its name in the mod, how many points it has, how long and how wide it is.
OLD = {
    "MK82": ("flight", 993, 2.21, .36), "MK84": ("flight", 993, 3.28, .57), "MK62": ("flight", 993, 2.21, .27), "MK63": ("flight", 993, 3.0, .36),
    "MK56": ("flight", 737, 2.9, .53), "MK65": ("flight", 737, 3.25, .53), "M117": ("flight", 1089, 2.16, .41),
    "CBU87": ("flight", 889, 2.34, .58), "CBU52": ("flight", 889, 2.31, .58), "CBU103": ("flight", 953, 2.34, .53), "GBU38": ("flight", 1209, 2.38, .41),
    "B83": ("flight", 921, 3.67, .52), "B61": ("flight", 1081, 3.58, .42), "B53": ("flight", 881, 3.81, 1.27),
    "GBU10": ("flight", 1178, 4.32, 1.12), "GBU10 folded": ("stowed", 1178, 4.32, .46), "GBU28": ("flight", 1178, 5.84, 1.19), "GBU28 folded": ("stowed", 1178, 5.84, .37),
    "AGM142": ("flight", 1233, 4.82, 1.38), "AGM69": ("flight", 901, 4.83, .66), "AGM84": ("flight", 1033, 3.85, .70),
    "AGM129": ("flight", 336, 6.35, 3.1), "AGM129 folded": ("stowed", 320, 6.35, .89), "AGM181": ("flight", 272, 6.3, 2.8), "AGM181 folded": ("stowed", 256, 6.3, .8),
    "ADM160": ("flight", 297, 2.85, 1.7), "ADM160 folded": ("stowed", 281, 2.85, .37),
    "AGM158": ("flight", 7775, 4.27, 3.23), "AGM158 folded": ("stowed", 6304, 4.27, .61), "AGM86": ("flight", 5765, 6.32, 3.66), "AGM86 folded": ("stowed", 5572, 6.32, .75),
}


def dome(z0, z1, r, n=8, blunt=.001):
    """An elliptic nose from its tip z1 back to z0, where the body with radius r begins."""
    return [(z0 + (z1 - z0) * np.cos(t), max(r * np.sin(t), blunt)) for t in np.linspace(0, np.pi / 2, n)]


def closed(end, r): return ["hard", (end, r * .55), "hard", (end + .03, r * .5), "hard", (end + .03, .001)]


def bomb(base, body, fin=None, small=GREY, **skin):
    return paint_missile("", base, body, {name: fin or base for name in ("tail", "canard", "wing", "strake")}, small=small, **skin)


def lot(c, S, z, lines, size=.014, up=8):
    """The filling and lot number of a bomb, small, on both sides."""
    for a in (0, 1): c.lines(lines, z, S(a, up), size, STENCIL)


def general_purpose(old):
    """The Mk 80 family: plain bombs, and the same bodies as sea mines with short fins."""
    m = Model()
    cut(m, "MK82", rounds([(1.105, .001), (1.1045, .020), (1.075, .024), (1.052, .030), "hard", (1.05, .046), (.99, .079), (.87, .099), (.76, .112), (.64, .122), (.53, .1285), (.41, .133),
                           (.29, .136), (.18, .137), (-.30, .137), (-.60, .137), "hard", (-.602, .134), (-.68, .132), (-.76, .126), (-.86, .110), (-.96, .086), (-1.05, .062), (-1.105, .057), *closed(-1.105, .057)]), -.30)
    lugs(m, "MK82", .174, .125)
    m.parts["MK62"] = list(m.parts["MK82"])
    fins(m, "MK82", [(.045, -.66, -1.06, .010), (.12, -.74, -1.06, .008), (.250, -.89, -1.06, .004)], CROSS)
    fins(m, "MK62", [(.045, -.72, -1.06, .012), (.12, -.78, -1.06, .010), (.163, -.86, -1.06, .008)], CROSS, name="strake")
    again(m, "MK84", "MK82", size=old["MK84"].size)
    again(m, "MK63", "MK62", size=old["MK63"].size)

    def body(c, S):
        c.zone(1.0515, 9, BARE, .5, .7)
        c.zone(-.601, -9, DRAB)
        seams(c, ((1.02, 0), (-.601, .05), (-1.02, 0)))
        c.band(.80, .055)
        lot(c, S, .30, ["TRITONAL", "LOT 04-H"])
        labels(c, S, ((.60, 12, "label"), (-.34, -8, "cross"), (-.48, 8, "triangle"), (-.80, 0, "panel")))
        c.panel(0, 90, .09, .07, .03, "plate")
        inside(c, -1.105)

    return m, bomb(OLIVE, body, DRAB, BARE)


def bottom_mine(old):
    m = Model()
    cut(m, "MK56", rounds([*dome(1.21, 1.45, .265, 9), (.60, .265), (0, .265), (-.87, .265), "hard", (-.875, .194), (-1.10, .189), (-1.449, .189), *closed(-1.45, .189)], 7), 0)
    lugs(m, "MK56", .302, .25, (.385, -.385))
    fins(m, "MK56", [(.17, -.93, -1.33, .012), (.310, -1.02, -1.31, .008)], CROSS)
    again(m, "MK65", "MK56", size=old["MK65"].size)

    def body(c, S):
        c.zone(1.18, 9, (.17, .175, .17))
        c.zone(-.872, -9, BARE, .5, .6)
        seams(c, ((1.18, .06), (.55, .07), (-.45, .07), (-.80, .05), (-1.10, .05)))
        c.band(.86, .07)
        lot(c, S, .22, ["LOT 11-B"], .022)
        labels(c, S, ((.70, 6, "label"), (-.60, 8, "triangle"), (-.62, -10, "cross")))
        for a in (0, 1): c.panel(.40, S(a, -20), .22, .14, .03)
        for z in (.70, -.62): c.panel(z, 270, .20, .20, .10, "plate")
        inside(c, -1.45)

    return m, bomb((.20, .215, .19), body, (.24, .25, .235), BARE)


def m117(old):
    m = Model()
    cut(m, "M117", rounds([(1.08, .001), (1.079, .026), (1.045, .036), "hard", (1.043, .074), (.99, .118), (.90, .148), (.81, .168), (.72, .182), (.64, .193), (.55, .200), (.46, .204), (.37, .205),
                           (-.10, .205), (-.60, .205), "hard", (-.602, .201), (-.72, .196), (-.84, .170), (-.96, .132), (-1.04, .098), (-1.075, .085), *closed(-1.075, .085)], 7), -.10)
    lugs(m, "M117", .243, .19)
    square = lambda z, w: box(z, w, w, -w, .008)
    m.loft("M117", [square(-.70, .1475), square(-.86, .149), square(-1.08, .149), "hard", square(-1.08, .143), "hard", square(-.70, .1415), "hard", square(-.70, .1475)], "shroud")
    fins(m, "M117", [(.07, -.68, -1.07, .010), (.205, -.70, -1.07, .008)], CROSS)

    def paint_body(c, S):
        c.zone(1.044, 9, BARE, .5, .7)
        c.zone(-.601, -9, DRAB)
        seams(c, ((-.601, .06), (.98, 0)))
        c.band(.70, .06)
        lot(c, S, .22, ["TRITONAL", "LOT 68-02"])
        labels(c, S, ((.52, -16, "label"), (-.34, 6, "triangle"), (-.46, -8, "cross")))
        inside(c, -1.075)

    painter = bomb(OLIVE, paint_body, DRAB, BARE)

    def paint(island, canvas):
        if island.name != "shroud": return painter(island, canvas)
        c = canvas(base=DRAB, smooth=.42)
        seams(c, ((-.74, .05), (-1.05, .05)))
        return c.finish(1.2, 1.2)

    return m, paint


def dispenser(old):
    """Cluster bombs: the tactical dispenser, plain and with the wind-corrected tail."""
    m = Model()
    front = [(1.17, .001), (1.169, .040), (1.150, .060), "hard", (1.148, .072), (1.11, .120), (1.05, .147), (.99, .166), (.94, .179), (.88, .189), (.82, .195), (.75, .199), (.69, .200), (0, .200)]
    m.loft("CBU87", rounds(front, 7), "body")
    lugs(m, "CBU87", .239, .19)
    share = None
    for a in (90, -90): share = bump(m, "CBU87", a, .199, .66, -.78, .012, .0068, "rail", share)
    m.parts["CBU103"] = list(m.parts["CBU87"])
    m.loft("CBU87", rounds([(0, .200), (-.80, .200), "hard", (-.802, .197), (-.92, .192), (-1.01, .177), (-1.09, .153), (-1.169, .124), *closed(-1.17, .124)], 7), "body")
    fins(m, "CBU87", [(.115, -.77, -1.17, .012), (.20, -.81, -1.15, .009), (.290, -.85, -1.13, .005)], PLUS)
    m.loft("CBU103", rounds([(0, .200), (-.72, .200), "hard", (-.722, .1965), (-.85, .191), (-.96, .171), (-1.06, .138), (-1.169, .100), *closed(-1.17, .100)], 7), "body")
    fins(m, "CBU103", [(.10, -.75, -1.17, .014), (.25, -.80, -1.145, .010), (.370, -.83, -1.13, .005)], CROSS, name="wing")
    again(m, "CBU52", "CBU87", size=old["CBU52"].size)

    def body(c, S):
        front = c.Z.max() > .5
        c.zone(1.149, 9, BARE, .5, .7)
        seams(c, ((1.02, 0), (.72, .06), (-.76, .05), (-1.06, 0)))
        if front:
            c.band(.80, .055)
            lot(c, S, .46, ["LOT 02"], up=16)
            labels(c, S, ((.60, -14, "label"), (.12, -14, "cross")))
            c.panel(.95, 90, .10, .07, .02)
        else:
            labels(c, S, ((-.30, 14, "triangle"), (-.52, -14, "label"), (-.18, -14, "cross"), (-.92, 0, "panel")))
        c.long(270, .70, -.74)
        for z in (.44, -.44): c.panel(z, 270, .10, .08, .02)
        inside(c, -1.17)

    return m, bomb(OLIVE, body, DRAB, BARE)


def jdam(old):
    """The small guided bombs: a Mk 82 with strakes and a guided tail."""
    m = Model()
    cut(m, "GBU38", rounds([(1.19, .001), (1.1895, .020), (1.16, .025), (1.132, .031), "hard", (1.13, .060), (1.10, .079), (1.01, .099), (.92, .112), (.83, .122), (.74, .128), (.66, .133), (.56, .136),
                            (.48, .137), (-.10, .137), (-.57, .137), "hard", (-.572, .1335), (-.73, .131), (-.88, .117), (-1.02, .096), (-1.189, .070), *closed(-1.19, .070)]), -.10)
    lugs(m, "GBU38", .174, .125)
    fins(m, "GBU38", [(.128, .30, -.31, .022), (.165, .28, -.29, .014), (.206, .20, -.24, .006)], (0, 180), name="strake")
    fins(m, "GBU38", [(.070, -.87, -1.19, .014), (.13, -.92, -1.19, .010), (.212, -.97, -1.19, .005)], CROSS)
    share = None
    for z0, z1 in ((.36, .33), (-.33, -.36)): share = strap(m, "GBU38", z0, z1, .137, .003, share)

    def body(c, S):
        c.zone(1.131, 9, BARE, .5, .7)
        c.zone(-.571, -9, HULL, .45)
        seams(c, ((1.08, 0), (-.571, .05), (-.88, .045), (-1.10, 0)))
        c.band(.86, .05)
        for a in (0, 1):
            c.panel(-.72, S(a, 0), .13, .06, .01)
        labels(c, S, ((.66, 6, "label"), (-.46, 24, "triangle"), (-.46, -20, "cross"), (-1.0, 0, "label")))
        c.panel(-.74, 90, .12, .05, .02, "plate", LIGHT)
        inside(c, -1.19)

    return m, bomb(OLIVE, body, HULL, BARE, age="modern")


def silver(name, ends, body, tail, lug, finset):
    """The nuclear bombs: bare metal grey, a dark nose and few words."""
    m = Model()
    st = rounds([*body, "hard", (tail[0][0] - .002, tail[0][1] - .004), *tail[1:], *closed(-ends, tail[-1][1])], 7)
    cut(m, name, st, body[-2][0])
    lugs(m, name, lug[0], lug[1], lug[2])
    fins(m, name, *finset)

    def paint_body(c, S):
        c.zone(body[-3][0] + (ends - body[-3][0]) * (.32 if ends < 1.9 else .72), 9, (.24, .245, .25), .4)
        seams(c, ((body[-3][0] - .04, .07), (body[-2][0] - .30, 0), (tail[0][0] - .001, .06), (body[-3][0] * .4, .07)))
        c.band(body[-3][0] - .14, .035, SCARLET)
        labels(c, S, ((body[-3][0] - .28, 4, "label"), (tail[0][0] + .22, 8, "triangle"), (tail[0][0] + .20, -10, "cross")))
        for a in (0, 1): c.panel(tail[0][0] + .44, S(a, -4), .20, .10, .02)
        c.panel(.55, 90, .16, .10, .02)
        inside(c, -ends)

    return m, bomb((.60, .61, .61), paint_body, (.52, .53, .535), BARE)


def b83(old):
    front = [(1.835, .001), (1.832, .046), (1.79, .092), (1.73, .135), (1.63, .168), (1.53, .190), (1.43, .205), (1.33, .217), (1.23, .224), (1.13, .229), (1.03, .230), (0, .230), (-1.32, .230)]
    return silver("B83", 1.835, front, [(-1.32, .230), (-1.45, .225), (-1.58, .210), (-1.71, .187), (-1.834, .161)], (.267, .22, (.175, -.175)),
                  ([(.15, -1.34, -1.83, .018), (.28, -1.50, -1.82, .012), (.361, -1.60, -1.81, .006)], CROSS))


def b61(old):
    front = [(1.79, .001), (1.788, .033), (1.74, .066), (1.66, .097), (1.52, .120), (1.39, .136), (1.25, .147), (1.12, .155), (.98, .161), (.85, .164), (.72, .165), (0, .165), (-1.36, .165)]
    return silver("B61", 1.79, front, [(-1.36, .165), (-1.47, .162), (-1.57, .153), (-1.68, .140), (-1.789, .124)], (.203, .155, (.175, -.175)),
                  ([(.11, -1.37, -1.79, .014), (.22, -1.50, -1.785, .010), (.294, -1.60, -1.78, .005)], CROSS))


def b53(old):
    return silver("B53", 1.905, [*dome(1.43, 1.905, .635, 11)[:-1], (1.43, .635), (.10, .635), (-1.22, .635)], [(-1.22, .635), (-1.45, .600), (-1.70, .548), (-1.904, .495)],
                  (.672, .61, (.385, -.385)), ([(.48, -1.36, -1.90, .030), (.62, -1.46, -1.89, .022), (.741, -1.55, -1.88, .010)], CROSS))


def paveway(old):
    """Laser-guided bombs, with their tail fins out and folded."""
    m = Model()

    def seeker(part, z, k, r):
        """The guidance section in front of the body, whose end is at z."""
        st = [(z + .90, .001), (z + .898, .030 * k), (z + .885, .055 * k), (z + .86, .070 * k), (z + .84, .076 * k), "hard", (z + .838, .088 * k), (z + .80, .096 * k), (z + .76, .100 * k), (z + .62, .142 * k),
              (z + .47, .142 * k), "hard", (z + .465, .128 * k), (z + .34, .092 * k), (z + .19, .083 * k), (z + .16, .095 * k), (z + .02, .115 * k), (z - .02, .120 * k)]
        m.loft(part, rounds(st), "guidance")
        fins(m, part, [(.075 * k, z + .37, z + .20, .012), (r * .7, z + .33, z + .195, .008), (r, z + .29, z + .20, .004)], CROSS, name="canard")

    for name, z, r, k, wide, slim, front, rear in (
            ("GBU10", 1.71, .229, 1, .792, .230, [(1.71, .001), (1.7095, .126), (1.67, .176), (1.60, .206), (1.52, .221), (1.45, .228), (1.39, .229)], [(-1.41, .2275), (-1.49, .222), (-1.56, .210), (-1.64, .189), (-1.709, .165)]),
            ("GBU28", 2.47, .185, .81, .838, .186, [(2.47, .001), (2.4695, .102), (2.43, .142), (2.36, .167), (2.28, .179), (2.20, .184), (2.15, .185)], [(-2.17, .1835), (-2.25, .179), (-2.32, .170), (-2.40, .153), (-2.469, .133)])):
        end = rear[-1][0]
        body = rounds([*front, (0, r), (rear[0][0] + .005, r), "hard", *rear, *closed(end - .001, rear[-1][1])], 7)
        cut(m, name, body, 0)
        seeker(name, z, k, .309 if name == "GBU10" else .250)
        lugs(m, name, r + .038, r - .02, (.385, -.385))
        again(m, name + " folded", name)
        root, tip = .10 * k, rear[0][0] + .11
        fins(m, name, [(root, tip, end + .005, .022), (wide * .45, tip - .09, end + .003, .015), (wide, tip - .21, end + .01, .006)], CROSS)
        fins(m, name + " folded", [(root, tip, end + .005, .030), (slim * .93, tip - .02, end + .003, .030), (slim, tip - .05, end + .01, .012)], CROSS, name="strake")

    def body(c, S):
        long = c.i.h < 1.3      # the GBU-28 is the thinner one
        z = 2.47 if long else 1.71
        c.zone(-z + .305, -9, HULL, .45)
        seams(c, ((z - .20, .06), (-z + .305, .055), (.0 if not long else 1.2, 0), (-z + .10, 0)))
        c.band(z - .32, .06)
        lot(c, S, .95 if not long else 1.45, ["LOT 91-G"], .018)
        labels(c, S, ((z - .55, -14, "label"), (-.55, 12, "triangle"), (-.75, -10, "cross"), (-1.05, 4, "label")))
        inside(c, -z)

    painter = paint_missile("", OLIVE, body, {"tail": HULL, "canard": HULL, "strake": SHADE}, small=BARE)

    def paint(island, canvas):
        if island.name != "guidance": return painter(island, canvas)
        c = canvas(base=HULL, smooth=.46)
        z = c.Z.max() - .90
        c.zone(z + .839, 9, SEEKER, .9)
        c.zone(z + .467, z + .345, SHADE)
        seams(c, ((z + .64, .04), (z + .49, .04), (z + .15, .04)))
        c.panel(z + .55, 0, .09, .05, .008)
        c.panel(z + .55, 180, .09, .05, .008)
        c.label(z + .10, 0, .05, .03)
        c.label(z + .10, 180, .05, .03)
        return c.finish(1, 1.1)

    return m, paint


def agm142(old):
    m, r = Model(), .266
    cut(m, "AGM142", rounds([(2.41, .001), (2.405, .040), (2.39, .075), (2.36, .112), "hard", (2.355, .150), (2.32, .187), (2.23, .214), (2.15, .233), (2.06, .246), (1.97, .255), (1.89, .262), (1.71, r), (1.33, r),
                             (0, r), (-1.60, r), (-2.16, r), (-2.24, .258), (-2.33, .235), (-2.409, .205), *nozzle(-2.41, .200, .150, .20)], 8), 0)
    lugs(m, "AGM142", .304, .25, (.385, -.385))
    fins(m, "AGM142", [(.25, .97, -.96, .030), (.50, .46, -.91, .022), (.80, -.32, -.85, .014), (.967, -.78, -.95, .006)], CROSS, name="wing", le=.05, te=.04)
    fins(m, "AGM142", [(.19, -1.94, -2.38, .024), (.40, -2.08, -2.38, .016), (.540, -2.20, -2.39, .007)], CROSS)
    share = None
    for a in (90, -90): share = bump(m, "AGM142", a, .265, 1.30, -1.85, .030, .001, "rail", share)

    def body(c, S):
        c.zone(2.357, 9, SEEKER, .9)
        c.zone(2.20, 2.357, BARE, .5, .6)
        c.zone(-2.30, -9, BARE, .5, .6)
        seams(c, ((2.20, .05), (1.66, .07), (1.15, .07), (-1.02, .07), (-1.90, .07), (-2.30, 0)))
        c.band(1.52, .06)
        c.band(-1.30, .06, BROWN)
        labels(c, S, ((1.85, 10, "label"), (1.40, -14, "triangle"), (-1.15, 12, "label"), (-1.55, 8, "cross"), (-1.72, -10, "triangle")))
        for a in (0, 1):
            c.panel(1.90, S(a, -12), .24, .12, .02)
            c.panel(-1.46, S(a, -14), .26, .12, .02)
        c.panel(1.25, 90, .30, .16, .03)
        c.panel(-.90, 90, .30, .14, .03)
        inside(c, -2.41)

    return m, paint_missile("", (.57, .59, .60), body, dict(wing=HULL, tail=HULL), small=BARE)


def agm69(old):
    m, r = Model(), .222
    cut(m, "AGM69", rounds([(2.415, .001), (2.410, .011), (2.36, .070), (2.28, .113), (2.15, .151), (2.02, .176), (1.89, .194), (1.76, .207), (1.63, .216), (1.50, .221), (1.36, r), (0, r), (-1.40, r), (-2.12, r),
                            (-2.19, .217), (-2.27, .203), (-2.35, .176), (-2.414, .156), *nozzle(-2.415, .154, .115, .18)], 7), 0)
    lugs(m, "AGM69", .259, .21, (.385, -.385))
    fins(m, "AGM69", [(.16, -1.87, -2.41, .022), (.29, -2.03, -2.41, .015), (.378, -2.13, -2.41, .007)], (90, -30, 210))

    def body(c, S):
        c.zone(1.86, 9, (.20, .205, .21), .42)
        seams(c, ((1.86, .06), (1.20, .07), (-1.55, .07), (-2.12, .05)))
        c.band(1.42, .05)
        c.band(-1.36, .05, BROWN)
        labels(c, S, ((1.55, 4, "label"), (1.02, -10, "triangle"), (-.62, 8, "label"), (-1.15, -8, "cross"), (-1.75, 4, "panel")))
        for a in (0, 1): c.panel(1.05, S(a, 14), .22, .10, .02)
        c.long(270, 1.10, -1.45)
        inside(c, -2.415)

    return m, paint_missile("", LIGHT, body, dict(tail=(.60, .61, .61)), small=BARE)


def agm84(old):
    m, r = Model(), .171
    cut(m, "AGM84", rounds([*dome(1.38, 1.925, r, 11)[:-1], (1.38, r), (.70, r), (.20, r), (-.95, r), (-1.75, r), (-1.79, .168), (-1.83, .159), (-1.88, .145), (-1.924, .129), *nozzle(-1.925, .127, .100, .20)], 7), .20)
    lugs(m, "AGM84", .209, .16, (.385, -.385))
    fins(m, "AGM84", [(.16, .50, -.12, .020), (.33, .27, -.12, .014), (.492, .08, -.12, .006)], CROSS, name="wing")
    fins(m, "AGM84", [(.125, -1.54, -1.92, .018), (.27, -1.65, -1.92, .012), (.397, -1.76, -1.92, .006)], CROSS)
    m.loft("AGM84", [box(-.38, .062, -.13, -.226, .012), "hard", box(-.38, .072, -.13, -.231, .014), box(-.55, .080, -.13, -.231, .016), box(-.72, .076, -.13, -.222, .02), box(-.93, .05, -.13, -.174, .01)], "inlet")
    m.loft("AGM84", [box(-.3785, .058, -.172, -.222, .010), box(-.379, .058, -.172, -.222, .010), "hard", box(-.379, .001, -.196, -.198, .0005)], "hole", plain=True)
    share = None
    for z0, z1 in ((.90, .87), (-1.17, -1.20)): share = strap(m, "AGM84", z0, z1, r, .003, share)

    def body(c, S):
        c.zone(1.40, 9, (.74, .74, .73), .42)
        c.zone(-1.76, -9, BARE, .5, .6)
        seams(c, ((1.40, .05), (1.02, .055), (.60, .055), (-.32, .055), (-1.02, .055), (-1.50, .055), (-1.76, 0)))
        c.band(.78, .045)
        c.band(-1.32, .045, BROWN)
        labels(c, S, ((1.22, 6, "label"), (.70, -18, "triangle"), (-.55, 14, "label"), (-.72, 20, "cross"), (-1.10, 16, "triangle")))
        for a in (0, 1): c.panel(-.62, S(a, -2), .22, .09, .015)
        c.panel(1.20, 90, .16, .09, .02)
        inside(c, -1.925)

    painter = paint_missile("", (.56, .58, .59), body, dict(wing=HULL, tail=HULL), small=BARE)
    return m, darkened(painter, inlet=HULL)


def darkened(painter, stealth=False, **boxes):
    """Paints an inlet's box in the colour given and the hole at its front black."""

    def paint(island, canvas):
        if island.name == "hole":
            c = canvas(base=VOID, smooth=.2)
            return c
        if island.name not in boxes: return painter(island, canvas)
        c = canvas(base=boxes[island.name], smooth=.45, stealth=stealth)
        z0, z1 = c.Z.min(), c.Z.max()
        seams(c, ((z1 - .05, .04), ((z0 + z1) / 2, .04)))
        return c.finish(1.1, 1.2)

    return paint


def lens(z, w, top, bottom, k=1.0):
    """The cross-section of a stealthy missile: sharp edges at the sides, a round back and a flat belly. k makes it smaller."""
    mid = 0
    y = lambda v: v * k
    return z, [(-.507 * w * k, y(bottom)), (-w * k, mid), (-.293 * w * k, y(top)), (.293 * w * k, y(top)), (w * k, mid), (.507 * w * k, y(bottom))], [.12 * w * k, .03 * w * k, .55 * w * k, .55 * w * k, .03 * w * k, .12 * w * k], 5


def nose(z, y):
    """The point of such a missile, drawn towards height y."""
    return z, [(-.002, y - .001), (-.004, y), (-.001, y + .001), (.001, y + .001), (.004, y), (.002, y - .001)], [.0003] * 6, 5


def flat_exhaust(end, w, top, bottom, depth):
    rim, deep = lens(end, w, top, bottom, .80), lens(end + depth, w, top, bottom, .62)
    return ["hard", rim, "hard", deep, "hard", lens(end + depth, w, top, bottom, .004)]


def flank(c, S, hatches, slots, marks, size=1.0):
    """One side of a stealthy missile: hatches (z, up, width, height, teeth), dark aerials (z, up) and small marks (z, up, kind)."""
    for i, (z, up, w, h, n) in enumerate(hatches): c.hatch(z, S(up), w, h, n, amp=.028 * size, tone=.03 if i % 2 else -.03)
    for z, up in slots: c.slot(z, S(up), .13 * size, .026 * size)
    for z, up, kind in marks: c.mark(z, S(up), kind)


def stealth(name, old, stations, point, wings, tail, inlet, middle, body_paint, colours, slot):
    """stations: (z, half width, top, bottom) from the nose back; wings, tail: spans and angles; inlet: a list of boxes, its front first."""
    m = Model()
    st = [*fine([point, *(lens(*q) for q in stations)], 2), *flat_exhaust(stations[-1][0], *stations[-1][1:], .16)]
    cut(m, name, st, middle)
    fins(m, name, *tail)
    m.loft(name, inlet, "inlet")
    z, corners, radius, k = inlet[0]
    c = np.array(corners)
    centre = c.mean(0)
    hole = [tuple(centre + (q - centre) * [.88, .72]) for q in c]
    m.loft(name, [(z + .0015, hole, radius * .7, k), (z + .001, hole, radius * .7, k), "hard", (z + .001, [tuple(centre + (np.array(q) - centre) * .01) for q in hole], .0001, k)], "hole", plain=True)
    again(m, name + " folded", name)
    share = None
    for a in (0, 180): share = m.fin(name, wings, a, name="wing", share=share, le=.10, te=.12)
    share = None
    x, z0, z1 = slot
    for s in (1, -1): share = m.loft(name + " folded", [box(z1, .006, .012, -.012, .003, s * x), box(z0, .006, .012, -.012, .003, s * x)], "hole", share=share, plain=True)
    painter = paint_missile("", colours[0], body_paint, dict(wing=colours[1], tail=colours[1]), small=BARE, stealth=True)
    return m, darkened(painter, True, inlet=colours[1])


def agm129(old):
    st = [(3.12, .120, .070, -.038), (2.92, .255, .187, -.101), (2.75, .305, .255, -.137), (2.58, .338, .304, -.164), (2.28, .363, .358, -.193), (1.98, .375, .390, -.210), (.40, .375, .390, -.210), (-1.20, .375, .390, -.210),
          (-2.27, .375, .390, -.210), (-2.55, .368, .378, -.205), (-2.83, .356, .359, -.193), (-3.00, .315, .305, -.165), (-3.172, .233, .214, -.116)]

    def body(c, S):
        c.zone(2.60, 9, (.30, .31, .32), .40)
        for z0, z1, k in ((2.60, 2.02, -.035), (.85, -.55, .03), (-2.45, -9, -.05)): c.section(z0, z1, k)
        c.seam(2.60, saw=18, amp=.05)
        for z in (2.02, .85, -.55, -1.55): c.seam(z)
        c.seam(-2.45, saw=18, amp=.05)
        for a in (0, 1):
            flank(c, lambda up: S(a, up), ((2.30, 24, .24, .15, 2), (1.72, 20, .34, .15, 1), (1.18, 30, .30, .17, 2), (.20, 22, .52, .17, 1), (-.95, 30, .36, .17, 2), (-1.98, 22, .42, .16, 1), (-2.68, 24, .20, .14, 2)),
                  ((1.98 + .16, 40), (-1.38, 40)), ((1.45, 14, "label"), (.62, 14, "box"), (-.72, 14, "arrow"), (-2.25, 14, "label")))
        c.hatch(1.35, 90, .40, .20, 2, tone=-.03)
        c.hatch(-1.10, 90, .50, .20, 2)
        c.window(.30, 90, .20, .12, (.33, .34, .36))
        c.hatch(.60, 270, .50, .24, 2)
        c.window(2.35, 270, .22, .14)
        inside(c, -3.172)

    return stealth("AGM129", old, st, nose(3.174, -.072), [(.33, .62, -.27, .036), (.60, .74, -.10, .030), (1.10, .95, .32, .020), (1.55, 1.15, .68, .008)],
                   ([(.16, -2.58, -3.08, .024), (.36, -2.71, -3.08, .016), (.510, -2.83, -3.08, .007)], (30, 150, 210, 330)),
                   [box(-.95, .125, -.15, -.262, .02), box(-1.02, .130, -.15, -.268, .025), box(-1.55, .130, -.15, -.268, .03), box(-1.84, .10, -.15, -.215, .01)], .40, body, ((.46, .475, .49), (.42, .435, .45)), (.366, -.25, .60))


def agm181(old):
    st = [(3.09, .128, .061, -.033), (2.90, .272, .162, -.087), (2.72, .325, .222, -.120), (2.55, .360, .264, -.142), (2.25, .387, .312, -.168), (1.95, .400, .338, -.182), (.40, .400, .338, -.182), (-1.20, .400, .338, -.182),
          (-2.25, .400, .338, -.182), (-2.53, .392, .327, -.176), (-2.80, .380, .311, -.167), (-2.98, .330, .260, -.140), (-3.148, .248, .186, -.100)]

    def body(c, S):
        c.zone(2.50, 9, (.18, .185, .195), .38)
        for z0, z1, k in ((2.50, 1.90, -.045), (.72, -.62, .035), (-2.35, -9, -.06)): c.section(z0, z1, k)
        c.seam(2.50, saw=18, amp=.05)
        for z in (1.90, .72, -.62, -1.62): c.seam(z)
        c.seam(-2.35, saw=18, amp=.05)
        for a in (0, 1):
            flank(c, lambda up: S(a, up), ((2.20, 20, .26, .14, 1), (1.55, 16, .34, .15, 2), (1.02, 24, .24, .15, 1), (.28, 18, .46, .16, 2), (-.30, 26, .26, .14, 1), (-1.12, 18, .44, .16, 2), (-1.98, 20, .36, .15, 1), (-2.60, 20, .20, .13, 2)),
                  ((2.02, 34), (-1.75, 34)), ((1.28, 11, "label"), (.60, 11, "box"), (-.75, 11, "arrow"), (-2.20, 11, "label")))
        c.hatch(1.20, 90, .40, .20, 2, tone=-.03)
        c.window(1.65, 90, .18, .11, (.23, .24, .255))
        c.hatch(.20, 270, .50, .24, 2)
        c.window(2.25, 270, .24, .15)
        inside(c, -3.148)

    return stealth("AGM181", old, st, nose(3.15, -.062), [(.35, .42, -.50, .036), (.70, .24, -.56, .026), (1.40, -.20, -.69, .008)],
                   ([(.12, -2.40, -3.00, .026), (.36, -2.58, -3.00, .018), (.516, -2.70, -3.00, .007)], (55, 125)),
                   [box(-.94, .130, .392, .27, .02), box(-1.02, .138, .400, .27, .025), box(-1.50, .138, .398, .27, .03), box(-1.83, .10, .350, .27, .01)], .40, body, ((.31, .32, .335), (.28, .29, .305)), (.392, -.50, .40))


def adm160(old):
    st = [(1.36, .048, .032, -.017), (1.27, .078, .060, -.032), (1.18, .102, .084, -.045), (1.00, .122, .114, -.062), (.82, .135, .137, -.074), (.52, .145, .162, -.087), (.23, .150, .176, -.094), (-.53, .150, .176, -.094),
          (-.82, .147, .170, -.091), (-1.07, .142, .161, -.087), (-1.26, .120, .131, -.070), (-1.424, .093, .097, -.052)]

    def body(c, S):
        c.zone(1.10, 9, (.36, .37, .38), .4)
        for z0, z1, k in ((1.10, .80, -.03), (.42, -.12, .025), (-.98, -9, -.045)): c.section(z0, z1, k)
        c.seam(1.10, saw=12, amp=.028)
        for z in (.80, .42, -.12, -.58): c.seam(z)
        c.seam(-.98, saw=12, amp=.028)
        c.band(.76, .026, (.72, .36, .10))
        for a in (0, 1):
            flank(c, lambda up: S(a, up), ((.95, 22, .11, .07, 1), (.60, 18, .15, .075, 2), (.13, 24, .20, .08, 1), (-.33, 18, .18, .08, 2), (-.78, 20, .15, .075, 1)),
                  ((-.90, 34),), ((.31, 10, "label"), (-.21, 10, "arrow")), .5)
        c.hatch(-.30, 90, .24, .09, 1, amp=.018, tone=-.03)
        c.window(.60, 270, .12, .08)
        inside(c, -1.424)

    return stealth("ADM160", old, st, nose(1.426, -.032), [(.13, .36, .06, .020), (.45, .28, .06, .014), (.85, .20, .05, .005)],
                   ([(.06, -1.11, -1.40, .012), (.19, -1.17, -1.395, .008), (.281, -1.23, -1.38, .004)], (50, 130, 270)),
                   [box(-.43, .046, -.05, -.150, .01), box(-.47, .050, -.05, -.153, .012), box(-.70, .050, -.05, -.153, .015), box(-.83, .035, -.05, -.115, .006)], .23, body, ((.60, .61, .62), HULL), (.147, .07, .35))


def jassm(old):
    """The body of the Eroge pack's new AGM-158, at the size of the mod's, with its wings out and folded."""
    m, painter, _ = agm158()
    place = lambda p: np.c_[p[:, 0] * 1.045, p[:, 1] - .145, p[:, 2] * 1.040 + .146]
    keep = [dict(p, v=place(p["v"])) for p in m.parts["Body"] if p["isl"].name != "pylon"]
    folded = [dict(p, v=place(p["v"])) for part in ("WingL", "WingR") for p in m.parts[part]]
    m.islands = [i for i in m.islands if i.name not in ("pylon", "tail")]
    m.parts = {"AGM158": keep, "AGM158 folded": [dict(p, first=False) for p in keep] + folded}
    upright = [(.0, -1.42, -2.08, .034), (.20, -1.52, -2.10, .028), (.45, -1.70, -2.13, .018), (.545, -1.79, -2.14, .008)]
    share = m.fin("AGM158", upright, 90, at=(0, -.145), name="fin")
    m.fin("AGM158 folded", upright, 90, at=(0, -.145), name="fin", share=share)
    share = None
    for a in (0, 180): share = m.fin("AGM158", [(.02, .50, .06, .034), (.30, .29, -.13, .032), (1.30, -.45, -.83, .020), (1.62, -.68, -1.05, .008)], a, at=(0, -.375), name="sweep", share=share, le=.10, te=.10)

    def paint(island, canvas):
        if island.name not in ("sweep", "fin"): return painter(island, canvas)
        c = canvas(base=(.36, .375, .395), smooth=.46, stealth=True)
        c.finedge()
        return c.finish()

    return m, paint


def agm86(old):
    m = Model()
    st = [(3.10, .110, -.130, -.340), (3.00, .190, -.070, -.440), (2.80, .260, -.020, -.520), (2.50, .310, .010, -.580), (2.25, .338, .022, -.598), (2.00, .355, .030, -.610), (1.00, .367, .030, -.630), (0, .370, .030, -.640),
          (-1.00, .370, .030, -.640), (-1.55, .366, .030, -.625), (-2.00, .355, .030, -.600), (-2.60, .300, 0, -.570), (-2.90, .240, -.040, -.500), (-3.12, .155, -.140, -.450)]

    def hull(z, w, top, bottom, k=1.0):
        mid = (top + bottom) / 2
        h = (top - bottom) / 2 * k
        w = w * k
        low, high = min(.92 * w, 1.05 * h), min(.36 * w, .7 * h)
        return box(z, w, mid + h, mid - h, (low, high, high, low), k=6)

    end = st[-1]
    body = [hull(3.16, .012, -.192, -.211), hull(3.148, .050, -.170, -.262), *(hull(*q) for q in st), "hard", hull(end[0], *end[1:], .82), "hard", hull(end[0] + .20, *end[1:], .62), "hard", hull(end[0] + .20, *end[1:], .005)]
    cut(m, "AGM86", body, 1.00, -1.00)
    m.loft("AGM86", [box(-1.52, .080, .112, -.05, .035, k=4), "hard", box(-1.52, .090, .120, -.05, .04, k=4), box(-1.80, .090, .120, -.05, .045, k=4), box(-2.30, .080, .095, -.05, .04, k=4), box(-2.80, .04, -.012, -.09, .01, k=4)], "inlet")
    m.loft("AGM86", [box(-1.5185, .074, .104, .036, .028, k=4), box(-1.519, .074, .104, .036, .028, k=4), "hard", box(-1.519, .001, .071, .069, .0004, k=4)], "hole", plain=True)
    m.loft("AGM86", [box(-3.10, .06, -.20, -.36, .04, k=4), box(-3.155, .055, -.21, -.35, .04, k=4), "hard", box(-3.155, .046, -.22, -.34, .035, k=4), "hard", box(-3.05, .04, -.225, -.335, .03, k=4), "hard", box(-3.05, .001, -.28, -.281, .0004, k=4)], "pipe")
    lugs(m, "AGM86", .062, .0, (.385, -.385))
    again(m, "AGM86 folded", "AGM86")
    fins(m, "AGM86", [(.02, -2.25, -2.86, .034), (.30, -2.37, -2.86, .026), (.650, -2.54, -2.86, .010)], (90,))
    share = None
    for a, x in ((-34, .25), (214, -.25)): share = m.fin("AGM86", [(0, -2.28, -2.70, .028), (.35, -2.42, -2.71, .020), (.640, -2.54, -2.71, .008)], a, at=(x, -.25), name="tail2", share=share)
    share = None
    for a in (0, 180): share = m.fin("AGM86", [(.28, .955, .19, .040), (.71, .63, -.02, .034), (1.40, .10, -.36, .022), (1.83, -.22, -.57, .008)], a, at=(0, -.28), name="wing", share=share, le=.10, te=.10)

    def paint_body(c, S):
        c.zone(2.86, 9, (.33, .34, .35), .42)
        c.zone(-3.02, -9, BARE, .5, .6)
        seams(c, ((2.86, .06), (2.05, .08), (1.30, .08), (.45, .08), (-.55, .08), (-1.40, .08), (-2.20, .08), (-2.78, .07)))
        c.band(1.72, .05)
        if -1 < c.Z.mean() < 1:
            for a in (0, 1): c.text("NO STEP", .10, S(a, 14), .030, k=.7)
        labels(c, S, ((2.45, 4, "label"), (1.15, 12, "triangle"), (.70, 16, "label"), (-.80, 14, "cross"), (-1.20, 10, "triangle"), (-1.85, 8, "label"), (-2.45, 0, "label")))
        for a in (0, 1):
            c.panel(2.30, S(a, 2), .30, .20, .02)
            c.panel(-1.75, S(a, -8), .36, .20, .02)
            c.panel(-2.52, S(a, 0), .24, .16, .02)
        for z in (1.55, .85, -.25, -.95): c.panel(z, 90, .40, .26, .03)
        for z in (1.60, .55, -.60, -1.70): c.panel(z, 270, .46, .24, .03)
        if c.Z.min() < -3.09: c.void(round(float(c.S.max())) - 3.5)

    painter = paint_missile("", (.62, .63, .635), paint_body, dict(wing=HULL, tail=HULL, tail2=HULL), small=BARE)
    pipes = darkened(painter, inlet=(.55, .56, .57))

    def paint(island, canvas):
        if island.name != "pipe": return pipes(island, canvas)
        c = canvas(base=STEEL, smooth=.5)
        c.me += .7
        c.void(round(float(c.S.max())) - 3.5)
        return c.finish(1.1, 1.3)

    return m, paint


GROUPS = {"Mk 80 family": (general_purpose, 1024, 1024), "mines": (bottom_mine, 1024, 512), "M117": (m117, 1024, 512), "cluster bombs": (dispenser, 1024, 1024), "GBU-38": (jdam, 1024, 512),
          "B83": (b83, 1024, 512), "B61": (b61, 1024, 512), "B53": (b53, 1024, 1024), "laser-guided": (paveway, 1024, 1024), "AGM-142": (agm142, 1024, 1024), "AGM-69": (agm69, 1024, 512), "AGM-84": (agm84, 1024, 512),
          "AGM-129": (agm129, 1024, 1024), "AGM-181": (agm181, 1024, 1024), "ADM-160": (adm160, 1024, 512), "AGM-158": (jassm, 1024, 1024), "AGM-86": (agm86, 1024, 1024)}


def find(parts, wanted):
    name, points, length, width = wanted
    return next(p for p in parts if p.name == name and len(p.points) == points and abs(p.size[2] - length) < .012 and abs(p.size[0] - width) < .012)


def main():
    source, folder = sys.argv[1:3]
    parts = bundle.parts(source, lambda name: re.match(r"(B52_)?(AGM|ADM|GBU|MK|CBU|B53|B61|B83|M117)", name))
    old = {name: find(parts, wanted) for name, wanted in OLD.items()}
    book = own.Book()
    for name in sys.argv[3:] or GROUPS:
        group, width, height = GROUPS[name]
        model, paint = group(old)
        book.add(*own.make(name, model, paint, {part: old[part] for part in model.parts}, width, height, shadow=.5))
    book.write(Path(folder) / "b52j.looks", "B-52J")


if __name__ == "__main__":
    main()
