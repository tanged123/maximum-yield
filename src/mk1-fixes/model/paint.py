"""Paints the Mk.1's skin: relief, metal and gloss, shade, and the five liveries.

paint.py <shapes.npz> <shade.png or -> <out folder> [size [livery ...]]. The art is drawn as line work on flat views of the aircraft (from above,
from below, from the side and square on the fins), and every point of the sheet looks up the view that it faces.
"""
import sys
from functools import lru_cache

import cv2
import numpy as np
from numba import njit

import hull
from assemble import above_sill
from wings import TAIL, WING

SCALE = 220                                   # pixels a metre of the flat views
VIEWS = {'top': ((0, 9.5), (-11.2, 12.9)), 'low': ((0, 9.5), (-11.2, 12.9)), 'side': ((-2.1, 1.7), (-11.2, 12.9)), 'fin': ((-.4, 3.2), (-11.2, -4.8))}


class View:
    """Layers of line work over one flat view. Its first axis is x, y or s, and its second is z."""

    def __init__(self, name):
        (self.a0, a1), (self.z0, z1) = VIEWS[name]
        self.shape = int((z1 - self.z0) * SCALE), int((a1 - self.a0) * SCALE)
        blank = lambda: np.zeros(self.shape, np.uint8)
        self.seam, self.tone, self.second, self.dark, self.accent, self.raised, self.third, self.tape = blank(), np.full(self.shape, 128, np.uint8), blank(), blank(), blank(), blank(), blank(), blank()

    def at(self, points):
        p = np.asarray(points, float)
        return np.round(np.stack([(p[:, 0] - self.a0) * SCALE, (p[:, 1] - self.z0) * SCALE], 1) * 16).astype(np.int32)

    def line(self, *points, layer='seam', width=.010, closed=False, strength=255):
        cv2.polylines(getattr(self, layer), [self.at(points)], closed, int(strength), max(1, round(width * SCALE)), cv2.LINE_AA, 4)
        if layer == 'seam' and strength > 200:  # the smooth tape that covers a joint, a little lighter than the paint
            cv2.polylines(self.tape, [self.at(points)], closed, 255, round(.055 * SCALE), cv2.LINE_AA, 4)

    def fill(self, *points, layer='second', value=255):
        cv2.fillPoly(getattr(self, layer), [self.at(points)], int(value), cv2.LINE_AA, 4)

    def panel(self, *points, tone=0, width=.009, strength=255):
        """A flush panel: its own shade, up to 100, and a seam around it."""
        if tone:
            self.fill(*points, layer='tone', value=128 + tone)
        self.line(*points, closed=True, width=width, strength=strength)

    def teeth(self, a, b, count, depth, **kind):
        """A saw-toothed seam from a to b."""
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        side = np.array([-d[1], d[0]]) / np.hypot(*d) * depth
        self.line(*[a + d * k / (count * 2) + (side if k % 2 else 0) for k in range(count * 2 + 1)], **kind)

    def door(self, x0, x1, z0, z1, count=2, depth=.10, tone=4):
        """A bay door: straight along the aircraft, saw-toothed across it."""
        w = x1 - x0
        front = [(x0 + w * k / (2 * count), z1 + (depth if k % 2 else 0)) for k in range(2 * count + 1)]
        back = [(x0 + w * k / (2 * count), z0 - (depth if k % 2 else 0)) for k in range(2 * count + 1)]
        self.panel(*front, *back[::-1], tone=tone, width=.011)

    def cut_corner(self, x0, x1, z0, z1, c=.06, **kind):
        """A hatch with angled corners."""
        self.panel((x0 + c, z0), (x1, z0), (x1, z1 - c), (x1 - c, z1), (x0, z1), (x0, z0 + c), **kind)

    def notched(self, x0, x1, z0, z1, **kind):
        """A hatch whose front and back ends are saw-toothed."""
        m, c = (x0 + x1) / 2, (x1 - x0) * .16
        self.panel((x0, z0 + c), (x0 + c, z0), (m - c, z0), (m, z0 + c), (m + c, z0), (x1 - c, z0), (x1, z0 + c),
                   (x1, z1 - c), (x1 - c, z1), (m + c, z1), (m, z1 - c), (m - c, z1), (x0 + c, z1), (x0, z1 - c), **kind)

    def sensor(self, a, z, wide, long):
        """A dark window with pointed ends, along the aircraft."""
        shape = [(a, z - long / 2), (a + wide / 2, z - long / 2 + wide * .7), (a + wide / 2, z + long / 2 - wide * .7), (a, z + long / 2), (a - wide / 2, z + long / 2 - wide * .7), (a - wide / 2, z - long / 2 + wide * .7)]
        self.fill(*shape, layer='dark')
        self.line(*shape, closed=True, width=.012)

    def louvre(self, x, z, wide, count, step=.055, lean=.05):
        for k in range(count):
            q = z - k * step
            self.fill((x, q), (x + wide, q - lean), (x + wide, q - lean - step * .5), (x, q - step * .5), layer='dark')
            self.line((x, q), (x + wide, q - lean), layer='raised', width=.008)
        self.line((x - .03, z + .03), (x + wide + .03, z + .03 - lean), (x + wide + .03, z - count * step - lean - .01), (x - .03, z - count * step - .01), closed=True, width=.008)


