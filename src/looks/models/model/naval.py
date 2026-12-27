"""Makes naval.looks: new models and paint for six missiles of Eroge's ships: HHQ-9C, HHQ-26, 48N6, 9M96E2, Dark Eagle and Zircon.

    python3 -I naval.py <folder with the .bundle files that ilspycmd -p takes out of the mod's DLL> <output folder> [missiles]

From the mod it takes where the old models begin and end, and the whole shape of the Zircon, which only gets new paint. Takes about
two minutes. Needs the same as macmillan.py.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np
import UnityPy
from PIL import Image
from scipy import ndimage

import bundle
import looks
import own
from arms import *  # noqa: F403 - the names of one small painting language
from macmillan import DUSK, EDGE, OCHRE, Atlas, Skin

PLUS = 0, 90, 180, 270
RADOME, SOOT = (.64, .645, .63), (.105, .108, .115)


def hhq9c():
    """A slim missile on a booster that falls off, so the two are parts of their own."""
    m = Model()
    nose = fine(rounds([(3.40, .001), (3.37, .012), (3.33, .028), (3.19, .062), (2.98, .099), (2.84, .114), (2.69, .121)], 7), 2)
    cut(m, "missile", [*nose, *rounds([(1.20, .121), (-.20, .122), (-1.28, .124), (-1.52, .124), "hard", (-1.535, .112), (-1.56, .100), (-1.80, .100), (-1.86, .098), "hard", (-1.86, .001)], 7)], 1.20)
    m.loft("booster", rounds([(-1.86, .001), "hard", (-1.86, .100), (-1.872, .130), (-1.89, .155), (-1.915, .168), (-1.95, .174), (-2.6, .174), (-3.24, .174), (-3.29, .171), "hard", (-3.292, .152),
                              "hard", (-3.10, .096), "hard", (-3.10, .001)], 7), "stage")
    m.loft("booster", rounds([(-3.10, .066), (-3.22, .086), (-3.33, .112), (-3.395, .124), "hard", (-3.40, .122), (-3.40, .114), "hard", (-3.24, .072), "hard", (-3.23, .001)], 6), "bell")
    shares = [None] * 4
    for a in PLUS:
        shares[0] = m.fin("missile", [(.118, -1.295, -1.700, .016), (.255, -1.505, -1.695, .010), (.285, -1.522, -1.694, .007), (.297, -1.545, -1.690, .003)], a, name="tail", share=shares[0])
        shares[1] = bump(m, "missile", a - 45, .1205, 1.66, 1.49, .024, .015, "aerial", shares[1])
        shares[2] = bump(m, "missile", a - 90, .1225, -1.02, -1.52, .011, .008, "root", shares[2])
        # jet vanes on their arms, behind the rim
        shares[3] = m.loft("booster", [box(-3.29, .030, .176, .128, .003), box(-3.33, .030, .195, .128, .003), "hard", box(-3.36, .030, .195, .150, .003), box(-3.388, .024, .158, .128, .003)],
                           "arm", share=shares[3], move=turned(a - 90), plain=True)
    base = (.475, .49, .50)

    def paint(island, canvas):
        n = island.name
        if n in ("bell", "arm"):
            c = canvas(base=(.30, .295, .29), smooth=.5, age="modern")
            c.me += .75
            if n == "bell": inside(c, -3.40)
            return c.finish(1, 1.2)
        if n == "aerial": return canvas(base=(.30, .31, .32), smooth=.45, age="modern").finish()
        if n == "stage":
            c = canvas(base=base, smooth=.46, age="modern")
            seams(c, ((-1.96, .055), (-2.42, 0), (-3.20, .055)))
            c.section(-2.42, -3.20, -.03)
            c.zone(-3.22, -3.32, (.33, .33, .33), .45, .55)
            c.band(-2.06, .030, BROWN)
            for a in (0, 1):
                c.panel(-2.20, side(a, 0), .16, .085, .010)
                c.panel(-3.04, side(a, -8), .14, .070, .010)
                c.long(side(a, 20), -2.46, -3.16, 0)
            for a in PLUS: c.panel(-3.14, a + 45, .05, .05, .025)
            labels(c, side, ((-2.55, 12, "label"), (-2.84, -10, "cross")))
            return c.finish(.8, 1.2)
        return missile(island, canvas)

    def body(c, S):
        c.zone(2.69, 9, RADOME, .40)
        c.zone(3.345, 9, (.40, .39, .38), .5, .6)
        c.section(1.74, 2.42, .03)
        c.section(-.96, .62, -.025)
        seams(c, ((2.69, .05), (2.42, .05), (1.74, .05), (1.40, 0), (.62, .055), (-.96, .055), (-1.24, .05)))
        c.zone(-1.535, -9, (.33, .33, .33), .45, .55)
        c.band(2.34, .026, YELLOW)
        c.band(.54, .030, BROWN)
        for a in (0, 1):
            c.panel(2.08, S(a, 8), .20, .080, .010)
            c.panel(1.18, S(a, -8), .26, .075, .010)
            c.panel(-1.10, S(a, 26), .14, .060, .008)
            for z in (2.55, 1.90): c.slot(z, S(a, -26), .10, .020)
        labels(c, S, ((1.80, -14, "label"), (.90, 14, "triangle"), (.30, -12, "label"), (-.40, 12, "cross")))

    missile = paint_missile("HHQ-9C", base, body, dict(tail=(.40, .41, .42)), small=(.40, .41, .42), age="modern")
    return m, paint, {"missile": "HHQ9C", "booster": "HHQ9C_Step"}


def hhq26():
    m = Model()
    nose = fine(rounds([(4.25, .001), (4.246, .014), (4.232, .027), (4.13, .066), (3.87, .131), (3.55, .190), (3.36, .224), (3.21, .247), (3.04, .258)], 8), 2)
    cut(m, "missile", [*nose, *rounds([(2.10, .270), (1.01, .284), (.55, .302), (-.03, .3305), (-.60, .3305), (-2.40, .3305), (-4.00, .3305), (-4.06, .327), "hard", (-4.08, .322), (-4.08, .292), "hard", (-3.86, .200),
                                       "hard", (-3.86, .001)], 8)], .55, -2.40)
    m.loft("missile", rounds([(-3.86, .125), (-3.96, .165), (-4.06, .198), (-4.12, .212), "hard", (-4.125, .208), (-4.12, .200), "hard", (-3.92, .110), "hard", (-3.90, .001)], 7), "bell")
    shares = [None] * 2
    for a in PLUS:
        shares[0] = m.loft("missile", [box(-4.05, .060, .3125, .268, .004), box(-4.12, .060, .3125, .272, .004), box(-4.22, .056, .3125, .276, .004), box(-4.25, .050, .306, .282, .003)], "tab",
                           share=shares[0], move=turned(a + 45), plain=True)
        shares[1] = bump(m, "missile", a, .3300, -.62, -3.70, .022, .0008, "duct", shares[1])
    teal, dark = (.215, .300, .315), (.115, .12, .125)

    def body(c, S):
        c.zone(3.21, 9, RADOME, .40)
        c.zone(4.20, 9, (.40, .39, .38), .5, .6)
        c.section(1.98, 3.21, .03)
        c.section(-.03, 1.01, -.04)
        c.zone(-.78, -9, dark, .40)
        c.section(-2.45, -.78, .10)
        seams(c, ((3.21, .07), (2.92, .07), (1.98, .07), (1.01, 0), (-.03, .08), (-.78, .08), (-2.45, 0), (-3.72, .08)))
        c.zone(-4.02, -9, (.32, .31, .30), .5, .7)
        c.band(3.08, .034, (.10, .105, .11))
        c.band(1.10, .050, (.10, .105, .11))
        c.band(.10, .050, (.10, .105, .11))
        c.band(.86, .028, YELLOW)
        for a in (0, 1):
            c.panel(2.62, S(a, 14), .30, .16, .014)
            c.panel(1.62, S(a, -16), .34, .14, .014)
            c.panel(.44, S(a, 20), .24, .12, .012)
            c.panel(-1.50, S(a, 0), .30, .13, .012)
            c.panel(-3.40, S(a, 14), .26, .13, .012)
            for z in (3.02, .92): c.slot(z, S(a, -30), .15, .028)
            c.long(S(a, 32), 1.92, 1.06, 0)
        for a in PLUS: c.panel(-3.88, a + 45, .09, .07, .03)
        labels(c, S, ((2.24, -14, "label"), (1.32, 14, "triangle"), (.62, -12, "label"), (-.42, 14, "cross"), (-1.95, -12, "label")))
        inside(c, -4.08)

    painter = paint_missile("HHQ-26", teal, body, {}, small=dark, age="modern")

    def paint(island, canvas):
        if island.name != "bell": return painter(island, canvas)
        c = canvas(base=(.30, .295, .29), smooth=.5, age="modern")
        c.me += .75
        inside(c, -4.12)
        return c.finish(1, 1.2)

    return m, paint, {"missile": "HQ26"}


def s48n6():
    m = Model()
    nose = fine(rounds([(3.75, .001), (3.742, .008), (3.70, .024), (3.60, .053), (3.49, .081), (3.14, .144), (2.74, .192), (2.20, .222), (1.70, .243), (1.17, .258)], 8), 2)
    cut(m, "missile", [*nose, *rounds([(-.10, .258), (-1.26, .258), (-2.55, .258), (-3.60, .258), (-3.68, .2565), "hard", (-3.69, .252), (-3.69, .214), "hard", (-3.50, .125), "hard", (-3.50, .001)], 8)], 1.17, -1.26)
    shares = [None] * 3
    for a in PLUS:
        shares[0] = m.fin("missile", [(.250, -2.62, -3.635, .034), (.440, -2.90, -3.690, .024), (.622, -3.150, -3.744, .014), (.638, -3.175, -3.750, .004)], a, name="tail", share=shares[0], le=.09, te=.07)
        shares[1] = bump(m, "missile", a - 90, .2575, -2.46, -3.66, .026, .012, "root", shares[1])
        shares[2] = bump(m, "missile", a - 45, .2575, .92, -2.30, .015, .009, "duct", shares[2])
    metal, blue = (.50, .505, .51), (.245, .315, .375)

    def body(c, S):
        c.me += .30
        c.zone(2.74, 9, SOOT, .42, 0)
        c.zone(3.70, 9, BARE, .5, .7)
        c.zone(1.17, 2.74, blue, .44, 0)
        c.zone(-2.66, -9, blue, .44, 0)
        seams(c, ((2.74, .06), (2.10, .06), (1.17, .06), (.20, 0), (-1.26, .07), (-2.38, 0), (-2.66, .06), (-3.44, .06)))
        c.zone(-3.60, -9, BARE, .5, .7)
        c.band(1.28, .040, YELLOW)
        c.band(-1.16, .045, SCARLET)
        for a in (0, 1):
            c.panel(2.42, S(a, 0), .20, .10, .012)
            c.panel(1.72, S(a, 14), .28, .13, .012)
            c.panel(.68, S(a, -16), .30, .12, .012)
            c.panel(-2.52, S(a, 0), .16, .10, .012)
            c.panel(-.55, S(a, 0), .10, .10, .05)
        for a in PLUS: c.panel(1.50, a + 45, .16, .08, .008, "sunk")
        labels(c, S, ((1.95, -16, "label"), (1.02, 16, "triangle"), (-.14, 14, "label"), (-1.62, -14, "cross"), (-2.12, 14, "label")))
        inside(c, -3.69)

    return m, paint_missile("48N6", metal, body, dict(tail=(.265, .335, .395)), small=(.30, .36, .41), age="modern"), {"missile": "S400_Visual"}


def s9m96():
    m = Model()
    nose = fine(rounds([(2.85, .001), (2.846, .007), (2.81, .019), (2.75, .039), (2.66, .061), (2.58, .080), (2.48, .099), (2.34, .111), (2.16, .1145)], 7), 2)
    cut(m, "missile", [*nose, *rounds([(1.91, .121), (1.10, .131), (.21, .146), (-1.10, .147), (-2.55, .147), (-2.82, .147), "hard", (-2.848, .142), (-2.85, .122), "hard", (-2.62, .084), "hard", (-2.62, .001)], 7)],
        1.10, -1.10)
    shares = [None] * 4
    for a in PLUS:
        shares[0] = m.fin("missile", [(.112, 2.165, 1.893, .015), (.178, 2.118, 1.892, .011), (.280, 2.042, 1.890, .007), (.293, 2.026, 1.892, .003)], a, name="canard", share=shares[0])
        shares[1] = m.fin("missile", [(.142, -2.375, -2.830, .018), (.188, -2.420, -2.832, .014), (.355, -2.600, -2.834, .008), (.370, -2.630, -2.832, .003)], a + 45, name="tail", share=shares[1])
        shares[2] = bump(m, "missile", a - 45, .1465, -2.34, -2.84, .017, .020, "root", shares[2])
        # small nozzles that push the missile sideways, around its middle
        shares[3] = bump(m, "missile", a - 45, .1455, .16, -.16, .019, .006, "jet", shares[3])
    blue = (.10, .27, .43)

    def body(c, S):
        c.zone(2.40, 9, blue, .48)
        c.zone(2.80, 9, (.42, .41, .40), .5, .6)
        c.section(1.60, 2.40, -.04)
        c.section(-.62, .60, -.05)
        seams(c, ((2.40, .045), (1.76, .045), (1.18, 0), (.60, .05), (-.62, .05), (-1.70, 0), (-2.26, .05)))
        c.band(.52, .045, blue)
        c.band(-.70, .030, BROWN)
        c.zone(-2.80, -9, BARE, .5, .7)
        for a in (0, 1):
            c.panel(1.46, S(a, 6), .22, .085, .010)
            c.panel(.38, S(a, 10), .12, .070, .010)
            c.panel(-2.05, S(a, 0), .16, .085, .010)
            c.slot(2.30, S(a, 0), .09, .018)
        labels(c, S, ((1.05, -12, "label"), (-.40, -10, "triangle"), (-1.05, 10, "label"), (-1.52, -10, "cross")))
        inside(c, -2.85)

    return m, paint_missile("9M96E2", (.70, .71, .71), body, dict(canard=(.60, .61, .615), tail=(.60, .61, .615)), small=(.55, .56, .57), age="modern"), {"missile": "9М96E2_Visual"}


def shell(z, outer, inner, n=14):
    """Half of a hollow cone, the left one."""
    t = np.linspace(-np.pi / 2, np.pi / 2, n)
    arc = lambda r: [(-r * np.cos(a), r * np.sin(a)) for a in t]
    soft = [0, *[9] * (n - 2), 0]
    return z, arc(outer) + arc(max(inner, 1e-3))[::-1], soft + soft, 1


def hollow(pieces):
    """The painter takes every bend for a bulge. On the inside of a shell its shading looks the wrong way, so this turns it round."""
    for piece in pieces:
        v, t = piece["v"], piece["t"]
        faces = np.zeros_like(v)
        np.add.at(faces, t.ravel(), np.repeat(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), 3, 0))
        piece["n"] = np.where((faces * piece["n"]).sum(1, keepdims=True) < 0, -piece["n"], piece["n"])


def eagle():
    """Two boosters, and under a fairing in two halves the glider. Each falls off in turn, so all are parts of their own."""
    m = Model()
    m.loft("first", rounds([(.04, .001), "hard", (.04, .352), (.04, .430), (.03, .440), (-1.60, .440), (-3.30, .440), (-5.16, .440), (-5.215, .435), "hard", (-5.225, .425), (-5.225, .345), "hard", (-5.00, .200),
                            "hard", (-5.00, .001)], 9), "stage one")
    m.loft("first", rounds([(-4.92, .150), (-5.05, .245), (-5.20, .298), (-5.295, .318), "hard", (-5.304, .312), (-5.30, .298), "hard", (-5.02, .160), "hard", (-4.98, .001)], 8), "bell one")
    m.loft("second", rounds([(2.69, .001), "hard", (2.69, .398), (2.69, .4285), "hard", (2.689, .4285), (2.43, .440), (1.20, .440), (.12, .440), (.045, .438), "hard", (.04, .432), (.04, .352), "hard",
                             (.22, .200), "hard", (.22, .001)], 9), "stage two")
    m.loft("second", rounds([(.40, .080), (.26, .095), (.12, .118), (.05, .126), "hard", (.045, .122), (.05, .114), "hard", (.24, .060), "hard", (.24, .001)], 6), "bell two")
    m.loft("second", [box(1.07, .060, .441, .415, .010), box(.98, .108, .498, .415, .016), box(.96, .110, .498, .415, .016), box(.46, .110, .498, .415, .016), "hard", box(.43, .108, .494, .415, .014),
                      "hard", box(.43, .001, .46, .455, .0004)], "cover", plain=True)
    glider = fine(rounds([(4.224, .001), (4.215, .012), (4.20, .021), (4.03, .055), (3.67, .133), (3.12, .213), (2.72, .270)], 9), 2)
    m.loft("glider", [*glider, *rounds([(2.62, .283), (2.50, .300), "hard", (2.50, .270), (2.46, .200), "hard", (2.46, .001)], 9)], "glider")
    m.loft("glider", rounds([(2.70, .270), (2.70, .338), "hard", (2.68, .339), (2.44, .339), "hard", (2.43, .330), (2.43, .270)], 9), "collar", plain=True)
    share = None
    for a in PLUS: share = m.fin("glider", [(.265, 2.98, 2.500, .030), (.340, 2.78, 2.500, .020), (.386, 2.690, 2.502, .008)], a, name="vane", share=share)
    ogive = [(5.304, .012), (5.28, .034), (5.20, .066), (5.12, .095), (4.90, .160), (4.67, .220), (4.45, .270), (4.20, .320), (3.95, .364), (3.69, .401), (3.42, .426), (3.14, .440), (2.92, .437), (2.70, .4285)]
    halves = fine([shell(z, r, r - (.012 if z > 5.2 else .029)) for z, r in ogive], 2)
    share = m.loft("left", halves, "fairing")
    m.loft("right", halves, "fairing", share=share, move=turned(180))
    for half in ("left", "right"): hollow(m.parts[half])
    grey, tile = (.40, .405, .405), (.085, .087, .092)

    def paint(island, canvas):
        n = island.name
        if n.startswith("bell"):
            c = canvas(base=(.30, .295, .29), smooth=.5, age="modern")
            c.me += .75
            inside(c, -5.304 if n == "bell one" else .045)
            return c.finish(1, 1.2)
        if n in ("glider", "vane", "collar"):
            c = canvas(base=(.33, .335, .335) if n == "collar" else tile, smooth=.34, age="new")
            if n == "vane": c.finedge(k=.5)
            if n == "glider":
                c.zone(4.12, 9, (.15, .145, .14), .45, .3)
                for z in (4.12, 3.70, 3.28, 2.86): c.seam(z)
                for a in (0, 1): c.panel(3.06, side(a, 0), .16, .09, .01)
            return c.finish()
        c = canvas(base=grey, smooth=.42, age="modern")
        if n == "fairing":
            c.section(2.6, 3.46, -.04)
            seams(c, ((4.98, 0), (4.10, .08), (3.46, 0), (2.80, .08)))
            c.zone(4.98, 9, (.27, .275, .28), .45, .25)
            for z in (4.30, 3.70, 3.00): c.panel(z, 180, .18, .11, .014)
            c.label(3.30, 180, .07, .04)
            c.band(2.88, .040, YELLOW)
        elif n == "cover":
            c.wear += .2
        elif n == "stage one":
            c.section(-3.30, -1.60, .03)
            seams(c, ((-.10, .09), (-1.60, 0), (-3.30, 0), (-4.78, .09)))
            c.zone(-5.16, -9, (.32, .31, .30), .5, .7)
            c.band(-.24, .050, BROWN)
            for a in (0, 1):
                S = lambda up: side(a, up)
                c.panel(-.52, S(10), .30, .20, .016)
                c.panel(-2.45, S(0), .22, .16, .016)
                c.panel(-4.52, S(-12), .34, .18, .016)
                c.long(S(38), -.62, -4.70, 0)
            for a in PLUS: c.panel(-4.96, a + 45, .14, .10, .04)
            labels(c, side, ((-.95, -14, "label"), (-1.36, 16, "triangle"), (-2.90, 16, "cross"), (-3.90, 14, "label")))
            inside(c, -5.225)
        else:
            c.zone(2.435, 9, (.30, .305, .305), .45, .3)
            c.section(.16, 1.12, -.04)
            seams(c, ((2.28, .09), (1.12, 0), (.16, .09)))
            c.band(2.18, .045, BROWN)
            for a in (0, 1):
                S = lambda up: side(a, up)
                c.panel(1.92, S(12), .26, .18, .016)
                c.panel(.62, S(-8), .30, .18, .016)
                c.long(S(38), 2.24, .20, 0)
            labels(c, side, ((1.48, -14, "label"), (1.30, 14, "triangle"), (.92, 22, "cross")))
            inside(c, .04)
        return c.finish(.8, 1.2)

    names = dict(first="dark-eagle_Booster1", second="dark-eagle_Booster2", glider="dark-eagle_Body", left="dark-eagle_FairingLeft", right="dark-eagle_FairingRight")
    return m, paint, names


def zircon(source, part, size=2048, tint=.8):
    """The mod's shape is fine enough. Only its shade stays of its picture; the paint over it is ours."""
    flying = own.upright(part)
    image = next(t for t in (o.read() for o in UnityPy.load(str(source)).objects if o.type.name == "Texture2D") if t.m_Name.startswith("Zircon_") and t.m_Name.endswith("_Albedo")).image
    grey = np.asarray(image.convert("L"), "f4")[::-1] / 255
    shade = (ndimage.median_filter(grey, 9) / np.median(grey)).clip(.45, 1)
    shade = np.asarray(Image.fromarray((shade * 255).astype("u1")).resize((size, size), Image.BICUBIC), "f4") / 255
    a = Atlas(flying, size)
    s = Skin(a, (.555, .565, .575), .5 + .5 * shade)
    x, y, z = np.abs(s.x), s.y, s.z
    out, down = np.hypot(x, y), a.N[..., 1] < -.5

    scoop = (y < -.085) & (z > -.765) & (z < 2.46)
    fins = (z > -.80) & (z < -.05) & (x > .415) & ~scoop           # the two on top have the same place on the picture
    tail = (z < -3.42) & (z > -4.06) & (out > .392)
    body = (~scoop & ~fins & ~tail) * 1.
    glider, booster = body * (z > -.78), body * (z <= -.78)
    edges = np.linspace(1.2, 4.5, 60)
    wide = np.array([x[(glider > 0) & a.on & (np.abs(z - q) < .05)].max(initial=0) for q in edges])

    # the glider: pale and heat-proof on top, dark tiles below and along its sharp edges
    s.put(s.aa(np.where(down, -1., 1.)) * glider, (.185, .19, .20), .95, .36)
    s.section(-.20, 1.30, -.04, glider)
    s.section(2.55, 4.02, .03, glider)
    s.put(s.aa(np.interp(z, edges, wide) - x - .030) * glider * (z > 1.2) * (y < -.035), EDGE, .85, .38)
    s.put(s.aa(4.02 + .05 * (teeth(x / .12, 1) - .5) - z) * glider, (.12, .12, .125), .95, .40)
    s.seam(4.02, glider, .12, .05)
    s.seam(2.55, glider)
    s.seam(1.30, glider, .15)
    s.seam(-.20, glider)
    s.put(scoop * 1., (.21, .215, .225), .95, .42)
    for q in (1.60, .42): s.joint(np.abs(z - q), scoop * 1.)
    # the booster
    s.put(booster, (.45, .455, .465), .85, .46)
    s.section(-2.17, -.78, -.05, booster)
    s.seam(-.86, booster)
    s.seam(-1.40, booster)
    s.seam(-2.19, booster, .16)
    s.seam(-3.36, booster)
    s.put(s.aa(np.abs(z + 2.36) - .022) * booster, OCHRE, .85)
    s.put(s.aa(np.abs(z + 3.24) - .022) * booster, BROWN, .85)
    s.put(s.aa(z + 4.10) * booster, (.13, .13, .135), .95, .42)
    s.seam(-4.10, booster)
    for place in ((3.30, 0, "top", .34, .13), (2.02, 0, "top", .44, .20, 2), (.62, 0, "top", .50, .22, 2), (-.48, 0, "top", .30, .18), (1.72, .12, "side", .26, .10),
                  (.55, .12, "side", .34, .11), (3.10, 0, "bottom", .34, .16)):
        s.hatch(*place[:5], glider, *place[5:])
    for place in ((-1.12, 0, "top", .30, .20), (-2.72, 0, "top", .44, .18), (-2.72, 0, "side", .40, .16), (-2.72, 0, "bottom", .44, .18), (-1.12, 0, "bottom", .30, .20)):
        s.hatch(*place[:5], booster, *place[5:])
    s.window(1.02, 0, "top", .10, .08, glider)
    s.window(3.62, 0, "bottom", .16, .10, glider)
    for q in (2.36, .12): s.slot(q, 0, "top", glider, .17, .028)
    s.slot(-3.06, 0, "side", booster, .17, .028)
    for q, u, face, only in ((1.48, .13, "top", glider), (.98, -.12, "top", glider), (-2.46, .10, "side", booster), (-3.12, -.10, "side", booster), (-1.62, .12, "top", booster)): s.label(q, u, face, only)
    s.put(fins | tail, (.36, .365, .375), .9, .42)
    for some, span in ((tail, out), (fins, x)):
        far = span[some & a.on].max()
        s.put(s.aa(far - .025 - span) * some, EDGE, .8, .38)
    s.joint(np.abs(out - .60), tail * 1., 0)

    colour, relief = s.finish()
    half = lambda m: m.reshape(size // 2, 2, size // 2, 2, -1).mean((1, 3))
    pictures = [looks.colour((colour / tint).clip(0, 1)), looks.mask(half(np.dstack([s.me, .4 + .6 * shade, 0 * shade, s.sm]))), looks.relief(relief / 2 + .5)]
    print("Zircon:", round(1 / float(np.median(a.px[a.on]))), "pixels a metre, the mod's shape")
    return pictures, [(part, np.hstack([part.points, part.normals, part.paint]), part.submeshes)]


# the mod's bundle and prefab of each, the size of its sheet, and how much its material darkens it if it does
MISSILES = {"HHQ-9C": (hhq9c, "NavalSAM", "hhq9cg_visual", 2048, 1024), "HHQ-26": (hhq26, "NavalSAM", "hhq26_visual", 2048, 1024),
            "48N6": (s48n6, "NavalBatch", "enc_48n6_visual", 2048, 1024, .8), "9M96E2": (s9m96, "NavalBatch", "enc_9m96_visual", 2048, 512),
            "Dark Eagle": (eagle, "StrikeExpansion", "dark-eagle", 2048, 2048),
            "Zircon": (None, "NavalBatch", "enc_3m22_visual")}


def main():
    source, folder = map(Path, sys.argv[1:3])
    book = own.Book()
    for name in sys.argv[3:] or MISSILES:
        shape, file, prefab, *sheet = MISSILES[name]
        path = source / f"ErogeNavalCollection.{file}.bundle"
        old = {p.name: p for p in bundle.parts(path, lambda n: n == prefab)}
        if name == "Zircon":
            book.add(*zircon(path, old["Zircon"]))
            continue
        model, paint, names = shape()
        width, height, tint = (*sheet, 1)[:3]
        pictures, entries = own.make(name, model, paint, {part: own.upright(old[mesh]) for part, mesh in names.items()}, width, height, tint=tint)
        book.add(pictures, own.laid(entries, [old[mesh].place for mesh in names.values()]))
    folder.mkdir(parents=True, exist_ok=True)
    book.write(folder / "naval.looks", "Eroge ships' missiles")


if __name__ == "__main__":
    main()
