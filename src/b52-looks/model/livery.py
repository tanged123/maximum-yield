"""The B-52J's six liveries: base colours, camouflage and markings. paint.py adds panel lines, rivets, dirt and bare metal."""

import numpy as np
from PIL import Image, ImageDraw
from paint import step, rgb, put, line, noise, lay, stamp

DIRT = dict(std=1.0, clean=0.35, boscali=0.8, siop=0.75, sea=0.9, primeva=0.9)
# places in metres: across, up, along; see paint.py
PLANE = dict(
    R=1.75,
    mid=-0.6,
    z=(-21, 27.7),
    axes=[(12.18, -0.58), (10.79, -0.59), (19.41, -0.19), (18.01, -0.24)],
    cowl=[(8.8, 13.75), (8.8, 13.75), (3.4, 8.4), (3.4, 8.4)],
    lap=(-2.2, -1.5, -0.55, 0.55, 1.5, 2.2),
    frame=0.51,
    big=[25.1, 23.2, 21.1, 19.3, 17.2, 14.9, 12.6, 9.6, 6.6, 3.4, 0.6, -1.6, -3.4, -6.2, -9.1, -12.2, -15.2, -18.2],
    LE=[(0, 16.95), (28.2, -4.95)],
    TE=[(0, 6.55), (28.2, -7.95)],
    FLE=[(1.2, -9.15), (8.57, -15.4)],
    FTE=[(1.2, -17.3), (8.57, -18.6)],
    SLE=[(0, -9.5), (7.87, -16.95)],
    STE=[(0, -18.3), (7.87, -18.74)],
    doors=[],
    ns=0.013,
)


def sections(p, kinds, number):
    """The mod has engines and pylons in one mesh: what isn't close to an engine's middle line is a pylon."""
    a = np.abs(p[:, 0])
    inner = a < 15.3
    r = np.minimum(
        np.hypot(a - np.where(inner, 12.18, 19.41), p[:, 1] + np.where(inner, 0.58, 0.19)),
        np.hypot(a - np.where(inner, 10.79, 18.01), p[:, 1] + np.where(inner, 0.59, 0.24)),
    )
    return np.where((kinds == number('cowl')) & ((r > 0.84) | (p[:, 2] < np.where(inner, 8.75, 3.35))), number('pylon'), kinds)


def blob(a, b, c, seed):
    """noise with rounded instead of pointed shapes"""
    e = lambda t: np.floor(t) + (lambda f: f * f * (3 - 2 * f))(t - np.floor(t))
    return noise(e(a), e(b), e(c), seed)


def fields(g, size, seed):
    """two smooth fields over the aircraft as seen from above (fin and sides: from the side)"""
    x, y, z = g['x'], g['y'], g['z']
    h = y * 1.3
    u = (x + h * 0.6) * 0.88 + z * 0.47
    v = -x * 0.47 + z * 0.88 + h * 0.4
    u = u / size + 0.35 * blob(u / size * 2.7, v / size * 2.7, h * 0 + 3, seed + 5)
    v = v / size + 0.35 * blob(u * 2.1, v / size * 2.4, h * 0 + 9, seed + 6)
    f = lambda q: 0.78 * blob(u + q * 13.3, v + q * 7.7, h * 0 + q, seed) + 0.22 * blob(u * 2.6 + q, v * 2.6, h * 0 + q * 2, seed + 1)
    return f(1.0), f(2.0)


def upper(g, edge):
    """1 where the upper colours go: over a wavy line along hull and engines, on wings from above, on the fin"""
    G = g['G']
    z = g['z']
    sf = 0.035
    w = 0.42 * (blob(z / 2.6, g['s'] * 3.0, z * 0 + 1, 51) - 0.5) + 0.16 * (blob(z / 0.9, g['s'] * 3.0, z * 0 + 5, 52) - 0.5)
    a = g['arc']
    t = step(edge - sf, edge + sf, a + w) * G('hull')
    t = np.maximum(t, (g['ny'] > 0) & (G('wing') | G('stab')))
    t = np.maximum(t, (G('fin') | G('pylon')).astype('f4'))
    return np.maximum(t, step(0.12 - sf, 0.12 + sf, g['cy'] + w * 0.5) * G('cowl'))


def camo(g, col, m, base, second, third, size, seed, a=0.55, b=0.60, sf=0.012):
    f1, f2 = fields(g, size, seed)
    put(col, base, m)
    put(col, second, step(a - sf, a + sf, f1) * m)
    if third is not None:
        put(col, third, step(b - sf, b + sf, f2) * m)


