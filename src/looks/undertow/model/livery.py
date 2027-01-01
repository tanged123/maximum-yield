"""Paints an aircraft's sheet by position on the aircraft, so that lines and markings run on from one part to the next."""
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import atlas
from noise import cloud, relief, step

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


class Canvas:
    """All painted pixels as flat arrays: at (x, y, z on the aircraft), face (its direction), along and around (on an unrolled
    skin: metres along it and from its top; elsewhere not a number), material, part, skin (name of its tube)."""

    def __init__(self, pieces, bodies, painted, size, sheets):
        charts = atlas.charts(pieces, bodies, painted, sheets)
        self.scale = atlas.place(charts, size)
        which, share = atlas.rasterize(charts, size)
        self.size, self.pieces, self.charts = size, pieces, charts
        self.full = atlas.spread(which)
        self.here = which >= 0
        self.triangle = t = which[self.here]
        w = share[self.here]
        w = np.stack([1 - w.sum(1), w[:, 0], w[:, 1]], 1)
        join = lambda get: np.concatenate([get(c)[c.rows] for c in charts])
        mix = lambda a: np.einsum("nk,nk...->n...", w, a[t]).astype(np.float32)
        self.at = mix(join(lambda c: c.piece.corners))
        self.face = mix(join(lambda c: c.piece.normals))
        self.open = np.clip(mix(join(lambda c: c.piece.open)), 0, 1)
        # Names are kept for each triangle and only the answers are spread over its pixels.
        self.material = join(lambda c: c.piece.materials)
        self.part = np.concatenate([np.repeat(c.piece.part, len(c.rows)) for c in charts])
        self.body = np.concatenate([np.repeat(c.piece.body or "", len(c.rows)) for c in charts])
        self.skin = np.concatenate([np.repeat(c.piece.body if c.piece.skin else "", len(c.rows)) for c in charts])
        self.along, self.around, self.turn = (np.full(len(t), np.nan, np.float32) for _ in range(3))
        for name in {c.piece.body for c in charts if c.piece.skin}:
            on, body = self.of(self.skin, name), bodies[name]
            half = np.sign(self.at[on][:, 0] - body.mid[:, 0].mean())
            places = body.unroll(self.at[on].astype(float), half)
            self.along[on], self.around[on] = places[:, 0], places[:, 1]
            turn = body.polar(self.at[on])[1]
            self.turn[on] = np.minimum(turn, 2 * np.pi - turn)
        self.colour = np.zeros((len(t), 3), np.float32)
        self.gloss, self.metal, self.height = (np.zeros(len(t), np.float32) for _ in range(3))
        ys, xs = np.nonzero(self.here)
        self.px, self.py = xs, ys

    def of(self, names, *starts):
        """The pixels of triangles whose name begins with one of these."""
        return np.logical_or.reduce([np.char.startswith(names, s) for s in starts])[self.triangle]

    def image(self, values, fill=0.):
        full = np.full((self.size, self.size) + values.shape[1:], fill, np.float32)
        full[self.here] = values
        return full

    def grain(self, cells, seed, octaves=4):
        """Noise without a direction, sampled by position so that it runs across parts."""
        size = 512
        n = cloud(size, size, (4, 4), seed, octaves)
        p = self.at * cells * size / 4
        pick = lambda u, v: n[(v.astype(int)) % size, (u.astype(int)) % size]
        w = np.abs(self.face) ** 3
        w /= np.maximum(w.sum(1, keepdims=True), 1e-6)
        return w[:, 0] * pick(p[:, 2], p[:, 1]) + w[:, 1] * pick(p[:, 0], p[:, 2]) + w[:, 2] * pick(p[:, 0], p[:, 1])

    def tint(self, amount, colour):
        amount = np.asarray(amount, np.float32)[:, None]
        self.colour += (np.asarray(colour, np.float32) - self.colour) * amount

    def seam(self, distance, width=.0075, depth=1.):
        """A gap between two panels. distance: metres from its middle."""
        d = np.nan_to_num(np.abs(distance), nan=9.)
        line = np.clip(1.4 - d / width, 0, 1)
        self.height -= line * depth
        self.lines = np.maximum(self.lines, line * min(depth, 1))

    def rivets(self, distance, run, offset=.028, every=.045, size=.006, height=.32):
        """Rows of screws on both sides of a seam. run: metres along it."""
        d = np.abs(np.abs(distance) - offset)
        r = np.hypot(d, (run + every / 2) % every - every / 2)
        head = np.nan_to_num(np.clip(1.5 - r / size, 0, 1), nan=0.)
        self.height += head * height
        self.heads = np.maximum(self.heads, head)

    def decal(self, picture, on, across, down, middle, size, wear=.12, seed=5):
        """Prints a picture (RGBA) where on is true. across and down: metres; middle and size: metres, size is its height."""
        fit = min(1., 1.3 * size * self.scale / picture.height)      # no finer than the sheet, or its edges turn ragged
        picture = picture.convert("RGBA").resize((max(2, round(picture.width * fit)), max(2, round(picture.height * fit))), Image.BOX)
        a = np.asarray(picture, np.float32)
        h, w = a.shape[:2]
        rows = np.flatnonzero(on)
        x = (across[rows] - middle[0]) / size * h + w / 2
        y = (down[rows] - middle[1]) / size * h + h / 2
        ok = np.isfinite(x) & np.isfinite(y)
        rows, x, y = rows[ok], x[ok], y[ok]
        ok = (x >= 0) & (y >= 0) & (x < w - 1) & (y < h - 1)
        rows, x, y = rows[ok], x[ok], y[ok]
        i, j = y.astype(int), x.astype(int)
        f, g = (y - i)[:, None], (x - j)[:, None]
        got = (a[i, j] * (1 - f) + a[i + 1, j] * f) * (1 - g) + (a[i, j + 1] * (1 - f) + a[i + 1, j + 1] * f) * g
        cover = got[:, 3:] / 255 * (1 - wear * step(self.wear[rows], .5, 1.4))[:, None]
        self.colour[rows] += (got[:, :3] - self.colour[rows]) * cover

    def finish(self, strength):
        """The three sheets as pictures: colour, mask (red metal, green shade, alpha gloss) and relief."""
        fill = lambda a: a[self.full[0], self.full[1]]
        colour = fill(self.image(self.colour))
        mask = np.dstack([fill(self.image(self.metal)), fill(self.image(self.shade)), np.zeros((self.size, self.size), np.float32), fill(self.image(self.gloss))])
        height = fill(self.image(self.height))
        to = lambda a: np.clip(np.round(a), 0, 255).astype(np.uint8)
        return Image.fromarray(to(colour), "RGB"), Image.fromarray(to(mask * 255), "RGBA"), relief(height, strength)


