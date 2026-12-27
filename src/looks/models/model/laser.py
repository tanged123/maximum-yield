"""Makes sl300.looks: ladders, stairs, railings, walkways and service gear for the SL-300 laser of Jp.T's Ground Units Pack.

    python3 -I laser.py <the pack's .nobp file> <output folder>

The laser is 310 m long, but nothing on it is the size of a person, so it looks like a small model. Its own shapes and paint
stay: the new pieces join three of its steel parts, one for the ground, one that turns and one that lifts. Takes a few seconds.
Needs numpy, Pillow, UnityPy and etcpak.
"""
import sys
from dataclasses import replace
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import looks
from steelwork import UP, Steelwork, unit


def ground():
    """On the bunker, which stands still: stairs, railings, doors, air intakes, lamps and the cooling plant in its corners."""
    w, top, edge, short = Steelwork(), 6.2, 47.4, 32.9
    corner = [(-edge, -short), (-short, -edge), (short, -edge), (edge, -short), (edge, short), (short, edge), (-short, edge), (-edge, short)]
    at = lambda x, z, y=top: np.array([x, y, z], float)
    for s in (-1, 1):       # stairs on the left and the right
        w.stairs(at(s * 50.1, -s * 8.6, .2), at(s * 50.1, -s * 1.4), 1.4)
        w.deck(at(s * 47, -1.4), at(s * 50.9, 1.4))
        w.railing([at(s * 50.8, -s * 1.3), at(s * 50.8, s * 1.3), at(s * edge, s * 1.3)])
        w.railing([at(s * 49.4, -s * 1.3), at(s * edge, -s * 1.3)])
        for z in (-1.2, 1.2): w.beam(at(s * 50.7, z, .2), at(s * 50.7, z), .2)
        w.railing([at(s * edge, 1.3), at(s * edge, short)])
        w.railing([at(s * edge, -1.3), at(s * edge, -short)])
    w.railing([at(*c) for c in (corner[0], corner[1], corner[2], corner[3])])
    w.railing([at(*c) for c in (corner[4], corner[5], corner[6], corner[7])])
    for out in (np.array([0., 0, -1]), np.array([0., 0, 1])):
        side = np.cross(UP, out)
        w.door(out * 49 + UP * .2, out, 6, 4.2, 6)
        w.door(out * 49 + side * 7 + UP * .2, out, 1.3, 2.3, 2)
        for x in (-28, -21, -14, 15, 22, 29): w.louvre(out * 49.03 + side * x + UP * 2.9, out, 4.2, 2.2)
    for s in (-1, 1):
        for z in (-27, -19, 14, 22, 29): w.louvre([s * 49.03, 2.9, z * s], [s, 0, 0], 4.2, 2.2)
    for number, (a, b) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        out, side = unit([a, 0, b]), unit([-b, 0, a])
        place = lambda o, s, y=0.: out * o + side * s + UP * (top + y)
        for s in (-6.5, 0, 6.5) if number % 2 else (-4.6, 4.6):         # cooling plants, or transformers
            if number % 2:
                w.beam(place(49.3, s, 1.7), place(53.7, s, 1.7), 5, 3, ends=True)
                w.beam(place(49.1, s, .12), place(53.9, s, .12), 5.2, .24, ends=True)
                for o in (50.4, 52.6):
                    for q in (-1.2, 1.2): w.drum(place(o, s + q, 3.2), .95, .5)
                for h in np.arange(.6, 3, .4): w.beam(place(49.22, s - 2.3, h), place(49.22, s + 2.3, h), .12, .08)
                w.pipe([place(49.3, s, 1), place(47.6, s, 1), place(47.6, s, .3), place(44.6, s * .8, .3)], .22)
            else:
                w.beam(place(50, s, 1.9), place(53, s, 1.9), 4.4, 3.2, ends=True)
                for q in np.arange(-1.9, 2, .42):
                    for o in (49.6, 53.4): w.beam(place(o, s + q, .5), place(o, s + q, 3.2), .1, .8, up=out)
                for q in (-1.4, 0, 1.4):
                    w.drum(place(51.5, s + q, 3.5), .16, 1.1, 8)
                    for h in (.25, .5, .75): w.drum(place(51.5, s + q, 3.5 + h), .3, .08, 8)
                w.pipe([place(50.2, s + 1.4, 4.7), place(48, s + 1.4, 5), place(46.8, s * .7, .3), place(44.6, s * .6, .3)], .09, 6)
        # a mast with lamps
        w.beam(place(56.2, 0), place(56.2, 0, 13), .32)
        w.beam(place(56.2, -1.6, 13), place(56.2, 1.6, 13), .2)
        for s in (-1.2, -.4, .4, 1.2): w.beam(place(56.3, s, 13.35), place(55.7, s, 13.15), .6, .45, ends=True)
        w.ladder(place(56.05, 0), place(56.05, 0, 12), -out, cage=False)
    return w


