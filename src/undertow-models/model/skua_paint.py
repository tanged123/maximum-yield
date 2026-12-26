"""The MR-7's paint: charcoal over slate, with panel seams, screws, wear and pale markings."""
import numpy as np
from PIL import Image, ImageDraw

from livery import Canvas, box, stack, warning, words
from noise import blur, cloud, step

TOP, SIDE, BELLY, DARK, PALE, RED = (58, 64, 71), (72, 79, 87), (88, 96, 104), (30, 33, 37), (188, 194, 198), (176, 44, 36)
FRAMES = (-10.4, -9.6, -8.8, -7.9, -7.0, -6.1, -5.95, -4.2, -3.3, -2.35, -1.4, -.45, .5, 1.45, 2.4, 3.2, 4.45, 6.05, 7.3, 8.5, 9.5)
STRINGERS = (.38, .95, 1.42, 1.95, 2.55)                             # angles from the top
HATCHES = ((-8.4, 1.6, .5, .3), (-7.4, 1.1, .36, .22), (-6.6, 2.2, .6, .34), (-3.8, 1.75, .5, .4), (-1.9, 1.15, .45, .3), (-.95, 1.2, .3, .3), (1.0, 1.72, .6, .34),
           (2.8, 1.25, .4, .3), (2.75, 2.1, .55, .34), (4.8, 1.55, .62, .5), (6.7, 2.05, .5, .3), (8.95, 1.5, .4, .26), (-9.2, 1.3, .36, .24))
NOSE = 9.55                                                          # from here on the nose is a radar dome


def emblem(colour, height=512):
    """The three strokes that Undertow puts on this aircraft."""
    big = height * 3
    im = Image.new("RGBA", (big, big), colour + (0,))
    d = ImageDraw.Draw(im)
    at = lambda *p: [(x * big, y * big) for x, y in p]
    for s in (1, -1):
        side = lambda x: .5 + s * x
        d.polygon(at((side(.46), .06), (side(.35), .06), (side(.015), .84), (side(.015), .97), (side(.07), .97)), fill=colour + (255,))
    d.polygon(at((.455, .06), (.545, .06), (.545, .70), (.5, .82), (.455, .70)), fill=colour + (255,))
    return im.resize((height, height), Image.LANCZOS)