def draw():
    v = {name: View(name) for name in VIEWS}
    top, low, side, fin = v['top'], v['low'], v['side'], v['fin']
    # The nose cone ends in a saw-toothed joint all around, at the same place in every view.
    for q in (top, low):
        q.teeth((0, 10.05), (.72, 10.05), 3, -.12, width=.013)
    side.line((-1.6, 10.05), (1.2, 10.05), width=.013)

    # Upper side, fuselage.
    top.panel((0, 3.55), (.24, 3.55), (.36, 3.25), (.36, 2.45), (.24, 2.15), (0, 2.15), tone=-5)
    top.line((.50, 4.1), (.50, 1.7), (.62, 1.4), (.62, -.9), (.50, -1.2), (.50, -4.3), (.62, -4.6), (.62, -7.3), (0, -8.3))
    top.teeth((.62, .55), (2.40, .55), 3, .14)
    top.teeth((0, -4.45), (.56, -4.45), 1, .14)
    top.line((0, -1.05), (.56, -1.05))
    top.cut_corner(.10, .40, -.75, .15, tone=4)
    top.cut_corner(.10, .40, -3.6, -2.7, tone=-4)
    top.louvre(.74, -1.15, .26, 8)
    top.louvre(.74, -5.25, .22, 6)
    top.cut_corner(1.35, 1.88, 1.35, 2.35, c=.14, tone=4)
    top.cut_corner(.80, 1.18, 1.0, 2.0, c=.10, tone=-3)
    top.cut_corner(.80, 1.12, -3.9, -2.4, c=.10, tone=3)
    top.panel((.0, 9.55), (.17, 9.35), (.17, 8.85), (.0, 8.65), tone=-3)
    top.notched(1.95, 2.35, -.75, .05, tone=3)
    top.notched(.90, 1.28, 3.0, 3.75, tone=-3)
    top.notched(5.55, 6.0, -4.9, -4.2, tone=4)
    top.notched(3.75, 4.2, -7.9, -7.1, tone=-3)
    top.sensor(.28, 1.55, .07, .30)
    top.sensor(1.15, -7.9, .07, .30)
    low.notched(.75, 1.05, 5.2, 6.1, tone=4)
    low.notched(.36, .78, 7.35, 8.2, tone=-3)
    low.notched(.70, 1.0, -1.2, .4, tone=3)
    low.notched(.62, .92, -4.9, -3.7, tone=-3)
    low.notched(5.6, 6.1, -5.0, -4.2, tone=3)
    low.notched(3.75, 4.2, -7.9, -7.1, tone=-3)
    low.sensor(.0, 9.35, .16, .42)
    low.sensor(.45, 6.9, .07, .30)
    low.sensor(1.8, -4.85, .07, .30)
    side.sensor(-.345, 9.62, .08, .30)
    side.sensor(.10, 5.0, .07, .32)
    # The launch cells in the ramps: two rows of hatches in a dark tray.
    x0, wide, mid, long = 1.74, hull.CELLS_WIDE, hull.CELLS_MID, hull.CELLS_LONG
    top.fill((x0 - wide, mid - long), (x0 + wide, mid - long), (x0 + wide, mid + long), (x0 - wide, mid + long), layer='third')
    for k in range(8):
        for s in (-1, 1):
            cx, cz, a, b, c = x0 + s * .135, mid - long + .24 + k * .393, .105, .150, .035
            shape = [(cx - a + c, cz - b), (cx + a - c, cz - b), (cx + a, cz - b + c), (cx + a, cz + b - c), (cx + a - c, cz + b), (cx - a + c, cz + b), (cx - a, cz + b - c), (cx - a, cz - b + c)]
            top.fill(*shape, layer='raised')
            top.line(*shape, closed=True, width=.012)
            top.line((cx - .05, cz), (cx + .05, cz), width=.012)
    top.line((x0 - wide - .035, mid + long + .06), (x0 + wide + .035, mid + long + .06), layer='accent', width=.028)
    for s in (-1, 1):
        top.line((x0 + s * (wide + .035), mid + long + .06), (x0 + s * (wide + .035), mid + long - .55), layer='accent', width=.016)
    top.cut_corner(1.48, 2.0, -6.35, -5.35, c=.12, tone=-4)
    top.teeth((1.40, -7.1), (2.15, -7.1), 2, .10)
    top.louvre(1.60, -7.55, .30, 7)
    top.line((1.1, -8.75), (2.6, -8.75), width=.012)

    # Wings, both sides: slats along the front edge, box, hatches.
    for q in (top, low):
        slat = [(3.02, -.74), (6.16, -3.27), (6.16, -3.22), (8.95, -5.72)]
        q.line(*slat, width=.012)
        for x in (4.6, 6.18, 7.7):
            z = np.interp(x, *np.array(slat).T)
            q.line((x, z), (x + .0, np.interp(x, *WING.front.T)), width=.012)
        q.line((3.02, -3.72), (5.32, -4.55), (5.42, -5.14), (8.55, -5.96), width=.010)
        q.line((4.35, -1.80), (4.35, -4.20))
        q.line((6.55, -3.62), (6.55, -5.42))
        q.fill((3.02, -.2), (6.12, -2.85), (6.2, -2.85), (9.3, -5.7), (8.95, -5.72), (6.16, -3.22), (3.02, -.74), layer='third', value=110)
        q.line((8.72, -5.22), (8.92, -6.42), layer='accent', width=.05)
    top.cut_corner(3.45, 4.05, -3.15, -2.15, c=.13, tone=4)
    top.cut_corner(4.75, 5.40, -4.05, -3.25, c=.13, tone=-4)
    top.cut_corner(7.0, 7.5, -5.35, -4.75, c=.10, tone=3)
    low.cut_corner(3.35, 4.10, -3.35, -2.0, c=.14, tone=-3)
    low.cut_corner(4.85, 5.5, -4.2, -3.3, c=.13, tone=4)
    # Tailplanes and canards share these views.
    for q in (top, low):
        q.line((3.05, -5.75), (5.70, -8.80), width=.010)
        q.line((3.25, -7.2), (4.40, -9.75))
        q.line((2.25, 2.35), (3.45, 1.0), width=.010)

    # Lower side.
    low.line((0, 8.9), (.30, 8.7), (.30, 7.3), (0, 7.1))
    low.door(0, .27, 4.42, 6.34, count=1, depth=.13, tone=0)
    low.door(0, .56, -2.3, 2.3, count=2)
    low.door(.13, .75, 2.52, 3.42, count=1, depth=.07, tone=0)
    low.line((.28, 2.5), (.28, -2.3), width=.007, strength=150)
    low.teeth((0, 3.3), (1.7, 3.3), 4, .12)
    low.door(.04, .50, -5.6, -3.2, count=1, tone=-4)
    low.door(1.48, 2.22, -4.42, -2.42, count=2, depth=.11, tone=0)
    low.door(1.36, 2.14, -1.5, .1, count=2, tone=4)
    low.door(1.395, 2.165, -6.95, -5.85, count=2, depth=.07, tone=0)
    low.teeth((1.10, -7.55), (2.45, -7.55), 3, .12)
    low.louvre(1.62, -8.0, .30, 6)
    low.line((1.1, -8.75), (2.6, -8.75), width=.012)
    low.louvre(2.36, -1.0, .2, 5)

    # Sides: y is the first axis here.
    side.panel((-.70, 9.45), (-.45, 9.65), (-.45, 9.0), (-.70, 8.85), tone=4)
    side.panel((-.55, 7.75), (-.20, 7.95), (-.14, 7.8), (-.14, 6.75), (-.20, 6.6), (-.55, 6.6), tone=4)
    side.panel((-.50, 6.35), (-.18, 6.35), (-.12, 6.2), (-.12, 5.35), (-.45, 5.25), tone=-3)
    side.line((-1.6, 3.42), (.0, 3.42))
    side.panel((-.98, -.2), (-.50, .1), (-.35, -.05), (-.35, -1.5), (-.98, -1.7), tone=4)
    side.panel((-.85, -2.2), (-.30, -2.2), (-.24, -2.35), (-.24, -4.0), (-.75, -4.1), tone=-3)
    side.panel((-.55, -5.3), (-.10, -5.3), (-.10, -6.9), (-.45, -6.9), tone=4)
    side.line((-1.6, -8.75), (1.4, -8.75), width=.012)
    side.line((-1.6, -7.45), (.2, -7.45))
    # Broken accent lines below the edge of the nose, and a formation light behind the cockpit.
    for a, b in ((9.35, 8.85), (8.75, 7.55)):
        side.line(*((hull.BODY_MID(z) - .075, z) for z in np.linspace(a, b, 6)), layer='accent', width=.030)
    side.fill((.68, 3.3), (.72, 3.3), (.72, 2.4), (.68, 2.4), layer='raised')
    # Intake lips.
    for q, points in ((side, [(-1.35, .60), (.0, 1.44), (.0, 1.32), (-1.35, .48)]),):
        q.fill(*points, layer='dark', value=150)

    # Fins, both faces.
    fin.line((.0, -6.1), (2.86, -9.42), width=.011)
    fin.line((.10, -7.6), (1.0, -7.9), (1.55, -9.7))
    fin.line((1.0, -7.9), (1.72, -8.3), width=.009)
    fin.panel((.35, -8.05), (.80, -8.15), (.92, -8.35), (.92, -8.95), (.35, -8.65), tone=4)
    fin.fill((2.62, -8.4), (3.3, -8.9), (3.3, -10.6), (2.62, -10.6), layer='third')
    fin.line((2.55, -8.4), (2.55, -10.6), layer='accent', width=.045)
    fin.fill((-.4, -5.3), (3.1, -9.2), (2.9, -9.45), (-.4, -5.95), layer='third', value=110)
    # Second colour: long wedges that follow the shapes.
    top.fill((0, 4.0), (.50, 4.1), (.62, 1.4), (.62, -.9), (.50, -1.2), (.50, -4.3), (.62, -4.6), (.62, -7.3), (0, -8.3))
    top.fill((3.02, -.74), (4.35, -1.80), (6.55, -5.42), (5.42, -5.14), (5.32, -4.55), (4.9, -4.40))
    top.fill((7.3, -4.24), (8.1, -4.96), (8.55, -5.96), (7.9, -5.79))
    top.fill((3.05, -5.75), (4.4, -7.3), (4.4, -9.75), (3.25, -7.2))
    fin.fill((.0, -6.1), (1.75, -8.13), (2.55, -10.6), (1.55, -10.8), (1.0, -7.9), (.10, -7.6))
    return v


