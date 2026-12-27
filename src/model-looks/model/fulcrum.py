"""Makes mig29.looks: new models and paint for the missiles, launch rails, drop tanks and decoy pod of the MiG-29.

    python3 -I fulcrum.py <the mod's .nobp file> <output folder>

From the mod it takes only where the old models begin and end. Takes about a minute. Needs numpy, scipy, Pillow, UnityPy, etcpak
and bpy (Blender as a Python module), and the font DejaVu Sans Bold.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import own
from arms import *  # noqa: F403 - the names of one small painting language


def r73():
    m, r = Model(), .085
    cut(m, "missile", rounds([(1.45, .001), (1.4465, .015), (1.436, .034), (1.418, .052), (1.392, .067), (1.36, .0775), (1.325, .083), (1.29, r),
                              (.62, r), (-.05, r), (-.70, r), (-1.32, r), (-1.40, .0835), *nozzle(-1.45, .078, .060)]), -.05)
    shares = [None] * 5
    for a in CROSS:
        shares[0] = m.fin("missile", [(.080, 1.252, 1.150, .009), (.118, 1.182, 1.150, .006), (.130, 1.160, 1.150, .003)], a, name="vane", share=shares[0])
        shares[1] = m.fin("missile", [(.080, 1.095, .830, .012), (.176, .965, .862, .008), (.192, .945, .870, .003)], a, name="canard", share=shares[1])
        shares[2] = m.fin("missile", [(.080, -.880, -1.390, .014), (.232, -1.105, -1.362, .009), (.255, -1.150, -1.350, .003)], a, name="wing", share=shares[2])
        shares[3] = bump(m, "missile", a - 90, .0845, 1.130, .800, .013, .006, "boss", shares[3])
        shares[4] = bump(m, "missile", a - 90, .0845, -.860, -1.400, .012, .006, "boss", shares[4])

    def body(c, S):
        c.zone(1.352, 9, GLASS, .88)
        c.zone(1.300, 1.352, BARE, .55, .7)
        c.zone(-1.35, -9, BARE, .5, .7)
        seams(c, ((1.300, 0), (1.120, .045), (.780, .045), (.560, 0), (-.640, .05), (-.840, 0), (-1.350, .045)))
        c.band(.700, .030, INK)
        c.band(.520, .022, SCARLET)
        c.band(-.760, .030, BROWN)
        for a in (0, 1):
            c.text("Р-73", .30, S(a, 8), .040)
            c.panel(.965, S(a, 0), .16, .060, .008)
            c.lines(["ЗАВ. № 73-0418", "НЕ НАГРУЖАТЬ"], -.12, S(a, 6), .010)
        labels(c, S, ((.62, 12, "triangle"), (.02, -14, "label"), (-.45, 10, "cross"), (-.72, 0, "label"), (-1.10, 0, "panel")))
        tube(c, -1.449, .066)

    return m, paint_missile("R-73", PALE, body, dict(vane=BARE, canard=(.62, .63, .62), wing=(.60, .61, .605))), {"missile": "MiG29_R73"}


def r27(infrared):
    """The long-burn family: butterfly wings in the middle, broad tail fins. T has a heat seeker, R a radar one."""
    m, r = Model(), .115
    shift, name = (-.14, "MiG29_R27T") if infrared else (0, "MiG29_R27R")
    if infrared:
        nose = [(1.90, .001), (1.8955, .020), (1.882, .046), (1.860, .067), (1.832, .080), (1.810, .084), "hard", (1.804, .0905), (1.74, .0985), (1.64, .1085), (1.54, r)]
    else:
        nose = [(2.04, .001), (2.034, .007), (2.015, .018), (1.96, .038), (1.88, .061), (1.76, .085), (1.62, .101), (1.48, .1105), (1.36, r)]
    m_end = -2.04 - shift
    cut(m, "missile", rounds([*nose, (.90, r), (.10, r), (-.80, r), (-1.55, r), (m_end + .09, r), (m_end + .035, .108), *nozzle(m_end, .098, .074, .16)]), .10)
    shares = [None] * 5
    z = lambda v: v + shift if v > -.5 else v - shift     # the T is shorter at both ends
    for a in CROSS:
        shares[0] = m.fin("missile", [(.108, z(.985), z(.742), .018), (.30, z(.940), z(.575), .013), (.462, z(.905), z(.440), .008), (.485, z(.885), z(.430), .003)],
                          a, name="butterfly", share=shares[0], le=.10, te=.08)
        shares[1] = m.fin("missile", [(.108, z(-.985), z(-1.940), .020), (.375, z(-1.575), z(-1.922), .010), (.400, z(-1.625), z(-1.915), .003)],
                          a, name="tail", share=shares[1], le=.07, te=.05)
        shares[2] = bump(m, "missile", a - 90, .1145, z(1.04), z(.69), .020, .010, "boss", shares[2])
        shares[3] = bump(m, "missile", a - 90, .1145, z(-.94), z(-1.95), .013, .006, "boss", shares[3])
    for a in (0, 180): shares[4] = bump(m, "missile", a, .1145, z(.62), z(-.92), .016, .009, "boss", shares[4])

    def body(c, S):
        if infrared:
            c.zone(1.807, 9, GLASS, .88)
            c.zone(1.735, 1.807, BARE, .55, .7)
        else:
            c.zone(1.40, 9, (.30, .305, .31), .42)
            c.zone(1.985, 9, BARE, .5, .6)
        seams(c, ((z(1.40), .06), (z(1.12), .06), (z(.655), .06), (z(.40), 0), (z(-.30), .07), (z(-.96), .07), (z(-1.95), .05)))
        c.zone(z(-1.95), -9, BARE, .5, .7)
        c.band(z(.52), .040, INK)
        c.band(z(.32), .028, SCARLET)
        c.band(z(-.86), .040, BROWN)
        for a in (0, 1):
            c.text("Р-27Т" if infrared else "Р-27Р", z(-.02), S(a, 10), .055)
            c.panel(z(1.25), S(a, 12), .17, .075, .010)
            if not infrared: c.panel(-.68, S(a, -14), .22, .080, .010)
            c.lines(["ИЗД. 470-3" if infrared else "ИЗД. 470-1", "СЕРИЯ 04 № 1183"], -.56 if infrared else -.44, S(a, 14), .012)
        labels(c, S, ((z(.58), 24, "triangle"), (z(.22), -12, "label"), (z(-.16), -16, "cross"), (-.60, -16, "label"), (z(-1.45), 0, "panel"))[:5 if infrared else 3])
        tube(c, m_end + .001, .088)

    return m, paint_missile(name, PALE, body, dict(butterfly=(.61, .62, .61), tail=(.60, .61, .605))), {"missile": name}


def r60():
    m, r = Model(), .060
    m.loft("missile", rounds([(1.045, .001), (1.0425, .012), (1.034, .027), (1.018, .039), (.996, .0475), (.965, .054), (.93, .0585), (.90, r), (.3, r), (-.4, r), (-.96, r),
                              (-1.01, .058), *nozzle(-1.045, .053, .040, .08)], 5), "body")
    shares = [None] * 5
    for a in CROSS:
        shares[0] = m.fin("missile", [(.056, .946, .885, .007), (.080, .905, .885, .005), (.090, .890, .885, .002)], a, name="vane", share=shares[0])
        shares[1] = m.fin("missile", [(.056, .848, .685, .009), (.138, .785, .708, .006), (.150, .772, .714, .002)], a, name="canard", share=shares[1])
        shares[2] = m.fin("missile", [(.056, -.618, -1.005, .011), (.180, -.815, -.990, .007), (.195, -.845, -.985, .002)], a, name="wing", share=shares[2])
        shares[3] = bump(m, "missile", a - 90, .0598, -.60, -1.01, .008, .004, "boss", shares[3])
    shares[4] = bump(m, "missile", 0, .0598, .55, -.35, .007, .004, "boss", shares[4])

    def body(c, S):
        c.zone(.968, 9, GLASS, .88)
        c.zone(.935, .968, BARE, .55, .7)
        c.zone(-.975, -9, BARE, .5, .7)
        seams(c, ((.935, 0), (.870, .035), (.655, .035), (.42, 0), (-.40, .04), (-.590, 0), (-.975, .035)))
        c.band(.36, .022, SCARLET)
        c.band(.56, .018, INK)
        c.band(-.50, .022, BROWN)
        for a in (0, 1):
            c.text("Р-60М", .15, S(a, 8), .030)
            c.lines(["ИЗД. 62М", "№ 60-2217"], -.10, S(a, 8), .009)
        labels(c, S, ((.48, 10, "triangle"), (-.28, -10, "label"), (-.72, 0, "cross")))
        tube(c, -1.0445, .044)

    return m, paint_missile("R-60M", PALE, body, dict(vane=BARE, canard=(.62, .63, .62), wing=(.60, .61, .605))), {"missile": "MiG29_R60M"}


# Each rail: half its width, how low it hangs at places along it, the shoe the missile slides on (half width, height at the rear and front, ends), its clamps.
RAILS = {
    "MiG29_APU73": (.050, ((1.05, .028), (.82, .074), (.59, .117), (.13, .140), (-.33, .160), (-.79, .180), (-.94, .182), (-1.02, .175), (-1.25, .090)),
                    (.020, -.205, -.132, -1.01, .65), .026),
    "MiG29_APU73_O": (.040, ((1.05, .028), (.82, .081), (.59, .138), (.13, .180), (-.33, .221), (-.79, .261), (-.94, .268), (-1.02, .258), (-1.25, .136)),
                      (.020, -.295, -.150, -1.01, .65), .026),
    "MiG29_AKU470": (.050, ((.95, .039), (.74, .096), (.53, .148), (.11, .177), (-.31, .195), (-.73, .213), (-.86, .216), (-.94, .197), (-1.15, .104)),
                     (.028, -.236, -.172, -.91, .55), .036),
    "MiG29_APU60": (.045, ((.80, .022), (.625, .058), (.45, .091), (.10, .111), (-.25, .126), (-.60, .141), (-.71, .144), (-.775, .132), (-.95, .070)),
                    (.016, -.160, -.106, -.75, .48), .021),
    "MiG29_APU60_O": (.040, ((.80, .022), (.625, .063), (.45, .107), (.10, .141), (-.25, .172), (-.60, .202), (-.71, .208), (-.775, .193), (-.95, .105)),
                      (.016, -.228, -.120, -.75, .48), .021),
}


CLAMPS = {"MiG29_APU73": (.45, -.18, -.81), "MiG29_AKU470": (.375, -.18, -.735), "MiG29_APU60": (.332, -.135, -.602)}
LOW = {"MiG29_APU73": .214, "MiG29_APU73_O": .298, "MiG29_AKU470": .247, "MiG29_APU60": .171, "MiG29_APU60_O": .235}


def rails(table=RAILS, clamps=CLAMPS, low=LOW):
    m = Model()
    for name, (half, drop, (shoe, rear, front, z0, z1), jaw) in table.items():
        st = [box(drop[0][0], half * .35, 0, -drop[0][1] * .8, .004)]
        st += [box(z - .012 * (i == 0), half * (.72 if i == 0 else 1), 0, -y, (.018, .003, .003, .018)) for i, (z, y) in enumerate(drop)]
        last = drop[-1]
        st[-1] = box(last[0] + .004, half * .8, 0, -last[1], (.018, .003, .003, .018))
        st += ["hard", box(last[0], half * .8, -.002, -last[1] + .002, .002), "hard", box(last[0] - .0002, .0005, -last[1] / 2, -last[1] / 2 - .001, .0002)]
        m.loft(name, st, "rail")
        at = lambda z: rear + (front - rear) * (z - z0) / (z1 - z0)
        m.loft(name, [box(z1, shoe * .6, at(z1) + .03, at(z1) + .004, .002), box(z1 - .02, shoe, at(z1) + .03, at(z1), .003), box(z0 + .02, shoe, at(z0) + .03, at(z0), .003),
                      box(z0, shoe * .6, at(z0) + .03, at(z0) + .004, .002)], "shoe", plain=True)
        share, middle = None, clamps[name.removesuffix("_O")]
        for number, z in enumerate(reversed(middle)):
            y = at(z) - (low[name] + at(middle[-1])) * 1
            share = m.loft(name, [box(z + .045, jaw * .8, y + .03, y + .004, .002), box(z + .035, jaw, y + .03, y, .003), box(z - .035, jaw, y + .03, y, .003), box(z - .045, jaw * .8, y + .03, y + .004, .002)],
                           "clamp", share=share, plain=True)

    def paint(island, canvas):
        if island.name != "rail":
            c = canvas(base=BARE, smooth=.55)
            c.me += .55
            c.wear += .4
            return c.finish(1.3, 1.2)
        c = canvas(base=(.56, .60, .62), smooth=.42)
        front, back = c.Z.max(), c.Z.min()
        length = front - back
        for share, bolts in ((.10, .05), (.36, 0), (.62, 0), (.88, .05)): c.seam(front - share * length, bolts)
        for a in (0, 180):
            up = 20 if a == 0 else 160
            for share, w in ((.23, .20), (.50, .26), (.75, .20)): c.panel(front - share * length, up, w, .055, .008)
            c.label(front - .42 * length, up, .05, .025)
            c.triangle(front - .66 * length, up, .035, SCARLET)
        c.zone(front, front - .03 * length, BARE, .5, .5)
        return c.finish(1.2, 1.3)

    return m, paint, {name: name for name in table}


def decoys(m, part):
    """The pod with flares and chaff."""
    m.loft(part, rounds([(.80, .001), (.797, .010), (.785, .021), (.75, .036), (.70, .051), (.64, .065), (.55, .075), (-.62, .075), "hard", (-.62, .073), (-.72, .060),
                         (-.80, .030), "hard", (-.80, .001)]), "pod")


def paint_decoys(canvas):
    c = canvas(base=(.60, .64, .66), smooth=.44)
    for z, b in ((.55, .04), (.20, 0), (-.62, .04)): c.seam(z, b, -1)
    for a in (1, 0):
        for k in range(8): c.panel(.08 - k * .085, side(a, 0), .060, .060, .004, "sunk")
        c.text("АСО", .40, side(a, 6), .028)
        c.label(.28, side(a, 0), .045, .025)
    return c.finish(1.1, 1.2)


def tanks():
    m = Model()
    for part, ends, r, straight in (("MiG29_PTB1500", 2.45, .40, (1.10, -1.20)), ("MiG29_PTB1150", 2.30, .32, (1.10, -1.30))):
        nose, tail = ends - straight[0], ends + straight[1]
        curve = [(ends - nose * (1 - np.cos(t)), max(r * np.sin(t), .001)) for t in np.linspace(0, np.pi / 2, 12)]
        rear = [(straight[1] - tail * q, r * (1 - .86 * q ** 1.75)) for q in np.linspace(0, 1, 9)]
        st = [*curve, (.35, r), (-.45, r), *rear, "hard", (-ends, r * .06), "hard", (-ends + .02, .001)]
        flat = np.diag([1, .85 if r > .35 else 1, 1, 1])       # the large one is wider than high, to clear the ground
        cut(m, part, rounds(st, 8), -.45, move=flat)
    for part, half, height, length, brace in (("MiG29_PTB_PYLON_C", .060, .080, .95, (.070, .092, .65, -.80)), ("MiG29_PTB_PYLON_W", .050, .100, .80, (.060, .112, .50, -.65))):
        m.loft(part, [box(length, half * .3, 0, -.012, .003), box(length - .03, half * .6, 0, -.03, .006), box(length - .30, half, 0, -height, .008), box(-length + .08, half, 0, -height, .008),
                      box(-length, half * .35, 0, -height * .8, .004)], "pylon")
        w, y, z1, z0 = brace
        share = None
        for z in (z1 - .06, z0 + .06):
            share = m.loft(part, [box(z + .06, w * .85, -y + .03, -y + .006, .003), box(z + .045, w, -y + .032, -y, .004), box(z - .045, w, -y + .032, -y, .004), box(z - .06, w * .85, -y + .03, -y + .006, .003)],
                           "clamp", share=share, plain=True)
    decoys(m, "mig29_cmpod")

    def paint(island, canvas):
        n = island.name
        if n == "clamp":
            c = canvas(base=BARE, smooth=.5)
            c.me += .5
            return c.finish(1.2)
        if n == "pylon":
            c = canvas(base=(.60, .65, .67), smooth=.44)
            for z in (.42, -.42): c.seam(z, .05)
            for a in (0, 180): c.panel(0, a, .4, .045, .008)
            return c.finish(1.1, 1.2)
        if n == "pod": return paint_decoys(canvas)
        c = canvas(base=(.66, .70, .71), smooth=.46)
        big = c.P is not None and np.abs(c.P[..., 0]).max() > .36
        seams(c, ((1.55, .08), (1.10, .10), (.35, 0), (-.45, .10), (-1.25, .10), (-1.80, .08)))
        c.zone(2.24 if big else 2.10, 9, (.36, .37, .38), .45)
        c.long(90, 1.10, -1.25)
        c.long(270, 1.10, -1.25)
        c.band(.82, .035, SCARLET)
        for a in (0, 1):
            S = lambda up: side(a, up)
            c.text("ПТБ-1500" if big else "ПТБ-1150", .02, S(12), .085)
            c.lines(["ТОПЛИВО Т-1  ТС-1", "НЕ СТАНОВИТЬСЯ"], -.02, S(-4), .024)
            c.panel(-.85, S(-8), .26, .18, .03)
            c.crossbox(.60, S(-16), .06)
            c.triangle(-.62, S(16), .07, SCARLET)
            c.label(1.30, S(4), .09, .05)
            c.arrow(-1.42, S(0), .07)
        for z in (.72, -.55): c.panel(z, 90, .13, .13, .06)
        c.panel(.12, 90, .20, .12, .02, "plate")
        for z in (.45, -.75): c.panel(z, 270, .10, .10, .045)
        return c.finish(.9, 1.3)

    return m, paint, {name: name for name in ("MiG29_PTB1500", "MiG29_PTB1150", "MiG29_PTB_PYLON_C", "MiG29_PTB_PYLON_W", "mig29_cmpod")}


GROUPS = {"R-73": (r73, 1024, 1024), "R-27R": (lambda: r27(False), 1024, 1024), "R-27T": (lambda: r27(True), 1024, 1024), "R-60M": (r60, 1024, 1024),
          "rails": (rails, 1024, 1024), "tanks": (tanks, 2048, 1024)}


def main():
    source, folder = sys.argv[1:3]
    old = {part.name: part for part in bundle.parts(source, lambda name: name.startswith("mig29_"))}
    book = own.Book()
    for name in sys.argv[3:] or GROUPS:
        group, width, height = GROUPS[name]
        model, paint, parts = group()
        book.add(*own.make(name, model, paint, {part: old[mesh] for part, mesh in parts.items()}, width, height))
    book.write(Path(folder) / "mig29.looks", "MiG-29")


if __name__ == "__main__":
    main()