def roundel(height=768):
    big = height * 2
    im = Image.new("RGBA", (big, big), RED + (0,))
    d = ImageDraw.Draw(im)
    ring = lambda r, c: d.ellipse([big * (.5 - r), big * (.5 - r), big * (.5 + r), big * (.5 + r)], fill=c + (255,))
    ring(.43, RED)
    ring(.365, PALE)
    ring(.345, DARK)
    for x, y in ((.5, .07), (.5, .93), (.07, .5), (.93, .5)):
        w, h = (.03, .07) if x == .5 else (.07, .03)
        d.rectangle([big * (x - w), big * (y - h), big * (x + w), big * (y + h)], fill=RED + (255,))
        w, h = (.011, .055) if x == .5 else (.055, .011)
        d.rectangle([big * (x - w), big * (y - h), big * (x + w), big * (y + h)], fill=PALE + (255,))
    mark = emblem(PALE, int(big * .5))
    im.alpha_composite(mark, ((big - mark.width) // 2, int(big * .27)))
    return im.resize((height, height), Image.LANCZOS)


def wing_seams(c, on, plane, chords, ribs, span):
    """Seams along the wing at shares of its chord, and across it."""
    p = c.at.astype(float)
    share, _, _ = plane.place(p)
    s = np.abs(p[:, plane.span])
    chord = (plane.front[0] + plane.front[1] * s) - (plane.back[0] + plane.back[1] * s)
    pick = lambda d, where=True: np.where(on & where, d, np.nan)
    inside = (s > span[0]) & (s < span[1])
    for k in chords:
        c.seam(pick((share - k) * chord, inside))
        c.rivets(pick((share - k) * chord, inside), s)
    for r in ribs:
        c.seam(pick(s - r, (share > chords[0]) & (share < .97)))
        c.rivets(pick(s - r, (share > chords[0]) & (share < .72)), p[:, 2])
    return share, s, chord


def paint(pieces, bodies, painted, size, sheets):
    c = Canvas(pieces, bodies, painted, size, sheets)
    x, y, z = c.at.T
    side = np.where(x > 0, 1., -1.)
    out = np.abs(x)
    hull = c.of(c.skin, "hull")
    on_hull = c.of(c.body, "hull")                                   # with everything that is fixed to it
    is_ = lambda *names: c.of(c.material, *names)
    starts = lambda *names: c.of(c.part, *names)
    wing, tail, fin = starts("Wing"), starts("Tailplane"), starts("Fin")
    fin &= ~starts("Fuselage")
    pod, engine, saddle = c.of(c.skin, "pod"), c.of(c.skin, "engine"), c.of(c.skin, "saddle")
    c.wear, c.lines, c.heads = c.grain(.9, 11), np.zeros(len(x), np.float32), np.zeros(len(x), np.float32)
    broad, fine = c.grain(.22, 12, 3), c.grain(5., 13, 3)
    a = np.nan_to_num(c.turn, nan=0)
    radius = np.abs(c.around) / np.maximum(a, 1e-3)
    pick = lambda on, d: np.where(on, d, np.nan)

    # Colours. The edges between them are soft and slightly uneven, as sprayed.
    c.colour[:] = SIDE
    wave = .05 * broad
    line = np.interp(z, (-11.2, -5, 0, 5, 8, 10.6), (1.12, .95, .85, .75, .3, .02))
    c.tint(np.where(on_hull | c.of(c.body, "saddle"), step(y + wave, line - .05, line + .05), 0), TOP)
    low = np.interp(z, (-11.2, -8, -5, -3, 6, 8, 10.6), (.72, .1, -.42, -.62, -.62, -.5, -.16))
    c.tint(np.where(on_hull, 1 - step(y + wave, low - .04, low + .04), 0), BELLY)
    c.tint(np.where(c.of(c.body, "pod") | starts("GearDoor"), 1 - step(y + wave, -.72, -.66), 0), BELLY)
    c.tint(np.where((wing | tail) & (c.face[:, 1] > 0), 1., 0), TOP)
    c.tint(np.where((wing | tail) & (c.face[:, 1] < -.05), 1., 0), BELLY)
    c.tint(np.where(c.of(c.body, "engine") | engine, step(y + wave, .82, .92), 0), TOP)
    c.tint(np.where(c.of(c.body, "engine") | engine, 1 - step(y + wave, .1, .18), 0), BELLY)
    c.tint(np.where(fin, 1., 0), TOP)
    c.tint(np.where(starts("MadBoom"), 1., 0), SIDE)
    c.tint(np.where(starts("Fin") & (y > 4.55), 1., 0), DARK)
    c.tint(np.where(fin & (np.abs(y - 4.5) < .035), 1., 0), RED)
    c.tint((is_("Radome", "Boot") | is_("Panel") & ~hull) & ~(hull & (z < 8)), DARK)
    dome = np.where(hull | starts("Fuselage") & (z > 10.3), step(z, NOSE - .004, NOSE + .004), 0)
    c.tint(dome, (36, 39, 43))
    glare = np.where(hull & (z > 7.9), 1 - step(a - np.interp(z, (7.9, 8.25, NOSE), (1.02, .98, .62)), -.012, .012), 0) * (1 - dome)
    c.tint(glare, (27, 29, 32))                                      # against reflections before the windscreen

    # Panels: each field between seams has its own shade.
    shade = np.random.default_rng(4).uniform(-1, 1, 400)
    field = np.zeros(len(x))
    field[hull] = np.searchsorted(FRAMES, z[hull]) * 7 + np.searchsorted(STRINGERS, a[hull]) * 3 + (x[hull] > 0)
    field[wing] = 200 + np.searchsorted((2.7, 4.35, 5.9, 6.81, 8.2, 9.55, 11), out[wing]) * 5 + (c.face[wing, 1] > 0) * 60
    c.colour *= (1 + .05 * shade[field.astype(int) % 400])[:, None]

    skin = hull & (z < NOSE - .02) & ~((z > 6.2) & (z < 8.35) & (a < 1.2))
    bay = hull & (np.abs(x) < .86) & (y < -.5) & (z > -2.9) & (z < 3.6)
    skin &= ~bay
    for f in FRAMES:
        c.seam(pick(skin, z - f))
        c.rivets(pick(skin, z - f), c.around)
    for f in (-1.97, 1.83):                                          # where the hull comes apart
        c.seam(pick(skin, z - f), .012, 1.6)
        c.rivets(pick(skin, z - f), c.around, .04, .07, .011, .8)
    c.seam(pick(hull | starts("Fuselage") & (z > 9), z - NOSE), .012, 1.5)
    c.rivets(pick(hull & (z < NOSE), z - NOSE), c.around, .035, .06, .009, .7)
    for i, s in enumerate(STRINGERS):
        first, last = ((-10.4, 6.1), (-9.6, 6.1), (-10.4, 8.5), (-8.8, 9.5), (-7.9, 8.5))[i]
        on = skin & (z > first) & (z < last)
        c.seam(pick(on, (a - s) * radius), .0065, .8)
        c.rivets(pick(on, (a - s) * radius), z, .024)
    for along, angle, w, h in HATCHES:
        d = pick(skin, box(z - along, (a - angle) * radius, w, h))
        c.seam(d, .008, 1.3)
        inside = np.nan_to_num(d, nan=9) < 0
        c.colour[inside] *= .96
        spots = np.abs(np.abs(z - along) - w / 2 + .045) + np.abs(np.abs((a - angle) * radius) - h / 2 + .045)
        c.height += np.where(inside, np.clip(1.5 - spots / .012, 0, 1), 0) * .8
    for ahead, height, w, h in [(3.85, .94, .92, .86)] + [(z0, .97, .5, .46) for z0 in (-3.8, -4.6, -5.4)]:
        d = pick(hull, box(z - ahead, y - height, w, h, .07))        # frames round the side windows
        c.seam(d, .008, 1.)
        c.tint(np.where(np.nan_to_num(d, nan=9) < 0, .55, 0), DARK)
    for z0 in (-2.4, -1.4, 1.5, 2.6, 3.5):
        c.seam(pick(saddle, z - z0))
        c.rivets(pick(saddle, z - z0), c.around)
    for z0 in (-.1, .75, 1.7, 2.9, 3.75):
        c.seam(pick(engine, z - z0), .0085, 1.1)
        c.rivets(pick(engine, z - z0), c.around)
    for s0 in (-1.75, -.62, .62, 1.75):
        c.seam(pick(engine & (z > -.1) & (z < 3.75), c.around - s0), .0085, 1.1)
    c.seam(pick(engine, box(z - 2.3, np.abs(c.around) - 1.18, .6, .4)), .007, 1.1)
    c.seam(pick(engine, box(z - 1.2, np.abs(c.around) - 1.18, .36, .3)), .007, 1.1)
    for z0 in (-2.9, -2.2, .55):
        c.seam(pick(pod, z - z0))
        c.rivets(pick(pod, z - z0), c.around)
    c.seam(pick(pod, np.abs(c.around) - .5), .0065, .8)

    flat = np.abs(c.face[:, 1]) > .5
    share, s, _ = wing_seams(c, wing & flat & ~is_("Radome"), bodies["wing"], (.13, .36, .62), (1.9, 2.7, 3.55, 4.35, 5.1, 5.9, 6.81, 7.5, 8.2, 8.9, 9.55, 10.3, 11.1, 12.0), (.9, 12.4))
    for span in (3.1, 4.75, 6.35, 8.6, 10.7):                        # tank covers below, filler caps above
        across = (share - .25) * 2.6
        c.seam(pick(wing & (c.face[:, 1] < -.5), np.hypot((s - span) * .7, across) - .15), .008, 1.2)
    for span in (4.0, 7.9):
        c.seam(pick(wing & (c.face[:, 1] > .5), np.hypot(s - span, (share - .5) * 2.8) - .07), .007, 1.2)
    wing_seams(c, tail & flat, bodies["tail"], (.13, .36, .58), (.75, 1.5, 2.3, 3.1, 3.9), (.2, 4.2))
    wing_seams(c, fin & (np.abs(c.face[:, 0]) > .5), bodies["fin"], (.12, .36, .6), (2.3, 2.95, 3.75, 4.35, 4.9), (1.7, 5.2))

    # Wear: dust in the seams, streaks along the airflow and down the sides, soot behind the engines.
    dirt = blur(c.image(c.lines), 7)[c.here] * 3
    c.tint(np.clip(c.lines, 0, 1) * .55, (18, 20, 22))
    c.tint(np.clip(c.heads, 0, 1) * .16, (96, 102, 108))
    c.tint(np.clip(dirt * (.22 + .25 * c.wear), 0, .2), (92, 94, 94))
    rain = cloud(512, 512, (3, 60), 22, 3)
    down = rain[(y * 90).astype(int) % 512, (z * 85).astype(int) % 512]
    back = rain[(z * 50).astype(int) % 512, (x * 85).astype(int) % 512]
    run = np.where(np.abs(c.face[:, 1]) > .75, back, down)
    c.tint(np.clip((run - .35) * .2, 0, .14), (34, 36, 38))
    c.tint(np.clip((-run - .5) * .16, 0, .1), (150, 156, 160))
    c.tint(np.where(engine, step(-z, -.7, .45) * .6, 0), (30, 29, 29))
    c.tint(np.where(starts("Engine") & (z < -.45), .45, 0), (66, 58, 52))
    soot = np.clip((-1.6 - z) / 1.2, 0, 1) * np.exp(-((out - 3.5) / .45) ** 2)
    c.tint(np.where(wing & (c.face[:, 1] < 0), soot * .5, 0), (30, 30, 30))
    c.colour *= (1 + .03 * broad + .02 * fine)[:, None]

    # Markings. Letters read from left to right on both sides. Parts that both sides share only get signs that may be mirrored.
    height = -y
    for sign in (1, -1):
        on, ahead = hull & (side == sign), z * sign
        put = lambda what, z0, y0, h, **k: c.decal(what, on, ahead, height, (z0 * sign, -y0), h, **k)
        put(words("MR-7", PALE), 7.05, .12, .27)
        put(emblem(PALE), 7.72, .12, .34)
        put(words("0424", PALE), -6.55, .5, .34)
        put(warning("DANGER", RED), 3.84, .2, .2)
        put(words("ENGINE INTAKE", RED, 90), 3.84, .02, .1)
        put(words("NO STEP", PALE, 80), -9.0, 1.05, .05)
        put(stack(words("GROUND HERE", PALE, 80), words("115/200V 400HZ", PALE, 60)), 2.75, -.62, .07)
        put(stack(words("HYD FLUID", PALE, 80), words("MIL-H-83282", PALE, 60)), -3.8, .22, .07)
        put(stack(words("RESCUE", (190, 140, 40), 110), words("PUSH TO OPEN", PALE, 60)), 4.8, .62, .1)
        blade = fin & (side == sign) & (np.abs(c.face[:, 0]) > .6)
        c.decal(emblem(PALE), blade, ahead, height, (-9.75 * sign, -4.08), .74)
        c.decal(words("0424", PALE), blade, ahead, height, (-8.75 * sign, -2.45), .32)
        door = starts("CrewDoor") & (side == sign) & (np.abs(c.face[:, 0]) > .5)
        c.decal(stack(words("CREW", PALE, 90), words("ENTRY", PALE, 90)), door, ahead, height, (5.5 * sign, .3), .12)
        cowl = engine & (side == sign)
        c.decal(warning("", RED), cowl & (out > 3.5), ahead, height, (3.3 * sign, -.7), .26)
        c.decal(emblem(PALE), cowl & (out > 3.5), ahead, height, (1.72 * sign, -.62), .5)
        c.decal(roundel(), wing & (side == sign) & (c.face[:, 1] > .3), x, -z, (sign * 10.0, 2.62), 1.25)
        c.decal(roundel(), wing & (side == sign) & (c.face[:, 1] < -.3), x, -z, (sign * 10.0, 2.62), 1.1)
    c.tint(np.where(engine, np.exp(-((z - 3.55) / .02) ** 2) * .85, 0), RED)

    # Surface.
    c.gloss[:] = np.where(is_("Radome", "Boot"), .34, .37) + .03 * broad + .025 * fine
    c.gloss -= .1 * np.clip(dirt, 0, 1) + .12 * c.lines
    c.gloss += (.12 - c.gloss) * glare
    c.metal[:] = .06
    corner = np.clip((c.wear - .9) * 2, 0, 1) * np.clip(c.heads + c.lines * .5, 0, 1)
    c.tint(corner * .5, (140, 144, 146))
    c.metal += corner * .5
    c.shade = np.clip(.32 + .72 * c.open, 0, 1) * (1 - .35 * c.lines)
    c.colour *= np.clip(.78 + .24 * c.open, 0, 1)[:, None]
    c.height += .05 * fine
    return c
