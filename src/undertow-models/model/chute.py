"""The parachute of the air-dropped torpedoes, and the sonobuoy with its small drogue: small.bin.

    python chute.py <output file>
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from noise import blur, cloud, relief, rgb, step
from pack import COLOUR, MASK, RELIEF, mesh, texture, write

# Undertow moves and scales the parachute itself, so its measures stay: the rim lies 4.6 m behind the tail with a radius of 1.3 m.
RADIUS, RISER, JOINT = 1.30, 4.6, 1.15
CLOTH = .75                                  # the cloth takes the left three quarters of the sheet, cords and metal the rest


class Shape:
    def __init__(self):
        self.p, self.n, self.u, self.t, self.count = [], [], [], [], 0

    def grid(self, points, places, turn=False, normals=None):
        """A sheet of points (rows, columns, 3). Its front looks along columns x rows, or against it with turn."""
        r, c = points.shape[:2]
        if normals is None:
            normals = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
            normals /= np.maximum(np.linalg.norm(normals, axis=2, keepdims=True), 1e-9)
            normals = -normals if turn else normals
        i = np.arange(r * c).reshape(r, c) + self.count
        a, b, d, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel()
        t = np.concatenate([np.stack([a, b, d], 1), np.stack([b, e, d], 1)])
        self.t.append(t[:, ::-1] if turn else t)
        self.p.append(points.reshape(-1, 3)), self.n.append(normals.reshape(-1, 3)), self.u.append(places.reshape(-1, 2))
        self.count += r * c

    def lathe(self, profile, sides, place, frame=None, sharp=True, lobes=0, depth=0):
        """Turns (radius, height) about y. place: the sheet's rectangle (u0, v0, u1, v1). frame: 3 x 4, where to put it."""
        profile = np.array(profile, float)
        length = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(profile, axis=0), axis=1))])
        a = np.linspace(0, 2 * math.pi, sides + 1)
        wave = 1 - depth * np.abs(np.cos(a * lobes / 2)) ** 6 if lobes else np.ones_like(a)
        pieces = [(i, i + 2) for i in range(len(profile) - 1)] if sharp else [(0, len(profile))]
        for lo, hi in pieces:
            q, v = profile[lo:hi], length[lo:hi] / length[-1]
            pts = np.stack([q[:, :1] * np.sin(a) * wave, np.repeat(q[:, 1:], len(a), 1), q[:, :1] * np.cos(a) * wave], 2)
            uv = np.stack([np.repeat((place[2] + (place[0] - place[2]) * a / a[-1])[None], len(q), 0),
                           np.repeat((place[1] + (place[3] - place[1]) * v)[:, None], len(a), 1)], 2)
            if frame is not None:
                pts = pts @ frame[:, :3].T + frame[:, 3]
            self.grid(pts, uv, turn=False)

    def rod(self, a, b, r0, r1, place, sides=6):
        a, b = np.array(a, float), np.array(b, float)
        y = (b - a) / np.linalg.norm(b - a)
        x = np.cross(y, [0, 0, 1] if abs(y[2]) < .9 else [1, 0, 0])
        x /= np.linalg.norm(x)
        z = np.cross(x, y)
        self.lathe([(r0, 0), (r1, np.linalg.norm(b - a))], sides, place, np.stack([x, y, z, a], 1))

    def pack(self, name):
        p, n, u, t = np.concatenate(self.p), np.concatenate(self.n), np.concatenate(self.u), np.concatenate(self.t)
        # The front of every triangle must be the side its normals look to.
        c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        wrong = (c * n[t].sum(1)).sum(1) < 0
        t[wrong] = t[wrong][:, ::-1]
        return mesh(name, p, n, u, [t]), len(t), (p, n, u, t)