@njit(cache=True)
def raster(uv, attrs, size, out, owner):
    """Writes each triangle's attributes onto the sheet, and one pixel beyond its edges where nothing else is."""
    for t in range(len(uv)):
        x, y = uv[t, :, 0] * size - .5, uv[t, :, 1] * size - .5
        area = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(area) < 1e-9:
            continue
        for j in range(max(0, int(y.min()) - 1), min(size, int(y.max()) + 3)):
            for i in range(max(0, int(x.min()) - 1), min(size, int(x.max()) + 3)):
                a = ((x[1] - i) * (y[2] - j) - (x[2] - i) * (y[1] - j)) / area
                b = ((x[2] - i) * (y[0] - j) - (x[0] - i) * (y[2] - j)) / area
                c = 1 - a - b
                least = min(a, b, c)
                if least < -1e-4 and (owner[j, i] > 0 or least * abs(area) < -1.5 * max(np.abs(x - x[0]).max(), np.abs(y - y[0]).max(), np.abs(x[1] - x[2]), np.abs(y[1] - y[2]))):
                    continue
                owner[j, i] = 2 if least >= -1e-4 else 1
                for k in range(attrs.shape[2]):
                    out[j, i, k] = a * attrs[t, 0, k] + b * attrs[t, 1, k] + c * attrs[t, 2, k]


