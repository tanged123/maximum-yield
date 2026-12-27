"""Paints a plane by the place on it, in metres, so that lines run on from part to part: paint.py <plane>
Writes colour (full size), relief and gloss (half size) to the work folder as <plane>_{col,naval,wear,nrm,msk}.png"""

import os
import sys
import pickle
import re
import subprocess
import numpy as np
from load import WORK
from multiprocessing import Pool
from scipy import ndimage as nd
from PIL import Image, ImageDraw, ImageFont
from covers import PANEL
from prep import K, load_plane

Image.MAX_IMAGE_PIXELS = None
SRC = WORK + '/'
I = lambda name: [a for a, _ in K].index(name)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i : i + 2], 16) for i in (0, 2, 4)], 'f4') / 255


def put(c, to, m):
    m = np.asarray(m, 'f4')[:, None]
    c += (np.asarray(to, 'f4') - c) * m


def line(d, w, soft):
    return 1 - step(w / 2 - soft / 2, w / 2 + soft / 2, np.abs(d))


def rep(d, every):
    return np.abs((d + every / 2) % every - every / 2)


def box(a, b, cx, cy, w, h, r):
    qx = np.abs(a - cx) - w / 2 + r
    qy = np.abs(b - cy) - h / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


_g = {}


def noise(a, b, c, seed):
    if seed not in _g:
        _g[seed] = np.random.default_rng(seed).random((48, 48, 48)).astype('f4')
    return nd.map_coordinates(_g[seed], [a % 48, b % 48, c % 48], order=1, mode='grid-wrap')


def font(style, size):
    f = subprocess.run(['fc-match', '-f', '%{file}|%{index}', f'Inter Display:style={style}'], capture_output=True, text=True).stdout.split('|')
    return ImageFont.truetype(f[0], size, index=int(f[1]) & 0xFFFF)


def text(t, style='Bold', size=260, track=0.02, slant=0.0, squeeze=1.0):
    f = font(style, size)
    im = Image.new('L', (int(sum(f.getlength(c) + track * size for c in t) + size), int(size * 1.4)))
    d = ImageDraw.Draw(im)
    x = size * 0.4
    for c in t:
        d.text((x, size * 0.1), c, fill=255, font=f)
        x += f.getlength(c) + track * size
    if slant:
        im = im.transform(
            (im.width + int(size * abs(slant)), im.height), Image.AFFINE, (1, slant, -slant * size * 1.2 if slant > 0 else 0, 0, 1, 0), Image.BICUBIC
        )
    im = im.crop(im.getbbox())
    return im.resize((max(1, int(im.width * squeeze)), im.height), Image.LANCZOS)


P = {
    'e9': dict(
        R=1.95,
        mid=0.35,
        z=(-21, 20.7),
        axes=[(9.95, -1.5), (15.75, -0.8)],
        cowl=[(0, 5.1), (-4.4, 0.6)],
        lap=(-1.75, -0.55, 0.75, 2.0),
        frame=0.51,
        big=[17, 14.5, 11.8, 8.9, 5.4, 3, -1, -4, -7.2, -10, -12.6, -15.4, -18.5],
        LE=[(0, 8.1), (22.5, -8)],
        TE=[(0, -3.2), (7.4, -4.2), (12, -5.4), (22, -10.9)],
        FLE=[(2, -12.6), (3.1, -14.6), (9.5, -19.5)],
        FTE=[(2, -19.6), (9.5, -21.7)],
        SLE=[(0, -15.2), (7.3, -21)],
        STE=[(0, -20.8), (7.3, -23)],
        doors=[],
        ns=0.012,
    ),
    'p5': dict(
        R=2.0,
        mid=0.0,
        z=(-20.5, 16.9),
        axes=[(4.95, -1.8)],
        cowl=[(-1.1, 3.8)],
        lap=(-1.9, -0.75, 0.95, 2.2),
        frame=0.51,
        big=[15.1, 13.3, 11.5, 9.1, 6.4, 3.4, 0.2, -2.2, -4.6, -7.6, -10.4, -13.3, -16.4],
        LE=[(0, 4.7), (3, 1.95), (5, 0.4), (15.8, -5.4), (18.5, -7.4)],
        TE=[(0, -4.4), (5, -4.7), (16, -7.4), (18.5, -8.6)],
        FLE=[(1.5, -12.6), (2.6, -14.1), (3.6, -15.8), (8.7, -20.2)],
        FTE=[(1.4, -18.7), (8.7, -21.8)],
        SLE=[(0, -16), (7.2, -21.1)],
        STE=[(0, -20.6), (7.2, -22.1)],
        doors=[
            (12.45, 0.18, 0.86, 1.75, 0),
            (-13.2, 0.25, 0.78, 1.65, 0),
            (1.15, 0.62, 0.5, 0.95, 0),
            (-9.2, -1.25, 1.2, 0.8, 1),
            (8.6, -1.35, 1.1, 0.7, -1),
        ],
        ns=0.010,
    ),
    'yal': dict(
        R=3.25,
        mid=0.0,
        z=(-33.5, 32.9),
        axes=[(11.7, -3.45), (20.7, -2.5)],
        cowl=[(4.03, 11.0), (-4.9, 2.05)],
        lap=(-3.6, -2.0, -0.4, 1.35, 3.0),
        frame=0.62,
        big=[30.2, 27.4, 23.6, 19.8, 15.6, 11.6, 7, 2.6, -1.5, -5.5, -9.6, -13.6, -17.4, -21.5, -25.4, -28.5],
        LE=[(0, 16.5), (31.2, -11.3), (32.3, -14.4)],
        TE=[(0, -1.2), (10, -3.5), (14, -4.4), (31, -14.9), (32.3, -16.2)],
        FLE=[(3.4, -20.4), (8.9, -27.9), (13, -31.5)],
        FTE=[(3.4, -31.8), (13, -35.5)],
        SLE=[(0, -21), (10.6, -33.4)],
        STE=[(0, -30.1), (10.6, -34.6)],
        doors=[
            (21.6, 0.25, 1.15, 2.0, 0),
            (9.9, 0.25, 1.15, 2.0, 0),
            (-6.9, 0.25, 1.15, 2.0, 0),
            (-24.9, 0.3, 1.1, 1.95, 0),
            (24.2, 2.9, 0.8, 1.35, -1),
            (-13.3, -1.9, 2.7, 1.7, 1),
            (14.5, -2.05, 2.7, 1.75, 1),
        ],
        ns=0.013,
    ),
}


