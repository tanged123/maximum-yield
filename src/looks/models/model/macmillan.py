"""Makes macmillan.looks: new paint for the Starfire missile and a round ADMM for the Macmillan superplanes.

    python3 -I macmillan.py <resources of X02S.StrikeWyvern.dll> <resources of CFA44.Nosferatu.dll> <output folder>

Both folders hold what ilspycmd -p takes out of the DLLs. The Starfire keeps the mod's shape and the shade of its picture; its paint
is ours, laid over it in metres. The ADMM is wholly our own and takes only its length and width from the mod. Takes about a minute.
Needs the same as fulcrum.py, and texture2ddecoder.
"""
import gzip
import struct
import sys
from dataclasses import replace
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np
import texture2ddecoder
from PIL import Image
from scipy import ndimage

import looks
import own
from arms import *  # noqa: F403 - the names of one small painting language
from bundle import Part
from forge import GROOVE, LINE, TAPE, fine, teeth

LIGHT, NOSE, EDGE, DUSK = (.50, .515, .53), (.30, .31, .325), (.27, .28, .295), (.055, .06, .07)
OCHRE = (.56, .46, .20)


# ---- reading the mods' resources ----

def bank(folder):
    """The mod's packed pictures, by the number that a 40 byte note gives in place of each picture."""
    data = (folder / "MAE.BC7").read_bytes()
    count, at = struct.unpack_from("<H", data, 4)[0], 6
    at += 1 + data[at]
    places = {}
    for _ in range(count):
        # A picture can be there twice, small and large; the large one wins.
        if data[at + 32] or data[at:at + 32] not in places: places[data[at:at + 32]] = struct.unpack_from("<2i", data, at + 33)
        at += 77
    return lambda note: data[places[note[8:]][0]:][:places[note[8:]][1]]


def picture(folder, name):
    """0 to 1, bottom row first."""
    packed = bank(folder)((folder / name).read_bytes())
    data = gzip.decompress(packed) if packed[:2] == b"\x1f\x8b" else packed
    width, height = struct.unpack("<2i", data[4:12])
    size = sum(((max(1, width >> i) + 3) // 4) * ((max(1, height >> i) + 3) // 4) * 16 for i in range(max(width, height).bit_length()))
    pixels = np.frombuffer(texture2ddecoder.decode_bc7(data[len(data) - size:], width, height), "u1").reshape(height, width, 4)
    return pixels[..., [2, 1, 0, 3]].astype("f4") / 255


class Reader:
    def __init__(self, data): self.data, self.at = data, 0

    def array(self, kind, *shape):
        count = int(np.prod(shape))
        self.at += 4 * count
        return np.frombuffer(self.data, kind, count, self.at - 4 * count).reshape(shape).copy()

    def number(self): return int(self.array("<i4", 1)[0])

    def text(self):
        size = self.number()
        self.at += size
        return self.data[self.at - size:self.at].decode()


def group(r):
    """The meshes of one of the model's groups."""
    for _ in range(r.number()): r.text(), r.number(), r.array("<f4", 10)
    parts = []
    for _ in range(r.number()):
        name, _, _, points = r.text(), r.text(), r.number(), r.number()
        v, n, uv = r.array("<f4", points, 3), r.array("<f4", points, 3), r.array("<f4", points, 2)
        t = r.array("<i4", r.number()).reshape(-1, 3)
        parts.append(Part("", "", np.eye(4), name, tuple(np.ptp(v, axis=0)), v, n, uv, [t]))
        for _ in range(r.number()):
            r.text(), r.array("<f4", points, 3)
            r.at += 1
            if r.data[r.at - 1]: r.array("<f4", points, 3)
    for _ in range(r.number()):
        r.text()
        for _ in range(r.number()):
            r.number()
            wide = 4 if r.number() == 1 else 3
            r.array("<f4", r.number(), wide)
    return parts


# ---- Starfire ----

class Atlas:
    """The mod's own sheet, with the place on the missile and the outward direction of every pixel."""

    def __init__(self, part, size):
        self.size = size
        self.P, self.N, self.px = np.zeros((size, size, 3), "f4"), np.zeros((size, size, 3), "f4"), np.full((size, size), 1e-3, "f4")
        self.on = np.zeros((size, size), bool)
        uv, v, n = part.paint * size - .5, part.points, part.normals
        for t in part.submeshes[0]:
            a, b, c = uv[t]
            across = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            if abs(across) < 1e-6: continue
            low, high = np.floor(uv[t].min(0)).astype(int).clip(0), (np.ceil(uv[t].max(0)).astype(int) + 1).clip(0, size)
            y, x = np.mgrid[low[1]:high[1], low[0]:high[0]]
            q = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / across
            r = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / across
            inside = (q >= -.01) & (r >= -.01) & (q + r <= 1.01)
            weights = np.stack([1 - q - r, q, r], -1)[inside]
            face = np.cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]])
            place = y[inside], x[inside]
            self.P[place], self.N[place], self.on[place] = weights @ v[t], weights @ n[t], True
            self.px[place] = np.sqrt(np.linalg.norm(face) / abs(across))
        # Smaller sizes of the picture mix in what lies beside the pieces, so the paint runs on there.
        near = ndimage.distance_transform_edt(~self.on, return_distances=False, return_indices=True)
        self.P, self.N, self.px = self.P[tuple(near)], self.N[tuple(near)], self.px[tuple(near)]


