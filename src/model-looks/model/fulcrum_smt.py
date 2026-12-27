"""Makes mig29smt.looks: new models and paint for what the MiG-29SMT carries beyond the weapons of the MiG-29.

    python3 -I fulcrum_smt.py <the mod's .nobp file> <output folder>

The weapons it shares with the MiG-29 have the same old models, so mig29.looks covers them. Takes about a minute. Needs the same as fulcrum.py.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import own
from arms import *  # noqa: F403 - the names of one small painting language
from fulcrum import decoys, paint_decoys, rails

OLIVE = (.33, .355, .27)
FIN = (.60, .61, .605)


def turned_out(angle):
    """From a frame whose y points away from the axis of the missile to the missile."""
    a = np.radians(angle - 90)
    place = np.eye(4)
    place[:2, :2] = [[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]
    return place


def lattice(m, part, angle, z, inner, outer, half, depth, share):
    """A grid fin: a frame across the air stream with crossed plates in it."""
    out = turned_out(angle)
    share = share or {}

    def plate(name, a, b, thick):
        a, b = np.array(a, float), np.array(b, float)
        length = np.linalg.norm(b - a)
        ahead = np.array([*(b - a) / length, 0])
        place = np.eye(4)
        place[:3, :3] = np.column_stack([np.cross([0, 0, 1], ahead), [0, 0, 1], ahead])
        place[:3, 3] = [*(a + b) / 2, z]
        size = thick / 2, depth / 2, -depth / 2, .0002
        share[name] = m.loft(part, [box(length / 2, *size, k=1), box(-length / 2, *size, k=1)], name, share=share.get(name), move=out @ place, plain=True)

    for x in (-1, 1):
        plate("frame", (x * half, inner + .045), (x * half, outer), .004)
        plate("shoulder", (x * .020, inner - .004), (x * half, inner + .045), .004)
    plate("end", (-half, outer - .002), (half, outer - .002), .004)
    # the crossed plates, cut off where they meet the frame
    low, high = inner + .045, outer - .002
    step = (high - low) / 3
    for sign in (-1, 1):
        for start in np.arange(-3, 4) * step + low:
            ends = []
            for x in (-half, half): ends.append((x, start + sign * x + half))
            (x0, y0), (x1, y1) = ends
            clip = lambda y: (x0 + (y - y0) / (y1 - y0) * (x1 - x0), y)
            a, b = sorted(((x0, y0), (x1, y1)), key=lambda p: p[1])
            if b[1] < low + .01 or a[1] > high - .01: continue
            if a[1] < low: a = clip(low)
            if b[1] > high: b = clip(high)
            if np.hypot(a[0] - b[0], a[1] - b[1]) > .02: plate("web", a, b, .0016)
    return share


def r77():
    m, r = Model(), .100
    cut(m, "missile", rounds([(1.80, .001), (1.795, .007), (1.77, .022), (1.70, .048), (1.60, .070), (1.48, .087), (1.34, .097), (1.25, r), (.75, r), (0, r), (-.90, r), (-1.55, r),
                              (-1.76, r), *nozzle(-1.80, .083, .064, .14)]), 0)
    strake = grid = boss = band = None
    for a in CROSS:
        strake = m.fin("missile", [(.095, .70, -1.05, .012), (.150, .52, -.96, .007), (.158, .49, -.95, .003)], a, name="strake", share=strake, le=.03, te=.02)
        grid = lattice(m, "missile", a, -1.7675, .100, .3015, .0865, .063, grid)
        boss = bump(m, "missile", a - 90, .0995, -1.60, -1.785, .024, .012, "boss", boss)
        band = bump(m, "missile", a - 45, .0995, .95, .62, .012, .005, "boss", band)

    def body(c, S):
        c.zone(1.30, 9, (.60, .60, .565), .42)
        c.zone(1.765, 9, BARE, .5, .6)
        c.zone(-1.55, -9, (.55, .55, .54), .45, .3)
        seams(c, ((1.30, 0), (1.02, .055), (.80, .055), (.56, 0), (-.30, .06), (-1.10, .06), (-1.55, .05)))
        c.band(1.12, .030, INK)
        c.band(.68, .028, SCARLET)
        c.band(-.62, .034, BROWN)
        for a in (0, 1):
            c.text("Р-77", .28, S(a, 12), .052)
            c.panel(.90, S(a, 0), .13, .070, .010)
            c.lines(["ИЗД. 170-1", "СЕРИЯ 02 № 0771"], -.12, S(a, 14), .012)
        labels(c, S, ((.46, 14, "triangle"), (.06, -12, "label"), (-.42, -14, "cross"), (-.80, 14, "label"), (-1.30, 0, "panel")))
        tube(c, -1.799, .068)

    return m, paint_missile("R-77", PALE, body, dict(strake=FIN), small=(.36, .36, .36)), {"missile": "MiG29_R77"}


def kh29():
    m, r = Model(), .190
    cut(m, "missile", rounds([(1.95, .001), (1.945, .022), (1.93, .055), (1.905, .084), (1.875, .106), (1.85, .118), (1.83, .124), "hard", (1.825, .146), (1.80, .152), (1.65, .172),
                              (1.52, .184), (1.40, r), (.90, r), (.10, r), (-.85, r), (-1.55, r), (-1.87, r), (-1.92, .176), *nozzle(-1.95, .158, .112, .18)], 7), .10)
    vane = canard = wing = boss = duct = None
    for a in CROSS:
        vane = m.fin("missile", [(.165, 1.55, 1.375, .012), (.250, 1.405, 1.372, .007), (.264, 1.390, 1.370, .003)], a, name="vane", share=vane)
        canard = m.fin("missile", [(.183, 1.195, .955, .016), (.318, 1.105, .975, .009), (.335, 1.095, .980, .003)], a, name="canard", share=canard)
        wing = m.fin("missile", [(.183, -.91, -1.865, .024), (.525, -1.560, -1.852, .012), (.5555, -1.620, -1.848, .003)], a, name="wing", share=wing, le=.08, te=.06)
        boss = bump(m, "missile", a - 90, .1895, -.88, -1.89, .018, .008, "boss", boss)
    for a in (0, 180): duct = bump(m, "missile", a, .1895, .78, -.80, .026, .014, "boss", duct)

    def body(c, S):
        c.zone(1.828, 9, GLASS, .9)
        c.zone(1.775, 1.828, BARE, .5, .7)
        seams(c, ((1.775, 0), (1.60, .08), (1.28, .09), (.88, 0), (.10, .10), (-.80, .10), (-1.87, .08)))
        c.zone(-1.87, -9, BARE, .5, .7)
        c.band(.74, .045, INK)
        c.band(.62, .030, SCARLET)
        c.band(-.62, .045, BROWN)
        for a in (0, 1):
            c.text("Х-29Л", .36, S(a, 14), .070)
            c.panel(1.44, S(a, 0), .16, .10, .012)
            c.panel(-.32, S(a, -12), .26, .13, .015)
            c.lines(["ИЗД. 63", "ЗАВ. № 29-1406", "НЕ НАГРУЖАТЬ"], -.12, S(a, 18), .016)
        labels(c, S, ((.50, -16, "triangle"), (.24, -16, "label"), (-.50, 20, "cross"), (-1.05, 0, "label"), (-1.40, 0, "panel")))
        tube(c, -1.949, .118)

    return m, paint_missile("Kh-29L", PALE, body, dict(vane=FIN, canard=FIN, wing=(.59, .60, .595))), {"missile": "MiG29_KH29L"}


def kh31():
    """A ramjet: four long air ducts, each with a cone that covers its mouth until the booster has burnt out."""
    m, r = Model(), .180
    cut(m, "missile", rounds([(2.35, .001), (2.343, .012), (2.30, .048), (2.17, .098), (1.99, .139), (1.80, .165), (1.60, .179), (1.50, r), (.60, r), (0, r), (-.80, r), (-1.60, r),
                              (-2.27, r), (-2.32, .168), *nozzle(-2.35, .150, .118, .20)], 7), 0)
    duct = wing = tail = None
    for turn in (0, 90, 180, 270):
        duct = m.loft("missile", [box(.30, .004, .196, .168, .002), box(.27, .017, .214, .165, .008), box(.16, .036, .248, .165, .018), box(.02, .049, .279, .165, .028), "hard",
                                  box(.015, .046, .275, .165, .028), box(-.01, .046, .275, .165, .028), "hard", box(-.015, .050, .280, .165, .028), box(-1.10, .050, .280, .165, .028),
                                  box(-1.95, .050, .280, .165, .028), box(-2.06, .044, .262, .165, .024), box(-2.10, .030, .215, .165, .010)], "duct", share=duct, move=turned_out(turn))
    for a in CROSS:
        wing = m.fin("missile", [(.174, .54, -.25, .018), (.435, .270, -.158, .010), (.4595, .240, -.150, .003)], a, name="wing", share=wing, le=.06, te=.04)
        tail = m.fin("missile", [(.174, -1.76, -2.285, .018), (.365, -2.085, -2.272, .010), (.3845, -2.115, -2.268, .003)], a, name="tail", share=tail, le=.05, te=.04)

    def body(c, S):
        c.zone(1.60, 9, (.33, .335, .335), .42)
        c.zone(2.28, 9, BARE, .5, .6)
        seams(c, ((1.60, 0), (1.42, .08), (.98, .08), (.60, 0), (-.30, .09), (-1.45, .09), (-2.27, .07)))
        c.zone(-2.27, -9, BARE, .5, .7)
        c.band(1.37, .030, INK)
        c.band(.84, .030, SCARLET)
        c.band(-1.60, .045, BROWN)
        for a in (0, 1):
            c.text("Х-31П", 1.15, S(a, 0), .060)
            c.panel(.72, S(a, 26), .14, .10, .012)
        labels(c, S, ((1.50, 0, "triangle"), (.90, -24, "label"), (.48, 30, "cross"), (-1.20, 40, "label")))
        tube(c, -2.349, .124)

    rest = paint_missile("Kh-31P", PALE, body, dict(wing=FIN, tail=FIN))

    def paint(island, canvas):
        if island.name != "duct": return rest(island, canvas)
        c = canvas(base=PALE, smooth=.5)
        c.zone(.016, 9, (.52, .53, .52), .45)
        c.zone(-.012, .016, (.10, .10, .10), .8)
        for z, bolts in ((-.10, .05), (-.70, .05), (-1.30, .05), (-1.92, .05)): c.seam(z, bolts)
        for z in (-.40, -1.62): c.panel(z, 90, .16, .050, .006)
        c.label(-.92, 90, .06, .03)
        c.arrow(-1.12, 90, .035)
        return c.finish(.9, 1.2)

    return m, paint, {"missile": "MiG29_KH31P"}


def kab500():
    m, r = Model(), .200
    cut(m, "bomb", rounds([(1.525, .001), (1.52, .022), (1.50, .055), (1.47, .078), (1.435, .092), "hard", (1.43, .106), (1.415, .110), (1.36, .110), (1.345, .106), "hard", (1.34, .084),
                           (1.28, .082), (1.23, .090), "hard", (1.225, .094), (1.16, .121), (1.08, .149), (.98, .178), (.88, .194), (.78, r), (.20, r), (-.40, r), (-.96, r), (-1.10, .189),
                           (-1.38, .151), "hard", (-1.38, .147), (-1.515, .118), (-1.525, .110), "hard", (-1.525, .001)], 7), -.40)
    front = tail = boss = None
    for a in CROSS:
        front = m.fin("bomb", [(.17, .97, .085, .018), (.290, .600, .165, .009), (.304, .570, .172, .003)], a, name="front", share=front, le=.05, te=.04)
        tail = m.fin("bomb", [(.130, -1.09, -1.500, .018), (.385, -1.282, -1.486, .010), (.4045, -1.302, -1.482, .003)], a, name="tail", share=tail, le=.05, te=.04)
    for z in (.125, -.125): boss = m.loft("bomb", [box(z + .040, .014, .204, .18, .004), box(z + .026, .018, .220, .18, .007), box(z - .026, .018, .220, .18, .007), box(z - .040, .014, .204, .18, .004)],
                                          "boss", share=boss, plain=True)

    def body(c, S):
        c.zone(1.432, 9, GLASS, .9)
        c.zone(1.342, 1.432, (.40, .41, .40), .5, .4)
        c.zone(1.228, 1.342, (.10, .10, .10), .5)
        seams(c, ((1.12, .06), (.84, .10), (.66, 0), (-.62, .10), (-.96, 0), (-1.38, .07)))
        c.band(.74, .040, YELLOW)
        c.band(-.78, .035, BROWN)
        for a in (0, 1):
            c.text("КАБ-500Л", .30, S(a, 14), .066, (.86, .86, .82))
            c.panel(1.00, S(a, 0), .13, .09, .012)
            c.panel(-1.20, S(a, 0), .15, .09, .012)
            c.lines(["МАССА 525 КГ", "ПАРТИЯ 11-88"], -.26, S(a, 16), .020, (.80, .80, .76))
        labels(c, S, ((.52, -18, "triangle"), (.24, -18, "label"), (-.50, -16, "cross")))

    return m, paint_missile("KAB-500L", OLIVE, body, dict(front=(.32, .345, .262), tail=(.32, .345, .262))), {"bomb": "MiG29_KAB500L"}


RAILS = {
    "MiG29_AKU58": (.065, ((.95, .048), (.74, .116), (.53, .176), (.11, .207), (-.31, .225), (-.73, .243), (-.86, .246), (-.94, .223), (-1.15, .118)), (.032, -.269, -.205, -.91, .55), .042),
    "MiG29_AKU170": (.050, ((.75, .028), (.595, .071), (.44, .109), (.13, .127), (-.18, .141), (-.49, .154), (-.57, .156), (-.64, .136), (-.80, .075)), (.022, -.174, -.127, -.60, .47), .029),
}


def carriers():
    m, paint, parts = rails(RAILS, {"MiG29_AKU58": (.375, -.18, -.735), "MiG29_AKU170": (.345, -.065, -.475)}, {"MiG29_AKU58": .280, "MiG29_AKU170": .186})
    # the bomb rack: a beam with two pairs of sway braces
    part = "MiG29_BD3"
    m.loft(part, [box(.70, .030, 0, -.010, .003), box(.67, .052, 0, -.030, .008), box(.40, .070, 0, -.120, .014), box(-.62, .070, 0, -.120, .014), box(-.70, .055, 0, -.095, .008), "hard",
                  box(-.70, .001, -.040, -.042, .0002)], "beam")
    brace = foot = None
    for z in (.25, -.25):
        brace = m.loft(part, [box(z + .030, .100, -.082, -.106, .006), box(z + .020, .122, -.080, -.120, .008), box(z - .020, .122, -.080, -.120, .008), box(z - .030, .100, -.082, -.106, .006)],
                       "clamp", share=brace, plain=True)
        for x in (-.108, .108): foot = m.loft(part, [box(z + .026, .022, -.105, -.145, .005, x), box(z - .026, .022, -.105, -.145, .005, x)], "clamp", share=foot, plain=True)
    decoys(m, "mig29smt_cmpod")

    def all_paint(island, canvas):
        if island.name == "pod": return paint_decoys(canvas)
        if island.name != "beam": return paint(island, canvas)
        c = canvas(base=(.56, .60, .62), smooth=.42)
        for z in (.40, 0, -.45): c.seam(z, .05)
        for a in (0, 180): c.panel(.14, a, .20, .060, .008)
        c.triangle(-.20, 0, .035, SCARLET)
        c.triangle(-.20, 180, .035, SCARLET)
        return c.finish(1.2, 1.3)

    return m, all_paint, {**parts, part: part, "mig29smt_cmpod": "mig29smt_cmpod"}


GROUPS = {"R-77": (r77, 1024, 1024), "Kh-29L": (kh29, 1024, 1024), "Kh-31P": (kh31, 1024, 1024), "KAB-500L": (kab500, 1024, 1024), "carriers": (carriers, 1024, 1024)}


def main():
    source, folder = sys.argv[1:3]
    old = {part.name: part for part in bundle.parts(source, lambda name: name.startswith("mig29"))}
    book = own.Book()
    for name in sys.argv[3:] or GROUPS:
        group, width, height = GROUPS[name]
        model, paint, parts = group()
        book.add(*own.make(name, model, paint, {part: old[mesh] for part, mesh in parts.items()}, width, height))
    book.write(Path(folder) / "mig29smt.looks", "MiG-29SMT")


if __name__ == "__main__":
    main()