KINDS = {'hull': 1, 'plan': 2, 'fin': 3, 'ventral': 4}


def sheet(shapes, size):
    """Position, normal, tangent frame and kind of every pixel."""
    d = np.load(shapes)
    uv, attrs = [], []
    for key in d.files:
        name, kind, what = key.split('|')
        if kind != 'skin' or what != 'v':
            continue
        v, t = d[key], d[f'{name}|skin|t']
        q = v[t]
        group = KINDS['fin'] if name[:-1] in ('vstab', 'rudderLower', 'rudderUpper') else KINDS['plan'] if name[:-1] in ('wing', 'aileron', 'aileronFlap', 'elevator', 'canard') else KINDS['hull']
        e1, e2, d1, d2 = q[:, 1, :3] - q[:, 0, :3], q[:, 2, :3] - q[:, 0, :3], q[:, 1, 6:] - q[:, 0, 6:], q[:, 2, 6:] - q[:, 0, 6:]
        area = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
        area = np.where(np.abs(area) < 1e-12, 1e-12, area)[:, None]
        along_u, along_v = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / area, (e2 * d1[:, :1] - e1 * d2[:, :1]) / area
        extra = np.concatenate([along_u, along_v, np.full((len(q), 1), group)], 1)
        attrs.append(np.concatenate([q[..., :6], np.repeat(extra[:, None], 3, 1)], 2)); uv.append(q[..., 6:])
    out, owner = np.zeros((size, size, 13), np.float32), np.zeros((size, size), np.uint8)
    raster(np.concatenate(uv).astype(np.float32), np.concatenate(attrs).astype(np.float32), size, out, owner)
    return out, owner


