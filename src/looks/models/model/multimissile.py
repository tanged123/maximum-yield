"""Makes multimissile.looks: a round R-27ER, and light models of the Brimstone, the CUDA and the BRU-57 rack, for Multi-Missile.

    python3 -I multimissile.py <Multi-Missile.dll> <output folder> [missiles]

The mod's Brimstone has 514,000 triangles in 204 pieces that are drawn one by one, and its CUDA 202,000 triangles. Ours have about
2,000 each, in one piece, and look the same. From the mod it takes only where the old models begin and end. Takes about a minute.
Needs the same as fulcrum.py.
"""
import sys
from dataclasses import replace
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import looks
import own
from arms import *  # noqa: F403 - the names of one small painting language

AMBER = (.80, .52, .08)
FADED_BROWN = (.36, .25, .22)


def raised(profile, y, k=6, x=0.):
    """rounds() around an axis that doesn't lie at height 0"""
    return [q if q == "hard" else circle(q[0], q[1], y, x, k) for q in profile]


def r27er():
    m, r, y = Model(), .1175, .019
    nose = fine(raised([(2.2435, .001), (2.236, .008), (2.21, .020), (2.13, .041), (2.02, .064), (1.90, .086), (1.78, .102), (1.64, .1135), (1.50, r)], y, 7), 2)
    cut(m, "missile", [*nose, *raised([(1.05, r), (-.30, r), (-1.72, r), (-1.79, .115), *nozzle(-1.8975, .098, .076, .16)], y, 7)], 1.05, -.30)
    shares = [None] * 5
    for a in CROSS:
        shares[0] = m.fin("missile", [(.110, .345, .235, .020), (.180, .370, .205, .017), (.500, .447, .090, .008), (.538, .447, .080, .006), (.553, .440, .082, .003)], a, at=(0, y), name="butterfly",
                          share=shares[0], le=.10, te=.08)
        shares[1] = m.fin("missile", [(.110, -.996, -1.897, .022), (.180, -1.060, -1.897, .016), (.350, -1.600, -1.896, .009), (.365, -1.640, -1.894, .003)], a, at=(0, y), name="tail", share=shares[1],
                          le=.07, te=.05)
        shares[2] = bump(m, "missile", a - 90, .1170, .375, .200, .021, .012, "boss", shares[2], y)
        shares[3] = bump(m, "missile", a - 90, .1170, -.96, -1.80, .013, .006, "boss", shares[3], y)
    for q in (.29, -.19): shares[4] = bump(m, "missile", 0, .1170, q + .06, q - .06, .024, .014, "shoe", shares[4], y, .02)
    lug = None
    for x in (-.058, .058):
        lug = m.loft("missile", [box(-.730, .010, .158, .104, .003, x), box(-.738, .014, .162, .104, .004, x), box(-.786, .014, .162, .104, .004, x), box(-.794, .010, .158, .104, .003, x)], "hook", share=lug, plain=True)

    def body(c, S):
        c.zone(1.62, 9, (.60, .605, .59), .40)
        c.zone(2.175, 9, BARE, .5, .6)
        seams(c, ((1.62, .06), (1.10, .06), (.52, .06), (-.02, 0), (-.40, .06), (-.92, .06), (-1.76, .05)))
        c.zone(-1.80, -9, BARE, .5, .7)
        for z, w in ((.94, .15), (.29, .17), (-.13, .14), (-.76, .14)): c.band(z, w, INK)
        for a in (0, 1):
            c.panel(1.34, S(a, 10), .20, .075, .010)
            c.panel(.70, S(a, -12), .20, .070, .010)
            c.panel(-.58, S(a, 0), .14, .080, .010)
            c.lines(["СЕРИЯ 07 № 2164"], .10, S(a, 14), .012)
        labels(c, S, ((1.18, -12, "label"), (.62, 16, "triangle"), (-.27, -12, "label"), (-1.30, 0, "cross"), (-1.55, 0, "label")))
        tube(c, -1.896, .088, y)

    return m, paint_missile("R-27ER", (.72, .725, .72), body, dict(butterfly=(.64, .65, .645), tail=(.62, .63, .625)), age="old"), {"missile": "R-27 (2)"}