def canopy(shape, gores, radius, height, slices, rings, rim_folds):
    """A filled canopy, crown towards +z, with its rim on z = 0. Each gore bulges between the two cords that hold it."""
    k, t = np.linspace(0, 1, slices + 1), np.linspace(.055, 1, rings + 1)
    bulge = np.sin(math.pi * k)
    for g in range(gores):
        phi = (g + k) / gores * 2 * math.pi
        angle = t[:, None] * math.pi * .56           # past the widest place, so the rim is drawn in
        r = radius * np.sin(angle) / math.sin(math.pi * .56)
        z = height * (np.cos(angle) - math.cos(math.pi * .56)) / (1 - math.cos(math.pi * .56))
        out = .085 * bulge ** .8 * step(t, .02, .6)[:, None]
        phase = g * 2.4
        folds = rim_folds * np.sin(2 * math.pi * (k * 3 + phase)) * bulge * step(t, .55, 1)[:, None]
        folds = folds + rim_folds * .6 * np.sin(2 * math.pi * (k * 2 + t[:, None] * 1.3 + phase)) * bulge
        r = r * (1 + out + folds)
        z = z + height * .13 * bulge * step(t, .8, 1)[:, None]            # the hem arches up between the cords
        pts = np.stack([np.cos(phi) * r, np.sin(phi) * r, np.broadcast_to(z, r.shape)], 2)
        uv = np.stack([np.broadcast_to((g + k) / gores * CLOTH, r.shape), np.broadcast_to(1 - t[:, None], r.shape)], 2)
        before = len(shape.n)
        shape.grid(pts, uv)
        n = shape.n[before].reshape(pts.shape)
        if (n * (pts - [0, 0, -height])).sum() < 0:
            n = -n
        shape.n[before] = n.reshape(-1, 3)
        # Seen from below, light still comes through the cloth: the inside is lit half from its own side, half from outside.
        inner = -n * .62 + np.array([0, 0, .55])
        shape.grid(pts * .9985, uv, normals=inner / np.linalg.norm(inner, axis=2, keepdims=True))


def seam_rim(gores, radius):
    return [np.array([math.cos(2 * math.pi * g / gores) * radius, math.sin(2 * math.pi * g / gores) * radius, 0]) for g in range(gores)]


CORD, STRAP, STEEL = (.77, .02, .80, .98), (.82, .02, .88, .98), (.90, .02, .98, .98)


def torpedo_chute():
    top, lines = Shape(), Shape()
    canopy(top, 12, RADIUS, RADIUS * .92, 9, 16, .012)
    p = np.concatenate(top.p)
    top.p = [q + [0, 0, RISER] for q in top.p]
    joint = np.array([0, 0, JOINT])
    for q in seam_rim(12, RADIUS):
        lines.rod(joint, q + [0, 0, RISER], .009, .009, CORD, 5)
    for side in (-1, 1):                                                   # a riser of two straps, a swivel, and the shackle on the tail
        lines.rod([side * .03, 0, .10], [side * .018, 0, JOINT - .10], .017, .017, STRAP, 6)
    axis = np.array([[1, 0, 0, 0], [0, 0, 1, 0], [0, 1, 0, 0]], float)
    lines.lathe([(0, -.13), (.032, -.13), (.044, -.10), (.044, -.03), (.03, -.01), (.03, .02), (.05, .04), (.05, .07), (.02, .09), (0, .09)], 14, STEEL, axis + [[0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, JOINT]])
    lines.lathe([(0, 0), (.05, 0), (.05, .06), (.036, .11), (0, .11)], 14, STEEL, axis)
    return top, lines


def drogue():
    """Rim 1.17 m over the buoy's cap, radius 0.46 m, y up."""
    s = Shape()
    canopy(s, 8, .47, .36, 7, 9, .012)
    turn = np.array([[1, 0, 0], [0, 0, 1], [0, 1, 0]], float)
    s.p = [q @ turn.T + [0, 1.12, 0] for q in s.p]
    s.n = [q @ turn.T for q in s.n]
    s.t = [t[:, ::-1] for t in s.t]
    for q in seam_rim(8, .47):
        s.rod([0, 0, 0], q @ turn.T + [0, 1.12, 0], .0035, .0035, CORD, 4)
    return s


