"""Makes ships1509.looks: new gun turrets for the Destrier battleship of the 1509 Ship Pack and for its coastal batteries.

    python3 -I phoenix.py <the mod's .nobp file> <output folder>

From the mod it takes only where the old models begin and end. Takes about a minute. Needs the same as fulcrum.py.

The guns turn and rise inside the turret, so the turret has black slots in its face that each gun comes out of, and the gun wears a
canvas bag there.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import own
from arms import *  # noqa: F403 - the names of one small painting language

HULL = (.53, .53, .53)          # the grey of the ship's plating
DARKER = (.33, .335, .34)
CANVAS = (.20, .205, .20)
BLACK = (.03, .03, .035)
FIRE = (.55, .10, .08)


def house(z, foot, roof, top, low, r=.12, k=2):
    """A cross-section with leaning sides: half its width at the foot and at the roof."""
    return z, [(-foot, low), (-roof, top), (roof, top), (foot, low)], (.03, r, r, .03), k


def finer(stations, cuts):
    """More cross-sections in between, so that paint with straight edges stays straight on a curved face."""
    out = []
    for a, b in zip(stations, stations[1:]):
        out.append(a)
        if "hard" in (a, b): continue
        for q in np.arange(1, cuts) / cuts:
            mix = lambda u, v: tuple(np.array(u) * (1 - q) + np.array(v) * q)
            out.append((a[0] * (1 - q) + b[0] * q, [mix(u, v) for u, v in zip(a[1], b[1])], mix(a[2], b[2]), a[3]))
    return [*out, stations[-1]]


def back_plate(c, w, h, y=0):
    """The seams, hinges and grip of a door, on the rear face of a block."""
    x, up = c.P[..., 0], c.P[..., 1] - y
    rear = c.N[..., 2] < -.9
    d = Canvas.rbox(x, up, w, h, .05)
    c.put(c.aa(np.abs(d) - .012) * rear, BLACK, .7, ht=-2)
    for v in (-.33, .33): c.put(c.aa(Canvas.rbox(x - w * .40, up - v * h, w * .16, h * .05, .01)) * rear, DARKER, .9, .5, ht=6)
    c.put(c.aa(np.abs(np.hypot(x + w * .24, up) - .07) - .012) * rear, DARKER, 1, .5, .3, ht=6)


def block(m, part, at, size, name, share=None, r=.02, turn=None):
    """A box with rounded edges along its length (z)."""
    w, h, length = np.array(size) / 2
    place = np.eye(4)
    if turn is not None: place[:3, :3] = turn
    place[:3, 3] = at
    end = lambda z: [box(z, w * .02, h * .02, -h * .02, .0002), "hard", box(z, w, h, -h, r)]
    return m.loft(part, [*end(length), "hard", *end(-length)[::-1]], name, share=share, move=place, plain=True)


def rod(m, part, a, b, r, name="rod", share=None):
    """A thin round bar from a to b."""
    a, b = np.array(a, float), np.array(b, float)
    length = np.linalg.norm(b - a)
    ahead = (b - a) / length
    across = np.cross([0, 1, 0] if abs(ahead[1]) < .9 else [1, 0, 0], ahead)
    across /= np.linalg.norm(across)
    place = np.eye(4)
    place[:3, :3] = np.column_stack([across, np.cross(ahead, across), ahead])
    place[:3, 3] = (a + b) / 2
    return m.loft(part, [circle(length / 2, r, k=1), circle(-length / 2, r, k=1)], name, share=share, move=place, plain=True)


def about_x(degrees):
    a = np.radians(degrees)
    return np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])


def about_y(degrees):
    a = np.radians(degrees)
    return np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])


def muzzle(end, bore, depth):
    """The front of a barrel, seen from inside it."""
    return [(end - depth, .001), "hard", (end - depth, bore), "hard", (end, bore), "hard"]


def barrel(m, part, end, bore, depth, outside):
    m.loft(part, rounds([*muzzle(end, bore, depth), *outside], 5), "barrel")


def roof_rails(m, part, points, height, share=None):
    """Posts with a bar along their tops."""
    tops = [np.array(p) + [0, height, 0] for p in points]
    for p, t in zip(points, tops): share = rod(m, part, p, t, .022, "rail", share)
    for a, b in zip(tops, tops[1:]): share = rod(m, part, a, b, .022, "rail", share)
    return share


def slots(c, places, half, low, back, relief=-25):
    """The openings in the face, painted: everything in front of 'back' and above 'low', beside each gun."""
    for x in places:
        inside = np.maximum.reduce([np.abs(c.P[..., 0] - x) - half, low - c.P[..., 1], back - c.P[..., 2]])
        c.put(c.aa(np.abs(inside + .02) - .05), DARKER, .9)
        c.put(c.aa(inside), BLACK, 1, .2, 0, ht=relief)


def main_battery():
    m, name = Model(), "1509_Triple406mmTurret"
    m.loft(name, [
        house(5.80, .05, .04, -.45, -.50, .005), "hard", house(5.80, 4.62, 4.60, .02, -.50, .05), "hard",
        house(5.62, 4.72, 4.66, .20, -.50), house(4.45, 4.95, 4.42, 1.24, -.50), house(3.40, 5.15, 4.18, 2.17, -.50), "hard",
        house(3.30, 5.17, 4.17, 2.21, -.50), house(1.0, 5.58, 4.38, 2.34, -.50), house(-1.6, 5.70, 4.50, 2.42, -.50), house(-3.6, 5.62, 4.54, 2.47, -.50),
        house(-5.4, 5.40, 4.56, 2.50, -.50), house(-6.6, 5.10, 4.42, 2.50, -.50), house(-7.4, 4.72, 4.18, 2.50, -.40), house(-8.05, 4.20, 3.78, 2.48, -.30), "hard",
        house(-8.12, 4.12, 3.68, 2.42, -.28), house(-8.62, 3.55, 3.05, 1.72, -.12), house(-9.0, 2.98, 2.48, 1.06, .0), "hard", house(-9.0, .02, .02, .55, .50, .005)], "turret")
    # rangefinder: one tube across the turret, its windows at both ends
    m.loft(name, [box(-4.94, .1, 1.95, 1.85, .01), "hard", box(-4.94, 6.62, 2.32, 1.48, .06), box(-5.02, 6.70, 2.38, 1.42, .10), box(-6.78, 6.70, 2.38, 1.42, .10),
                  box(-6.86, 6.62, 2.32, 1.48, .06), "hard", box(-6.86, .1, 1.95, 1.85, .01)], "finder")
    hood = hatch = vent = step = rail = raft = lamp = None
    for x in (-1, 1):
        hood = block(m, name, (x * 5.95, 1.90, -4.90), (.95, .62, .14), "window", hood)
        for z in (.4, -3.9): hatch = block(m, name, (x * 2.6, 2.41 if z > 0 else 2.50, z), (.95, .16, .95), "hatch", hatch, .05)
        for z, y in ((2.35, 2.32), (-1.5, 2.47)): vent = m.loft(name, [circle(.17, .16, k=3), circle(.15, .20, k=3), circle(.02, .20, k=3), "hard", circle(.02, .11, k=3), circle(-.15, .11, k=3)],
                                                                "vent", share=vent, move=np.block([[about_x(-90), np.array([[x * 3.55], [y + .08], [z]])], [np.zeros((1, 3)), 1]]), plain=True)
        for i in range(8):      # steps up the side
            y = -.25 + i * .33
            step = block(m, name, (x * (5.52 - (y + .5) * .40 + .10), y, .55), (.16, .05, .50), "step", step, .01)
        for z in (-.75, -2.45): raft = m.loft(name, [circle(.62, .10, k=3), circle(.58, .24, k=3), circle(-.58, .24, k=3), circle(-.62, .10, k=3)], "raft", share=raft,
                                              move=np.block([[np.eye(3), np.array([[x * 3.95], [2.68], [z]])], [np.zeros((1, 3)), 1]]), plain=True)
        rail = roof_rails(m, name, [(x * 4.05, 2.28, 3.0), (x * 4.2, 2.36, 1.3)], .40, rail)
        rail = roof_rails(m, name, [(x * 4.25, 2.48, -3.4), (x * 4.3, 2.50, -4.7)], .40, rail)
        rail = roof_rails(m, name, [(x * 4.15, 2.50, -7.05), (x * 3.55, 2.46, -7.95), (x * 1.8, 2.46, -7.95), (0, 2.46, -7.95)], .40, rail)
        lamp = block(m, name, (x * 1.45, 2.33, 3.05), (.34, .28, .42), "scope", lamp, .05)
    for x in (-2.9, 0, 2.9): lamp = block(m, name, (x, 2.52, -2.2), (.34, .28, .42), "scope", lamp, .05)
    block(m, name, (0, 2.56, -5.9), (2.2, .22, 1.3), "cover", None, .06)

    # one gun: the drum it turns on is out of sight, the canvas bag closes the slot
    gun = "1509_406Gun1"
    m.loft(gun, [box(1.0, 1.36, .03, -.03, .01, .02), box(.7, 1.36, .71, -.71, .01, .02), box(0, 1.36, 1.0, -1.0, .01, .02), box(-.7, 1.36, .71, -.71, .01, .02), box(-1.0, 1.36, .03, -.03, .01, .02)],
           "drum", .3, plain=True)
    m.loft(gun, rounds([(3.50, .535), (3.44, .585), (3.30, .60), (2.62, .61), "hard", (2.60, .66), (2.52, .68), (2.44, .66), (2.36, .72), (2.26, .80), (2.16, .77), (2.05, .86), (1.94, .92),
                        (1.82, .88), (1.68, .96), (1.45, .98), (1.0, .90)], 4), "bag")
    tube_name = "1509_406Barrel_1"
    barrel(m, tube_name, 11.0, .203, .8, [(11.0, .325), (10.97, .345), (10.62, .345), (10.50, .312), (8.2, .345), (5.6, .392), "hard", (5.55, .415), (3.0, .452), "hard", (2.95, .485), (1.0, .515), (-.5, .53)])

    def paint(i, canvas):
        n = i.name
        if n == "turret":
            c = canvas(base=HULL, smooth=.42)
            for z, bolts in ((3.05, .22), (.95, .20), (-1.6, .20), (-3.6, .20), (-6.6, .22), (-8.09, 0)): c.seam(z, bolts, -1, w=.02)
            slots(c, (-2.9, 0, 2.9), .98, -.12, 3.42)
            for a in (0, 1):
                S = lambda up: side(a, up)
                c.panel(-4.25, S(-9), .85, 1.55, .12, "plate", DARKER)
                c.panel(-4.25, S(-9), .70, 1.38, .10)
                c.label(-3.45, S(4), .34, .20)
                c.panel(2.1, S(-6), .8, .5, .06)
                c.slots(-7.35, S(4), .9, .45, 7)
                c.crossbox(-2.2, S(-4), .32, FIRE)
                c.triangle(1.55, S(8), .30)
                c.lines(["DANGER", "TURRET MOVES", "WITHOUT WARNING"], -1.15, S(0), .11)
            c.dirt += np.clip((.1 - c.P[..., 1]) / .6, 0, 1) * .5 * (np.abs(c.N[..., 1]) < .8)
            streaks = np.clip(noise(c.dirt.shape, (c.h, .10 / c.px), 7) - .15, 0, 1) * (np.abs(c.N[..., 1]) < .75)
            c.dirt += streaks * np.clip((2.4 - c.P[..., 1]) / 2.5, .15, 1) * .3
            c.dirt *= c.N[..., 2] > -.99
            walk = (c.N[..., 1] > .97) & (np.abs(c.P[..., 0]) < 3.6) & (c.P[..., 2] < 2.9) & (c.P[..., 2] > -7.6)
            c.put(walk * 1.0, DARKER, .8, .22)
            return c.finish(.7, 1.3)
        if n == "finder":
            c = canvas(base=HULL, smooth=.44)
            for x in (5.35, -5.35, 6.25, -6.25): c.put(c.aa(np.abs(c.P[..., 0] - x) - .012), (.12, .12, .12), .7, ht=-1)
            return c.finish(.8, 1.2)
        if n == "window":
            c = canvas(base=DARKER, smooth=.5)
            c.zone(.10, .0699, GLASS, .92, 0, np.abs(c.P[..., 0]) < .36)
            return c.finish(.5)
        if n == "bag":
            c = canvas(base=HULL, smooth=.45)
            c.zone(2.61, -9, CANVAS, .12, 0)
            for z in (2.48, 2.31, 2.10, 1.88): c.put(np.exp(-((c.Z - z) / .05) ** 2), BLACK, .45)
            return c.finish(.5, 1.2)
        if n == "barrel":
            c = canvas(base=HULL, smooth=.45)
            c.zone(10.55, 12, (.26, .26, .27), .55, .7)
            c.void(-1, 4.5)
            c.dirt += np.clip((c.Z - 9.0) / 2, 0, 1) * .7
            return c.finish(.7, 1.1)
        colours = dict(drum=(BLACK, .2), hatch=(HULL, .42), raft=((.72, .72, .70), .40), step=(DARKER, .4), rail=((.58, .58, .57), .4), scope=(DARKER, .5))
        base, smooth = colours.get(n, (HULL, .42))
        c = canvas(base=base, smooth=smooth)
        if n == "raft":
            for z in (.3, -.3): c.band(z, .05, INK)
        if n in ("hatch", "cover", "scope"): c.dirt += .15
        return c.finish(.9, 1.1)

    return m, paint, {part: part for part in (name, gun, tube_name)}


def second_battery():
    m, name = Model(), "1509_Double127mm_Turret_50s"
    shell = lambda *place: house(*place, k=3)
    m.loft(name, finer([
        shell(2.60, .03, .02, -.35, -.40, .005), "hard", shell(2.60, .86, .84, .35, -.40, .05), shell(2.55, .96, .92, .72, -.40, .10), shell(2.40, 1.12, 1.05, 1.10, -.40, .14),
        shell(2.18, 1.32, 1.17, 1.38, -.40, .16), shell(1.86, 1.50, 1.28, 1.63, -.40, .18), shell(1.40, 1.64, 1.38, 1.84, -.40, .18), shell(.85, 1.78, 1.48, 1.96, -.40, .18),
        shell(.10, 1.95, 1.60, 2.03, -.40, .16), shell(-.7, 2.03, 1.68, 2.04, -.40, .14), shell(-2.72, 2.03, 1.67, 2.02, -.40, .12), shell(-2.80, 1.98, 1.60, 1.96, -.36, .10), "hard",
        shell(-2.80, .02, .02, .8, .76, .005)], 3), "turret")
    door = hood = step = rail = None
    for x in (-1, 1):
        door = block(m, name, (x * 1.0, .82, -2.835), (.74, 1.72, .11), "door", door, .06)
        hood = block(m, name, (x * 1.22, 2.08, -2.15), (.46, .22, .50), "scope", hood, .04)
        for i in range(5):
            y = -.05 + i * .36
            step = block(m, name, (x * (2.03 - (y + .4) * .145), y, -1.05), (.12, .035, .36), "step", step, .008)
        rail = roof_rails(m, name, [(x * 1.52, 2.0, -.25), (x * 1.55, 2.0, -1.5)], .17, rail)
    block(m, name, (0, 2.03, -1.0), (.70, .10, .70), "hatch", None, .04)

    gun = "1509_127mmGun_1"
    m.loft(gun, [box(.9, .33, .03, -.03, .01), box(.63, .33, .63, -.63, .01), box(0, .33, .9, -.9, .01), box(-.63, .33, .63, -.63, .01), box(-.9, .33, .03, -.03, .01)], "drum", .3, plain=True)
    m.loft(gun, rounds([(2.10, .165), (2.07, .182), (1.96, .186), "hard", (1.95, .21), (1.90, .222), (1.84, .212), (1.76, .25), (1.68, .268), (1.60, .255), (1.48, .29), (1.30, .30), (.8, .28)], 3), "bag")
    m.parts["1509_127mmGun_2"] = [{**p, "first": False} for p in m.parts[gun]]
    tube_name = "1509_127Gun_Barrel_1"
    barrel(m, tube_name, 2.70, .064, .5, [(2.70, .092), (2.69, .099), (2.56, .099), (2.52, .088), (1.6, .098), "hard", (1.59, .108), (.7, .122), "hard", (.69, .134), (0, .142)])
    m.parts["1509_127Gun_Barrel_2"] = [{**p, "first": False} for p in m.parts[tube_name]]

    def paint(i, canvas):
        n = i.name
        if n == "turret":
            c = canvas(base=HULL, smooth=.42)
            slots(c, (-.55, .55), .30, .55, .30, -12)
            for z, bolts in ((-.45, .12), (-1.95, .12)): c.seam(z, bolts, -1, w=.01)
            for a in (0, 1):
                S = lambda up: side(a, up)
                c.panel(-1.55, S(-8), .62, .80, .05)
                c.slots(-2.36, S(12), .45, .24, 6)
                c.label(.25, S(10), .16, .10)
                c.crossbox(-.10, S(-10), .15, FIRE)
                c.triangle(1.05, S(2), .14)
            c.dirt += np.clip((-.05 - c.P[..., 1]) / .3, 0, 1) * .5
            streaks = np.clip(noise(c.dirt.shape, (c.h, .05 / c.px), 7) - .15, 0, 1) * (np.abs(c.N[..., 1]) < .75)
            c.dirt += streaks * .35
            c.dirt *= c.N[..., 2] > -.9
            return c.finish(.7, 1.2)
        if n == "bag":
            c = canvas(base=HULL, smooth=.45)
            c.zone(1.955, -9, CANVAS, .12, 0)
            return c.finish(.5, 1.2)
        if n == "barrel":
            c = canvas(base=HULL, smooth=.45)
            c.zone(2.54, 3, (.26, .26, .27), .55, .7)
            c.void(-1, 4.5)
            return c.finish(.7, 1.1)
        if n == "door":
            c = canvas(base=HULL, smooth=.42)
            back_plate(c, .62, 1.58)
            return c.finish(.8, 1.1)
        colours = dict(drum=(BLACK, .2), step=(DARKER, .4), rail=((.58, .58, .57), .4), scope=(DARKER, .5))
        base, smooth = colours.get(n, (HULL, .42))
        return canvas(base=base, smooth=smooth).finish(.9, 1.1)

    return m, paint, {part: part for part in (name, gun, "1509_127mmGun_2", tube_name, "1509_127Gun_Barrel_2")}


GROUPS = {"406 mm": (main_battery, 2048, 2048, .27), "127 mm": (second_battery, 1024, 1024, .06)}


def main():
    source, folder = sys.argv[1:3]
    old = {part.name: part for part in bundle.parts(source, lambda name: name in ("1509_BattleShip1", "1509_Coastal_Artillery"))}
    book = own.Book()
    for name in sys.argv[3:] or GROUPS:
        group, width, height, margin = GROUPS[name]
        model, paint, parts = group()
        book.add(*own.make(name, model, paint, {part: old[mesh] for part, mesh in parts.items()}, width, height, margin, shadow=.55))
    book.write(Path(folder) / "ships1509.looks", "1509 Ship Pack")


if __name__ == "__main__":
    main()