class Skin:
    """Paints an Atlas in the words of forge.Canvas, at the same level of detail."""

    def __init__(self, atlas, base, shade):
        self.a = atlas
        self.x, self.y, self.z = np.moveaxis(atlas.P, -1, 0)
        self.c = np.ones((atlas.size, atlas.size, 3), "f4") * base * shade[..., None]
        self.shade, self.ht = shade, np.zeros(shade.shape, "f4")
        self.sm, self.me, self.dirt = np.full(shade.shape, .46, "f4"), np.zeros(shade.shape, "f4"), np.zeros(shade.shape, "f4")

    def aa(self, d): return np.clip(.5 - d / self.a.px, 0, 1)

    def put(self, m, col, k=1., sm=None):
        self.c += (np.array(col, "f4") * self.shade[..., None] - self.c) * (m * k)[..., None]
        if sm is not None: self.sm += (sm - self.sm) * m * k

    def joint(self, d, only, tape=.018):
        if tape:
            strip = self.aa(d - tape) * only
            self.c *= (1 + TAPE * strip)[..., None]
            self.sm -= .05 * strip
            self.c *= (1 - .35 * LINE * self.aa(np.abs(d - tape) - .5 * self.a.px) * only)[..., None]
        groove = self.aa(d - np.maximum(.003, self.a.px * .8) / 2) * only
        self.c *= (1 - LINE * groove)[..., None]
        self.ht -= GROOVE / 1000 * groove

    def seam(self, z, only, tooth=0., amp=.03):
        """tooth: the width of one tooth, in metres"""
        if tooth: z = z + amp * (teeth(np.abs(self.x) / tooth, 1) - .5)
        self.joint(np.abs(self.z - z), only)
        self.dirt += np.exp(-np.clip(z - self.z, 0, 9) / .12) * (self.z < z) * .5 * only

    def section(self, z0, z1, k, only):
        m = self.aa(np.maximum(self.z - z1, z0 - self.z)) * only
        self.c *= (1 + k * m)[..., None]
        self.sm += .6 * k * m

    def at(self, z, across, face, only):
        """dz and du from a place on the top, bottom or one of the sides, and where that face is."""
        n = self.a.N
        turned = dict(top=n[..., 1] > .5, bottom=n[..., 1] < -.5, side=np.abs(n[..., 0]) > .55)[face]
        return self.z - z, (self.y if face == "side" else self.x) - across, turned * only

    def hatch(self, z, across, face, w, h, only, n=1, amp=.028, tone=.05):
        dz, du, m = self.at(z, across, face, only)
        d = np.maximum((np.abs(dz) - w / 2 + amp * teeth(du / h + .5, n)) * .8, np.abs(du) - h / 2)
        self.c *= (1 + tone * self.aa(d) * m)[..., None]
        self.joint(np.abs(d), m, .010)
        self.dirt += np.exp(-np.abs(d) / .015) * .3 * m

    def window(self, z, across, face, w, h, only):
        dz, du, m = self.at(z, across, face, only)
        d = Canvas.rbox(dz, du, w, h, .4 * h)
        self.joint(np.abs(d - .012), m, 0)
        self.put(self.aa(d) * m, DUSK, .92, .74)

    def slot(self, z, across, face, only, w=.13, h=.02):
        dz, du, m = self.at(z, across, face, only)
        self.put(self.aa(np.maximum((np.abs(dz) + np.abs(du) - w / 2) * .7, np.abs(du) - h / 2)) * m, DUSK, .95, .66)

    def label(self, z, across, face, only):
        dz, du, m = self.at(z, across, face, only)
        self.put(self.aa(np.maximum(np.abs(dz) - .019, np.abs(du) - .011)) * m, (.68, .69, .70), .7)
        rows = (np.abs((du / .0066) % 1 - .5) < .22) & (np.abs(du) < .009) & (np.abs(dz) < .015)
        self.put(rows * m, (.2, .2, .21), .7)

    def finish(self):
        a, seed = self.a, np.random.default_rng(5)

        def cloud(across, along):
            """Soft noise in space, so it runs on from one piece of the sheet to the next."""
            box = ndimage.zoom(seed.random((14, 14, 60)).astype("f4") * 2 - 1, 2, order=1)
            place = [self.x / across + 14, self.y / across + 14, self.z / along + 60]
            return ndimage.map_coordinates(box, place, order=1, mode="wrap")

        soft, streak = cloud(.05, .12), cloud(.006, .30)
        self.c *= (1 + .035 * soft + .022 * streak + .008 * seed.standard_normal(soft.shape).astype("f4"))[..., None]
        self.sm += .03 * soft + .02 * streak
        self.c *= (1 - np.clip(self.dirt, 0, 1) * (.6 + .4 * np.clip(.5 + streak, 0, 1)) * .16)[..., None]
        rows, columns = np.gradient(self.ht)
        relief = np.dstack([-columns / a.px, -rows / a.px, np.ones(self.ht.shape)])
        return self.c.clip(0, 1), relief / np.linalg.norm(relief, axis=2, keepdims=True)