def cloth(gores, first, second, size=(1024, 512), seed=3):
    w, h = size
    v, u = np.mgrid[0:h, 0:w].astype(np.float32)
    u, t = u / w, v / h                                                   # t: 0 at the vent, 1 at the hem
    g = u / CLOTH * gores
    k = g % 1
    a = np.where(((g.astype(int)) % 2 == 0)[..., None], np.array(first, np.float32), np.array(second, np.float32))
    edge = np.minimum(k, 1 - k)
    height = np.zeros((h, w), np.float32)
    weave = np.random.default_rng(seed).normal(size=(h, w)).astype(np.float32)
    a *= 1 + .018 * weave[..., None]
    a *= (1 + .05 * cloud(h, w, (5, 9), seed) + .045 * cloud(h, w, (2, 60), seed + 1))[..., None]          # soft creases run from crown to hem
    height += 2.2 * cloud(h, w, (2, 48), seed + 2, 3) * step(t, .1, .5)
    tape = step(-edge, -.045, -.035)                                          # tape over the seams that carry the cords
    a *= (1 - .16 * tape)[..., None]
    a *= (1 - .22 * step(-edge, -.16, -.03) * (1 - tape))[..., None]            # the cloth is drawn into folds beside it
    height += 1.5 * tape
    for at, wide, dark in ((.03, .035, .30), (.33, .006, .13), (.62, .006, .13), (.972, .024, .20)):         # vent band, cross seams, hem
        band = step(-np.abs(t - at), -wide, -wide * .8)
        a *= (1 - dark * band)[..., None]
        height += 1.2 * band
    stitch = (np.abs(edge - .028) < .004) & ((v % 6) < 4)
    a[stitch] *= .72
    a *= (1 - .30 * step(cloud(h, w, (3, 14), seed + 5), .35, 1.4) * step(t, .5, 1))[..., None]             # grime towards the hem
    smooth = np.full((h, w), .16, np.float32) + .05 * tape
    metal = np.zeros((h, w), np.float32)
    right = u > CLOTH
    a[right] = (52, 50, 44)
    a[(u > .765) & (u < .805)] = (150, 146, 132)                                 # cords
    ring = (u > .765) & (u < .805)
    a[ring] *= (1 + .18 * np.sin((v + u * w) * .9))[ring][:, None]
    strap = (u > .815) & (u < .885)
    a[strap] = (92, 86, 62)
    a[strap] *= (1 + .12 * np.sin(v * 1.5))[strap][:, None]
    steel = u > .895
    a[steel] = (150, 152, 155)
    a[steel] *= (1 + .10 * cloud(h, w, (40, 6), 9))[steel][:, None]
    metal[steel], smooth[steel] = .9, .55
    height[right] = 0
    mask = np.dstack([metal, np.ones_like(metal), np.zeros_like(metal), smooth]) * 255
    return rgb(a), rgb(mask), relief(blur(height, 1), 1.0)


# ---------------------------------------------------------------- the sonobuoy

LENGTH, WIDE = 1.05, .062


def buoy():
    """The parts under the names that Undertow gives them, each around the origin of the part, in metres."""
    parts = {}
    s = Shape()
    r = WIDE
    s.lathe([(0, 0), (r * .8, 0), (r * .97, .012), (r, .03), (r, .10), (r * .93, .106), (r * .93, .118), (r, .124), (r, .47), (r * 1.05, .474), (r * 1.05, .50),
             (r, .504), (r, .86), (r * .93, .866), (r * .93, .878), (r, .884), (r, 1.03), (r * .9, LENGTH), (0, LENGTH)], 28, (0, 0, 1, .48))
    parts["Canister"] = s
    s = Shape()                                                                # an inflated collar of eight cushions with a strap round it
    ring = [(.055, -.075), (.095, -.082), (.124, -.066), (.137, -.03), (.139, .012), (.128, .046), (.10, .066), (.055, .062)]
    s.lathe(ring, 64, (0, .50, 1, .74), sharp=False, lobes=8, depth=.16)
    s.lathe([(.136, -.022), (.1415, -.018), (.1415, .006), (.137, .010)], 64, (0, .965, .5, .995), lobes=8, depth=.16)
    s.p = [q + [0, .065, 0] for q in s.p]
    parts["Collar"] = s
    s = Shape()
    s.lathe([(.068, 0), (.070, .012), (.064, .034), (.046, .050), (.026, .056), (.026, .078), (.016, .084), (0, .084)], 24, (.02, .78, .48, .94))
    parts["Cap"] = s
    s = Shape()
    s.lathe([(.0085, 0), (.0085, .05), (.0055, .06), (.0035, .60), (.006, .605), (.006, .62), (0, .625)], 8, (.52, .78, .72, .94))
    parts["Aerial"] = s
    s = Shape()
    s.lathe([(0, 0), (.030, 0), (.040, .01), (.040, .05), (.033, .054), (.033, .064), (.040, .068), (.040, .108), (.033, .112), (.033, .122), (.040, .126), (.040, .16), (.022, .178), (0, .18)], 20, (.76, .78, .98, .94))
    parts["Transducer"] = s
    return parts