def scheme(k, style, g):
    z = g['z']
    n = len(z)
    col = np.empty((n, 3), 'f4')
    G = g['G']
    if style in ('std', 'clean'):
        col[:] = rgb('565f68' if style == 'std' else '5e6871')
        put(col, rgb('4a535c'), (G('hull') & (z > 25.1)) * 0.9)  # radome
    elif style == 'boscali':
        col[:] = rgb('c2c9cc')
        camo(g, col, upper(g, 0.15), rgb('8397a5'), rgb('4e6374'), rgb('a9b6bd'), 5.2, 21, 0.52, 0.62)
    elif style == 'siop':
        col[:] = rgb('e2e3dd')
        camo(g, col, upper(g, 0.45), rgb('a5835c'), rgb('4f6142'), rgb('354732'), 6.0, 31, 0.45, 0.56)
        put(col, rgb('1f2326'), G('hull') & (z > 25.1))
    elif style == 'sea':
        col[:] = rgb('1e2022')
        m = upper(g, 1.35) * ~G('fin')
        camo(g, col, m, rgb('9c7a55'), rgb('4c5e3f'), rgb('33452f'), 6.0, 31, 0.45, 0.56)
    elif style == 'primeva':
        col[:] = rgb('868c8d')
        camo(g, col, upper(g, -0.1), rgb('5e5641'), rgb('3f4d3a'), rgb('2b2d2f'), 4.6, 41, 0.50, 0.60)
    return col


