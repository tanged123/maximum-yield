"""Paints the skin in metres on the aircraft: paint.py <sheet> , sheet 1001 to 1005. Relief, gloss and the mod's three liveries.
The mod's own colours, badges and numbers stay; its blurred seams on the hull are replaced by drawn ones."""

import os, pickle, re, sys
import cv2, numpy as np, numba as nb
from PIL import Image
from scipy import ndimage as nd

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../black-widow/model'))
from brush import *  # noqa: E402,F403

TILE = int(sys.argv[1])
S = 4096 if TILE == 1001 else 2048
METRE = {1001: 206.0, 1002: 176.0, 1003: 148.0, 1004: 147.0, 1005: 131.0}[TILE]
HULL = TILE in (1001, 1004)
LIVERIES = {'original': 'kr/map%d.png' % (2 * (TILE - 1001)), 'breakwater': f'kr/breakwater_{TILE}.png', 'nocturne': f'kr/nocturne_{TILE}.png'}
CAP = {'original': None, 'breakwater': (0.11, 0.20, 0.26), 'nocturne': (0.08, 0.10, 0.13)}


@nb.njit(cache=True)
def ras(P, N, UV, pid, pos, nor, part, S):
    for i in range(len(P)):
        x = UV[i, :, 0] * S - 0.5
        y = (1 - UV[i, :, 1]) * S - 0.5
        A = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(A) < 1e-9:
            continue
        for r in range(max(0, int(np.floor(y.min()))), min(S, int(np.ceil(y.max())) + 1)):
            for c in range(max(0, int(np.floor(x.min()))), min(S, int(np.ceil(x.max())) + 1)):
                b = ((c - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (r - y[0])) / A
                g = ((x[1] - x[0]) * (r - y[0]) - (c - x[0]) * (y[1] - y[0])) / A
                a = 1 - b - g
                if a >= -2e-3 and b >= -2e-3 and g >= -2e-3 and part[r, c] == 0:
                    for k in range(3):
                        pos[r, c, k] = a * P[i, 0, k] + b * P[i, 1, k] + g * P[i, 2, k]
                        nor[r, c, k] = a * N[i, 0, k] + b * N[i, 1, k] + g * N[i, 2, k]
                    part[r, c] = pid


class K:
    pass


def skin():
    s = K()
    pos = np.zeros((S, S, 3), 'f4')
    nor = np.zeros((S, S, 3), 'f4')
    part = np.zeros((S, S), 'i2')
    names = ['']
    for x in pickle.load(open('kr/shaped.pkl', 'rb')):
        if not x['mats'][0].startswith(str(TILE)):
            continue
        names.append(x['path'].split('/')[0])
        t = x['tris'][0]
        w = (x['v'] + x['m'][:3, 3]).astype('f8')
        ras(w[t], x['n'].astype('f8')[t], x['uv'].astype('f8')[t], len(names) - 1, pos, nor, part, S)
    nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6)
    far, (r, c) = nd.distance_transform_edt(part == 0, return_indices=True)
    s.solid = part > 0
    s.use = far < 12
    s.at = np.nonzero(s.use)
    r, c = r[s.at], c[s.at]
    s.x, s.y, s.z = pos[r, c].T
    s.nx, s.ny, s.nz = nor[r, c].T
    s.ax = np.abs(s.x)
    s.side = np.where(s.x < 0, -1, 1)
    s.part = part[r, c]
    s.names = names
    s.kind = lambda rx: np.array([bool(re.search(rx, n)) for n in names])[s.part]
    return s


def image(s, v, fill=0.0):
    o = np.full((S, S) + v.shape[1:], fill, 'f4')
    o[s.at] = v
    return o


RINGS = [3.42, 2.72, 2.0, 1.28, 0.45, -0.42, -1.25, -2.05, -2.9, -3.75, -4.6, -5.45, -6.3, -7.15, -8.0, -8.85, -9.7, -10.55, -11.4, -12.2, -12.9]