def buoy_sheet(size=1024):
    h = w = size
    img = Image.new("RGB", (w, h), (120, 122, 122))
    d = ImageDraw.Draw(img)
    y = lambda v: int((1 - v) * h)
    d.rectangle((0, y(.49), w, h), fill=(206, 208, 204))                              # a bare white tube with a green band, as real ones have
    d.rectangle((0, y(.075), w, h), fill=(62, 66, 68))
    d.rectangle((0, y(.205), w, y(.185)), fill=(44, 98, 70))
    d.rectangle((0, y(.415), w, y(.39)), fill=(214, 92, 26))
    font = lambda n: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", n)
    for x in (.08, .58):
        for i, (line, n, c) in enumerate((("SONOBUOY", 34, (30, 34, 36)), ("SB-36  LOT 07", 20, (30, 34, 36)), ("DO NOT OPEN IN CABIN", 15, (170, 40, 30)), ("OPEN THIS END", 15, (30, 34, 36)))):
            d.text((int(x * w), y(.375) + (0, 42, 74, 98)[i]), line, font=font(n), fill=c)
        d.rectangle((int((x + .3) * w), y(.36), int((x + .37) * w), y(.27)), outline=(30, 34, 36), width=4)
    d.rectangle((0, y(.75), w, y(.495)), fill=(222, 96, 30))
    d.rectangle((0, y(.95), int(.5 * w), y(.77)), fill=(228, 110, 38))
    d.rectangle((int(.51 * w), y(.95), int(.74 * w), y(.77)), fill=(210, 212, 208))
    d.rectangle((int(.75 * w), y(.95), w, y(.77)), fill=(38, 41, 44))
    d.rectangle((0, 0, int(.51 * w), y(.96)), fill=(48, 48, 46))
    a = np.asarray(img).astype(np.float32)
    v, u = np.mgrid[0:h, 0:w].astype(np.float32) / size
    v = 1 - v
    a *= (1 + .05 * cloud(h, w, (8, 8), 21) + .03 * cloud(h, w, (3, 90), 22))[..., None]
    height, smooth, metal = np.zeros((h, w), np.float32), np.full((h, w), .42, np.float32), np.zeros((h, w), np.float32)
    bag = (v > .49) & (v < .76)
    lobe = np.abs(((u * 8) % 1) - .0)
    lobe = np.minimum(lobe, 1 - lobe)
    a[bag] *= (1 - .35 * step(-lobe, -.10, 0))[bag][:, None]
    height += np.where(bag, 1.6 * cloud(h, w, (10, 40), 25, 3) * (.4 + step(-lobe, -.3, 0)), 0)
    smooth[bag] = .30
    tube = v < .49
    dirt = step(cloud(h, w, (5, 12), 24), .4, 1.6)
    a[tube] *= (1 - .25 * dirt)[tube][:, None]
    for at in (.075, .205, .39):
        height -= 2 * step(-np.abs(v - at), -.003, -.001)
    metal[v < .075], smooth[v < .075] = .6, .5
    rod = (u > .51) & (u < .75) & (v > .765) & (v < .955)
    metal[rod], smooth[rod] = .8, .6
    mask = np.dstack([metal, np.ones_like(metal), np.zeros_like(metal), smooth]) * 255
    return rgb(a), rgb(mask), relief(blur(height, 1), 1.0)


def build():
    top, lines = torpedo_chute()
    shapes = {"Canopy": top, "Lines": lines, "Drogue": drogue()}
    shapes.update({"Buoy " + k: v for k, v in buoy().items()})
    sheets = {"chute": cloth(12, (232, 92, 30), (232, 228, 216)), "drogue": cloth(8, (230, 96, 34), (224, 88, 30), (512, 256), 13), "buoy": buoy_sheet()}
    return shapes, sheets


if __name__ == "__main__":
    shapes, sheets = build()
    meshes = [s.pack(n) for n, s in shapes.items()]
    textures = []
    for n, (c, m, r) in sheets.items():
        half = lambda i: i.resize((i.width // 2, i.height // 2), Image.BOX)
        textures += [texture(n + " colour", c, COLOUR), texture(n + " mask", half(m), MASK), texture(n + " relief", r if n == "chute" else half(r), RELIEF)]
    print({n: m[1] for n, m in zip(shapes, meshes)}, write(sys.argv[1], [m[0] for m in meshes], textures))
