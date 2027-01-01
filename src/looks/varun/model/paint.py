"""Paints the Varun: python paint.py <work folder> [relief gloss bdf pala navy sea_mist blue_reef flight_test]

The mod's liveries keep their colours, badges and numbers. Its soft seams are taken out, and panels, hatches, tape, wear and small print
are put in, drawn in metres on the aircraft (panels.py), so they run on from part to part. Needs map.npz and the mod's pictures
(extract.py)."""
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

import panels

S = 4096
CELL = .003                         # metres for each point of the flat drawings
LOW, HIGH = (-6.7, -1.3), (7.9, 4.6)
SIZE = [round((b - a) / CELL) for a, b in zip(LOW, HIGH)]
LIVERIES = dict(bdf=(.13, .13, .135), pala=(.06, .055, .06), navy=(.13, .16, .20), sea_mist=(.17, .18, .19), blue_reef=(.05, .08, .11), flight_test=(.15, .15, .15))       # and the dirt in their seams


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(x, y, z, seed):
    grid = np.random.default_rng(seed).normal(size=(48, 48, 48)).astype("f4")
    return nd.map_coordinates(grid, np.mod([x, y, z], 48), order=1, mode="grid-wrap")


def at(points):
    return [((a - LOW[0]) / CELL, (b - LOW[1]) / CELL) for a, b in points]


class Flat:
    """What one list of panels looks like from its side: seams, tape beside them, and plates of slightly different tone."""

    def __init__(self, groups, seed):
        seams, gaps = (Image.new("L", SIZE, 0) for _ in range(2))
        for strength, lines in groups:
            for points in lines:
                ImageDraw.Draw(gaps if strength == 1 else seams).line(at(points), fill=255 if strength == 1 else round(255 * strength), width=4 if strength == 1 else 2, joint="curve")
        seams, self.gaps = np.asarray(seams, "f4") / 255, np.asarray(gaps, "f4") / 255
        solid = np.maximum(seams, self.gaps) > .2
        self.away = nd.distance_transform_edt(~solid).astype("f4") * CELL
        plates, count = nd.label(~nd.binary_dilation(solid))
        tone = np.random.default_rng(seed).normal(size=count + 1).clip(-1.5, 1.5).astype("f4")
        size = np.bincount(plates.ravel(), minlength=count + 1) * CELL ** 2
        tone *= np.where(size > 4, .25, np.where(size < .2, 1.25, .8))
        near = nd.distance_transform_edt(plates == 0, return_distances=False, return_indices=True)
        self.tone = tone[plates[tuple(near)]]
        self.seams = nd.gaussian_filter(seams, .6) * 1.35
        # a row of flush screws inside each hatch, and along both sides of a large joint
        self.screws = np.zeros_like(seams)
        draw = Image.new("L", SIZE, 0)
        pen = ImageDraw.Draw(draw)
        for strength, lines in groups:
            if strength > .55: continue
            for points in lines:
                p = np.array(points)
                middle = (p.max(0) + p.min(0)) / 2
                half = np.maximum((p.max(0) - p.min(0)) / 2, .03)
                p = middle + (p - middle) * (1 - .022 / half)
                far = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
                for d in np.arange(.03, far[-1], far[-1] / max(4, round(far[-1] / .085))):
                    x, y = at([[np.interp(d, far, p[:, k]) for k in (0, 1)]])[0]
                    pen.ellipse((x - 1.1, y - 1.1, x + 1.1, y + 1.1), fill=255)
        self.screws = np.asarray(draw, "f4") / 255