def details(s):
    n = len(s.x)
    seam = np.zeros(n, 'f4')
    rivet = np.zeros(n, 'f4')
    dots = lambda along, every=0.055: rows(along, every) < 0.0062
    soft = max(0.004, 0.55 / METRE)
    wide = max(0.008, 1.1 / METRE)

    def cut(d, along, where, strong=1.0, both=True):
        nonlocal seam, rivet
        seam = np.maximum(seam, line(d, wide, soft) * where * strong)
        e = np.abs(np.abs(d) - 0.028) if both else np.abs(d - 0.028)
        rivet = np.maximum(rivet, line(e, 0.010, soft * 0.8) * dots(along) * where * strong)

    def hatch(u, v, cu, cv, hu, hv, where, strong=0.95, round_=0.03, lock=True):
        """a cover with round corners and its screws"""
        nonlocal seam, rivet
        i = np.where(where & (np.abs(u - cu) < hu + 0.1) & (np.abs(v - cv) < hv + 0.1))[0]
        if not len(i):
            return
        a, b = np.abs(u[i] - cu) - hu + round_, np.abs(v[i] - cv) - hv + round_
        d = np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - round_
        clear = (d > wide * 1.5) | (d < -hu * 9)
        seam[i] = np.maximum(seam[i] * clear, line(d, wide, soft) * strong)
        rivet[i] = np.maximum(rivet[i] * clear, line(d + 0.022, 0.011, soft * 0.8) * (dots(u[i] - cu, 0.05) | dots(v[i] - cv, 0.05)))

    s.hatch = np.zeros(n, 'f4')
    if HULL:
        yc = np.interp(s.z, [-14, -9, -5, 0, 2, 5], [-1.2, -1.2, -1.15, -0.95, -0.95, -1.12])
        a = np.degrees(np.arctan2(s.ax, s.y - yc))
        r = np.hypot(s.ax, s.y - yc)
        around = np.radians(a) * r
        low = s.y < -1.6 if TILE == 1004 else np.zeros(n, bool)
        body = ~s.kind('Pod') if TILE == 1001 else np.ones(n, bool)
        for i, z in enumerate(RINGS):
            cut(s.z - z, around if TILE == 1001 else s.x + s.y, body & (np.abs(s.nz) < 0.8), 1 if i % 2 else 0.8)
        if TILE == 1001:
            bay = np.searchsorted(-np.array(RINGS), -s.z)
            top, side = s.ny > 0.5, np.abs(s.nx) > 0.55
            for ang, odd in ((24, 0), (52, 1), (78, 0), (104, 1), (128, 0), (152, 1)):
                cut(np.radians(a - ang) * r, s.z, body & ((bay % 2 == odd) | (bay % 3 == 0)) & (s.z < 3.42), 0.75)
            for x, z, hu, hv in (
                (0.0, 2.36, 0.16, 0.17),
                (0.36, 1.62, 0.10, 0.2),
                (1.06, -2.6, 0.16, 0.22),
                (0.86, -4.15, 0.2, 0.24),
                (1.05, -5.9, 0.17, 0.26),
                (0.84, -7.6, 0.22, 0.24),
                (0.84, -9.2, 0.2, 0.25),
                (0.84, -11.0, 0.18, 0.22),
            ):
                hatch(s.ax, s.z, x, z, hu, hv, s.ny > 0.45)
            for y, z, hu, hv in (
                (-1.1, 1.62, 0.17, 0.10),
                (-0.84, 0.98, 0.13, 0.1),
                (-1.2, -4.95, 0.24, 0.13),
                (-1.35, -6.7, 0.22, 0.14),
                (-1.3, -8.45, 0.2, 0.13),
                (-1.3, -10.2, 0.24, 0.13),
            ):
                hatch(s.z, s.y, z, y, hu, hv, side)
            for x, z, hu, hv in ((0.0, 2.9, 0.15, 0.24), (0.3, 1.6, 0.13, 0.22), (0.5, 0.6, 0.2, 0.2), (0.55, -10.4, 0.24, 0.3), (0.55, -11.9, 0.22, 0.26)):
                hatch(s.ax, s.z, x, z, hu, hv, s.ny < -0.5)
        else:
            for z in (-0.75, -1.7):
                cut(s.z - z + 0.0 * s.y, s.y, np.abs(s.nx) > 0.5, 0.8)
            cut(s.y + 1.88, s.z, (np.abs(s.nx) > 0.5) & (s.z < -1.0), 0.8)
            for y, z, hu, hv in ((-1.72, -2.6, 0.2, 0.09), (-2.05, -5.2, 0.24, 0.1), (-1.75, -6.9, 0.2, 0.1)):
                hatch(s.z, s.y, z, y, hu, hv, np.abs(s.nx) > 0.5)
            for x in (0.42, 0.98):
                cut(s.ax - x, s.z, (s.ny < -0.6) & ((s.z > -3.9) | (s.z < -8.3)), 0.75)
            for x, z, hu, hv in ((0.7, -1.1, 0.16, 0.2), (0.7, -3.1, 0.18, 0.2), (0.25, -9.3, 0.16, 0.22), (0.7, -10.6, 0.2, 0.26)):
                hatch(s.ax, s.z, x, z, hu, hv, s.ny < -0.6)
    elif TILE in (1002, 1003):
        flat = np.abs(s.ny) > 0.5
        for x in (2.0, 2.55, 3.35, 3.95, 4.5, 5.35, 6.0, 6.6, 7.25):
            cut(s.ax - x, s.z, flat, 0.55)
        for z in (-13.05, -11.6, -10.1, -8.6):
            cut(s.z - z - 0.0 * s.ax, s.x, flat & (s.z < -5.4), 0.6)
        lead = np.interp(s.ax, [1.3, 2.9, 7.9], [-4.5, -6.4, -12.4])
        cut((lead - s.z - 0.24) * 0.77, s.x, flat, 0.6)
        for x, z, hu, hv in ((3.65, -10.8, 0.13, 0.2), (4.9, -11.0, 0.12, 0.18), (2.25, -8.0, 0.14, 0.24), (6.3, -12.3, 0.13, 0.15)):
            hatch(s.ax, s.z, x, z, hu, hv, flat)
    else:
        can = s.kind('^Canard')
        fin = s.kind('^Fin|^Rudder')
        tp = s.kind('^Tail')
        for x in (1.75, 2.5, 3.2):
            cut(s.ax - x, s.z, can & (np.abs(s.ny) > 0.5), 0.6)
        for z in (-2.0, -3.1):
            cut(s.z - z, s.x, can & (np.abs(s.ny) > 0.5), 0.6)
        for y in (-0.45, 0.25, 0.95, 1.55):
            cut(s.y - y, s.z, fin & (np.abs(s.nx) > 0.5), 0.65)
        for z in (-12.6, -13.7, -15.0):
            cut(s.z - z + 0.28 * (s.y + 1), s.y, fin & (np.abs(s.nx) > 0.5), 0.6)
        for z in (-14.6, -15.4):
            cut(s.z - z, s.x, tp & (np.abs(s.ny) > 0.5), 0.6)
        rest = ~(can | fin | tp)
    return seam, rivet