WING_ROOT = {'e9': 2.1, 'p5': 1.85, 'yal': 2.9}  # where the hull ends and the underside of the wing begins
# half length along the aircraft and centre of the main gear, and how far out it reaches: no round plates there
GEAR = {'e9': (1.2, -1.0, 6.5), 'p5': (1.0, -2.45, 4.4), 'yal': (2.0, 2.97, 6.2)}


def cz(k):
    return {'e9': -11.0, 'p5': -11.0, 'yal': -19.0, 'b52': -99.0}[k]


def kit(k):
    """The B-52J's outlines, colours and markings are in ../../b52-looks/model/livery.py, which must be on the path."""
    if k != 'b52':
        return None
    import livery

    P[k] = livery.PLANE
    return livery


_H = {}


def half(k, z):
    """half the hull's width at this place"""
    if k not in _H:
        d = load_plane(k)[0]
        p = np.concatenate([v[:, :3] for n, (v, *_) in d.items() if K[0][1] and re.search(K[0][1], n) and 'bay' not in n and len(v)])
        g = np.arange(p[:, 2].min(), p[:, 2].max(), 0.5)
        w = np.array([np.abs(p[(np.abs(p[:, 2] - q) < 1.0) & (p[:, 1] > -1) & (p[:, 1] < 1), 0]).max(initial=0.3) for q in g])
        _H[k] = (g, nd.gaussian_filter1d(w, 1.5))
    return np.interp(z, *_H[k])


def scheme(k, style, g):
    """base colour of the skin, and marks that go on top"""
    z, x, y, s, a = g['z'], g['x'], g['y'], g['s'], g['arc']
    n = len(z)
    col = np.empty((n, 3), 'f4')
    G = g['G']
    sf = g['soft']
    root = g['root']
    if k == 'p5':
        a = g['cfg']['R'] * np.arcsin(
            np.clip((y - g['cfg']['mid']) / half(k, z), -1, 1)
        )  # by height, so that flat plates at the tail match their neighbours
    G0 = G
    G = lambda q: (G0(q) | root) if q == 'fin' else (G0(q) & ~root) if q == 'hull' else G0(q)
    if k == 'e9':
        top, low = rgb('77838d'), rgb('a7afb4')
        col[:] = low
        wavy = 0.10 * np.sin(z * 0.9) + 0.06 * np.sin(z * 2.3 + 1)
        t = step(-0.62, -0.38, a + wavy) * G('hull')
        t = np.maximum(t, G('fin') | G('strut'))
        up = (g['ny'] > 0.0) & (G('wing') | G('stab'))
        t = np.maximum(t, up)
        put(col, top, t)
        put(col, rgb('5c6872'), step(0.55, 0.85, noise(x / 3.1, y / 3.1, z / 3.1, 5)) * t * 0.35)
    elif k == 'p5' and style == 'naval':
        top, mid, low = rgb('33434f'), rgb('60717d'), rgb('c3c8c8')
        col[:] = low
        w = 0.10 * np.sin(z * 0.7) + 0.05 * np.sin(z * 1.9 + 2)
        h = G('hull')
        put(
            col,
            mid,
            np.maximum(step(-0.95, -0.7, a + w) * h, (G('fin') | ((g['ny'] > 0) & (G('wing') | G('stab'))) | G('pylon') | (G('cowl') & (y > -1.9)))),
        )
        put(
            col,
            top,
            np.maximum(
                step(0.55, 0.95, a + w) * h, np.maximum(step(4.2, 3.0, y + 0.2 * np.sin(z * 2)) * G('fin'), (g['ny'] > 0) & (G('wing') | G('stab')))
            ),
        )
    elif k == 'p5':
        col[:] = rgb('b3babe')
        h = G('hull')
        put(
            col,
            rgb('87949c'),
            np.maximum.reduce(
                [step(0.99 - sf, 0.99 + sf, a) * h, G('fin') * step(1.86 + sf, 1.86 - sf, y), (g['ny'] > 0.0) & (G('wing') | G('stab'))]
            ),
        )
    else:
        col[:] = rgb('9fa8ae')
        h = G('hull')
        edge = -0.62
        up = step(edge - sf, edge + sf, a)
        put(col, rgb('d6d9d9'), np.maximum(up * h, G('fin')))
        put(col, rgb('959fa6'), (g['ny'] > 0) & (G('wing') | G('stab')))
        for lo, hi, c in ((edge - 0.02, edge + 0.30, '1d3354'), (edge + 0.345, edge + 0.395, 'd9a441')):
            put(col, rgb(c), step(lo - sf, lo + sf, a) * step(hi + sf, hi - sf, a) * h)
    return col


