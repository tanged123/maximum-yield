"""Makes ibis.looks: new models and paint for the AH-90 Super Ibis's own weapons, the grenade launcher turret under its nose and the
twin 23 mm gun on its side.

    python3 -I ibis.py <the mod's .nobp file> <output folder>

From the mod it takes only where the old models begin and end. Takes about a minute. Needs the same as fulcrum.py.

Both wear the game's paint for things that take the colour of the aircraft they hang on. So there is a second picture of the colour,
in which those places are white.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import own
from arms import *  # noqa: F403 - the names of one small painting language
from phoenix import about_x, about_y, block, rod

SKIN = (.42, .42, .42)          # what takes the aircraft's colour
WHITE_SKIN = (.97, .97, .97)    # the same places in the second picture
GUNMETAL = (.115, .117, .122)
STEEL_GREY = (.22, .222, .228)
CAN = (.235, .28, .20)
BLACK = (.03, .03, .035)
LENS = (.05, .035, .085)
UPWARDS = about_x(-90)          # the length of a loft stands up
ACROSS = about_y(90)            # it points to the right, with the loft's x backwards


def placed(turn, at=(0, 0, 0)):
    place = np.eye(4)
    place[:3, :3], place[:3, 3] = turn, at
    return place


def disc(m, part, turn, at, r, thick, name, share=None, k=4):
    """A short cylinder with a bevelled front."""
    b = min(.004, thick * .3)
    return m.loft(part, [circle(thick, .001, k=k), "hard", circle(thick, r - b, k=k), circle(thick - b, r, k=k), "hard", circle(0, r, k=k)], name, share=share, move=placed(turn, at), plain=True)


def nuts(m, part, turn, at, ring, n, r, thick, share=None, start=0):
    """A ring of bolt heads, six-sided."""
    turn = np.array(turn)
    for a in np.radians(start + np.arange(n) * 360 / n):
        place = placed(turn, np.array(at) + turn @ [np.cos(a) * ring, np.sin(a) * ring, 0])
        hexagon = lambda z, q: (z, [(q * np.cos(b), q * np.sin(b)) for b in np.radians(np.arange(6) * -60)], 1e-5, 1)
        share = m.loft(part, [hexagon(thick, r * .02), "hard", hexagon(thick, r), "hard", hexagon(0, r)], "nut", share=share, move=place, plain=True)
    return share


def plate(m, part, x, thick, outline, name, r=.012, share=None):
    """A flat plate that looks sideways. outline: (z, y) of its corners, lower front first, then up and to the back."""
    corners = [(-z, y) for z, y in outline]
    middle = np.mean(corners, 0)
    smaller = lambda q: [tuple(middle + (np.array(c) - middle) * q) for c in corners]
    b = min(.003, thick / 3)
    ends = [(thick / 2, smaller(.02), .0002, 2), "hard", (thick / 2, smaller(.965), r, 2), (thick / 2 - b, corners, r, 2), "hard"]
    back = [(-thick / 2 + b, corners, r, 2), (-thick / 2, smaller(.965), r, 2), "hard", (-thick / 2, smaller(.02), .0002, 2)]
    return m.loft(part, ends + back, name, share=share, move=placed(ACROSS, (x, 0, 0)), plain=True)


def turret():
    m = Model()
    # what turns: a drum in the nose, the ring it turns on, and the block between the arms
    part = "mount"
    wide = lambda z, r: circle(z, r, k=9)
    m.loft(part, [wide(0, .001), "hard", wide(0, .197), wide(-.008, .2055), wide(-.120, .2055), "hard", wide(-.120, .200), wide(-.126, .200), "hard", wide(-.126, .2055), wide(-.262, .2055), "hard",
                  wide(-.264, .203), wide(-.300, .168), "hard", wide(-.300, .148), wide(-.322, .148), "hard", wide(-.322, .168), wide(-.326, .172), wide(-.346, .172), wide(-.350, .168),
                  "hard", wide(-.350, .001)], "drum", move=placed(UPWARDS), plain=True)
    bolt = nuts(m, part, about_x(90), (0, -.349, 0), .158, 12, .0085, .008)
    yoke = lambda z, w, top, low, r: box(z, w, top, low, r, k=3)
    m.loft(part, [yoke(.153, .005, -.47, -.48, .001), "hard", yoke(.153, .096, -.392, -.598, .020), yoke(.147, .104, -.384, -.606, .022), "hard", yoke(.140, .124, -.350, -.640, .024), yoke(.132, .131, -.345, -.648, .026),
                  yoke(-.128, .131, -.345, -.648, .026), yoke(-.136, .124, -.350, -.640, .024), "hard", yoke(-.143, .104, -.384, -.606, .022), yoke(-.149, .096, -.392, -.598, .020), "hard", yoke(-.149, .005, -.47, -.48, .001)], "yoke")
    rib = hub = None
    for i in range(7): rib = block(m, part, (0, -.420 - i * .024, -.150), (.150, .007, .014), "rib", rib, .002)     # cooling ribs on its back
    for x in (-1, 1): hub = disc(m, part, about_y(90 * x), (x * .128, -.533, 0), .098, .012, "hub", hub, 5)
    for x in (-.060, .060): rod(m, part, (x, -.318, .146), (x, -.410, .158), .007, "cable")
    board = lambda z, w, out, r: box(z, w, .004, -out, (r, .0004, .0004, r), k=2)
    m.loft(part, [board(-.415, .070, .001, .0005), board(-.418, .074, .006, .003), "hard", board(-.418, .074, .006, .003), board(-.577, .074, .006, .003), "hard", board(-.577, .074, .006, .003), board(-.580, .070, .001, .0005)], "hatch", move=placed(UPWARDS, (0, 0, .153)), plain=True)

    # what rises: everything else, around the axis at y = 0
    part = "gun"
    m.loft(part, [circle(.190, .060), circle(-.190, .060)], "shaft", move=placed(ACROSS), plain=True)
    # left: the sights, in an armoured box
    x0, half = -.284, .120
    case = lambda z, top, low, r=.022, w=half: box(z, w, top, low, r, x0, k=3)
    m.loft(part, [case(.318, .100, .09, .001, .004), "hard", case(.318, .184, -.022, .016, .112), case(.314, .190, -.030, .020), case(.262, .191, -.105), case(.244, .191, -.113), case(.05, .191, -.113), case(-.222, .191, -.113),
                  case(-.240, .182, -.113), case(-.309, .101, -.113), case(-.318, .088, -.106, .016, .112), "hard", case(-.318, .002, -.004, .0005, .004)], "case")
    hole = lambda z, w, top, low, r: box(z, w, top, low, r, x0 - .004, k=2)
    m.loft(part, [hole(.312, .002, .09, .088, .0002), "hard", hole(.312, .066, .168, .006, .012), "hard", hole(.338, .066, .168, .006, .012), "hard", hole(.342, .070, .172, .002, .014), hole(.342, .078, .180, -.006, .018),
                  hole(.338, .082, .184, -.010, .020), "hard", hole(.314, .082, .184, -.010, .020)], "frame", plain=True)
    lens = small = None
    def eye(x, y, r, share):
        return m.loft(part, [circle(.0155, .001, k=5), circle(.0135, r * .5, k=5), circle(.008, r * .86, k=5), "hard", circle(.020, r * .88, k=5), circle(.020, r, k=5), "hard", circle(0, r, k=5)], "eye", share=share, move=placed(np.eye(3), (x, y, .312)), plain=True)
    lens = eye(x0 - .004, .118, .042, None)
    small = eye(x0 - .032, .038, .024, None)
    small = eye(x0 + .024, .038, .024, small)
    lid = lambda z, top, w=.005: box(z, w, top, -.075, .002, x0 - half - .002, k=1)
    m.loft(part, [lid(.216, .158, .003), lid(.213, .160), lid(-.185, .160), lid(-.243, .088), lid(-.246, .084, .003)], "door", plain=True)
    hinge = latch = nut = None
    for z in (.150, -.030, -.170): hinge = rod(m, part, (x0 - half - .002, .168, z + .022), (x0 - half - .002, .168, z - .022), .007, "pin", hinge)
    for z in (.130, -.150): latch = block(m, part, (x0 - half - .008, -.078, z), (.014, .030, .036), "latch", latch, .004)
    for z in (.120, -.120): nut = nuts(m, part, about_x(-90), (x0, .190, z), .018, 1, .016, .012, nut)
    plug = disc(m, part, about_y(180), (x0 + .050, -.050, -.314), .017, .016, "plug")
    plug = disc(m, part, about_y(180), (x0 - .010, -.050, -.314), .017, .016, "plug", plug)
    # under it: the ammunition, and the chute that leads it to the gun
    can = lambda z, w, top, low, r=.012: box(z, w, top, low, r, -.2855)
    m.loft(part, [can(.131, .002, -.19, -.192, .0002), "hard", can(.131, .078, -.112, -.260, .010), can(.126, .084, -.112, -.266), can(.086, .084, -.112, -.266), "hard", can(.084, .0875, -.112, -.269), can(.070, .0875, -.112, -.269), "hard",
                  can(.068, .084, -.112, -.266), can(-.198, .084, -.112, -.266), "hard", can(-.200, .0875, -.112, -.269), can(-.214, .0875, -.112, -.269), "hard", can(-.216, .084, -.112, -.266), can(-.257, .084, -.112, -.266),
                  can(-.262, .078, -.112, -.260, .010), "hard", can(-.262, .002, -.19, -.192, .0002)], "can")
    for z in (.137, -.268): block(m, part, (-.2855, -.150, z), (.070, .026, .012), "latch", latch, .004)
    a, b, c, d = map(np.array, ((-.205, -.239), (.060, -.247), (.262, -.215), (.270, -.052)))
    at = lambda t: (1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d
    far = np.linspace(0, 1, 400)
    line = np.array([at(t) for t in far])
    length = np.r_[0, np.cumsum(np.hypot(*np.diff(line, axis=0).T))]
    links, link = 21, None
    for i in range(links):
        t = np.interp((i + .5) / links * length[-1], length, far)
        ahead = at(t + .005) - at(t - .005)
        ahead /= np.hypot(*ahead)
        turn = np.column_stack([[0, 0, 1], [ahead[1], -ahead[0], 0], [ahead[0], ahead[1], 0]])
        if np.linalg.det(turn) < 0: turn[:, 1] *= -1
        step = length[-1] / links / 2
        link = m.loft(part, [box(step * 1.05, .052, .014, -.014, .005, k=1), box(step * .55, .052, .014, -.014, .005, k=1), "hard", box(step * .5, .059, .020, -.020, .006, k=1), box(-step * .5, .059, .020, -.020, .006, k=1), "hard",
                             box(-step * .55, .052, .014, -.014, .005, k=1), box(-step * 1.05, .052, .014, -.014, .005, k=1)], "link", share=link, move=placed(turn, (*at(t), .048)), plain=True)
    # right: the gun between two plates with a roof over them
    gx = .273
    outline = [(.082, -.111), (.148, .120), (.140, .150), (-.190, .172), (-.205, .150), (-.085, -.111)]
    plate(m, part, .370, .018, outline, "shield", .018)
    plate(m, part, .188, .016, outline, "arm", .018)
    roof = lambda x: [(x, [(-.144, .140), (-.144, .150), (.200, .174), (.200, .164)], .002, 1)]
    m.loft(part, [(.379, [(-.02, .158), (-.02, .159), (.02, .161), (.02, .160)], .0002, 1), "hard", *roof(.379), "hard", *roof(.180), "hard", (.180, [(-.02, .158), (-.02, .159), (.02, .161), (.02, .160)], .0002, 1)], "roof", move=placed(ACROSS), plain=True)
    nut = nuts(m, part, about_y(90), (.379, .030, -.020), .052, 6, .010, .007, nut, 30)
    disc(m, part, about_y(90), (.376, .030, -.020), .036, .012, "cap")
    receiver = lambda z, w, top, low, r=.008: box(z, w, top, low, r, gx)
    m.loft(part, [receiver(.212, .002, .024, .022, .0002), "hard", receiver(.212, .040, .070, -.026), receiver(.206, .046, .076, -.032), receiver(.120, .046, .076, -.032), "hard", receiver(.118, .056, .084, -.043), receiver(-.070, .056, .084, -.043), "hard",
                  receiver(-.072, .050, .080, -.036), receiver(-.240, .050, .076, -.036), receiver(-.246, .044, .070, -.030), "hard", receiver(-.246, .002, .024, .022, .0002)], "receiver")
    m.loft(part, [receiver(.095, .034, .086, .060), receiver(.080, .046, .106, .060, .012), receiver(-.060, .046, .111, .060, .012), receiver(-.150, .040, .098, .060, .012), receiver(-.190, .032, .078, .060)], "lid", plain=True)
    lever = None
    for s in (-1, 1): lever = block(m, part, (gx + s * .058, .010, -.120), (.018, .016, .060), "lever", lever, .004)
    grip = post = None
    for s in (-1, 1):
        grip = m.loft(part, [circle(.140, .011, k=2), circle(.136, .0145, k=2), circle(.098, .0155, k=2), circle(.070, .0135, k=2), circle(.040, .0155, k=2), circle(.004, .0145, k=2), circle(0, .011, k=2)], "grip", share=grip,
                      move=placed(UPWARDS, (gx + s * .056, -.043, -.331)), plain=True)
        for y in (-.018, .072): post = block(m, part, (gx + s * .050, y, -.285), (.014, .016, .088), "post", post, .003)
    block(m, part, (gx, .030, -.262), (.070, .060, .034), "back", None, .008)
    tube_at = lambda z, r: circle(z, r, .024, gx, k=5)
    m.loft(part, [tube_at(.560, .001), "hard", tube_at(.560, .020), "hard", tube_at(.668, .020), "hard", tube_at(.668, .029), tube_at(.664, .0325), tube_at(.556, .0325), tube_at(.540, .0235), "hard", tube_at(.540, .0215), tube_at(.420, .0215),
                  "hard", tube_at(.418, .0265), tube_at(.404, .0265), "hard", tube_at(.402, .0215), tube_at(.290, .024), "hard", tube_at(.288, .033), tube_at(.236, .036), "hard", tube_at(.234, .030), tube_at(.205, .030)], "barrel")
    # a bar behind them all keeps both sides in step
    m.loft(part, [box(.196, .032, .046, -.002, .010), box(-.176, .032, .046, -.002, .010)], "bar", move=placed(ACROSS, (0, 0, -.248)), plain=True)
    clamp = None
    for x in (-.158, .172): clamp = block(m, part, (x, .022, -.248), (.022, .066, .080), "clamp", clamp, .008)

    def paint(i, canvas, skin):
        n = i.name
        if n == "drum":
            c = canvas(base=skin, smooth=.40, age="modern")
            c.seam(-.060, .05, -1)
            c.zone(-.262, -9, GUNMETAL, .5, .5)
            for a in (20, 200):
                c.panel(-.195, a, .090, .110, .010)
                c.label(-.205, a + 50, .040, .022)
            c.dirt += np.clip((-.18 - c.Z) / .08, 0, 1) * .5
            return c.finish(.8, 1.2)
        if n == "yoke":
            c = canvas(base=skin, smooth=.40, age="modern")
            y = c.P[..., 1]
            c.seam(.060, .05, -1)
            c.seam(-.060, .05, -1)
            c.dirt += np.clip((-.56 - y) / .08, 0, 1) * .5
            return c.finish(.8, 1.2)
        if n == "hatch":
            c = canvas(base=skin, smooth=.40, age="modern")
            front, x, y = c.N[..., 1] < -.9, c.P[..., 0], c.Z
            for u in (-.064, .064):
                for v in (-.428, -.498, -.568): c.put(c.aa(np.hypot(x - u, y - v) - .0035) * front, STEEL_GREY, .9, .5, .5, ht=.5)
            for k in range(6): c.put(c.aa(Canvas.rbox(x + .028, y + .440 + k * .012, .050, .0055, .002)) * front, BLACK, .95, .3, ht=-1)
            sign = np.maximum(-(y + .552), (y + .552) * .5 + np.abs(x - .028) * .866 - .020)
            c.put(c.aa(np.abs(sign) - .0025) * front, SCARLET, .9)
            return c.finish(.9, 1.0)
        if n == "case":
            c = canvas(base=skin, smooth=.40, age="modern")
            c.seam(.255, .035, -1)
            c.seam(-.228, .035, -1)
            for z in (.120, -.120): c.triangle(z, -90, .018, SCARLET)
            c.slots(-.275, 35, .050, .090, 5)
            c.dirt += np.clip((-.06 - c.P[..., 1]) / .06, 0, 1) * .5
            return c.finish(.8, 1.2)
        if n == "door":
            c = canvas(base=skin, smooth=.40, age="modern")
            outside, z, y = c.N[..., 0] < -.9, c.Z, c.P[..., 1]
            for u in (-.17, .0, .195):
                for v in (.145, -.060): c.put(c.aa(np.hypot(z - u, y - v) - .0045) * outside, STEEL_GREY, .9, .5, .5, ht=.6)
            c.put(c.aa(np.abs(Canvas.rbox(z - .085, y - .040, .190, .120, .012)) - .0012) * outside, BLACK, .7, ht=-.7)
            c.put(c.aa(Canvas.rbox(z + .110, y - .075, .070, .040, .002)) * outside, (.70, .70, .66), .85)
            for k in range(4): c.put(c.aa(Canvas.rbox(z + .110, y - .087 + k * .008, .054, .0026, .0005)) * outside, INK, .8)
            return c.finish(1.0, 1.2)
        if n in ("shield", "arm"):
            c = canvas(base=skin, smooth=.40, age="modern")
            # these lie across the loft, so their paint is placed by the point in space
            outside, z, y = np.abs(c.N[..., 2]) > .9, -c.P[..., 0], c.P[..., 1]
            for u, v in (-.17, .145), (-.02, .135), (.115, .125), (.058, -.090), (-.062, -.090): c.put(c.aa(np.hypot(z - u, y - v) - .0055) * outside, STEEL_GREY, .9, .5, .5, ht=.8)
            return c.finish(1.0, 1.2)
        if n == "can":
            c = canvas(base=CAN, smooth=.34, age="modern")
            c.label(.020, -90, .05, .028)
            c.lines(["40 MM", "HEDP"], -.065, 180, .022, YELLOW)
            c.band(-.160, .012, YELLOW)
            c.dirt += np.clip((-.22 - c.P[..., 1]) / .05, 0, 1) * .5
            return c.finish(1.1, 1.3)
        if n == "barrel":
            c = canvas(base=GUNMETAL, smooth=.52)
            c.me += .55
            c.void(-1, 2.5)
            for z in (.640, .622, .604, .586):
                for a in (0, 90, 180, 270): c.slot(z, a, .008, .018)
            c.put(np.clip((c.Z - .60) / .07, 0, 1), (.27, .25, .23), .45)
            return c.finish(.6, .9)
        if n == "receiver":
            c = canvas(base=GUNMETAL, smooth=.46)
            c.me += .45
            for a in (0, 180):
                c.panel(.020, a, .110, .060, .005)
                c.slots(-.165, a, .070, .030, 4)
                c.panel(.165, a, .050, .050, .004)
            return c.finish(1.1, 1.1)
        if n == "eye":
            c = canvas(base=GUNMETAL, smooth=.5)
            c.put((c.S < 2.5) * 1.0, LENS, 1, .97, .25)
            return c.finish(.2, .2)
        if n == "frame":
            c = canvas(base=skin, smooth=.4, age="modern")
            c.put((c.S < 3.5) * 1.0, BLACK, .95, .25)
            return c.finish(.8, .8)
        kinds = dict(rib=(STEEL_GREY, .4, .3), hub=(STEEL_GREY, .45, .5), shaft=(GUNMETAL, .5, .6), nut=(STEEL_GREY, .5, .6), cable=(BLACK, .35, 0), pin=(STEEL_GREY, .5, .6), latch=(STEEL_GREY, .5, .6), plug=(STEEL_GREY, .5, .7),
                     link=((.33, .335, .34), .52, .75), cap=(STEEL_GREY, .5, .6), lid=(GUNMETAL, .42, .4), lever=(GUNMETAL, .5, .5), grip=(BLACK, .30, 0), post=(GUNMETAL, .5, .5), back=(GUNMETAL, .45, .4))
        base, smooth, metal = kinds.get(n, (skin, .40, 0))
        c = canvas(base=base, smooth=smooth, age="modern")
        c.me += metal
        c.dirt += .15
        return c.finish(1.1, 1.1)

    return m, paint, {"mount": 230, "gun": 896}


# The gun on the side: a fairing that leans against the hull, from its corners low at the hull, high at the hull, high outside, low outside.
FRONT = np.array([(-.128, -.100), (-.034, .157), (.116, .068), (.048, -.126)])
FULL = np.array([(-.135, -.119), (-.027, .178), (.138, .074), (.058, -.146)])
BARRELS = (-.0165, -.0535), (.0215, .0515)
BACK = .617                     # how far the gun's own middle is ahead of the fairing's


def fairing(z, size=1.0, r=1.0, k=5):
    corners = FULL + (FRONT - FULL) * np.clip((z + .15) / .667, 0, 1) ** 1.5
    middle = corners.mean(0)
    return z, [tuple(middle + (c - middle) * size) for c in corners], tuple(np.array((.012, .034, .060, .060)) * r), k


def on_face(z, along=0.0, out=0.0):
    """A place on the outer side: 'along' runs down it from its middle, y points away from it."""
    down = FULL[3] - FULL[2]
    down = down / np.hypot(*down)
    away = np.array([-down[1], down[0]])
    middle = (FULL[2] + FULL[3]) / 2 + down * along + away * out
    return placed(np.column_stack([[*down, 0], [*away, 0], [0, 0, 1]]), (*middle, z))


def side_gun():
    m = Model()
    part = "cover"
    m.loft(part, [fairing(.440, .02, .02), "hard", fairing(.440, .74, .8), "hard", fairing(.578, .78, .8), "hard", fairing(.586, .82, .8), fairing(.588, .87, .85), fairing(.580, .93, .9), fairing(.555, .98), fairing(.515), fairing(.400), fairing(.250),
                  fairing(.100), fairing(-.020), fairing(-.150)], "nose")
    m.loft(part, [fairing(-.150), fairing(-.500), fairing(-.790), fairing(-.850, .985), fairing(-.900, .93), fairing(-.940, .84), fairing(-.958, .74), "hard", fairing(-.958, .02, .02)], "body")
    latch = louvre = hinge = None
    for z in (.330, -.300, -.740):       # the straps that hold it
        ring = lambda q, s: (q, *fairing(z, s)[1:])
        m.loft(part, [ring(z + .020, .995), ring(z + .018, 1.028), "hard", ring(z + .016, 1.032), ring(z - .016, 1.032), "hard", ring(z - .018, 1.028), ring(z - .020, .995)], f"strap{z}", plain=True)
    low = lambda z, w, h, r, k=3: box(z, w, h, -.012, r, k=k)
    m.loft(part, [low(-.345, .038, .002, .002), low(-.400, .056, .020, .012), low(-.440, .060, .024, .014), low(-.600, .060, .024, .014), low(-.640, .056, .020, .012), low(-.695, .038, .002, .002)], "blister", move=on_face(0, -.020), plain=True)
    for i in range(6): louvre = m.loft(part, [low(.016, .040, .001, .0008, 1), low(-.006, .040, .0095, .002, 1), "hard", low(-.007, .036, .001, .0008, 1)], "louvre", share=louvre, move=on_face(.235 - i * .034, -.012), plain=True)
    for z in (.120, -.080, -.230, -.420, -.620): latch = m.loft(part, [low(.020, .007, .004, .002, 1), low(.016, .009, .010, .003, 1), low(-.016, .009, .010, .003, 1), low(-.020, .007, .004, .002, 1)], "latch", share=latch,
                                                               move=on_face(z, .088, -.004), plain=True)
    top = (FULL[1] + FULL[2]) / 2 + np.array([.006, .003])
    for z in (.060, -.100, -.450, -.620): hinge = rod(m, part, (*top, z + .035), (*top, z - .035), .0075, "hinge", hinge)
    # spent cases leave below, through a short chute
    m.loft(part, [box(-.030, .030, -.128, -.131, .0008, .002), box(-.050, .036, -.120, -.146, .008, .002), box(-.190, .036, -.120, -.158, .008, .002), "hard", box(-.190, .031, -.124, -.153, .005, .002), "hard", box(-.120, .031, -.124, -.140, .005, .002),
                  "hard", box(-.120, .001, -.130, -.131, .0002, .002)], "chute", plain=True)

    part = "gun"
    share = collar = None
    for x, y in BARRELS:
        ring = lambda z, r: circle(z, r, y, x, k=5)
        share = m.loft(part, [ring(1.100, .001), "hard", ring(1.100, .0118), "hard", ring(1.189, .0118), "hard", ring(1.189, .030), ring(1.184, .0335), ring(.960, .0335), ring(.935, .0265), "hard", ring(.935, .0235), ring(.560, .0245), "hard", ring(.558, .029),
                              ring(.536, .029), "hard", ring(.534, .0255), ring(.330, .0265), "hard", ring(.328, .0345), ring(.300, .037), ring(-.170, .037)], "barrel", share=share)
        collar = m.loft(part, [ring(.795, .024), ring(.793, .034), "hard", ring(.789, .0365), ring(.731, .0365), "hard", ring(.727, .034), ring(.725, .024)], "collar", share=collar, plain=True)
    (x0, y0), (x1, y1) = BARRELS
    along = np.array([x1 - x0, y1 - y0]) / np.hypot(x1 - x0, y1 - y0)
    turn = np.array([[along[1], along[0], 0], [-along[0], along[1], 0], [0, 0, 1]])
    web = lambda z, w: box(z, w, .032, -.032, .003)
    m.loft(part, [web(.782, .001), "hard", web(.782, .009), web(.778, .012), web(.742, .012), web(.738, .009), "hard", web(.738, .001)], "web", move=placed(turn, ((x0 + x1) / 2, (y0 + y1) / 2, 0)), plain=True)
    # the strut that holds the barrels off the hull
    m.loft(part, [box(.120, .018, .011, -.011, .005), box(.020, .012, .008, -.008, .004), box(.004, .012, .008, -.008, .004), "hard", box(.004, .034, .024, -.024, .006), box(-.006, .034, .024, -.024, .006), "hard", box(-.006, .001, .001, -.001, .0002)],
           "strut", move=placed(about_y(90), (-.124, -.004, .760)), plain=True)
    # the breech, seen in the mouth of the fairing
    m.loft(part, [box(-.130, .002, .001, -.001, .0002), "hard", box(-.130, .052, .100, -.104, .010), box(-.138, .058, .106, -.110, .012), box(-.240, .058, .106, -.110, .012)], "breech", plain=True)

    def paint(i, canvas, skin):
        n = i.name
        if n in ("nose", "body"):
            c = canvas(base=skin, smooth=.40, age="modern")
            outer = -20
            if n == "nose":
                c.void(-1, 2.5)
                c.seam(.545, .03, -1)
                c.seam(.060, .05, -1)
                c.panel(.440, outer, .090, .100, .012)
                c.triangle(.110, outer - 40, .022, SCARLET)
                c.put(np.clip((c.Z - .47) / .12, 0, 1) * .6, (.16, .155, .15), .7)
            else:
                c.seam(-.225, .05, -1)
                c.seam(-.845, .04, -1)
                c.panel(-.800, outer, .060, .080, .010)
                c.lines(["CHECK CHUTE", "CLEAR BEFORE", "CLOSING COVER"], -.275, outer - 32, .009)
                c.label(-.620, outer + 62, .045, .024)
            for z in (-.100, -.700): c.crossbox(z, outer + 62, .020)
            c.dirt += np.clip((-.06 - c.P[..., 1]) / .08, 0, 1) * .6
            return c.finish(.9, 1.3)
        if n == "barrel":
            c = canvas(base=GUNMETAL, smooth=.52)
            c.me += .6
            c.void(-1, 2.5)
            for z in (1.150, 1.110, 1.070, 1.030, .990):
                for a in (0, 180): c.slot(z, a, .016, .024)
            for z in np.arange(-.10, .29, .045):
                for a in range(0, 360, 60): c.slot(z, a, .024, .010)
            c.put(np.clip((c.Z - 1.06) / .12, 0, 1), (.27, .25, .23), .45)
            return c.finish(.7, .9)
        if n == "chute":
            c = canvas(base=skin, smooth=.4, age="modern")
            c.put((c.S > 3.5) * 1.0, BLACK, .95, .25)
            return c.finish(1, 1.2)
        kinds = dict(latch=(STEEL_GREY, .5, .6), hinge=(STEEL_GREY, .5, .6), collar=(STEEL_GREY, .5, .65), web=(STEEL_GREY, .5, .65), strut=(STEEL_GREY, .5, .6), breech=(GUNMETAL, .45, .5))
        base, smooth, metal = kinds.get(n, (skin, .40, 0))
        c = canvas(base=base, smooth=smooth, age="modern")
        c.me += metal
        c.dirt += .15
        return c.finish(1.1, 1.1)

    return m, paint, {"cover": 74, "gun": 598}


# The old guns reach back into the fairing, where nobody sees them, and the new ones don't.
GROUPS = {"grenade launcher turret": (turret, 1024, 1024, .02), "23 mm": (side_gun, 1024, 1024, 1.4)}


def main():
    source, folder = sys.argv[1:3]
    old = {len(part.points): part for part in bundle.parts(source, lambda name: name in ("SuperIbisGMGTurret", "SuperIbisGuns"))}
    book = own.Book()
    for name in sys.argv[3:] or GROUPS:
        group, width, height, margin = GROUPS[name]
        model, paint, parts = group()
        book.add(*own.make(name, model, lambda i, canvas: paint(i, canvas, SKIN), {part: old[points] for part, points in parts.items()}, width, height, margin, shadow=.6,
                           tinted=lambda i, canvas: paint(i, canvas, WHITE_SKIN)))
    book.write(Path(folder) / "ibis.looks", "Super Ibis")


if __name__ == "__main__":
    main()