def remap(picture, u, w, how, borderMode=cv2.BORDER_CONSTANT, borderValue=0):
    """cv2.remap for any number of points: it takes no picture with a side over 32,767 pixels."""
    count, wide = u.size, 4096
    pad = -count % wide
    u, w = (np.pad(a.ravel(), (0, pad)).reshape(-1, wide) for a in (u, w))
    parts = [cv2.remap(picture, u[k:k + 16384], w[k:k + 16384], how, borderMode=borderMode, borderValue=borderValue) for k in range(0, len(u), 16384)]
    return np.concatenate(parts).ravel()[:count]


def look(view, layer, a, z):
    picture = getattr(view, layer)
    return remap(picture, ((a - view.a0) * SCALE).astype(np.float32), ((z - view.z0) * SCALE).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT,
                     borderValue=128 if layer == 'tone' else 0).reshape(a.shape).astype(np.float32) / 255


def soft_noise(p, scale, seed):
    """Smooth random clouds in space, from 0 to 1."""
    rng = np.random.default_rng(seed)
    table = rng.random((32, 32, 32), np.float32)
    from scipy.ndimage import map_coordinates
    return map_coordinates(table, [((p[..., k] / scale) % 31).ravel() for k in range(3)], order=1, mode='wrap').reshape(p.shape[:-1])


FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'


@lru_cache(None)
def text(words, high=64):
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype(FONT, high)
    box = font.getbbox(words)
    picture = Image.new('L', (box[2] + 8, box[3] - box[1] + 8))
    ImageDraw.Draw(picture).text((4, 4 - box[1]), words, 255, font)
    return np.asarray(picture)


def polygon_picture(size, *shapes):
    picture = np.zeros((size, size), np.uint8)
    for value, points in shapes:
        cv2.fillPoly(picture, [np.round(np.array(points) * size * 16).astype(np.int32)], value, cv2.LINE_AA, 4)
    return picture


@lru_cache(None)
def crown():
    """Our own mark for the Monarch: a winged crown of five blades."""
    blades = []
    for k, (tip, high, wide) in enumerate(((.06, .30, .07), (.27, .16, .07), (.5, .05, .075), (.73, .16, .07), (.94, .30, .07))):
        foot = .5 + (tip - .5) * .52
        blades.append((255, [(foot - wide, .66), (tip, high), (foot + wide, .66)]))
    return polygon_picture(512, *blades, (255, [(.20, .70), (.80, .70), (.72, .80), (.28, .80)]), (255, [(.34, .84), (.66, .84), (.5, .97)]))


@lru_cache(None)
def star():
    points = [(.5 + (.46 if k % 2 == 0 else .19) * np.sin(k * np.pi / 5), .5 - (.46 if k % 2 == 0 else .19) * np.cos(k * np.pi / 5)) for k in range(10)]
    return polygon_picture(512, (255, points))


@lru_cache(None)
def fang():
    """Three claw marks, for the Crimson."""
    return polygon_picture(512, *[(255, [(.10 + k * .24, .95), (.36 + k * .24, .05), (.24 + k * .24, .95 - .18 * k)]) for k in range(3)])


def stamp(p, n, picture, centre, right, up, size, reach=.5):
    """A flat picture put onto the aircraft at a place, seen from outside."""
    right, up = np.array(right, float), np.array(up, float)
    right /= np.linalg.norm(right); up /= np.linalg.norm(up)
    out = np.cross(up, right)             # the game's axes are left-handed
    q = p - np.array(centre)
    high, wide = size, size * picture.shape[1] / picture.shape[0]
    u, w = (q @ right.astype(np.float32)) / wide + .5, .5 - (q @ up.astype(np.float32)) / high
    m = remap(picture, (u * picture.shape[1] - .5).astype(np.float32), (w * picture.shape[0] - .5).astype(np.float32), cv2.INTER_LINEAR).reshape(u.shape).astype(np.float32) / 255
    facing = np.abs(n @ out.astype(np.float32))
    return m * (facing > .35) * (np.abs(q @ out.astype(np.float32)) < reach)


