"""The labels on a cockpit's switch panels: words, rings and frames in worn white on dark grey."""
import math
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import numpy as np

INK, GROUND = (196, 199, 190), (38, 41, 43)


def corners(place, size):
    """A panel's corners on the sheet, back left and front right, with v upwards"""
    x, y, w, h = place; return (x + 1) / size, 1 - (y + h - 1) / size, (x + w - 1) / size, 1 - (y + 1) / size


def face(w, h, width, depth, draw):
    """One panel, w by h points, for halves of width by depth metres. draw(t, line, ring) gets places in metres from the middle."""
    k = 3; im = Image.new('RGB', (w * k, h * k), GROUND); d = ImageDraw.Draw(im); sx, sy = w * k / (2 * width), h * k / (2 * depth)
    P = lambda a, b: (w * k / 2 + a * sx, h * k / 2 - b * sy)
    font = lambda mm: ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', max(6, round(mm / 1000 * sy * 1.35)))
    def t(a, b, words, mm=4.2, ink=INK): d.text(P(a, b), words, ink, font(mm), 'mm')
    def line(*pts, wide=.0007): d.line([P(*q) for q in pts], INK, max(1, round(wide * sx)))
    def ring(a, b, r, n=10, sweep=270):
        for i in range(n + 1):
            q = math.radians(-sweep / 2 + sweep * i / n); line((a + math.sin(q) * r, b + math.cos(q) * r), (a + math.sin(q) * (r + .0035), b + math.cos(q) * (r + .0035)))
    m = .0028; line((-width + m, -depth + m), (width - m, -depth + m), (width - m, depth - m), (-width + m, depth - m), (-width + m, -depth + m), wide=.0005)
    draw(t, line, ring); return im.resize((w, h), Image.LANCZOS)


def worn(im, seed):
    """Uneven, as after years of hands"""
    a = np.asarray(im).astype(float); g = np.random.default_rng(seed)
    grime = np.asarray(Image.fromarray((g.random((64, 64)) * 255).astype('uint8')).resize(im.size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(6))) / 255.
    fine = np.asarray(Image.fromarray((g.random((im.width // 2, im.width // 2)) * 255).astype('uint8')).resize(im.size, Image.BILINEAR)) / 255.
    return Image.fromarray(np.clip(a * (.82 + .3 * grime + .1 * (fine - .5))[..., None], 0, 255).astype('uint8'))