class Skin:
    """Every painted point of the sheet, with its place on the aircraft."""

    def __init__(self, work):
        self.work = work
        m = np.load(work + "/map.npz")
        far, near = nd.distance_transform_edt(m["part"] == 0, return_indices=True)
        self.use = far < 10
        self.at = np.nonzero(self.use)
        near = near[0][self.use], near[1][self.use]
        part = np.abs(m["part"][near])
        named = lambda pattern: np.array([bool(re.search(pattern, n)) for n in m["names"]])[part]
        self.x, self.y, self.z = x, y, z = m["pos"][near].T
        self.nx, self.ny, self.nz = m["nor"][near].astype("f4").T
        out, side = np.abs(x), np.where(x < 0, -1, 1)
        hidden = named("Tank|Pylon|Centreline|airbrake|canopy")
        self.fin = named("vstab|rudder") & (y > .9)
        wing = (named("wing|flap|aileron") & (out > 1.12) | named("canard")) & ~hidden
        hull = ~self.fin & ~wing & ~hidden
        outward = self.nx * side
        # inner faces, such as ducts and wells, look towards the middle and stay as they are
        self.skin = ~hidden & (np.abs(self.nz) < .93) & ~(hull & (outward < -.25) & (out > .25))
        where = dict(wing_above=wing & (self.ny > .12), wing_below=wing & (self.ny < -.12), fin=self.fin & (np.abs(self.nx) > .3))
        sides = hull & (np.abs(self.nx) > .62)
        where.update(hull_side=sides, hull_above=hull & ~sides & (self.ny > 0), hull_below=hull & ~sides & (self.ny <= 0))
        self.where = {k: v & self.skin for k, v in where.items()}
        self.seams, self.gaps, self.tone, self.screws = (np.zeros(len(x), "f4") for _ in range(4))
        self.away = np.full(len(x), 1., "f4")
        for seed, (name, groups) in enumerate(panels.GROUPS.items()):
            i = np.nonzero(self.where[name])[0]
            flat = Flat(groups, seed + 3)
            spot = [((y if name in ("hull_side", "fin") else out)[i] - LOW[1]) / CELL, (z[i] - LOW[0]) / CELL]
            for what in ("seams", "gaps", "tone", "screws", "away"): getattr(self, what)[i] = nd.map_coordinates(getattr(flat, what), spot, order=1, mode="nearest")
        self.streaks = noise(x / .05, y / .05, z / 1.1, 1)
        self.wear = .6 * noise(x / .32, y / .32, z / 1.9, 2) + .4 * noise(x / .12, y / .12, z / .5, 3)
        self.grain = noise(x / .045, y / .045, z / .06, 4)
        self.tape = (1 - step(.020, .026, self.away)) * self.skin
        self.dark = (step(.05, .6, self.streaks) * (1 - step(.03, .5, self.away)) + .5 * (1 - step(0, .05, self.away))) * self.skin
        self.radome = step(6.2, 6.204, z) * hull
        # dull grey where people walk: the wing roots
        self.walk = where["wing_above"] * step(1.5, 1.505, out) * (1 - step(2.08, 2.085, out)) * step(-3.0, -2.995, z) * (1 - step(-.72 - .0, -.715, z))
        # soot and heat around the engines
        self.heat = hull * step(-5.1, -6.2, z)
        self.belly = where["hull_below"] * 1.
        self.text = self.small_print(where, x, y, z, side, out)

    def small_print(self, where, x, y, z, side, out):
        """Notes for the ground crew, 2 to 3 cm high, as far as they are visible at all. Returns how strongly each point is printed."""
        ink = np.zeros(len(x), "f4")
        font = ImageFont.truetype("DejaVuSans-Bold.ttf", 90)
        def put(words, mask, across, up, height):
            box = font.getbbox(words)
            im = Image.new("L", (box[2] + 20, 130), 0)
            ImageDraw.Draw(im).text((10, 10), words, fill=255, font=font)
            a, scale = np.asarray(im, "f4") / 255, 70 / height
            u, v = across * scale + im.width / 2, 65 - up * scale
            i = np.nonzero(mask & (u > 1) & (u < im.width - 1) & (v > 1) & (v < 128))[0]
            a = nd.gaussian_filter(a, scale * .0016)
            ink[i] = np.maximum(ink[i], nd.map_coordinates(a, [v[i], u[i]], order=1))
        for words, a, b, height in (("NO STEP", -3.45, 2.3, .032), ("NO STEP", -3.25, 3.3, .032), ("NO STEP", -.1, 2.35, .03)): put(words, where["wing_above"], (out - b) * side, z - a + (out - b) * (-.19 if a < -2 else 1.0), height)
        for words, a, b, height in (("GROUND HERE", 3.1, -.36, .022), ("FUEL VENT", -2.4, -.16, .022), ("HYD SERVICE", .62, -.24, .022), ("EXT PWR 115V", 5.3, -.38, .022), ("OXYGEN", 4.86, -.01, .022), ("ENGINE ACCESS", -4.9, -.19, .025), ("JACK POINT", -1.1, -.37, .022)):
            put(words, where["hull_side"], (z - a) * side, y - b, height)
        return ink

    def image(self, values, fill=0.):
        out = np.full((S, S) + values.shape[1:], fill, "f4")
        out[self.at] = values
        return out

    def old(self, name, mode="RGB"):
        return np.asarray(Image.open(f"{self.work}/{name}.png").convert(mode), "f4") / 255