def weather(s):
    N = noise
    s.broad = N(s.x / 1.1, s.y / 1.1, s.z / 2.4, 11)
    s.fine = N(s.x / 0.14, s.y / 0.14, s.z / 0.3, 12)
    s.grain = N(s.x / 0.035, s.y / 0.035, s.z / 0.05, 14)
    s.streak = step(0.05, 0.55, N(s.x / 0.09, s.y / 0.09, s.z / 1.7, 13))
    key = (np.floor(s.z / 0.85) * 17 + np.floor(s.ax / 0.75) * 5 + np.floor(s.y / 0.5) * 3 * HULL + (s.ny > 0) * 101 + s.side * 31).astype(int)
    s.tone = np.clip(np.random.default_rng(7).normal(size=4099).astype('f4')[key % 4099], -1.5, 1.5)


def clean(src, name):
    """the livery without its blurred seams"""
    a = np.asarray(Image.open(src).convert('RGB').resize((2048, 2048)), 'u1')
    if HULL:
        m = cv2.medianBlur(cv2.medianBlur(a, 19), 19)
        d = np.abs(a.astype('i2') - m).max(2)
        f = a.astype('i2')
        sat = f.max(2) - f.min(2)
        bold = {
            'original': (f[..., 0] - f[..., 2] > 40) | ((f[..., 2] - f[..., 0] > 70) & (f[..., 0] < 70)),
            'breakwater': (f[..., 1] - f[..., 2] > 45) | (f.min(2) > 215),
            'nocturne': (f[..., 0] - f[..., 2] > 35) | (f.min(2) > 105),
        }[name]
        keep = nd.gaussian_filter(
            nd.binary_dilation(nd.binary_opening(bold, iterations=2 if name != 'original' else 1), iterations=6 if name == 'original' else 13).astype('f4'), 1.5
        )[..., None]
        b = a * keep + m * (1 - keep)
    else:
        b = a.astype('f4')
    b = b.astype('f4') / 255
    return cv2.resize(b, (S, S), interpolation=cv2.INTER_CUBIC) if S != 2048 else b


def radome(s):
    return step(3.06, 3.075, s.z) * (TILE == 1001) * ~s.kind('Pod') if TILE == 1001 else np.zeros(len(s.x), 'f4')


def words(s, c, ink):
    face = np.where(s.x < 0, -1, 1)
    side = np.abs(s.nx) > 0.4
    if TILE == 1001:
        for t, z, y, w in (('RESCUE', 0.62, -0.60, 0.30), ('DANGER', -10.6, -1.0, 0.28)):
            stamp(c, side & (s.ny < 0.9), -(s.z - z) * -face, (s.y - y) * 1.3, text(t), w, ink, 0.8)
        stamp(c, (s.ny > 0.4) & (s.x > 0), -(s.z + 4.9), -(s.ax - 1.18) * -1, text('NO STEP'), 0.42, ink, 0.7)
    if TILE in (1002, 1003):
        up = s.ny > 0.5
        for z, x in ((-13.3, 3.6), (-13.3, 6.2)):
            stamp(c, up, (s.x - s.side * x), (s.z - z - 0.35), text('NO STEP'), 0.42, ink, 0.75)
    return c


