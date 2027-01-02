"""Paint for vehicles, in the manner of the game's own: camouflage, panel lines and fittings in relief, chipped edges, dust from below.

Everything is described by its place on the vehicle in metres; heights of the relief are millimetres."""

import numpy as np
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
hexed = lambda r, g, b: np.array([r, g, b], "f4") / 255

SCHEMES = {
    # The colours of the two sides' own tanks: Boscali's Type-12 is plain green, Primeva's Spearhead wears sand with dark pixels.
    "boscali": dict(base=hexed(112, 113, 98), camo=hexed(90, 92, 92), dust=hexed(82, 70, 58), chip=hexed(160, 158, 146), ink=hexed(36, 37, 36), pale=hexed(196, 198, 192)),
    "primeva": dict(base=hexed(157, 141, 119), camo=hexed(74, 72, 70), dust=hexed(122, 104, 84), chip=hexed(192, 180, 160), ink=hexed(48, 46, 44), pale=hexed(206, 200, 186), pixels={}),
    # the paint of the game's MSV trucks
    "msv": dict(base=hexed(150, 136, 124), camo=hexed(92, 86, 80), dust=hexed(108, 92, 78), chip=hexed(196, 188, 178), ink=hexed(50, 46, 44), pale=hexed(206, 200, 190)),
    # the paint of the game's HLT trucks
    "hlt": dict(base=hexed(92, 96, 84), camo=hexed(60, 62, 56), dust=hexed(74, 62, 50), chip=hexed(150, 154, 146), ink=hexed(30, 31, 28), pale=hexed(196, 198, 192), pixels=dict(cell=0.075, much=0.16)),
    # the paint of the game's Linebreakers
    "linebreaker": dict(base=hexed(160, 133, 110), camo=hexed(74, 84, 48), dust=hexed(104, 84, 68), chip=hexed(128, 92, 72), ink=hexed(48, 46, 40), pale=hexed(206, 196, 178), pixels=dict(cell=0.07, much=0.19, size=0.42)),
}


def lattice(i, j, seed):
    h = (i.astype(np.int64) * 374761393 + j.astype(np.int64) * 668265263 + seed * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF).astype("f4") / 65535


def noise2(x, y, seed):
    """soft noise, 0 to 1, one hill about every unit"""
    i, j = np.floor(x), np.floor(y)
    a, b = x - i, y - j
    a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    return (lattice(i, j, seed) * (1 - a) + lattice(i + 1, j, seed) * a) * (1 - b) + (lattice(i, j + 1, seed) * (1 - a) + lattice(i + 1, j + 1, seed) * a) * b