def stamp(col, mask, u, v, im, width, color=None, alpha=1.0):
    a = np.asarray(im, 'f4') / 255
    h, w = a.shape[:2]
    q = w / width
    i = np.flatnonzero(mask & (np.abs(u) < width / 2) & (np.abs(v) < h / q / 2))
    if not len(i):
        return
    X = [h / 2 - v[i] * q - 0.5, w / 2 + u[i] * q - 0.5]
    if color is None:
        c = np.stack([nd.map_coordinates(a[..., j], X, order=1) for j in range(4)], 1)
        m = c[:, 3:] * alpha
        col[i] = col[i] * (1 - m) + c[:, :3] * m
    else:
        m = nd.map_coordinates(a, X, order=1)[:, None] * alpha
        col[i] = col[i] * (1 - m) + color * m


def emblem():
    """The P-5's shark, a picture with a clear background that isn't in this repository."""
    return Image.open(os.path.join(os.environ['POEING_WORK'], 'emblem.png'))


T = {}


def T_(*a, **k):
    q = (a, tuple(k.items()))
    if q not in T:
        im = text(*a, **k)
        f = max(1, im.height / (k.get('px', 150)))
        T[q] = im
    return T[q]


def lay(t, h, *a, **k):
    im = text(t, *a, **k)
    return im, h * im.width / im.height