if __name__ == '__main__':
    s = skin()
    seam, rivet = details(s)
    weather(s)
    rad = radome(s)
    seam = np.maximum(seam * (1 - rad), line(s.z - 3.07, 0.012, 0.005) * (TILE == 1001))
    rivet = rivet * (1 - rad)
    ao = np.asarray(Image.open(f'kr/ao{TILE}.png').convert('L').resize((S, S), Image.BICUBIC), 'f4')[s.at] / 255
    ao = np.clip(ao, 0.0, 1)
    # relief: a height map in metres, and the mod's own relief on the wings
    h = nd.gaussian_filter(image(s, -0.0022 * seam + 0.0007 * rivet + 0.0009 * noise(s.x / 0.6, s.y / 0.6, s.z / 0.6, 40)), 0.6)
    inside = nd.binary_erosion(s.use, iterations=2)
    gx = np.zeros_like(h)
    gy = np.zeros_like(h)
    gx[:, 1:-1] = (h[:, 2:] - h[:, :-2]) / 2 * METRE
    gy[1:-1] = (h[2:] - h[:-2]) / 2 * METRE
    nx, ny = -gx * inside, gy * inside
    if not HULL:
        o = np.asarray(Image.open(f'kr/map{2*(TILE-1001)+1}.png').convert('RGB'), 'f4') / 127.5 - 1
        nx = nx + o[..., 0] * 0.9
        ny = ny + o[..., 1] * 0.9
    nz = 1 / np.sqrt(1 + nx**2 + ny**2)
    Image.fromarray((np.dstack([nx * nz, ny * nz, nz]) * 127.5 + 127.5).round().clip(0, 255).astype('u1')).save(f'new/{TILE}_relief.png', compress_level=1)
    hot = step(-12.6, -14.0, s.z) * (TILE == 1001)
    smooth = np.clip(
        0.56 + 0.035 * s.tone + 0.05 * s.broad + 0.03 * s.fine - 0.13 * seam - 0.07 * rivet - 0.05 * s.streak - 0.12 * hot - 0.06 * (1 - ao), 0.2, 0.8
    )
    smooth += (0.62 - smooth) * rad  # the radome matches its cap, which has a plain material
    g = image(s, np.stack([(0.05 + 0.10 * hot + 0.05 * rivet) * (1 - rad) + 0.24 * rad, smooth], 1), 0.5)
    g = np.dstack([g[..., :1]] * 3 + [g[..., 1:]])
    Image.fromarray((g * 255).round().clip(0, 255).astype('u1')).resize((S // 2,) * 2, Image.BOX).save(f'new/{TILE}_gloss.png', compress_level=1)
    for name, src in LIVERIES.items():
        base = clean(src, name)
        c = base[s.at]
        dark = name == 'nocturne'
        if TILE == 1001 and name == 'original':  # one clean line between the white top and the blue belly; the mod's changes from panel to panel
            top, low = [np.median(c[q], 0) for q in (s.ny > 0.6, s.ny < -0.6)]
            edge = np.interp(s.z, [-14, -5, -1, 1.5, 3.1], [-1.32, -1.22, -1.02, -1.02, -1.08])
            c = mix(np.repeat(top[None], len(c), 0), low, step(0.06, -0.06, s.y - edge))
        cap = np.array(CAP[name] or tuple(np.array([0.0869, 0.0987, 0.1247]) ** (1 / 2.2)), 'f4')
        c = mix(c, cap, rad)
        ink = rgb({'original': '34465c', 'breakwater': '17303f', 'nocturne': '67707e'}[name])
        c = words(s, c, ink)
        amt = 0.75 if dark else 1.0
        grime = rgb('0c0d10' if dark else '3a3f42')
        c = c * (1 + amt * (0.022 * s.tone + 0.05 * s.broad + 0.028 * s.fine + 0.012 * s.grain) * (1 - 0.6 * rad))[:, None]
        c = mix(c, grime, np.clip(seam * 0.72, 0, 0.8))
        c = mix(c, grime, rivet * 0.30)
        c = mix(c, grime, 0.16 * amt * s.streak * step(0.75, -0.6, s.ny) * (1 - rad))
        c = mix(c, rgb('2a2623'), 0.42 * step(-12.2, -14.1, s.z) * (TILE == 1001) * (0.65 + 0.35 * s.streak))  # soot by the engines
        c = c * (1 - (0.55 - 0.55 * ao**0.8) * (1 - rad))[:, None]
        o = base.copy()
        o[s.at] = np.clip(c, 0, 1)
        Image.fromarray((np.clip(o, 0, 1) * 255).round().astype('u1')).save(f'new/{name}_{TILE}.png', compress_level=1)
    print(TILE, 'done', len(s.x))
