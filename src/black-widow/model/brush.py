"""Tools for painting on points of the skin that know where on the aircraft they are."""
import numba as nb
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

FONT = '/usr/share/fonts/truetype/liberation/LiberationSansNarrow-Bold.ttf'
SPARE = '/usr/share/fonts/truetype/freefont/FreeSansBold.ttf'


def rgb(code):
    return np.array([int(code[i:i + 2], 16) for i in (0, 2, 4)], 'f4') / 255


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def line(distance, width, soft=.005):
    return 1 - step(width / 2 - soft, width / 2 + soft, np.abs(distance))


def rows(d, every):
    """Distance to the nearest of evenly spaced lines."""
    return np.abs((d / every + .5) % 1 - .5) * every


def mix(a, b, t):
    return a + (b - a) * np.asarray(t)[:, None]


@nb.njit(inline='always')
def _ease(q):
    return q * q * q * (q * (q * 6 - 15) + 10)


@nb.njit(parallel=True, fastmath=True, cache=True)
def _noise(g, a, b, c):
    out = np.empty(len(a), np.float32)
    m = g.shape[0] - 1
    for i in nb.prange(len(a)):
        fa, fb, fc = np.floor(a[i]), np.floor(b[i]), np.floor(c[i])
        ia, ib, ic = int(fa), int(fb), int(fc)
        u, v, w = a[i] - fa, b[i] - fb, c[i] - fc
        su, sv, sw = _ease(u), _ease(v), _ease(w)
        s = 0.
        for x in range(2):
            for y in range(2):
                for z in range(2):
                    q = g[(ia + x) & m, (ib + y) & m, (ic + z) & m]
                    s += (su if x else 1 - su) * (sv if y else 1 - sv) * (sw if z else 1 - sw) * (q[0] * (u - x) + q[1] * (v - y) + q[2] * (w - z))
        out[i] = s
    return out


def noise(a, b, c, seed):
    g = np.random.default_rng(seed).normal(size=(64, 64, 64, 3)).astype('f4')
    g /= np.linalg.norm(g, axis=3, keepdims=True)
    f = lambda q: np.ascontiguousarray(q, 'f4')
    return _noise(g, f(a), f(b), f(c))


def text(words, size=260, track=.05):
    try:
        font = ImageFont.truetype(FONT, size)
    except OSError:
        font = ImageFont.truetype(SPARE, size)
    image = Image.new('L', (int(sum(font.getlength(c) + track * size for c in words) + size), int(size * 1.5)))
    draw, x = ImageDraw.Draw(image), size * .3
    for c in words:
        draw.text((x, size * .1), c, fill=255, font=font)
        x += font.getlength(c) + track * size
    b = image.getbbox()
    return image.crop((b[0] - 6, b[1] - 6, b[2] + 6, b[3] + 6))


def star(size=900):
    """The United States' star and bars in one colour, as worn on grey aircraft."""
    image = Image.new('L', (size * 2, size))
    draw = ImageDraw.Draw(image)
    cx, cy, r = size, size / 2, size * .46
    draw.rectangle([cx - 2 * r, cy - r * .30, cx + 2 * r, cy + r * .30], fill=255)
    draw.rectangle([cx - 1.9 * r, cy - r * .20, cx + 1.9 * r, cy - r * .07], fill=0)
    draw.rectangle([cx - 1.9 * r, cy + r * .07, cx + 1.9 * r, cy + r * .20], fill=0)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255)
    points = []
    for i in range(10):
        a, q = np.pi * i / 5 - np.pi / 2, r * (.97 if i % 2 == 0 else .97 * .382)
        points.append((cx + q * np.cos(a), cy + q * np.sin(a)))
    draw.polygon(points, fill=0)
    return image


def hourglass(size=900):
    image = Image.new('L', (size * 2 // 3, size))
    draw = ImageDraw.Draw(image)
    w, h = image.size
    draw.polygon([(0, 0), (w, 0), (w * .56, h / 2), (w, h), (0, h), (w * .44, h / 2)], fill=255)
    return image


def stamp(colour, where, u, v, image, width, ink, strength=1.):
    """Lays a one-colour picture on the points where 'where' holds, u to its right and v up, in metres from its middle."""
    a = np.asarray(image, 'f4') / 255
    h, w = a.shape
    k = w / width
    i = np.where(where & (np.abs(u) < width / 2) & (np.abs(v) < h / k / 2))[0]
    a = ndimage.gaussian_filter(a, k * .003)
    q = ndimage.map_coordinates(a, [h / 2 - v[i] * k - .5, w / 2 + u[i] * k - .5], order=1)[:, None] * strength
    colour[i] = colour[i] * (1 - q) + ink * q
    return len(i)