def marks(k, style, g, col):
    z, y, s, a, ax = g['z'], g['y'], g['s'], g['arc'], np.abs(g['x'])
    G = g['G']
    hull = G('hull') & g['outer']
    fin = G('fin') | g['root']
    u = lambda z0: (z - z0) * s
    uf = lambda z0: (z - z0) * g['fs']
    navy, gold, ink, white, red = rgb('1d3354'), rgb('d9a441'), rgb('2e3840'), rgb('e8eaea'), rgb('b8342c')
    sf = g['soft']

    def lab(t, z0, a0, h, c, al=1.0, side=0, **kw):
        im, w = lay(t, h, **kw)
        stamp(col, hull & ((s == side) if side else True), u(z0), a - a0, im, w, c, al)

    def flab(t, z0, y0, h, c, al=1.0, lean=0.0, **kw):
        im, w = lay(t, h, **kw)
        stamp(col, fin, uf(z0) + lean * (y - y0) * g['fs'], y - y0, im, w, c, al)

    if k == 'yal':
        lab('BOSCALI AIR FORCE', 13.9, 1.15 + 0.75, 0.98, navy, track=0.10, squeeze=1.1)
        lab('00-0001', 25.3, -0.02 + 0.35, 0.34, navy)
        lab('AIRBORNE LASER', -11.4, 0.72, 0.42, navy, track=0.12)
        band = step(11.95 - sf, 11.95 + sf, y) * fin
        put(col, navy, band)
        put(col, gold, step(11.73 - sf, 11.73 + sf, y) * step(11.87 + sf, 11.87 - sf, y) * fin)
        flab('BOSCALI', -33.15, 12.42, 0.34, white, track=0.1)
        flab('ED', -29.75, 8.6, 1.55, navy)
        flab('AF 00-001', -29.2, 7.35, 0.42, navy)
        # laser warning behind the turret
        q = hull & (z > 29.3) & (z < 29.75)
        put(col, rgb('d8a024'), q)
        put(col, rgb('1b1d1f'), q & (((a * 1.0 + (z) * 1.0) % 0.5) < 0.25))
        lab('DANGER   LASER APERTURE', 27.7, -1.75, 0.13, red)
        lab('KEEP CLEAR 100 M', 27.7, -1.98, 0.10, ink)
        # upper deck windows
        w = hull & (a > 3.0) & (a < 4.6)
        d = box(rep(z - 21.95, 0.52), a, 0, 3.72, 0.24, 0.36, 0.10)
        q = w & (z > 19.6) & (z < 23.4)
        put(col, rgb('14191e'), step(sf, -sf, d) * q)
        put(col, rgb('9aa3a8'), line(d - 0.03, 0.03, sf) * q)
    if k == 'p5' and style != 'naval':
        lab('BOSCALI MARITIME FORCE', 1.4 + 0.35, 0.72 + 0.75, 0.52, navy, track=0.08)
        lab('268', 14.55, -0.55, 0.34, navy)
        put(col, navy, step(7.35 - sf, 7.35 + sf, y) * fin)
        put(col, gold, step(7.2 - sf, 7.2 + sf, y) * step(7.29 + sf, 7.29 - sf, y) * fin)
        flab('268', -20.35, 7.85, 0.42, white)
        flab('BM', -19.45, 6.35, 0.9, ink, squeeze=0.9)
        flab('P-5  170268', -17.4, 2.55, 0.17, ink)
        stamp(col, fin, z + 18.0, y - 4.5, emblem(), 2.9)  # swims forward on both sides
        d = y - (3.05 + 0.14 * (z + 17.4))
        put(col, navy, step(-0.13 - sf, -0.13 + sf, d) * step(0.13 + sf, 0.13 - sf, d) * fin)
        put(col, gold, step(-0.21 - sf, -0.21 + sf, d) * step(-0.16 + sf, -0.16 - sf, d) * fin)
    if k == 'p5' and style == 'naval':
        lab('NAVY', -8.8, 0.55, 0.5, rgb('aeb9bf'), track=0.1)
        lab('9', 14.55, -0.4, 0.36, rgb('aeb9bf'))
        flab('PC', -19.5, 6.4, 0.66, rgb('aeb9bf'))
        flab('BDF 009', -18.9, 5.35, 0.24, rgb('aeb9bf'))
    ink2 = ink if style != 'naval' else rgb('8d9aa3')
    if k != 'e9':
        up = G('wing') & (g['ny'] > 0.3)
        L = g['le']
        Q = g['te']
        for q0 in (0.17, 0.70):
            put(col, ink2, line((L - z) - (L - Q) * q0, 0.05, sf) * up * (ax > (3.1 if k == 'p5' else 4.6)) * (ax < (9 if k == 'p5' else 17)) * 0.75)
        im, w = lay('NO STEP', 0.12)
        for aa in np.arange(4.0, 16 if k == 'p5' else 29, 3.1):
            for q0, o in ((0.17, 0.16), (0.76, 0)):
                lz = np.interp(aa, *np.array(g['cfg']['LE']).T)
                tz = np.interp(aa, *np.array(g['cfg']['TE']).T)
                z0 = lz - (lz - tz) * q0
                slope = 0.5 if k == 'p5' else 0.85
                stamp(col, up, (ax - aa) * s, (z - z0 - o) + slope * (ax - aa), im, w, ink2, 0.8)
        t, wd = ('BM 268', 0.95) if k == 'p5' else ('BAF 001', 1.5)
        im, w = lay('NAVY' if style == 'naval' else t, wd)
        x0 = 12.9 if k == 'p5' else 25.6
        lz = np.interp(x0, *np.array(g['cfg']['LE']).T)
        tz = np.interp(x0, *np.array(g['cfg']['TE']).T)
        sl = 0.55 if k == 'p5' else 0.75
        stamp(
            col,
            (G('wing') & (g['ny'] > 0.3) & (g['x'] > 0)),
            (ax - x0),
            (z - (lz + tz) / 2) + sl * (ax - x0),
            im,
            w,
            ink if style != 'naval' else rgb('8d9aa3'),
        )
        for zc, a0, w0, h0, sd in g['cfg']['doors']:
            m = hull & ((s == sd) if sd else True)
            d = box(z, a, zc, a0, w0 + 0.13, h0 + 0.13, 0.17)
            put(col, ink2, line(d, 0.035, sf) * m * 0.85)
            im, w = lay('EXIT' if h0 > 1.2 and w0 < 1.3 else 'RESCUE' if h0 < 1.2 and a0 > 0 else 'CARGO DOOR', 0.08)
            stamp(col, m, (z - zc) * s, a - a0 - h0 / 2 - 0.18, im, w, red, 0.95)
            if h0 > 1.2 and w0 < 1.3:
                put(col, rgb('14191e'), step(sf, -sf, box(z, a, zc, a0 + h0 * 0.2, 0.22, 0.32, 0.09)) * m)
        # engine stripe
        ck = G('cowl') & g['cout']
        put(col, red, line(g['cf'] - 0.27, 0.045, sf * 1) * ck * 0.9)
        im, w = lay('DANGER', 0.13)
        stamp(col, ck, (g['cf'] - 0.95) * -g['cs'], (g['cy'] + 0.0), im, w, red)