def brimstone():
    m, r, y = Model(), .0905, -.0155
    dome = fine(raised([(1.0178, .001), (1.0165, .012), (1.008, .034), (.992, .054), (.967, .072), (.940, .083), (.918, .0885), (.895, r)], y, 7), 2)
    cut(m, "missile", [*dome, *raised([(.560, r), (.470, .0912), (-.18, .0905), (-.72, .0905), (-.752, .0865), (-.779, .0815), "hard", (-.7815, .079), (-.7815, .064), "hard", (-.69, .040), "hard", (-.69, .001)], y, 7)],
        -.18)
    shares = [None] * 4
    for a in CROSS:
        shares[0] = m.fin("missile", [(.088, .568, .484, .009), (.134, .553, .484, .006), (.139, .549, .486, .002)], a, at=(0, y), name="vane", share=shares[0])
        shares[1] = m.fin("missile", [(.087, -.198, -.752, .008), (.142, -.300, -.700, .006), (.1475, -.316, -.688, .002)], a, at=(0, y), name="wing", share=shares[1], le=.03, te=.03)
        shares[2] = bump(m, "missile", a - 90, .0902, -.215, -.585, .007, .004, "root", shares[2], y)
    bump(m, "missile", 180, .0900, .712, -.686, .0185, .0155, "duct", None, y, .012)
    for q in (.092, -.645): shares[3] = bump(m, "missile", 0, .0900, q + .032, q - .032, .020, .0095, "shoe", shares[3], y, .006)
    # the connector on top, with its blade
    m.loft("missile", [box(.587, .004, .084, .070, .002), box(.540, .0165, .106, .070, .005), box(.448, .0165, .108, .070, .005), box(.444, .0145, .106, .070, .004)], "plug", plain=True)
    m.fin("missile", [(.080, .562, .486, .004), (.119, .553, .486, .003), (.1212, .551, .488, .002)], 90, name="blade")

    def body(c, S):
        c.zone(.905, 9, (.66, .68, .69), .86)
        c.section(.735, .905, -.02)
        seams(c, ((.905, 0), (.822, 0), (.735, .05), (.640, .05), (.470, .045), (-.175, 0), (-.215, .045), (-.700, .05)))
        c.band(.785, .034, (.13, .14, .145))
        c.band(.435, .036, AMBER)
        c.band(-.145, .032, AMBER)
        for a in (0, 1):
            c.panel(.350, S(a, 3), .09, .055, .006)
            c.panel(-.030, S(a, -2), .11, .055, .006)
            c.panel(-.460, S(a, 0), .09, .050, .006)
            c.stripes(.680, S(a, 5), .030, .040, 3, INK)
            for z, up in ((.600, 5), (.270, 5), (-.02, 6), (-.40, 5)): c.label(z, S(a, up), .044, .026, (.15, .155, .16))
            c.crossbox(.150, S(a, 0), .032)
        labels(c, S, ((.215, -4, "label"), (-.330, -2, "triangle"), (-.620, 0, "label")))
        inside(c, -.7815)

    grey = (.60, .61, .615)
    return m, paint_missile("Brimstone", grey, body, dict(vane=(.63, .635, .64), wing=(.62, .625, .63), blade=(.60, .605, .61)), small=(.60, .61, .615), age="modern"), {"missile": "MBDA-Brimstone-Missile-belak-mata_.001"}