LIVERIES = {
    # base, second, third, lower side, nose, accent, seam strength
    'monarch': dict(base=(.435, .45, .465), second=(.275, .29, .315), third=(.14, .15, .165), low=(.38, .395, .415), nose=(.14, .15, .165), accent=(.86, .40, .06), mark=(.74, .50, .12)),
    'variation': dict(base=(.52, .575, .64), second=(.23, .30, .41), third=(.10, .125, .17), low=(.56, .60, .65), nose=(.10, .125, .17), accent=(.80, .83, .87), mark=(.86, .88, .91)),
    'green': dict(base=(.27, .285, .27), second=(.30, .31, .20), third=(.115, .125, .12), low=(.36, .375, .365), nose=(.12, .13, .125), accent=(.70, .60, .16), mark=(.58, .60, .50), camo=((.255, .275, .175), (.175, .185, .18))),
    'navy': dict(base=(.21, .30, .44), second=(.10, .155, .27), third=(.06, .085, .14), low=(.45, .53, .62), nose=(.075, .10, .16), accent=(.80, .85, .90), mark=(.80, .85, .90), camo=((.33, .45, .60), (.10, .155, .27))),
    'crimson': dict(base=(.115, .105, .11), second=(.33, .032, .035), third=(.055, .05, .055), low=(.15, .14, .145), nose=(.33, .032, .035), accent=(.90, .22, .06), mark=(.72, .70, .68)),
}


def splinter(a, z, seed):
    """A clean camouflage of large angular fields. Returns 0, 1 or 2."""
    rng = np.random.default_rng(seed)
    u, w = a * .92 + z * .38, z * .92 - a * .38
    best = np.full(a.shape, 9e9, np.float32); kind = np.zeros(a.shape, np.uint8)
    for k in range(70):
        cu, cw, stretch = rng.uniform(-5, 13), rng.uniform(-13, 13), rng.uniform(.35, .7)
        d = np.maximum(np.abs(u - cu) * stretch + (w - cw) * .35, np.abs(w - cw) * .8)
        near = d < best
        best[near] = d[near]; kind[near] = k % 3
    return kind