def one(job):
    k, styles, i0, i1 = job
    own_ = kit(k)
    D = _D
    cfg = P[k]
    sl = slice(i0, i1)
    p = D['p'][sl].astype('f4')
    nn = D['n'][sl].astype('f4') / 127
    own = D['o'][sl]
    kd = D['kinds'][own]
    if k == 'e9':  # the radome's legs belong to the hull's section, but aren't a tube
        kd = np.where((kd == I('hull')) & (p[:, 1] > 2.32) & (np.abs(p[:, 2] + 5.5) < 4), I('strut'), kd)
    panel = np.zeros(len(p), bool)
    if k in PANEL:  # the gear's doors are part of the skin they close, and the P-5's hull runs a little way out under the wing
        panel = np.isin(own, [i for i, name in enumerate(D['names']) if PANEL[k].match(str(name))])
        out = (np.abs(p[:, 0]) > WING_ROOT[k]) & (np.abs(nn[:, 1]) > 0.6)
        kd = np.where(panel, np.where(out, I('wing'), I('hull')), kd)
        if k == 'p5':
            kd = np.where((kd == I('hull')) & out & (p[:, 2] > -5) & (p[:, 2] < 5), I('wing'), kd)
    if own_:
        kd = own_.sections(p, kd, I)
    x, y, z = p.T
    nx, ny, nz = nn.T
    s = np.where(x < 0, -1, 1).astype('f4')
    ax = np.abs(x)
    n = len(x)
    G = lambda q: kd == I(q)
    hull = G('hull')
    d = np.arctan2(ax, y - cfg['mid'])
    arc = (np.pi / 2 - d) * cfg['R']
    soft = cfg['ns']
    g = dict(x=x, y=y, z=z, ny=ny, s=s, arc=arc, G=G, soft=soft, cfg=cfg, outer=nx * s > -0.3, fs=np.where(nx < 0, -1, 1))
    g['root'] = hull & (z < cz(k)) & (y > cfg['mid'] + cfg['R'] * 0.93) & (ax < 0.75)
    IP = lambda q, v: np.interp(v, *np.array(cfg[q]).T).astype('f4')
    wing, fin, stab, cowl, pyl, door = G('wing'), G('fin'), G('stab'), G('cowl'), G('pylon'), G('door')
    le = np.where(wing, IP('LE', ax), np.where(stab, IP('SLE', ax), IP('FLE', y)))
    te = np.where(wing, IP('TE', ax), np.where(stab, IP('STE', ax), IP('FTE', y)))
    g['le'], g['te'] = le, te
    foil = wing | stab | fin
    ch = (le - z) / np.maximum(le - te, 0.3)
    span = np.where(fin, y, ax)
    # engines
    j = np.argmin([np.abs(ax - a0) for a0, _ in cfg['axes']], 0)
    A = np.array(cfg['axes'], 'f4')[j]
    C = np.array(cfg['cowl'], 'f4')[j]
    ex, ey = ax - A[:, 0], y - A[:, 1]
    er = np.hypot(ex, ey)
    ea = np.arctan2(ex, ey)
    cf = (C[:, 1] - z) / (C[:, 1] - C[:, 0])
    cout = (nx * s * ex + ny * ey) / np.maximum(er, 1e-3) > -0.12
    g.update(cf=cf * (C[:, 1] - C[:, 0]), cout=cout, cy=ey, cs=np.where(ex * s < 0, -1, 1))
    # ------ relief (metres) and where dirt gathers
    H = np.zeros(n, 'f4')
    seam = np.zeros(n, 'f4')
    riv = np.zeros(n, 'f4')
    dz = np.min([np.abs(z - b) for b in cfg['big']], 0)
    hs = hull & g['outer']
    lap = np.min([np.abs(arc - l) for l in cfg['lap']], 0)
    seam = np.maximum(seam, line(dz, 0.014, soft) * hs)
    seam = np.maximum(seam, 0.8 * line(lap, 0.012, soft) * hs)
    dot = lambda along, across, w: (np.hypot(rep(along, 0.062), across) < w).astype('f4')
    r0 = 0.011
    riv = np.maximum(riv, np.maximum(dot(arc, np.abs(dz) - 0.045, r0), dot(z, np.abs(lap) - 0.04, r0)) * hs)
    fr = rep(z - 0.1, cfg['frame'])
    riv = np.maximum(riv, 0.75 * dot(arc, fr, r0 * 0.9) * hs)
    st = rep(arc - 0.2, 0.36)
    riv = np.maximum(riv, 0.55 * dot(z, st, r0 * 0.85) * hs)
    H += (
        -0.0016
        * np.exp(-((rep(z - 0.1 + cfg['frame'] / 2, cfg['frame']) / (cfg['frame'] * 0.33)) ** 2))
        * np.exp(-((rep(arc - 0.2 + 0.18, 0.36) / 0.13) ** 2))
        * hs
    )  # skin sinks a little between frames
    rib = 0.95 if k != 'yal' else 1.25
    dr = rep(span - 0.4, rib)
    seam = np.maximum(seam, 0.75 * line(dr, 0.012, soft) * foil * (ch > 0.13) * (ch < 0.98))
    riv = np.maximum(riv, 0.8 * dot(z, np.abs(dr) - 0.045, r0) * foil * (ch > 0.13))
    riv = np.maximum(riv, 0.5 * dot(z, rep(span - 0.4 + rib / 2, rib), r0 * 0.9) * foil * (ch > 0.13) * (ch < 0.72))
    for q in (0.14, 0.42, 0.70):
        dc = (ch - q) * np.maximum(le - te, 0.3)
        seam = np.maximum(seam, line(dc, 0.014, soft) * foil)
        riv = np.maximum(riv, 0.8 * dot(span, np.abs(dc) - 0.045, r0) * foil)
    # access plates under the wing
    under = wing & (ny < 0)
    if k in GEAR:
        half_length, middle, reach = GEAR[k]
        plate_x = np.round((ax - 0.4 - rib / 2) / rib) * rib + 0.4 + rib / 2  # centre of the plate that is nearest
        plate_z = IP('LE', plate_x) - 0.42 * (IP('LE', plate_x) - IP('TE', plate_x)) - 0.35
        under &= (np.abs(plate_z - middle) > half_length) | (plate_x > reach)
    dd = np.abs(np.hypot(rep(ax - 0.4 - rib / 2, rib), ((ch - 0.42) * np.maximum(le - te, 0.3) - 0.35) * 0.72) - 0.16)
    seam = np.maximum(seam, 0.8 * line(dd, 0.012, soft) * under)
    riv = np.maximum(
        riv, 0.7 * (np.abs(dd - 0.03) < 0.010) * (rep(np.arctan2(rep(ax - 0.4 - rib / 2, rib), 1e-3 + (ch - 0.42) * 4) * 0.2, 0.05) < 0.009) * under
    )
    # doors and hatches
    dl = np.zeros(n, 'f4')
    for zc, a0, w0, h0, sd in cfg['doors']:
        m = hs & ((s == sd) if sd else True)
        b = box(z, arc, zc, a0, w0, h0, 0.12)
        dl = np.maximum(dl, line(b, 0.022, soft) * m)
        riv = np.where((b < 0.0) & m, 0, riv)
    rg = np.random.default_rng(7)
    for _ in range(34):
        zc = rg.uniform(cfg['z'][0] + 4, cfg['z'][1] - 3)
        a0 = rg.choice([-2.4, -1.5, -1.2, -0.2, 1.4]) * cfg['R'] / 2
        sd = rg.choice([-1, 1])
        w0, h0 = rg.choice([0.3, 0.45, 0.65]), rg.choice([0.22, 0.32, 0.45])
        b = box(z, arc, zc, a0, w0, h0, 0.05)
        m = hs & ((s == sd) | (k == 'e9'))
        seam = np.maximum(seam, 0.75 * line(b, 0.012, soft) * m)
        riv = np.where(m & (b < 0.02), 0, riv)
        riv = np.maximum(riv, 0.8 * (np.abs(b + 0.03) < r0) * (rep(z + arc, 0.07) < r0 * 1.2) * m)
    seam = np.maximum(seam, dl)
    # cowl: split line, bands, latches
    cw = cowl & cout
    depth = cf * (C[:, 1] - C[:, 0])
    en = np.zeros(n, 'f4')
    for q in (0.075, 0.36, 0.66):
        en = np.maximum(en, line((cf - q) * (C[:, 1] - C[:, 0]), 0.014, soft))
        riv = np.maximum(riv, 0.8 * dot(ea * 1.1, np.abs((cf - q) * (C[:, 1] - C[:, 0])) - 0.04, r0) * cw)
    en = np.maximum(en, line((np.pi - np.abs(ea)) * er, 0.016, soft) * (cf > 0.075))
    en = np.maximum(en, 0.7 * line(rep(ea, np.pi / 3) * er, 0.011, soft) * (cf > 0.36))
    seam = np.maximum(seam, en * cw)
    if k == 'yal':  # its doors lie on the skin without a gap, so the gap is painted
        seam = np.maximum(seam, D['rim'][sl])
    H += -0.0045 * seam + 0.0011 * riv
    # ------ colours
    old = D['old'][sl].astype('f4') / 255 if 'old' in D else None
    skin = hull | foil | cowl | pyl | door | G('strut')
    # the E-9's right gear doors share the left ones' place on the sheet, so its dirt is the same on both sides
    X, S = (ax, np.ones_like(s)) if k == 'e9' else (x, s)
    n1 = noise(X / 1.1, y / 1.1, z / 1.1, 1)
    n2 = noise(X / 0.21, y / 0.21, z / 0.21, 2)
    streak = noise(z * 0.28, arc * 7.0, S * 3, 3)
    wst = noise(ax * 6.0, z * 0.35, S * 2 + 3, 4)
    panel = np.searchsorted(np.sort(cfg['big']), z) * 7 + np.searchsorted(np.sort(cfg['lap']), arc) + (S > 0) * 400
    pw = np.floor((span - 0.4) / rib + 0.5) * 5 + np.searchsorted([0.14, 0.42, 0.70], ch) + (ny > 0) * 300 + (S > 0) * 600 + kd * 31
    tint = np.random.default_rng(3).normal(0, 1, 5000)[(np.where(foil, pw, panel)).astype(int) % 5000].clip(-1.6, 1.6) * (foil | hull)
    grime = np.array([0.17, 0.155, 0.135], 'f4')
    res = {}
    lipd = 0.055 if k != 'yal' else 0.05
    lip = cowl & (cf < 0.075) & (cf > -0.2)
    edge = foil & (ch < np.where(fin, 0.03, 0.045)) & (ch > -0.3)
    if own_:
        edge = edge & False  # painted leading edges
    hot = cowl & ({'e9': cf > 0.90, 'p5': (cf > 0.89), 'yal': cf > 0.72, 'b52': cf > 9}[k])
    inner = cowl & ~cout & ~lip
    for name in styles:
        wild = name[:4] == 'wear'
        style = (name[4:] or 'std') if wild else name
        col = (own_ or sys.modules[__name__]).scheme(k, style, g)
        if k == 'e9':
            r = old / np.array([166, 172, 177], 'f4') * 255
            lum = r.mean(1)
            sat = np.ptp(old, axis=1)
            lum, sat = np.where(panel, D['plain'], lum), np.where(panel, 0, sat)  # the old doors were a shade darker
            plain = (lum > 0.62) & (sat < 0.12)
            keep = np.where(plain, 1, 0)
            col *= np.clip(lum, 0.55, 1.12)[:, None]
            put(col, old, ((sat >= 0.12) | (lum <= 0.55)) & skin)  # marks and dark parts of the old paint stay
        if own_:
            own_.marks(style, g, col, old)
        else:
            marks(k, style, g, col)
        dirt = own_.DIRT[style] if own_ else 1.0 if k != 'yal' else 0.75
        col *= (1 + (0.034 if own_ else 0.022) * tint + 0.05 * dirt * (n1 - 0.5) + 0.045 * dirt * (n2 - 0.5))[:, None]
        put(col, grime, np.clip(seam * (0.46 if style != 'naval' else 0.7), 0, 1) * skin)
        put(col, grime, riv * 0.26 * skin)
        put(
            col,
            grime,
            np.clip(
                dirt * (0.20 * step(-0.4, -1.6, arc / cfg['R'] * 2) + 0.24 * step(0.55, 0.95, streak) * step(1.6, -0.6, arc / cfg['R'] * 2)), 0, 1
            )
            * hs,
        )
        put(col, grime, dirt * 0.30 * step(0.58, 0.95, wst) * step(0.35, 0.95, ch) * foil)
        put(col, grime, dirt * 0.22 * np.exp(-np.abs(dz) / 0.05) * step(0.35, 0.8, n1) * hs)
        put(
            col,
            rgb('26231f'),
            dirt * 0.5 * np.exp(-((np.min([np.abs(ax - a0) for a0, _ in cfg['axes']], 0) / 0.6) ** 2)) * step(0.45, 1.0, ch) * (wing & (ny < 0)),
        )
        put(col, rgb('2a2724'), 0.4 * dirt * pyl * step(0.35, 1.1, cf) + 0.28 * cw * step(0.55, 1.0, cf))
        if wild:  # after heavy damage: scorched and scraped
            w = step(0.46, 0.80, noise(X / 0.55, y / 0.55, z / 0.55, 11) * 0.65 + noise(X / 0.13, y / 0.13, z / 0.13, 12) * 0.35)
            put(col, rgb('1d1b1a'), w * 0.88 * skin)
            w2 = step(0.72, 0.80, noise(X / 0.3, y / 0.3, z / 0.3, 13) * 0.6 + n2 * 0.4)
            put(col, rgb('8f9496'), w2 * 0.8 * skin)
        if k == 'p5':
            put(col, rgb('24272a'), hull & (z < -19.9) & (np.hypot(x, y - 0.6) < 0.16))  # exhaust in the tail
        if k == 'yal' and old is not None:  # exhaust in the tail and the camera under the nose, as on the old paint
            o = hull & ((z < -34.5) | ((z > 28) & (y < -3.4))) & (old.max(1) < 0.3)
            col[o] = old[o]
        metal = rgb('bcc0c3') * (1 - 0.10 * n2)[:, None]
        m = lip | edge
        put(col, metal, m)
        put(col, rgb('4b4845') * (1 + 0.5 * (n2 - 0.5))[:, None], hot)
        put(col, rgb('6f7376'), inner & ~hot & (k != 'e9'))
        if old is not None:
            o = ~skin
            col[o] = old[o]
            dk = (old.max(1) < 0.27) & (hull) & (z > cfg['z'][1] - (6 if k != 'yal' else 9)) & (arc > 0.2)
            col[dk] = old[dk] if k == 'e9' else col[dk]
        res[name] = (np.clip(col, 0, 1) * 255 + 0.5).astype('u1')
    met = np.where(lip | edge, 0.92, np.where(hot, 0.75, 0.0)).astype('f4')
    sm = np.where(lip | edge, 0.66, np.where(hot, 0.38, 0.44)).astype('f4')
    sm += skin * (-0.12 * seam - 0.10 * (n2 - 0.5) - 0.08 * step(0.5, 0.9, streak) * hs)
    lm = old.max(1) if old is not None else np.full(n, 0.6)
    ot = ~skin
    sm = np.where(ot, np.where(lm < 0.2, 0.18, 0.36), sm)
    if k == 'e9':
        sm = np.where(G('dome'), 0.30, sm)
    sm = np.where(G('glass') | G('laser') & (lm < 0.25), 0.85, sm)
    return i0, res, H, (np.clip(met, 0, 1) * 255).astype('u1'), (np.clip(sm, 0, 1) * 255).astype('u1')