def star(size=600):
    """star and bars as an outline mask"""
    q = 3
    w, h = int(size * 1.95) * q, size * q
    im = Image.new('L', (w, h))
    d = ImageDraw.Draw(im)
    cx, cy, r = w / 2, h / 2, h * 0.47
    d.rectangle([w * 0.01, cy - r * 0.5, w * 0.99, cy + r * 0.5], fill=255)
    d.rectangle([w * 0.01 + h * 0.05, cy - r * 0.42, w * 0.99 - h * 0.05, cy - r * 0.16], fill=0)
    d.rectangle([w * 0.01 + h * 0.05, cy + r * 0.16, w * 0.99 - h * 0.05, cy + r * 0.42], fill=0)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255)
    pts = []
    for i in range(10):
        a = -np.pi / 2 + i * np.pi / 5
        e = r * (0.93 if i % 2 == 0 else 0.93 * 0.382)
        pts.append((cx + e * np.cos(a), cy + e * np.sin(a)))
    d.polygon(pts, fill=0)
    return im.resize((w // q, h // q), Image.LANCZOS)


def marks(style, g, col, old):
    x, y, z, s, a = g['x'], g['y'], g['z'], g['s'], g['arc']
    ax = np.abs(x)
    G = g['G']
    hull = G('hull') & g['outer']
    fin = G('fin')
    sf = g['soft']
    cfg = g['cfg']
    ink = {
        'std': rgb('23292e'),
        'clean': rgb('23292e'),
        'boscali': rgb('1d3354'),
        'siop': rgb('1f2326'),
        'sea': rgb('a8372f'),
        'primeva': rgb('171819'),
    }[style]

    def lab(t, z0, a0, h, c, al=1.0, m=hull, **kw):
        im, w = lay(t, h, **kw)
        stamp(col, m, (z - z0) * s, a - a0, im, w, c, al)

    def flab(t, z0, y0, h, c, al=1.0, **kw):
        im, w = lay(t, h, **kw)
        stamp(col, fin, (z - z0) * g['fs'], y - y0, im, w, c, al)

    IP = lambda q, v: np.interp(v, *np.array(cfg[q]).T)
    # walkways and small warnings on the wings, as everywhere on big aircraft
    up = G('wing') & (g['ny'] > 0.3)
    L, Q = g['le'], g['te']
    pale = ink if style != 'sea' else rgb('1f2326')
    for q0 in (0.17, 0.70):
        put(col, pale, line((L - z) - (L - Q) * q0, 0.05, sf) * up * (ax > 2.2) * (ax < 20) * 0.7)
    im, w = lay('NO STEP', 0.12)
    for aa in np.arange(3.5, 26, 3.1):
        for q0, o in ((0.17, 0.16), (0.74, 0)):
            zc = IP('LE', aa) - (IP('LE', aa) - IP('TE', aa)) * q0
            stamp(col, up, (ax - aa) * s, (z - zc - o) + 0.77 * (ax - aa), im, w, pale, 0.8)
    red = rgb('b8342c')
    # vents of the jammers at the tail and the ports of the flare launchers
    for z0 in (-17.2, -18.15, -18.85):
        put(col, rgb('1c1f21'), (np.abs(z - z0) < 0.24) & (a > 0.9) & (a < 1.9) & hull & (ax > 0.2))
    lab('RESCUE', 19.9, 1.35, 0.09, rgb('d8a024') if style in ('sea', 'std', 'clean') else red)
    lab('NO PUSH', 4.0, -1.7, 0.10, pale if style != 'sea' else rgb('8a8f8c'), 0.8)
    if style in ('std', 'clean'):
        blue, white = rgb('2746a0'), rgb('d5d9da')
        put(col, blue, step(8.0 - sf, 8.0 + sf, y) * fin)
        put(col, white, line(y - 7.96, 0.05, sf) * fin)
        flab('BARKSDALE', -16.75, 8.2, 0.22, white, track=0.08)
        for dx, c in ((0.05, rgb('aab2b7')), (0, ink)):
            flab('LA', -15.6, 3.95 - dx, 1.0, c, track=0.08)
        flab('2D BW', -15.45, 3.0, 0.36, ink)
        flab('AF60 0001', -15.45, 2.55, 0.26, ink)
        im = star()
        stamp(col, hull, (z + 4.6) * s, a - 0.35, im, 1.75, ink, 0.75)
        for sd in (-1, 1):
            stamp(
                col,
                (up if sd < 0 else G('wing') & (g['ny'] < -0.3)) & (x * sd > 0),
                (ax - 22.4) * s,
                (z - (IP('LE', 22.4) + IP('TE', 22.4)) / 2) + 0.63 * (ax - 22.4),
                im,
                2.6,
                ink,
                0.7,
            )
        lab('USAF', 0.4, 0.35, 0.62, ink, 0.75)
        lab('0001', 20.3, 0.15, 0.42, ink)
        # nose art, wing badge and number come from the mod's own paint
        bg = np.array([102, 110, 118], 'f4') / 255
        d = np.abs(old - bg).max(1)
        m = hull & (z > 22.61) & (z < 25.0) & (a > -1.7) & (a < 1.2)
        t = step(0.09, 0.16, d) * m
        put(col, old, t)
        m = fin & (y > 5.7) & (y < 6.7)
        put(col, old, step(0.07, 0.13, d) * m)
    elif style == 'boscali':
        navy, gold, white = rgb('1d3354'), rgb('d9a441'), rgb('e8eaea')
        put(col, navy, step(7.55 - sf, 7.55 + sf, y) * fin)
        put(col, gold, step(7.36 - sf, 7.36 + sf, y) * step(7.48 + sf, 7.48 - sf, y) * fin)
        flab('BOSCALI', -16.55, 7.95, 0.34, white, track=0.1)
        flab('BC', -15.6, 3.95, 1.05, navy, track=0.05)
        flab('BAF 052', -15.45, 2.85, 0.32, navy)
        lab('BOSCALI AIR FORCE', -4.6, 0.75, 0.50, navy, track=0.1)
        lab('052', 20.6, -0.1, 0.42, navy)
    elif style == 'siop':
        yel = rgb('d9b23c')
        flab('60001', -15.75, 4.05, 0.55, ink, track=0.08)
        put(col, yel, step(7.95 - sf, 7.95 + sf, y) * step(8.22 + sf, 8.22 - sf, y) * fin)
        lab('U.S. AIR FORCE', 16.9, 1.02, 0.36, ink, track=0.1)
        lab('0001', 20.7, -0.15, 0.34, ink)
        im = star()
        stamp(col, hull, (z + 4.6) * s, a - 0.15, im, 1.7, ink, 0.9)
    elif style == 'sea':
        flab('60001', -15.75, 4.05, 0.55, ink, track=0.08)
        put(col, ink, step(7.95 - sf, 7.95 + sf, y) * step(8.22 + sf, 8.22 - sf, y) * fin)
        flab('DIAMOND LIL', -15.35, 3.2, 0.24, rgb('b9b7ab'))
        lab('0001', 20.7, -0.1, 0.34, ink)
        for i in range(24):  # one bomb for every mission flown
            zc = 18.9 - (i % 12) * 0.24
            ac = 0.45 - (i // 12) * 0.36
            b = np.hypot((z - zc) / 0.055, np.maximum(np.abs(a - ac) - 0.06, 0) / 0.055)
            f = (np.abs(z - zc) < 0.05) & (np.abs(a - ac - 0.125) < 0.025)
            put(col, rgb('b9b7ab'), ((b < 1) | f) & hull)
    elif style == 'primeva':
        red, white = rgb('9c2f2a'), rgb('d8d6cc')
        put(col, red, step(7.62 - sf, 7.62 + sf, y) * fin)
        put(col, white, line(y - 7.55, 0.07, sf) * fin)
        flab('52', -15.65, 3.95, 1.15, white, track=0.04)
        flab('PRIMEVA', -15.4, 2.85, 0.30, white, track=0.08)
        lab('52', 20.5, 0.0, 0.6, white)
        lab('PRIMEVA AIR ARM', -4.6, 0.55, 0.42, white, 0.9, track=0.1)
