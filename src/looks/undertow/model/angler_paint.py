"""The SH-52's paint: sea grey with a dark belly, panel seams, screws, wear and markings."""
import numpy as np

from livery import Canvas, box, emblem, roundel, shield, stack, warning, words
from noise import blur, cloud, step
from schemes import ANGLER, BDF, ZONES

BACK, SEA, BELLY = ZONES
FRAMES = (-7.35, -6.55, -5.75, -4.95, -3.62, -2.92, -2.2, -1.55, 1.75, 2.22, 3.4, 4.98)
STRINGERS = (.42, 1.02, 1.55, 2.08, 2.62)                            # angles from the top
HATCHES = ((-3.27, 1.28, .34, .26), (-2.55, 2.32, .4, .3), (2.8, 2.3, .62, .3), (4.05, 2.02, .5, .34), (1.98, 1.3, .26, .4), (-6.2, 1.3, .3, .22),
           (-5.3, .72, .36, .2), (3.0, 1.82, .3, .2), (-1.0, 2.36, .55, .28), (.55, 2.36, .55, .28), (4.8, 1.75, .22, .2))    # along, angle, sizes


def paint(pieces, bodies, painted, size, sheets, scheme=ANGLER):
    DARK = scheme.dark
    ours = scheme.force == BDF
    c = Canvas(pieces, bodies, painted, size, sheets)
    x, y, z = c.at.T
    side = np.where(x > 0, 1., -1.)
    hull, roof = c.of(c.skin, "hull"), c.of(c.skin, "roof")
    on_hull = c.of(c.body, "hull")                                   # with everything that is fixed to it
    is_ = lambda *names: c.of(c.material, *names)
    starts = lambda *names: c.of(c.part, *names)
    c.wear, c.lines, c.heads = c.grain(.9, 11), np.zeros(len(x), np.float32), np.zeros(len(x), np.float32)
    broad, fine = c.grain(.22, 12, 3), c.grain(5., 13, 3)

    # Colours. The edges between them are soft and slightly uneven, as sprayed.
    c.colour[:] = SEA
    wave = .035 * broad
    top = hull & (c.turn < 1.2) | roof | c.of(c.skin, "engine") | starts("Stabilator", "StubWing") & (c.face[:, 1] > 0)
    edge = np.interp(z, (-8, -4.3, -2.5, 1.5, 3.4, 5.6), (-.33, -.33, -.32, -.36, -.6, -1.2))
    c.tint(np.where(on_hull, step(y + wave * 1.4, edge - .03, edge + .03), 0), BACK)
    c.tint(np.where(top & ~hull, step(c.face[:, 1] + wave * 3, .18, .34), 0), BACK)
    low = np.interp(z, (-8, -6.5, -4.3, -2.9, -1.5, 3.4, 5.0, 5.6), (-1.2, -1.02, -1.4, -1.72, -1.9, -1.84, -1.62, -1.52))
    c.tint(np.where(on_hull, 1 - step(y + wave, low - .02, low + .02), 0), BELLY)
    c.tint(np.where(starts("Sponson", "GearDoor") | (~hull & (y < -1.9)), 1 - step(y + wave, -2.02, -1.98), 0), BELLY)
    c.tint(np.where(starts("Stabilator", "StubWing") & (c.face[:, 1] < 0), 1., 0), SEA)
    scheme.lay(c)
    fin = starts("TailBoom") & ~hull
    plate = fin & ~((np.hypot(y - .5, z + 8.12) < .765))           # not the duct round the tail rotor
    c.tint(np.where(plate, step(y - .42 * (z + 8.4), 1.02, 1.03), 0), DARK)
    c.tint(np.where(plate & (y > .3), step(y - .42 * (z + 8.4), .93, .935) * (1 - step(y - .42 * (z + 8.4), .985, .99)), 0), scheme.accent)
    black = is_("Radome") | is_("Panel") & ~(hull & (z > 4.55)) & ~roof
    c.tint(black, DARK)
    shield_ = np.where(hull & (z > 4.6), 1 - step(np.nan_to_num(c.turn, nan=9) - np.interp(z, (4.6, 5.2, 5.5), (1.16, 1.06, .8)), -.012, .012), 0) * (1 - step(z, 5.44, 5.45))
    c.tint(shield_, (43, 47, 52))                                    # the glare shield before the windscreen
    c.tint(np.where(starts("Turret"), .6, 0), (30, 33, 38))

    # Panels: each field between seams has its own shade.
    field = np.zeros(len(x))
    a = np.nan_to_num(c.turn, nan=0)
    field[hull] = np.searchsorted(FRAMES, z[hull]) * 7 + np.searchsorted(STRINGERS, a[hull]) * 3 + (x[hull] > 0)
    c.colour *= (1 + .035 * np.random.default_rng(4).uniform(-1, 1, 200)[field.astype(int) % 200])[:, None]

    glass_free = ~((z > 2.1) & (z < 4.66) & (a < 1.12))
    skin = hull & glass_free
    pick = lambda on, d: np.where(on, d, np.nan)
    for f in FRAMES:
        c.seam(pick(skin, z - f))
        c.rivets(pick(skin, z - f), c.around)
    c.seam(pick(hull, z + 4.3), .012, 1.6)
    c.rivets(pick(hull, z + 4.3), c.around, .04, .07, .011, .8)
    c.seam(pick(hull, z - 4.6), .009, 1.2)
    c.rivets(pick(hull, z - 4.6), c.around, .032, .055, .009, .7)
    radius = np.abs(c.around) / np.maximum(a, 1e-3)
    for i, s in enumerate(STRINGERS):
        bounds = ((-7.9, 5.0), (-7.35, 2.2), (-4.95, 1.75), (-7.35, 4.6), (-4.3, 4.6))[i]
        on = skin & (z > bounds[0]) & (z < bounds[1])
        c.seam(pick(on, (a - s) * radius), .0065, .8)
        c.rivets(pick(on, (a - s) * radius), z, .024)
    for along, angle, w, h in HATCHES:
        d = pick(hull, box(z - along, (a - angle) * radius, w, h))
        c.seam(d, .008, 1.3)
        inside = np.nan_to_num(d, nan=9) < 0
        c.colour[inside] *= .975
        spots = np.minimum(np.abs(np.abs(z - along) - w / 2 + .045), 9) + np.abs(np.abs((a - angle) * radius) - h / 2 + .045)
        c.height += np.where(inside, np.clip(1.5 - spots / .012, 0, 1), 0) * .8
    for z0 in (-2.3, -1.55, -.6, .5, 1.35):
        c.seam(pick(roof, z - z0))
        c.rivets(pick(roof, z - z0), c.around)
    c.seam(pick(roof, np.abs(c.around) - .3), .0065, .8)
    engine = c.of(c.skin, "engine")
    for z0 in (-1.32, -.55, .35, 1.02):
        c.seam(pick(engine, z - z0), .0085, 1.1)
        c.rivets(pick(engine, z - z0), c.around)
    for s0 in (-.62, .1, .78):
        c.seam(pick(engine & (z > -1.32) & (z < 1.02), c.around - s0), .0085, 1.1)
    c.seam(pick(engine, box(z + .1, np.abs(c.around) - .45, .5, .22)), .007, 1.)
    pod = c.of(c.skin, "sponson")
    for z0 in (-2.35, -1.75, -.15, .2):
        c.seam(pick(pod, z - z0))
        c.rivets(pick(pod, z - z0), c.around)
    c.seam(pick(pod, np.abs(c.around) - .34), .0065, .8)
    c.seam(pick(pod, box(z + .95, np.abs(c.around) - .62, .55, .24)), .007, 1.1)
    for y0 in (1.62, 1.25, -.62, -.98):
        on = fin & (np.abs(c.face[:, 0]) > .7) & (np.hypot(y - .5, z + 8.12) > .78)
        c.seam(pick(on, y - y0))
        c.rivets(pick(on, y - y0), z)
    lean = z + 8.95 + .38 * (y - .1)
    c.seam(pick(fin & (np.abs(c.face[:, 0]) > .7) & (y > .5), lean), .01, 1.4)
    c.rivets(pick(fin & (np.abs(c.face[:, 0]) > .7) & (y > .5), lean), y)
    tail = starts("Stabilator") & (np.abs(c.face[:, 1]) > .5)
    out = np.abs(x)
    for x0 in (.62, 1.1, 1.58):
        c.seam(pick(tail, out - x0))
        c.rivets(pick(tail, out - x0), z)
    c.seam(pick(tail & (out > .4), z + 6.86), .011, 1.5)
    stub = starts("StubWing") & (np.abs(c.face[:, 1]) > .5)
    for x0 in (2.12, 2.6):
        c.seam(pick(stub, out - x0))
        c.rivets(pick(stub, out - x0), z)
    door = starts("CabinDoor") & (np.abs(c.face[:, 0]) > .5)
    c.seam(pick(door & (z > -.18) & (z < 1.28), y + 1.12), .007, .9)
    c.rivets(pick(door, np.minimum(np.abs(z + .2), np.abs(z - 1.3))), y, .012)
    belly = starts("Radome")
    c.seam(pick(belly, np.hypot(x * 1.0, (z - 2.38)) - .55), .008, 1.)

    # Wear: dust in the seams, streaks below them, soot behind the engines, worn paint on edges.
    image = c.image(c.lines)
    dirt = blur(image, 7)[c.here] * 3
    c.tint(np.clip(c.lines, 0, 1) * .5, (28, 31, 35))
    c.tint(np.clip(c.heads, 0, 1) * .16, (60, 66, 72))
    c.tint(np.clip(dirt * (.22 + .25 * c.wear), 0, .2), (66, 68, 68))
    down = np.abs(c.face[:, 0]) > .3
    rain = cloud(512, 512, (3, 60), 22, 3)
    run = rain[(y * 90).astype(int) % 512, (z * 85).astype(int) % 512]
    c.tint(np.where(down, np.clip((run - .35) * .22, 0, .16), 0), (74, 76, 76))
    light = np.where(down, np.clip((-run - .55) * .14, 0, .08), 0)
    c.tint(light, (196, 202, 206))
    behind = np.clip((-2.4 - z) / .5, 0, 1) * np.clip((z + 6.6) / 3.2, 0, 1)
    soot = np.where(hull | roof, behind * np.exp(-((np.abs(x) - .5) / .42) ** 2) * step(y, -.95, -.35), 0)
    c.tint(np.clip(soot * (.5 + .22 * c.wear), 0, .6), (40, 40, 41))
    c.tint(np.where(engine, step(-z, 1.35, 2.1) * .55, 0), (52, 50, 49))
    c.tint(np.where(is_("Radome") & starts("Engine") & (z < -1.9), .5, 0), (72, 62, 54))
    c.colour *= (1 + .022 * broad + .018 * fine)[:, None]

    # Markings. Letters read from left to right on both sides.
    ink, pale, red = scheme.mark, scheme.pale, scheme.warn
    s = np.abs(c.around)
    for sign in (1, -1):
        on, ahead = hull & (side == sign), z * sign
        put = lambda what, z0, angle, h, **k: c.decal(what, on, ahead, (a - angle) * radius, (z0 * sign, 0), h, **k)
        put(shield() if ours else roundel(), -2.62, 1.2, .62)
        put(words(scheme.force, ink), -3.62, 1.22, .24)
        put(words("SH-52", ink), 2.86, 1.62, .2)
        put(warning("DANGER", red) if scheme is not ANGLER else warning("DANGER"), -5.72, 1.12, .15)
        put(words("ROTOR BLAST", red, 90), -5.72, 1.42, .05)
        put(stack(words("RESCUE", (150, 104, 28), 120), words("PUSH TO OPEN  >", ink, 70)), 1.99, 1.1, .1)
        put(words("NO STEP", ink, 80), 2.0, .55, .045)
        put(stack(words("GROUND HERE", ink, 80), words("115/200V 400HZ", ink, 60)), -3.27, 1.56, .07)
        put(stack(words("HYD FLUID", ink, 80), words("MIL-H-83282", ink, 60)), -2.55, 2.02, .06)
        put(words(scheme.numbers[1], ink, 150), -6.6, 1.35, .13)
        flat = fin & (side == sign) & (np.abs(c.face[:, 0]) > .6)
        c.decal(words("ASW-07", pale), flat, ahead, -y, (-9.07 * sign, -1.62), .16)
        c.decal(warning("DANGER", red) if scheme is not ANGLER else warning("DANGER"), flat, ahead, -y, (-8.62 * sign, .8), .1)
        cabin = door & (side == sign)
        c.decal(words("EXIT", (150, 104, 28), 120), cabin, ahead, -y, (.02 * sign, .62), .07)
        c.decal(stack(words("KEEP CLEAR", ink, 90), words("OF SLIDING DOOR", ink, 60)), cabin, ahead, -y, (.55 * sign, 1.2), .08)
    up = starts("StubWing") & (c.face[:, 1] > .3)
    for sign in (1, -1):
        c.decal(shield() if ours else emblem(pale), up & (side == sign), x, -z, (sign * 2.36, 1.12), .42)

    # Surface.
    c.gloss[:] = np.where(is_("Radome"), .36, .33) + .03 * broad + .025 * fine
    c.gloss -= .1 * np.clip(dirt, 0, 1) + .12 * c.lines
    c.gloss += (.12 - c.gloss) * shield_
    c.metal[:] = .06
    corner = np.clip((c.wear - .9) * 2, 0, 1) * np.clip(c.heads + c.lines * .5, 0, 1)
    c.tint(corner * .5, (150, 154, 156))
    c.metal += corner * .5
    c.shade = np.clip(.32 + .72 * c.open, 0, 1) * (1 - .35 * c.lines)
    c.colour *= np.clip(.78 + .24 * c.open, 0, 1)[:, None]
    c.height += .05 * fine
    return c