def paint(shapes, shade, folder, size=4096, only=None):
    whole, owner = sheet(shapes, size)
    # From here on only the pixels in use, as one long column.
    used = owner > 0
    q = whole[used][:, None]
    del whole
    def full(column, empty=0):
        out = np.full(owner.shape + column.shape[2:], empty, np.float32)
        out[used] = column[:, 0]
        return out
    p, n, tu, tv, kind = q[..., :3], q[..., 3:6], q[..., 6:9], q[..., 9:12], q[..., 12]
    n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    views = draw()
    ax, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    fin_s = (ax - TAIL.origin[0]) * TAIL.along[0] + (y - TAIL.origin[1]) * TAIL.along[1]
    is_fin, plan = kind > 2.5, (kind > 1.5) & (kind < 2.5)
    soft = lambda value, width: np.clip(value / width + .5, 0, 1)
    sideways = np.where(is_fin | plan, 0, soft(.50 - np.abs(n[..., 1]), .05))
    upward = np.where(n[..., 1] > 0, 1 - sideways, 0)
    is_side, is_top = sideways > .5, ~is_fin & (upward > .5)
    layers = {}
    for layer in ('seam', 'tape', 'tone', 'second', 'dark', 'accent', 'raised', 'third'):
        out = look(views['top'], layer, ax, z) * upward + look(views['side'], layer, y, z) * sideways + look(views['low'], layer, ax, z) * (1 - upward - sideways)
        out[is_fin] = look(views['fin'], layer, fin_s, z)[is_fin]
        layers[layer] = out
    # Around the canopy: a dark frame, and a seam where it closes on the hull.
    sill = above_sill(p.reshape(-1, 3)).reshape(ax.shape)
    near = ~is_fin & ~plan & (z > 3.2) & (y > .3) & (ax < .8)
    # The distance is measured along the skin, so that the frame has the same width all around.
    ahead = (above_sill((p + np.array([0, 0, .01], np.float32)).reshape(-1, 3)).reshape(ax.shape) - sill) / .01
    above = (above_sill((p + np.array([0, .01, 0], np.float32)).reshape(-1, 3)).reshape(ax.shape) - sill) / .01
    across = above * n[..., 1] + ahead * n[..., 2]
    away = -sill / np.sqrt(np.maximum(above ** 2 + ahead ** 2 - across ** 2, .02))
    layers['dark'] = np.where(near, np.maximum(layers['dark'], soft(.050 - away, .008) * .75), layers['dark'])
    layers['seam'] = np.where(near, np.maximum(layers['seam'], soft(.0045 - np.abs(away - .055), .005)), layers['seam'])
    # The first part of the intake's inside, up to where the plain dark tunnel starts.
    layers['dark'] = np.maximum(layers['dark'], np.where(is_fin, 0, soft(hull.in_duct(p, n) - .06, .02)))
    layers['tone'] = (layers['tone'] - 128 / 255) * 255 / 100
    tray = is_top & (layers['third'] > .9) & (np.abs(ax - 1.74) < .3) & (np.abs(z - hull.CELLS_MID) < 1.7)

    # Relief: seams are grooves, hatches in the ramps stand out a little. The slope is worked out on the sheet and turned into the usual picture.
    height = -layers['seam'] * .0035 + layers['raised'] * .004 - np.where(near, 0, layers['dark']) * .002
    height = cv2.GaussianBlur(full(height), (0, 0), .8)
    slope_x, slope_y = (cv2.Sobel(height, cv2.CV_32F, i, 1 - i, ksize=3)[used][:, None] / 8 for i in (1, 0))
    metre = np.maximum(np.linalg.norm(tu, axis=-1), 1e-3) / size
    edge = (cv2.erode(used.astype(np.uint8), np.ones((3, 3), np.uint8)) == 0)[used][:, None]
    nx, ny = -slope_x / metre, -slope_y / metre
    nx[edge] = ny[edge] = 0
    long = np.sqrt(1 + nx ** 2 + ny ** 2)
    save(folder, 'relief', full(np.stack([nx / long * .5 + .5, ny / long * .5 + .5, np.ones_like(nx)], -1)), owner)

    streaks = np.where(plan | is_fin, soft_noise(np.stack([p[..., 0] * 14, p[..., 1] * 14, z * .9], -1), 1., 3), soft_noise(np.stack([p[..., 0] * 9, p[..., 1] * 9, z * .7], -1), 1., 4))
    cloud = soft_noise(p, .9, 1) * .6 + soft_noise(p, .23, 2) * .4
    nose = np.where(plan | is_fin, 0, soft(z - 10.05 + np.where(is_side, 0, .12 * (1 - np.abs(((ax / .72 * 3) % 1) * 2 - 1))), .008))
    accent = layers['accent']
    metal = np.full(ax.shape, .10, np.float32) + layers['third'] * .10
    gloss = .46 + (cloud - .5) * .07 + layers['tone'] * .5 - layers['third'] * .05 + layers['second'] * .03
    metal[tray] = .55
    gloss[tray] = .42
    gloss += (.40 - gloss) * nose
    gloss = gloss * (1 - layers['dark'] * .4) - layers['seam'] * .15
    save(folder, 'gloss', full(np.stack([metal, metal * 0, metal * 0, np.clip(gloss, 0, 1)], -1)), owner)
    if shade is not None:
        s = cv2.resize(shade, (size, size), interpolation=cv2.INTER_LINEAR).astype(np.float32) / 255
        save(folder, 'shade', np.repeat(np.clip(s ** .9, .25, 1)[..., None], 3, -1), owner)

    for name, c in LIVERIES.items():
        if only and name not in only:
            continue
        rgb = np.empty(ax.shape + (3,), np.float32)
        rgb[:] = c['base']
        below = np.where(is_fin, 0, np.where(plan, n[..., 1] < 0, np.maximum(soft(-.45 - n[..., 1], .05), sideways * soft(hull.EDGE_MID(z) - .02 - y, .01))))
        def mix(weight, colour):
            w = np.asarray(weight, np.float32)[..., None]
            rgb[:] = rgb * (1 - w) + np.array(colour, np.float32) * w
        if 'camo' in c:
            field = splinter(np.where(is_fin, fin_s + 2.2, ax) * 1.0, z, 7 if name == 'green' else 11)
            for k in (1, 2):
                mix((field == k) * 1., c['camo'][k - 1])
        else:
            mix(layers['second'], c['second'])
        mix(below, c['low'])
        mix(layers['third'] * np.where(tray, 1, .9), c['third'])
        mix(nose, c['nose'])
        mix(layers['dark'], (.05, .053, .06))
        mix(accent, c['accent'])
        # Markings.
        def put(on, picture, colour, centre, right, up, high, reach=.5, weight=1):
            row = np.flatnonzero(on.ravel() & (np.linalg.norm(p.reshape(-1, 3) - np.array(centre, np.float32), axis=1) < high * max(1, picture.shape[1] / picture.shape[0])))
            if len(row):
                w = stamp(p.reshape(-1, 3)[row][:, None], n.reshape(-1, 3)[row][:, None], picture, centre, right, up, high, reach) * weight
                rgb.reshape(-1, 3)[row] = rgb.reshape(-1, 3)[row] * (1 - w) + np.array(colour, np.float32) * w
        for s in (1, -1):
            along = np.array([TAIL.along[0] * s, TAIL.along[1], 0])
            spot = np.array([TAIL.origin[0] * s, TAIL.origin[1], 0]) + along * 2.02 + [0, 0, -9.05]
            sign = {'monarch': crown(), 'green': crown(), 'crimson': fang()}.get(name, star())
            for face in (1, -1):
                normal = np.array([TAIL.along[1] * s, -TAIL.along[0], 0]) * face
                on = is_fin & (n @ normal.astype(np.float32) > .5) & (p[..., 0] * s > 0)
                right = np.cross(normal, along)
                put(on, sign, c['mark'], spot, right, along, .62)
                number = np.array([TAIL.origin[0] * s, TAIL.origin[1], 0]) + along * 1.27 + [0, 0, -8.72]
                put(on, text({'crimson': '01', 'monarch': '01', 'variation': '06', 'green': '06', 'navy': '06'}[name]), c['mark'], number, right, along, .24)
            for face, place in ((1, (7.05 * s, .14, -4.35)), (-1, (6.95 * s, .14, -4.35))):
                on = plan & (n[..., 1] * face > .5) & (p[..., 0] * s > 0)
                d = np.hypot(p[..., 0] - place[0], z - place[2])
                sharp = lambda r: np.clip((r - d) / .006 + .5, 0, 1)
                if name in ('monarch', 'green', 'crimson'):
                    mix((sharp(.34) - sharp(.305)) * on, c['mark']); mix((sharp(.27) - sharp(.20)) * on, c['mark']); mix(sharp(.075) * on, c['mark'])
                else:
                    mix((sharp(.34) - sharp(.31)) * on, c['mark']); put(on, star(), c['mark'], place, (face, 0, 0), (0, 0, 1), .52)
        for words, places in STENCILS:
            for centre, right, up, high in places:
                facing = np.cross(up, right) / np.linalg.norm(np.cross(up, right))
                on = (n @ facing.astype(np.float32) > .4)
                light = np.mean(c['base']) < .35
                put(on, text(words), (.62, .64, .66) if light else (.13, .14, .15), centre, right, up, high, .25, .75)
        # On dark paint the same difference is harder to see.
        faint = float(np.clip(.42 / np.mean(c['base']), 1, 3.2))
        # Shades of the panels, very soft clouds, and the seams last.
        rgb *= (1 + layers['tone'] * 1.6 * faint + (cloud - .5) * .07 + (streaks - .5) * .05 + layers['tape'] * (1 - layers['dark']) * .06 * faint)[..., None]
        rgb *= (1 - layers['seam'] * .50)[..., None]
        bright = layers['raised'] * tray
        rgb *= (1 + bright * (.6 + .4 * faint))[..., None]
        save(folder, name, full(np.clip(rgb, 0, 1)), owner)