def turning():
    """On the turning deck and the two frames that carry the laser. Heights count from the deck's own place, 8 m up."""
    w, top = Steelwork(), 2.2
    ring = [np.array([42.4 * np.sin(t), top, 42.4 * np.cos(t)]) for t in np.linspace(0, 2 * np.pi, 97)]
    for start in range(0, 96, 24): w.railing(ring[start + 1:start + 24], 3)       # open where the ladders come up
    for t in np.arange(4) * np.pi / 2:
        out = np.array([np.sin(t), 0, np.cos(t)])
        w.ladder(out * 43.15 - UP * 1.5, out * 43.15 + UP * top, out, cage=False)
    edge = lambda y: 30 - 18 * (y - top) / 52.8         # how far a leg's outer edge is from the middle
    for s in (-1, 1):
        X = lambda x, y, z: np.array([s * x, y, z], float)
        # up the rear leg in three runs, with a landing after each
        stops = (3.8, 17.4, 31, 44.6)
        for number, (low, high) in enumerate(zip(stops, stops[1:])):
            x = (20.2, 23.4)[number % 2]
            w.ladder(X(x, low, -edge(low)), X(x, high, -edge(high)), [0, 0, -1])
            z = -edge(high)
            w.deck(X(18.2, high, z + .3), X(25.6, high, z - 2))
            w.railing([X(18.3, high, z), X(18.3, high, z - 1.9), X(25.5, high, z - 1.9), *([] if number == 2 else [X(25.5, high, z)])])
            for q in (18.8, 25): w.beam(X(q, high - .1, z - 1.7), X(q, high - 2.4, -edge(high - 2.4)), .14)
        w.ladder(X(21.6, 44.6, -edge(44.6)), X(21.6, 55, -12), [0, 0, -1])
        w.ladder(X(21.6, 55, -12), X(21.6, 64, -5), [0, .6, -1], cage=False)
        w.railing([X(22.6, 64, -4.8), X(25.7, 64, -4.8), X(25.7, 64, 4.8), X(17.5, 64, 4.8), X(17.5, 64, -4.8), X(20.6, 64, -4.8)])
        w.box(X(19, 64, -1), X(23, 65.6, 3))
        # a balcony below the hub, reached from the uppermost landing
        z = -edge(44.6)
        w.deck(X(25.6, 44.6, z - 2), X(31.6, 44.6, 10))
        w.railing([X(25.5, 44.6, z - 1.9), X(31.5, 44.6, z - 1.9), X(31.5, 44.6, 9.9), X(26, 44.6, 9.9)])
        for q in (-14, -7, 0, 7): w.beam(X(31, 44.5, q), X(26, 40.5, q), .2)
        # the platform at the large service door
        w.deck(X(26, 20.4, 12.6), X(30, 20.4, 23.4))
        w.railing([X(26, 20.4, 12.7), X(29.9, 20.4, 12.7), X(29.9, 20.4, 23.3), X(28.7, 20.4, 23.3)])
        for q in (13.5, 18, 22.5): w.beam(X(29.6, 20.3, q), X(26, 17.2, q), .18)
        w.ladder(X(27.7, 3.8, 23.4), X(27.7, 20.4, 23.4), [0, 0, 1])
        # cables and hoses down the front leg, and boxes on the deck that they end in
        for number, x in enumerate((19, 19.7, 20.4, 23.4, 24.1)):
            radius = (.2, .2, .2, .3, .3)[number]
            w.pipe([X(x, 54, edge(54) + .4), X(x, 4.3, edge(4.3) + .4), X(x, top + .3, 33), X(x, top + .3, 35)], radius)
        for y in np.arange(6, 54, 4): w.beam(X(18.6, y, edge(y) + .3), X(24.6, y, edge(y) + .3), .25, .7)
        w.box(X(18, top, 34.6), X(21.4, top + 2.4, 36.6))
        w.box(X(22.6, top, 34.6), X(24.9, top + 1.7, 36.6))
        # drives that turn the deck, and cabinets between the legs
        for z in (-9, 9):
            w.box(X(33, top, z - 1.6), X(37, top + 1.6, z + 1.6))
            w.drum(X(35, top + 1.6, z), 1.1, 1.5)
        for z in (-9, -5.6, -2.2, 1.2, 4.6): w.box(X(19.5, top, z), X(21.7, top + 2.5, z + 3))
        w.pipe([X(22.4, top + .25, -10), X(22.4, top + .25, 9), X(33, top + .25, 9)], .18)
    return w