_D = None


def oldpixels(k, D, info, N):
    im = Image.open(SRC + {'e9': 'eagle.jpg', 'p5': 'neptune.jpg', 'yal': 'paint.png', 'b52': 'B52_atlas.png'}[k]).convert('RGB')
    r, c = D['r'], D['c']
    if k == 'b52':
        a = np.asarray(im.resize((N, N), Image.LANCZOS))
        return a[r, c], a
    if k == 'e9':
        return np.asarray(im)[r, c] if N == 8192 else None, np.asarray(im)
    f = N / 8192
    sheet = Image.new('RGB', (N, N), (120, 126, 130))
    cp = list(info['copies'])
    if info['hold']:
        h = info['hold']
        cp.append((*h, h[0], h[1]))
    for x0, y0, x1, y1, X, Y in cp:
        a, b = max(x0 - 2, 0), max(y0 - 2, 0)
        t = im.crop((a, b, x1 + 2, y1 + 2))
        w, h = max(1, round(t.width * f)), max(1, round(t.height * f))
        sheet.paste(t.resize((w, h), Image.LANCZOS) if f != 1 else t, (round((X - (x0 - a)) * f), round((Y - (y0 - b)) * f)))
    a = np.asarray(sheet)
    return a[r, c], a


def main(k, only=None):
    global _D
    d = np.load(f'{WORK}/{k}_map.npz')
    D = {q: d[q] for q in d.files}
    N = int(D['N'])
    info = load_plane(k)[2]
    D['old'], base = oldpixels(k, D, info, N)
    if k == 'e9':  # how light the old paint is on the plain skin under the hull and wing
        a = D['old'][:: 97].astype('f4')
        i = (np.abs(D['p'][::97, 2]) < 4) & (D['n'][::97, 1] < -60)
        D['plain'] = float(np.median((a[i] / [166, 172, 177]).mean(1)))
        print('old paint under the plane', round(D['plain'], 3))
    _D = D
    n = len(D['r'])
    styles = {'e9': ['std', 'wear'], 'p5': ['std', 'naval', 'wear', 'wearnaval'], 'yal': ['std', 'wear'], 'b52': list(kit('b52').DIRT) if k == 'b52' else []}[k]
    if only:
        styles = [only]
    step_ = 1000000
    jobs = [(k, styles, i, min(n, i + step_)) for i in range(0, n, step_)]
    cols = {s: np.zeros((n, 3), 'u1') for s in styles}
    H = np.zeros((N, N), 'f4')
    M = np.zeros((N, N, 2), 'u1')
    M[..., 1] = 100
    r, c = D['r'], D['c']
    with Pool(4) as pool:
        for i, res, h, me, sm in pool.imap_unordered(one, jobs):
            q = slice(i, i + len(h))
            for s in styles:
                cols[s][q] = res[s]
            H[r[q], c[q]] = h
            M[r[q], c[q], 0] = me
            M[r[q], c[q], 1] = sm
    seen = np.zeros((N, N), bool)
    seen[r, c] = 1
    idx = nd.distance_transform_edt(~seen[::2, ::2], return_distances=False, return_indices=True).astype('i2') if 0 else None

    def grow(a, mask, times=6):
        a = a.copy()
        m = mask.copy()
        for _ in range(times):
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                q = np.roll(m, (dy, dx), (0, 1)) & ~m
                b = np.roll(a, (dy, dx), (0, 1))
                a[q] = b[q]
                m |= q
        return a

    for s in styles:
        a = base.copy()
        a[r, c] = cols[s]
        a = grow(a, seen)
        if k == 'e9':
            w = ~seen[7414:7446, 3334:3366]
            a[7414:7446, 3334:3366][w] = (119, 131, 141)  # one point of the sheet colours both plugs over the wing
        if k == 'b52':  # the rest takes its neighbours' colour, so that no white creeps in from afar
            i = nd.distance_transform_edt(~seen[::4, ::4], return_distances=False, return_indices=True)
            f = np.repeat(np.repeat(a[::4, ::4][i[0], i[1]], 4, 0), 4, 1)
            m = ~nd.binary_dilation(seen, iterations=6)
            a[m] = f[m]
        Image.fromarray(a).save(f'{WORK}/{k}_{s}.png', compress_level=1)
    # normals: slope of the relief along the sheet, in metres by metres
    ps = np.zeros((N, N, 3), 'f4')
    ps[r, c] = D['p']
    own = np.full((N, N), 65535, 'u2')
    own[r, c] = D['o']
    nrm = np.zeros((N, N, 2), 'f4')
    for ax_, q in ((1, 0), (0, 1)):
        fwd = np.roll(H, -1, ax_) - np.roll(H, 1, ax_)
        dist = np.sqrt(((np.roll(ps, -1, ax_) - np.roll(ps, 1, ax_)) ** 2).sum(2))
        ok = seen & np.roll(seen, 1, ax_) & np.roll(seen, -1, ax_) & (dist < 0.09) & (dist > 0.002)
        sl = np.where(ok, fwd / np.maximum(dist, 0.002), 0)
        nrm[..., q] = -sl if q == 0 else sl
    nrm = np.clip(nrm * 1.15, -0.9, 0.9)
    small = lambda a: a.reshape(N // 2, 2, N // 2, 2, -1).mean((1, 3))
    nn = small(nrm)
    l = 1 / np.sqrt(1 + (nn**2).sum(2))
    o = np.stack([nn[..., 0] * l, nn[..., 1] * l, l], 2)
    Image.fromarray(((o * 0.5 + 0.5) * 255 + 0.5).astype('u1')).save(f'{WORK}/{k}_nrm.png', compress_level=1)
    m = small(grow(M, seen).astype('f4'))
    Image.fromarray(np.stack([m[..., 0], 255 - m[..., 1], np.zeros_like(m[..., 0])], 2).astype('u1')).save(f'{WORK}/{k}_msk.png', compress_level=1)


if __name__ == '__main__':
    main(*sys.argv[1:])