def pair(centre, right, up, high):
    """The same words on both sides, readable on each."""
    c, r = np.array(centre, float), np.array(right, float)
    return [(c, r, up, high), (c * [-1, 1, 1], r * [1, 1, -1], np.array(up, float) * [-1, 1, 1], high)]


STENCILS = [
    ('NO STEP', pair((3.55, .2, -4.25), (1, 0, -.36), (.36, 0, 1), .055) + pair((3.4, .2, -1.35), (1, 0, 0), (0, 0, 1), .055)),
    ('RESCUE', pair((.78, .28, 7.35), (0, 0, 1), (0, 1, 0), .06)),
    ('DANGER  INTAKE', pair((2.36, -.42, .55), (0, 0, 1), (0, 1, 0), .055)),
    ('LAUNCH CELLS  KEEP CLEAR', pair((2.12, .55, -3.4), (0, 0, 1), (0, 1, 0), .05)),
]


def save(folder, name, picture, owner):
    """Spreads the paint a little beyond every chart, so that smaller sizes of the picture don't pull in the background."""
    b = np.round(np.clip(picture, 0, 1) * 255).astype(np.uint8)
    known = owner > 0
    for _ in range(10):
        grown = cv2.dilate(b * known[..., None].astype(np.uint8), np.ones((3, 3), np.uint8))
        more = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new = more & ~known
        b[new] = grown.reshape(b.shape)[new]
        known = more
    average = b[owner > 0].reshape(-1, b.shape[-1]).mean(0)
    b[~known] = average
    # Pictures start at the top, the sheet's rows at the bottom.
    order = [2, 1, 0, 3][:b.shape[-1]]
    cv2.imwrite(f'{folder}/{name}.png', b[::-1][..., order], [cv2.IMWRITE_PNG_COMPRESSION, 1])


if __name__ == '__main__':
    shapes, shade, folder = sys.argv[1:4]
    paint(shapes, None if shade == '-' else cv2.imread(shade, 0)[::-1], folder, int(sys.argv[4]) if len(sys.argv) > 4 else 4096, sys.argv[5:])