def starfire(folder):
    size = 2048
    r = Reader(gzip.decompress((folder / "StrigonPack.Runtime.X02S.X02S.airframe.gz").read_bytes()))
    r.at = 4
    groups = {}
    for _ in range(r.number()):
        name = r.text()
        groups[name] = group(r)
    parts = {p.name: p for p in groups["X02S_Starfire"]}
    flying = parts["Starfire_Flying"]
    a = Atlas(flying, size)
    larger = lambda f: np.asarray(Image.fromarray((f * 255).astype("u1")).resize((size, size), Image.BICUBIC), "f4") / 255
    old = picture(folder, "StrigonPack.Runtime.X02S.starfire.png")[..., :3]
    metal = picture(folder, "StrigonPack.Runtime.X02S.starfire-metallic.png")
    # The median takes the mod's lines and bolts away and leaves the shade.
    grey = old.mean(2)
    shade = larger((ndimage.median_filter(grey, 21) / np.median(grey)).clip(0, 1))
    s = Skin(a, LIGHT, shade)
    x, y, z = np.abs(s.x), s.y, s.z

    engine = z < -2.553
    fins = ((x > .205) & (y < 0) | (y > .147) | (x > .165) & (y > .02) & (z < -2)) & ~engine
    body = (~engine & ~fins) * 1.
    front = body * (z > .80)
    # half the width of the front body at every z: its outline is the sharp edge that is dark on such missiles
    bins = np.linspace(.79, 2.79, 60)
    wide = np.array([x[(front > 0) & a.on & (np.abs(z - q) < .03)].max(initial=0) for q in bins])
    edge = np.interp(z, bins, wide) - x

    s.section(1.55, 2.33, .035, body)
    s.section(-.44, .80, -.045, body)
    s.section(-1.62, -.44, .03, body)
    s.section(-2.6, -1.62, -.06, body)
    s.put(s.aa(2.33 + .03 * (teeth(x / .07, 1) - .5) - z) * body, NOSE, .95, .52)
    s.seam(2.33, body, .07)
    s.seam(1.55, body)
    s.seam(.80, body, .09)
    s.seam(-.44, body)
    s.seam(-1.62, body, .08)
    s.put(s.aa(edge - .012) * front * (z < 2.33), EDGE, .75, .4)
    s.put(s.aa(np.abs(z - 1.02) - .009) * body, OCHRE, .8)
    for place in ((1.92, 0, "top", .26, .10), (1.25, 0, "top", .34, .13), (.30, 0, "top", .46, .14, 2), (-1.02, 0, "top", .44, .11), (-1.98, 0, "top", .30, .10),
                  (1.86, 0, "bottom", .30, .12), (1.24, 0, "bottom", .26, .12), (-.95, 0, "bottom", .52, .14, 2), (-1.95, 0, "bottom", .34, .12),
                  (-.78, -.10, "side", .22, .07), (-1.95, -.10, "side", .26, .07)):
        s.hatch(*place[:5], body, *place[5:])
    s.window(2.14, 0, "bottom", .13, .055, body)
    s.window(1.72, 0, "top", .05, .05, body)
    for face, spots in dict(top=(.62, -.62, -2.32), bottom=(.62, -1.45)).items():
        for q in spots: s.slot(q, 0, face, body)
    for q, u, face in ((1.42, .085, "top"), (1.42, -.085, "top"), (-.60, .06, "bottom"), (-1.30, -.10, "side")): s.label(q, u, face, body)

    for some, foot in ((fins & (y < 0), .20), (fins & (y > 0), .15)):
        out = np.hypot(x, y)
        spans = np.linspace(out[some & a.on].min(), out[some & a.on].max(), 40)
        first = np.array([z[some & a.on & (np.abs(out - q) < .008)].max(initial=-9) for q in spans])
        last = np.array([z[some & a.on & (np.abs(out - q) < .008)].min(initial=9) for q in spans])
        d = np.minimum((np.interp(out, spans, first) - z) - .030, (z - np.interp(out, spans, last)) - .014)
        s.put(s.aa(d) * some, EDGE, .85, .38)
        s.joint(np.abs(d), some * 1., 0)
    colour, relief = s.finish()
    keep = np.clip(engine * 1. + (z < -2.553), 0, 1)[..., None]         # the nozzle stays the mod's
    colour = colour * (1 - keep) + larger(old) * keep
    shine, bare = np.where(engine, larger(metal[..., 3]), s.sm), np.where(engine, larger(metal[..., 0]), 0)
    half = lambda m: m.reshape(size // 2, 2, size // 2, 2, -1).mean((1, 3))
    pictures = [looks.colour(colour), looks.mask(half(np.dstack([bare, .5 + .5 * shade, 0 * bare, shine]))), looks.relief(relief / 2 + .5)]
    entries = [(p, np.hstack([p.points, p.normals, p.paint]), p.submeshes) for p in (flying, parts["Starfire_Stowed"])]
    print("Starfire:", round(1 / float(np.median(a.px[a.on]))), "pixels a metre")
    return pictures, entries


# ---- ADMM ----

def admm(folder):
    data = (folder / "Cfa44.Assets.admm-body.bin").read_bytes()
    points, corners = struct.unpack_from("<2H", data)
    old = np.frombuffer(data, "<f4", points * 8, 4).reshape(-1, 8)
    was = Part("", "", np.eye(4), "Yukikaze Micro Missile", tuple(np.ptp(old[:, :3], axis=0)), old[:, :3], old[:, 3:6], old[:, 6:],
               [np.frombuffer(data, "<u2", corners, 4 + points * 32).reshape(-1, 3)])
    # Worked on at twice its size: seams and labels made for missiles of four metres would be too coarse on one of a metre.
    twice = replace(was, points=was.points * 2)
    q = lambda *profile: fine(rounds([(2 * z, 2 * r) for z, r in profile], k=7), 2)
    m = Model()
    # a slim nose in a collar, then the wide body and its ring-shaped nozzle around a cone
    m.loft("missile", q((.5, .001), (.494, .012), (.446, .025), (.293, .046), (.231, .051), (.165, .060)), "nose")
    m.loft("missile", [*rounds([(.304, .104), "hard", (.374, .176), (.378, .186), (.364, .195)], k=7), "hard",
                       *q((.182, .0975), (.10, .117), (.014, .132), (-.163, .146), (-.302, .135), (-.405, .109)), "hard",
                       *rounds([(-.856, .156), (-.860, .144), (-.856, .132), "hard", (-.770, .116)], k=7)], "body")
    m.loft("missile", q((-.385, .058), (-.404, .048), (-.487, .022), (-.5, .001)), "cone")

    def paint(island, canvas):
        if island.name == "cone":
            c = canvas(base=STEEL, smooth=.55, stealth=True)
            c.me += .7
            return c.finish()
        c = canvas(base=(.57, .58, .59), smooth=.5, stealth=True)
        if island.name == "nose":
            c.zone(.86, 1.02, NOSE, .6)
            c.seam(.86)
            turns = np.abs((c.ang / 360 * 6 + (c.Z - .46) / .20) % 1 * 2 - 1)      # the wound aerial of the mod's missile
            wound = c.aa(np.maximum(c.Z - .584, .456 - c.Z))
            c.put(wound, (.20, .21, .225), 1, .4)
            c.put(wound * np.clip((turns - .55) * 12, 0, 1), (.36, .37, .385), 1, .5, .3, ht=.5)
            for z in (.584, .456): c.seam(z)
            for a in (90, 210, 330): c.slot(.72, a, .09, .018)
            return c.finish()
        radius = np.hypot(c.P[..., 0], c.P[..., 1])
        c.zone(.352, .40, (.40, .41, .425), .45)
        c.section(.10, .352, -.04)
        c.section(-.62, -.40, .03)
        c.seam(.21)
        c.seam(-.10, saw=12, amp=.028)
        c.seam(-.40)
        c.zone(.122, .140, OCHRE, .5)
        c.zone(-.82, -.62, (.40, .41, .425), .42)
        c.seam(-.62)
        for a in (30, 150, 270):
            c.hatch(-.25, a, .19, .10, 1, .022, .04)
            c.window(.275, a + 60, .055, .022)
            c.slot(-.51, a + 60, .09, .018)
        for a in (0, 180): c.mark(.03, a + 8, "label")
        for a in range(0, 360, 30): c.joint(np.where((c.Z < -.64) & (c.Z > -.80), np.abs((c.ang - a + 180) % 360 - 180) * np.pi / 180 * .24, 9))
        c.put(c.aa(c.Z + .815), (.21, .205, .20), 1, .42, .7)
        c.put(c.aa(c.Z + .815) * c.aa(radius - .136), VOID, 1, .25, 0)
        return c.finish()

    pictures, entries = own.make("ADMM", m, paint, {"missile": twice}, 1024, 512, margin=.03, shadow=.5)
    corners = entries[0][1]
    corners[:, :3] /= 2
    return pictures, [(was, corners, entries[0][2])]


if __name__ == "__main__":
    wyvern, nosferatu, target = map(Path, sys.argv[1:])
    book = own.Book()
    book.add(*starfire(wyvern))
    book.add(*admm(nosferatu))
    target.mkdir(parents=True, exist_ok=True)
    book.write(target / "macmillan.looks", "Superplanes")