def lifting():
    """On the laser itself. Heights count from the axle, 62 m up."""
    w = Steelwork()
    at = lambda x, y, z: np.array([x, y, z], float)
    # the walkway over the whole length, with a wider place in each gap between the covers
    floor, gaps = 6.62, (71, 114.5, 159.5, 204)
    w.deck(at(-.9, floor, 29), at(.9, floor, 243))
    w.ladder(at(0, floor, 29.1), at(0, 9, 29.1), [0, 0, 1], cage=False)
    ends = [29.3, *(g + q for g in gaps for q in (-3, 3)), 242.9]
    for s in (-1, 1):
        for a, b in zip(ends[::2], ends[1::2]): w.railing([at(s * .85, floor, a), at(s * .85, floor, b)], 3)
        for g in gaps:
            w.deck(at(s * .9, floor, g - 3), at(s * 6.7, floor, g + 3))
            w.railing([at(s * .85, floor, g - 3), at(s * 6.6, floor, g - 3), at(s * 6.6, floor, g + 3), at(s * .85, floor, g + 3)])
            w.ladder(at(s * 5.6, -4, g + 1), at(s * 5.6, floor, g + 1), [-s, 0, 0], cage=False)
            w.deck(at(s * 4.4, -4, g - 2.5), at(s * 7.2, -4, g + 2.5))
        # the coolant pipes' clamps, and cables along the lower girder
        for z in np.arange(34, 244, 7.):
            for y in (-3.9, 3.9): w.box(at(s * 8.75, y - .85, z - .25), at(s * 10.45, y + .85, z + .25))
        for x in (6.6, 7, 7.4): w.pipe([at(s * x, -5.95, z) for z in (29, 249)], .16, 6)
        # the roof of the source and of the converter behind it
        w.railing([at(s * 1, 9, 28.6), at(s * 12.5, 9, 28.6), at(s * 12.5, 9, -19.6)])
        w.railing([at(s * 14.2, 11.5, -20.4), at(s * 14.2, 11.5, -41.2), at(0, 11.5, -41.2)])
        w.railing([at(s * 14.2, 11.5, -20.4), at(s * 11.4, 11.5, -20.4)])
        w.ladder(at(s * 10.4, 9, -19.95), at(s * 10.4, 11.5, -19.95), [0, 0, 1], cage=False)
        w.ladder(at(s * 7.55, 9, 12), at(s * 7.55, 11.4, 12), [s, 0, 0], cage=False)
        w.box(at(s * 9, 9, -14), at(s * 11.4, 10.6, -6))
        w.box(at(s * 9, 9, 2), at(s * 11.4, 10.2, 8))
        w.pipe([at(s * 10.2, 9.3, -6), at(s * 10.2, 9.3, 2)], .2)
        w.pipe([at(s * 11.8, 9.35, -19.5), at(s * 11.8, 9.35, 27)], .22)
        for z in (-37, -30.5, -24):
            w.box(at(s * 4, 11.5, z - 2.6), at(s * 11, 12.7, z + 2.2))
            for x in (5.8, 9.2): w.drum(at(s * x, 12.7, z - .2), 1.45, .45)
        for x, y in ((3.6, -5), (3.6, 0), (3.6, 5), (10, -5), (10, 0), (10, 5)): w.louvre([s * x, y, -42.03], [0, 0, -1], 5.4, 3.6)
        # sights and rods on the head
        w.box(at(s * 3.2, 8.3, 249), at(s * 4.8, 9.7, 252.5))
        w.beam(at(s * 6.4, 5.5, 250), at(s * 6.4, 13, 250), .12)
    return w


# the parts of the laser that take the new pieces, by the end of their names in the prefab
STEEL = {"SL300 traverse race": ground, "SL300 rotating load deck": turning, "SL300 enclosed optical axis": lifting}


def main():
    source, folder = sys.argv[1:3]
    models = {}
    for part in bundle.parts(source, lambda name: name == "Building"):
        make = STEEL.get(part.path.split("/")[-1])
        if not make: continue
        assert np.allclose(part.place[:3, :3], np.eye(3)), part.path
        work = make()
        models.setdefault((part.name, len(part.points), part.size), work.join(replace(part, place=np.eye(4))))        # they already count from the part's own place
        print(part.path.split("/")[-1], sum(map(len, work.triangles)), "new triangles")
    assert len(models) == len(STEEL)
    Path(folder).mkdir(parents=True, exist_ok=True)
    looks.write(Path(folder) / "sl300.looks", "SL-300", [], [], list(models.values()))


if __name__ == "__main__":
    main()