def save(skin, name, image):
    Image.fromarray((image * 255).round().clip(0, 255).astype("u1")).save(f"{skin.work}/new_{name}.png", compress_level=1)
    print(name, flush=True)


def relief(skin):
    """The slopes of our seams. The mod's own are left out."""
    height = -.0042 * skin.seams - .007 * skin.gaps + .0007 * skin.tape - .0010 * skin.screws + .0006 * skin.tone + .0002 * skin.wear
    down, right = np.gradient(nd.gaussian_filter(skin.image(height * skin.skin), .6), .00517)
    inside = nd.binary_erosion(skin.use, iterations=2)
    x, y = -right * inside, down * inside
    z = 1 / np.sqrt(1 + x * x + y * y)
    save(skin, "relief", np.stack([x * z, y * z, z], 2) * .5 + .5)


def gloss(skin):
    """Metal in the first three channels, smoothness in the last."""
    old = np.asarray(Image.open(skin.work + "/varun_skin_metal.png").convert("RGBA").resize((S, S), Image.BICUBIC), "f4") / 255
    shine = .40 + .035 * skin.tone + .018 * skin.wear + .02 * skin.grain + .05 * skin.tape - .14 * skin.seams - .07 * skin.dark - .12 * skin.walk + .05 * skin.radome - .10 * skin.heat
    metal, was = old[..., 0][skin.at], old[..., 3][skin.at]
    ours = skin.skin & (metal < .12)
    whole = old.copy()
    whole[..., 3][skin.at] = np.where(ours, shine.clip(.16, .56), was)
    save(skin, "gloss", whole)


def livery(skin, name):
    old = skin.old("varun_livery_" + name)
    # the mod's seams are about 8 cm wide and soft: there, paint from both sides closes over them
    drawn = skin.old("varun_skin", "L")
    lines = nd.binary_dilation(drawn < np.median(drawn) - .03, iterations=11)
    lines &= skin.use
    small = old[::2, ::2]
    plain = np.stack([np.asarray(Image.fromarray(nd.median_filter(small[..., i], 23)).resize((S, S), Image.BILINEAR)) for i in range(3)], 2)
    badge = nd.binary_dilation(nd.binary_opening(np.abs(old - plain).max(2) > .13, iterations=1), iterations=4)
    soft = nd.gaussian_filter((lines & ~badge).astype("f4"), 1.5)[..., None]
    clean = old + (plain - old) * soft
    paint = clean[skin.at]
    dirt = np.array(LIVERIES[name], "f4")
    bright = paint.mean(1)
    # hot metal, black edges and dark openings of the mod's stay
    ours = (skin.skin * step(.07, .11, bright) if name != "pala" else skin.skin * 1.)[:, None]
    light = 1 + .032 * skin.tone + .016 * skin.wear + .018 * skin.grain + .065 * skin.tape - .05 * skin.radome - .10 * skin.walk - .05 * skin.belly * step(-.5, 1.2, skin.streaks)
    colour = paint * light[:, None]
    mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[:, None]
    colour = mix(colour, dirt, .06 * skin.dark + .30 * skin.heat * (.6 + .4 * np.clip(skin.streaks, -1, 1)))
    colour = mix(colour, dirt * .8, .78 * skin.seams + .9 * skin.gaps + .30 * skin.screws)
    pale = 1. if bright[skin.skin].mean() < .3 else 0.
    colour = mix(colour, np.array([.62, .62, .6], "f4") * pale + dirt * (1 - pale), .62 * skin.text)
    whole = old.copy()
    whole[skin.at] = np.clip(paint + (colour - paint) * ours, 0, 1)
    save(skin, name, whole)


if __name__ == "__main__":
    skin = Skin(sys.argv[1])
    for what in sys.argv[2:] or ["relief", "gloss", *LIVERIES]: {"relief": relief, "gloss": gloss}.get(what, lambda s: livery(s, what))(skin)