def box(dx, dy, w, h, corner=.035):
    """Distance from the outline of a rounded rectangle."""
    x, y = np.abs(dx) - w / 2 + corner, np.abs(dy) - h / 2 + corner
    return np.hypot(np.maximum(x, 0), np.maximum(y, 0)) + np.minimum(np.maximum(x, y), 0) - corner


def words(text, colour, height=200, spread=.8):
    font = ImageFont.truetype(FONT, height)
    box = font.getbbox(text)
    im = Image.new("RGBA", (box[2] + 20, box[3] - box[1] + 20), colour + (0,))
    ImageDraw.Draw(im).text((10, 10 - box[1]), text, font=font, fill=colour + (255,))
    return im.resize((int(im.width * spread), im.height), Image.LANCZOS)


def stack(*pictures, gap=20):
    """Pictures below each other, centred."""
    w = max(p.width for p in pictures)
    im = Image.new("RGBA", (w, sum(p.height for p in pictures) + gap * (len(pictures) - 1)), (0, 0, 0, 0))
    y = 0
    for p in pictures:
        im.paste(p, ((w - p.width) // 2, y))
        y += p.height + gap
    return im


def emblem(colour, height=512):
    """The three strokes that Undertow puts on the Primeva Alliance's aircraft."""
    big = height * 3
    im = Image.new("RGBA", (big, big), colour + (0,))
    d = ImageDraw.Draw(im)
    at = lambda *p: [(x * big, y * big) for x, y in p]
    for s in (1, -1):
        side = lambda x: .5 + s * x
        d.polygon(at((side(.46), .06), (side(.35), .06), (side(.015), .84), (side(.015), .97), (side(.07), .97)), fill=colour + (255,))
    d.polygon(at((.455, .06), (.545, .06), (.545, .70), (.5, .82), (.455, .70)), fill=colour + (255,))
    return im.resize((height, height), Image.LANCZOS)


def roundel(height=768, red=(176, 44, 36), pale=(188, 194, 198), dark=(30, 33, 37)):
    """The badge of the Primeva Alliance."""
    big = height * 2
    im = Image.new("RGBA", (big, big), red + (0,))
    d = ImageDraw.Draw(im)
    ring = lambda r, c: d.ellipse([big * (.5 - r), big * (.5 - r), big * (.5 + r), big * (.5 + r)], fill=c + (255,))
    ring(.43, red)
    ring(.365, pale)
    ring(.345, dark)
    for x, y in ((.5, .07), (.5, .93), (.07, .5), (.93, .5)):
        w, h = (.03, .07) if x == .5 else (.07, .03)
        d.rectangle([big * (x - w), big * (y - h), big * (x + w), big * (y + h)], fill=red + (255,))
        w, h = (.011, .055) if x == .5 else (.055, .011)
        d.rectangle([big * (x - w), big * (y - h), big * (x + w), big * (y + h)], fill=pale + (255,))
    mark = emblem(pale, int(big * .5))
    im.alpha_composite(mark, ((big - mark.width) // 2, int(big * .27)))
    return im.resize((height, height), Image.LANCZOS)


def shield(height=512):
    """The badge of the Boscali Defence Force as Undertow shows it: a blue shield with white and green bands, and side bars."""
    s, big = 4, height * 4
    im = Image.new("RGBA", (big * 3 // 2, big), (24, 38, 74, 0))
    d = ImageDraw.Draw(im)
    w, h = im.size
    cx = w / 2
    form = lambda k: [(cx - .40 * h * k, h * (.5 - .40 * k)), (cx, h * (.5 - .48 * k)), (cx + .40 * h * k, h * (.5 - .40 * k)),
                      (cx + .40 * h * k, h * (.5 + .12 * k)), (cx, h * (.5 + .49 * k)), (cx - .40 * h * k, h * (.5 + .12 * k))]
    for x in (-1, 1):
        a, b = sorted((cx + x * .46 * h, cx + x * .62 * h))
        d.rectangle((a, h * .30, b, h * .60), fill=(28, 34, 44, 255))
        d.rectangle((a + .02 * h, h * .32, b - .02 * h, h * .44), fill=(226, 230, 232, 255))
        d.rectangle((a + .02 * h, h * .46, b - .02 * h, h * .58), fill=(58, 128, 70, 255))
    d.polygon(form(1), fill=(26, 34, 52, 255))
    inner = Image.new("L", im.size, 0)
    ImageDraw.Draw(inner).polygon(form(.92), fill=255)
    field = Image.new("RGBA", im.size, (38, 84, 158, 255))
    f = ImageDraw.Draw(field)

    def band(lo, hi, colour):
        f.polygon([(0, h * (hi + .42)), (w, h * (hi - .42)), (w, h * (lo - .42)), (0, h * (lo + .42))], fill=colour)

    band(.30, .74, (232, 236, 238, 255))
    band(.35, .69, (62, 138, 72, 255))
    im.paste(field, (0, 0), inner)
    return im.resize((w // s, h // s), Image.LANCZOS)


def warning(text, colour=(176, 38, 32)):
    """A triangle with an exclamation mark, and a word beside it."""
    t = Image.new("RGBA", (260, 230), colour + (0,))
    d = ImageDraw.Draw(t)
    d.line([(20, 210), (130, 22), (240, 210), (20, 210), (130, 22)], fill=colour + (255,), width=20, joint="curve")
    d.rectangle((119, 88, 141, 152), fill=colour + (255,))
    d.rectangle((119, 166, 141, 186), fill=colour + (255,))
    label = words(text, colour, 170)
    im = Image.new("RGBA", (label.width + 280, 230), colour + (0,))
    im.paste(t, (0, 0))
    im.paste(label, (275, 115 - label.height // 2))
    return im