class Paint:
    def __init__(s, spots, ao, scheme, pieces=(), seed=1):
        s.pieces = pieces
        s.s = spots
        s.P, s.N, s.px = spots.P, spots.N, spots.px
        s.scheme = scheme
        s.k = SCHEMES[scheme]
        s.seed = seed
        n = len(s.P)
        s.c = np.empty((n, 3), "f4")
        s.c[:] = s.k["base"]
        s.ht = np.zeros(n, "f4")
        s.me = np.zeros(n, "f4")
        s.sm = np.full(n, 0.34, "f4")
        s.dirt = np.zeros(n, "f4")
        s.wear = np.zeros(n, "f4")
        s.ao = ao
        s.scale = 1.0  # how coarse the wear, the grain and the relief are; more for something as large as a ship
        # each spot seen along its main direction: right side, top, front
        a = np.abs(s.N)
        s.side = np.where(a[:, 1] > 0.62, 1, np.where(a[:, 0] >= a[:, 2], 0, 2)).astype("u1")
        p = s.P
        s.u = np.where(s.side == 0, p[:, 2] * 1.0, p[:, 0])
        s.v = np.where(s.side == 1, p[:, 2], p[:, 1])
        s.off = s.side * 37.0 + np.where(s.side == 0, np.sign(s.N[:, 0]) * 11, np.sign(s.N[:, 2]) * (s.side == 2) * 7)
        # spots by half-metre cells, so that a mark only looks at its neighbourhood
        s.low = p.min(0) - 0.01
        s.cells = (np.ceil((p.max(0) - s.low) / 0.5) + 1).astype(int)
        i = ((p - s.low) / 0.5).astype(np.int32)
        i = i[:, 0] + s.cells[0] * (i[:, 1] + s.cells[1] * i[:, 2])
        s.order = np.argsort(i, kind="stable")
        s.start = np.searchsorted(i[s.order], np.arange(np.prod(s.cells) + 1))

    def kind(s, *names):
        q = np.zeros(len(s.P), bool)
        for x in names:
            if x in s.s.kinds:
                q |= s.s.K == s.s.kinds.index(x)
        return q

    def named(s, *names):
        q = np.zeros(len(s.P), bool)
        for x in names:
            if x in s.s.names:
                q |= s.s.M == s.s.names.index(x)
        return q

    def noise(s, size, seed, stretch=1.0):
        return noise2(s.u / size / stretch + s.off, s.v / size + s.off * 0.7, s.seed * 131 + seed)

    def put(s, m, col=None, sm=None, me=None, ht=0.0, at=None):
        q = slice(None) if at is None else at
        m = np.asarray(m, "f4")
        if col is not None:
            s.c[q] += (np.asarray(col, "f4") - s.c[q]) * m[:, None]
        if sm is not None:
            s.sm[q] += (sm - s.sm[q]) * m
        if me is not None:
            s.me[q] += (me - s.me[q]) * m
        if np.any(ht):
            s.ht[q] += m * ht

    # ---- things at a place: c is the middle, n the way they face, up which way is up; dx to the reader's right ----

    def at(s, c, n, up, w, h, depth=0.12, only=None, face=0.55):
        c, n, up = (np.asarray(q, float) for q in (c, n, up))
        n = n / np.linalg.norm(n)
        r = np.cross(n, up)  # Unity's axes are left-handed: this is to the right of somebody looking at the face
        r /= np.linalg.norm(r)
        up = np.cross(r, n)
        R = np.hypot(w, h) / 2 + 0.03
        a = np.clip(((c - R - depth - s.low) / 0.5).astype(int), 0, s.cells - 1)
        b = np.clip(((c + R + depth - s.low) / 0.5).astype(int), 0, s.cells - 1)
        q = [s.order[:0]]
        for k in range(a[2], b[2] + 1):
            for j in range(a[1], b[1] + 1):
                i = s.cells[0] * (j + s.cells[1] * k)
                q.append(s.order[s.start[i + a[0]] : s.start[i + b[0] + 1]])
        q = np.concatenate(q)
        d = s.P[q] - c
        x, y, z = d @ r, d @ up, d @ n
        ok = (np.abs(x) < w / 2 + 0.03) & (np.abs(y) < h / 2 + 0.03) & (np.abs(z) < depth) & (s.N[q] @ n > face)
        if only is not None:
            ok &= only[q]
        return q[ok], x[ok], y[ok]

    def aa(s, d, q):
        return np.clip(0.5 - d / s.px[q], 0, 1)

    @staticmethod
    def rbox(x, y, w, h, r):
        r = min(r, w / 2, h / 2)
        a, b = np.abs(x) - w / 2 + r, np.abs(y) - h / 2 + r
        return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r

    def line(s, q, d, w=0.007, depth=1.6, k=0.62):
        """a groove where d is 0"""
        w = np.maximum(w, s.px[q] * 1.5)
        m = np.clip(0.5 - (np.abs(d) - w / 2) / s.px[q], 0, 1)
        s.put(m * k, s.k["ink"], at=q)
        s.ht[q] -= m * depth
        s.dirt[q] += np.exp(-np.abs(d) / 0.018) * 0.4
        s.wear[q] += np.exp(-np.abs(np.abs(d) - w) / 0.006) * 0.28

    def dots(s, q, d, r=0.009, up=1.6):
        r = np.maximum(r, s.px[q] * 1.3)
        s.ht[q] += np.clip(1 - d / r / 1.15, 0, 1) ** 0.5 * up
        s.put(np.clip(0.5 - (np.abs(d - r * 1.15) - s.px[q] * 0.4) / s.px[q], 0, 1) * 0.35, s.k["ink"], at=q)
        s.wear[q] += np.clip(1 - d / r, 0, 1) * 0.45

    def panel(s, c, n, up, w, h, r=0.02, style="cut", bolts=0.0, **k):
        q, x, y = s.at(c, n, up, w + 0.05, h + 0.05, **k)
        if not len(q):
            return
        d = s.rbox(x, y, w, h, r)
        if style == "cut":
            s.line(q, d)
        elif style == "plate":  # a plate lying on top
            s.ht[q] += np.clip(0.5 - d / 0.008, 0, 1) * 5
            s.line(q, d - 0.004, 0.004, 0.3, 0.4)
            s.wear[q] += np.exp(-np.abs(d + 0.004) / 0.006) * 0.5
        elif style == "tint":
            s.put(s.aa(d, q) * 0.8, s.k["camo"], at=q)
        elif style == "paint":
            s.put(s.aa(np.abs(d) - 0.006, q) * 0.75, s.k["ink"], at=q)
        elif style == "sunk":
            s.ht[q] -= np.clip(0.5 - d / 0.008, 0, 1) * 8
            s.put(s.aa(d, q) * 0.45, s.k["ink"], at=q)
            s.dirt[q] += (d < 0) * 0.5
        if bolts:
            e = 0.024 if style != "plate" else 0.03
            a, b = max(1, round((w - 2 * e) / bolts)), max(1, round((h - 2 * e) / bolts))
            sx, sy = (w - 2 * e) / a, (h - 2 * e) / b
            gx = np.clip(np.round((x + w / 2 - e) / sx), 0, a) * sx - w / 2 + e
            gy = np.clip(np.round((y + h / 2 - e) / sy), 0, b) * sy - h / 2 + e
            row = np.minimum(np.hypot(x - gx, np.abs(np.abs(y) - (h / 2 - e))), np.hypot(np.abs(np.abs(x) - (w / 2 - e)), y - gy))
            s.dots(q, row)

    def seam(s, c, n, up, length, bolts=0.0, along="x", **k):
        w, h = (length, 0.08) if along == "x" else (0.08, length)
        q, x, y = s.at(c, n, up, w, h, **k)
        a, b = (x, y) if along == "x" else (y, x)
        i = np.abs(a) < length / 2
        q, a, b = q[i], a[i], b[i]
        s.line(q, b)
        if bolts:
            s.dots(q, np.hypot((a / bolts % 1 - 0.5) * bolts, b - 0.03))

    def studs(s, name, n, at, r=0.012, up=2.5, axis=0):
        """a ring of bolt heads on every round piece of that name; at: how far out, 1 is the rim"""
        for i in np.unique(s.s.I[s.named(name)] // 1000):
            p = s.pieces[i]
            c = (p.v.min(0) + p.v.max(0)) / 2
            o = [k for k in range(3) if k != axis]
            R = np.ptp(p.v[:, o[0]]) / 2
            q = np.where(s.s.I // 1000 == i)[0]
            q = q[np.abs(s.N[q, axis]) > 0.6]
            a, b = s.P[q, o[0]] - c[o[0]], s.P[q, o[1]] - c[o[1]]
            t = (np.arctan2(b, a) / 2 / np.pi * n) % 1 - 0.5
            d = np.hypot(np.hypot(a, b) - at * R, t / n * 2 * np.pi * at * R)
            s.dots(q, d, r, up)

    def grille(s, c, n, up, w, h, step=0.05, along="x", ink=0.85, **k):
        """slats in a frame: dark between, light on the upper edge"""
        q, x, y = s.at(c, n, up, w + 0.06, h + 0.06, **k)
        d = s.rbox(x, y, w, h, 0.01)
        i = s.aa(d, q)
        t = ((y if along == "x" else x) / step) % 1
        slat = np.clip((0.30 - np.abs(t - 0.5)) * step / s.px[q] + 0.5, 0, 1)
        s.put(i * (1 - slat) * ink, hexed(14, 14, 14), 0.1, 0, at=q)
        s.ht[q] += i * (slat * 7 - 7)
        s.wear[q] += i * slat * np.clip(np.abs(t - 0.5) * 4 - 0.6, 0, 1) * 0.35
        s.dirt[q] += i * 0.45
        s.ht[q] += np.clip(0.5 - (np.abs(d - 0.012) - 0.012) / s.px[q], 0, 1) * 3

    def mask(s, im, c, n, up, w, h, col, k=0.9, **a):
        """any drawing (a grey picture) as a stencil"""
        q, x, y = s.at(c, n, up, w, h, **a)
        if not len(q):
            return
        lvl = max(1, int(np.median(s.px[q]) / (h / im.height) * 0.8))
        g = np.asarray(im.resize((max(2, im.width // lvl), max(2, im.height // lvl)), Image.BOX), "f4") / 255
        xi, yi = (x / w + 0.5) * g.shape[1] - 0.5, (0.5 - y / h) * g.shape[0] - 0.5
        ok = (xi >= 0) & (yi >= 0) & (xi < g.shape[1] - 1.001) & (yi < g.shape[0] - 1.001)
        q, xi, yi = q[ok], xi[ok], yi[ok]
        i, j = xi.astype(int), yi.astype(int)
        fx, fy = xi - i, yi - j
        m = (g[j, i] * (1 - fx) + g[j, i + 1] * fx) * (1 - fy) + (g[j + 1, i] * (1 - fx) + g[j + 1, i + 1] * fx) * fy
        old = 0.55 + 0.45 * np.clip(noise2(x[ok] / 0.03, y[ok] / 0.03, 5) * 1.6 + 0.2, 0, 1)
        s.put(m * k * old, col, at=q)

    def text(s, t, c, n, up, size, col="ink", k=0.88, stencil=True, **a):
        f = ImageFont.truetype(FONT, 160)
        x, g = 12, []
        for ch in t:
            w = f.getlength(ch)
            im = Image.new("L", (int(w) + 8, 200), 0)
            d = ImageDraw.Draw(im)
            d.text((4, 14), ch, 255, font=f)
            if stencil and ch in "0689OQADPR4":
                m = im.width // 2 + (6 if ch in "DPR" else 0)
                d.rectangle((m - 6, 0, m + 6, 200), 0)
            g.append((int(x), im))
            x += w + 18
        im = Image.new("L", (int(x) + 12, 200), 0)
        for q, i in g:
            im.paste(i, (q, 0), i)
        h = size * 200 / 117
        s.mask(im, c, n, up, h * im.width / 200, h, s.k[col] if isinstance(col, str) else col, k, **a)

    def sign(s, what, c, n, up, size, col="ink", k=0.85, **a):
        im = Image.new("L", (256, 256), 0)
        d = ImageDraw.Draw(im)
        if what == "cross":
            d.rectangle((14, 14, 241, 241), outline=255, width=16)
            d.line((22, 22, 233, 233), 255, 14)
            d.line((22, 233, 233, 22), 255, 14)
        elif what == "triangle":
            d.polygon([(128, 20), (244, 230), (12, 230)], 255)
            d.polygon([(128, 62), (206, 208), (50, 208)], 0)
            d.rectangle((119, 100, 137, 160), 255)
            d.rectangle((119, 174, 137, 192), 255)
        elif what == "chevron":  # the sideways V of a modern tank
            d.line((236, 30, 30, 128, 236, 226), 255, 34, joint="curve")
        elif what == "corners":
            for x in (14, 200):
                for y in (14, 200):
                    d.rectangle((x if x > 100 else 14, y if y > 100 else 14, x + 42, y + 42), 255)
            d.rectangle((34, 34, 222, 222), 0)
        elif what == "arrow":
            d.polygon([(128, 16), (216, 120), (160, 120), (160, 240), (96, 240), (96, 120), (40, 120)], 255)
        s.mask(im, c, n, up, size, size, s.k[col] if isinstance(col, str) else col, k, **a)

    def hatch(s, c, n, up, w, h, step=0.05, col="ink", v=False, **a):
        """slanting warning stripes, or a row of V shapes"""
        q, x, y = s.at(c, n, up, w, h, **a)
        i = s.aa(s.rbox(x, y, w, h, 0.004), q)
        t = ((np.abs(x) if v else x) + y * 0.9) / step % 1
        s.put(i * np.clip((0.25 - np.abs(t - 0.5)) * step * 0.74 / s.px[q] + 0.5, 0, 1) * 0.85, s.k[col] if isinstance(col, str) else col, at=q)

    # ---- the coats ----

    def camouflage(s, cell=0.085, much=0.21, where=None, size=0.62):
        u, v = np.floor(s.u / cell), np.floor(s.v / cell)
        z = noise2(u * cell / size + s.off, v * cell / size + s.off * 1.3, s.seed + 3) * 0.72 + noise2(u * cell / 0.23 + s.off, v * cell / 0.23, s.seed + 4) * 0.28
        lim = np.quantile(z[::97], 1 - much)
        m = z > lim
        if where is not None:
            m &= where
        s.put(m * 0.92, s.k["camo"])
        return m

    def armour(s, where):
        """the feel of painted steel: patches, brush, grain"""
        k = s.scale
        w = where.astype("f4")
        n = 0.5 * s.noise(0.45 * k, 11) + 0.3 * s.noise(0.12 * k, 12) + 0.2 * s.noise(0.035 * k, 13) - 0.5
        g = s.noise(0.011 * k, 14) - 0.5
        run = s.noise(0.03 * k, 15, 9.0) - 0.5
        s.c *= (1 + w * (0.20 * n + 0.06 * g + 0.05 * run))[:, None]
        s.sm += w * (0.10 * n + 0.03 * g)
        s.ht += w * g * 0.16

    def grip(s, where):
        """sanded paint where the crew walks"""
        k = s.scale
        w = where * (s.N[:, 1] > 0.93)
        g = s.noise(0.0145 * k, 21)
        s.ht += w * g * 0.5
        s.c *= (1 - w * (0.05 + 0.09 * (g > 0.62)))[:, None]
        s.sm -= w * 0.10

    def finish(s, low=0.45, high=1.5, dust=1.0, chips=1.0):
        paint, k = s.painted, s.scale
        # soft edges: every sharp outer edge is rounded over a centimetre, and chipped
        e, i = s.s.E[:, 0], s.s.E[:, 1]
        s.ht -= np.exp(-e / 0.010 / k) * 4.0
        s.ht += np.exp(-i / 0.010 / k) * 1.5
        hit = 0.55 * s.noise(0.05 * k, 31) + 0.45 * s.noise(0.016 * k, 32)
        edge = np.exp(-e / 0.013 / k) * 1.0 + np.clip(s.wear, 0, 0.8)
        m = np.clip((hit + edge * 0.62 - 1.0) * 7, 0, 1) * paint * chips
        s.put(m * 0.75, s.k["chip"], 0.45, 0.25)
        deep = np.clip((hit + np.exp(-e / 0.006 / k) * 0.62 - 1.16) * 9, 0, 1) * paint * chips
        s.put(deep * 0.85, hexed(74, 62, 54), 0.4, 0.55, -0.6)
        # scratches and scuffs
        a = s.noise(0.008 * k, 33, 16.0)
        b = s.noise(0.35 * k, 34)
        m = np.clip((a - 0.80) * 8, 0, 1) * np.clip((b - 0.62) * 6, 0, 1) * paint * chips
        s.put(m * 0.45, s.k["chip"], ht=-0.25)
        # grime in the corners and lines
        ao = s.ao
        g = np.clip(s.dirt, 0, 1) * 0.55 + np.clip(0.78 - ao, 0, 1) * 0.75
        g = np.clip(g * (0.55 + 0.9 * s.noise(0.09 * k, 35)), 0, 0.85) * dust
        s.put(g, s.k["dust"] * 0.62, 0.12, 0)
        # dust from the tracks, thicker towards the ground, in smears that run backwards
        y = np.clip((high - s.P[:, 1]) / (high - low), 0, 1)
        r = 0.5 * s.noise(0.16 * k, 36, 3.0) + 0.3 * s.noise(0.05 * k, 37, 4.0) + 0.2 * s.noise(0.02 * k, 38)
        m = np.clip(y * 1.5 + r * 1.2 - 0.9, 0, 1) * (0.35 + 0.65 * y) * (s.side != 1) * dust
        s.put(np.clip(m, 0, 0.8) * np.where(s.kind("rubber"), 0.5, 1), s.k["dust"], 0.1, 0)
        s.sm = np.clip(s.sm, 0.04, 0.95)

    def pictures(s):
        """the four pictures the game's material wants, at the size of the sheet: colour, normal, metal and smoothness, shade"""
        S, ss = s.s.S, s.s.ss
        cover = s.s.image(np.ones(len(s.P), "f4"))
        h = s.s.image(s.ht * s.scale)
        px = np.ones((S, S), "f4")
        px[s.s.rows, s.s.cols] = s.px * 1000
        gx, gy = np.zeros_like(h), np.zeros_like(h)
        a = cover[:, 2:] * cover[:, :-2]
        gx[:, 1:-1] = (h[:, 2:] - h[:, :-2]) / 2 * a
        a = cover[2:] * cover[:-2]
        gy[1:-1] = (h[2:] - h[:-2]) / 2 * a
        n = np.dstack([-gx / px, gy / px])
        n = np.clip(n, -1.6, 1.6)
        half = lambda a: a.reshape(S // ss, ss, S // ss, ss, -1).mean((1, 3))
        w = np.maximum(half(cover), 1e-6)
        avg = lambda a: half(s.s.image(a)) / w
        got = half(cover) > 0
        c, m, o = avg(s.c.clip(0, 1)), avg(np.stack([s.me, s.sm], 1).clip(0, 1)), avg(s.ao)
        n = half(n) / w
        n = np.dstack([n, np.ones(n.shape[:2])])
        n /= np.linalg.norm(n, axis=2, keepdims=True)
        from scipy.ndimage import distance_transform_edt

        ix = distance_transform_edt(~got[..., 0], return_distances=False, return_indices=True)
        fill = lambda a: a[ix[0], ix[1]]
        return fill(c), fill(n), fill(m), fill(o)[..., 0]