def cuda():
    m, r = Model(), .065
    nose = fine(rounds([(.8890, .001), (.8875, .004), (.876, .0105), (.840, .0235), (.800, .0360), (.720, .0530), (.640, .0615), (.574, r)], 7), 2)
    m.loft("missile", [*nose, *rounds([(.20, r), (-.40, r), (-.862, r), (-.884, .0640), "hard", (-.8888, .0615), (-.8888, .052), "hard", (-.800, .030), "hard", (-.800, .001)], 7)], "body")
    shares = [None] * 3
    for a in CROSS:
        shares[0] = m.fin("missile", [(.062, .042, -.301, .008), (.110, -.158, -.262, .005), (.1235, -.205, -.243, .004), (.1285, -.216, -.238, .002)], a, name="wing", share=shares[0], le=.06, te=.06)
        shares[1] = m.fin("missile", [(.062, -.694, -.862, .009), (.130, -.818, -.872, .005), (.1397, -.836, -.873, .002)], a, name="tail", share=shares[1])
        shares[2] = m.loft("missile", rounds([(-.760, .001), (-.763, .006), (-.775, .009), (-.800, .009), (-.812, .006), (-.815, .001)], 2), "boss", share=shares[2], move=turned(a - 90) @ np.block([[np.eye(3), np.array([[0], [.066], [0]])], [np.zeros((1, 3)), 1]]), plain=True)
    bump(m, "missile", 180, .0645, .279, -.880, .020, .0040, "duct", None, 0, .012)
    lug = None
    for z in (.068, -.490): lug = m.loft("missile", [box(z + .021, .013, .072, .055, .002), box(z + .017, .017, .0795, .055, .003), box(z - .017, .017, .0795, .055, .003), box(z - .021, .013, .072, .055, .002)], "shoe",
                                         share=lug, plain=True)

    def body(c, S):
        c.zone(.690, 9, (.62, .625, .625), .42)
        # the small sideways rockets behind the seeker, in staggered rings
        n, step = 24, .0178
        turn, row = c.A / c.A.max(0).clip(1e-6) * n, (c.Z - .372) / step
        near = np.round(row).clip(0, 10)
        across = (turn + .5 * (near % 2)) % 1 - .5
        ring = c.A.max(0) / n
        c.put(c.aa(np.hypot(across * ring, (row - near) * step) - .0058), VOID, 1, .25, ht=-1.5)
        seams(c, ((.690, 0), (.572, 0), (.352, 0), (.200, .04), (-.350, 0), (-.640, .04)))
        c.band(.322, .032, YELLOW)
        c.band(.232, .036, FADED_BROWN)
        c.band(-.565, .036, FADED_BROWN)
        for a in (0, 1):
            c.panel(.130, S(a, 0), .08, .040, .005)
            c.panel(-.700, S(a, 0), .06, .040, .005)
            c.crossbox(-.010, S(a, 0), .022)
        labels(c, S, ((.030, -3, "label"), (-.420, 2, "label"), (-.470, -2, "triangle")))
        inside(c, -.8888)

    return m, paint_missile("CUDA", (.74, .745, .75), body, dict(wing=(.64, .645, .65), tail=(.64, .645, .65)), small=(.55, .555, .56), age="new"), {"missile": "CUDA"}


SMOOTH_FRAMES = 54866       # points of the lighter CUDA that our Smooth Frames puts in first

# the prefab of each, and the size of its sheet
MISSILES = {"R-27ER": (r27er, "R27", 1024, 1024), "Brimstone": (brimstone, "MBDA Brimstone Missile_mdt", 1024, 1024), "CUDA": (cuda, "CUDA", 1024, 512)}


def main():
    source, folder = bundle.inside(sys.argv[1]), Path(sys.argv[2])
    prefabs = {prefab for _, prefab, *_ in MISSILES.values()}
    parts = bundle.parts(source, lambda name: name in prefabs)
    book = own.Book()
    for name in sys.argv[3:] or MISSILES:
        shape, prefab, width, height = MISSILES[name]
        old = [p for p in parts if p.prefab == prefab]
        model, paint, names = shape()
        (part, mesh), = names.items()
        main_one = next(p for p in old if p.name == mesh)
        # All pieces together say how large it has to be. The new model takes the place of one, and the others are no longer shown.
        whole = replace(main_one, points=np.vstack([own.upright(p).points for p in old]))
        pictures, entries = own.make(name, model, paint, {part: whole}, width, height, margin=.012)
        book.add(pictures, own.laid([(main_one, *entries[0][1:])], [main_one.place]))
        if name == "CUDA": book.models.append(looks.model(mesh, SMOOTH_FRAMES, main_one.size, *own.laid([(main_one, *entries[0][1:])], [main_one.place])[0][1:], len(book.sheets) - 1))
        book.models += [looks.model(p.name, len(p.points), p.size, np.zeros((0, 8)), [np.zeros(0)]) for p in old if p is not main_one]
    # The BRU-57 rack has 44,000 triangles near by. The mod's own next simpler shape has 15,000 and looks the same, so it is used from the start.
    rack = {p.name: p for p in bundle.parts(source, lambda name: name == "BRU-57_Ejector_Rack")}
    fine_one, light = rack["BRU-57_LOD0"], rack["BRU-57_LOD1"]
    book.models.append(looks.model(fine_one.name, len(fine_one.points), fine_one.size, np.hstack([light.points, light.normals, light.paint]), light.submeshes))
    folder.mkdir(parents=True, exist_ok=True)
    book.write(folder / "multimissile.looks", "Multi-Missile")


if __name__ == "__main__":
    main()
