"""Gives the P-5 and the YAL-1 new places on their sheets: the skin is unrolled in metres and gets most of the room, small parts keep
their old picture, and the P-5's cockpit moves to a sheet of its own. A place depends only on the position on the aircraft, so the
damaged versions of a part, which have other triangles, match without more work."""

import re
import sys
import pickle
import numpy as np
from load import WORK
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

N = 8192
DECK = re.compile(r'\$deck|\$column|wheelGrip|hrottle|edal|\$gearHandle|Lever|CDU')
FRAME = re.compile(r'^(\$liner|\$inside|\$wingframe|\$structure)_|navlens')


def base(n):
    return n[4:] if re.match(r'\$d\d_', n) else n


P5 = dict(
    old=8192,
    hull=r'^(nose|cockpit|fuselage_.|tail|Darkreach|\$bay .*)$',
    R=2.0,
    mid=0.0,
    fin=r'^(hstab|\$rudder|\$rudderUpper)$',
    wing=r'^(wing1a|wing1b|wing2|wingtip)_[LR]$|^\$(flap|aileron)[LR]$|^\$lift',
    stab=r'^vstab1_[LR]$|^\$elevator[LR]$',
    cowl=r'^(engine|intake)_[LR]$',
    pylon=r'^nacelle_[LR]$',
    axes=[(4.95, -1.8)],
    wing_from=1.85,  # the hull's section holds the wing roots; faces further out than this,
    wing_tilt=0.6,  # that look this much up or down, are part of the wing
    fin_top=1.75,
    sweep=(0.47, 0.62, 0.75),
    hold=None,
    z_axis=1.0,
)
YAL = dict(
    old=8192,
    hull=r'^(nose|cockpit|fuselage_.*|FastBomber1|tail|tailcone|cheek_..|nozzles_.|\$bailDoor.)$',
    R=3.25,
    mid=0.0,
    fin=r'^(fin|finTip|rudder_.)$',
    wing=r'^(wing1|wing2|wingtip|wingroot|aileron|flap)_[LR]$|^\$(spoiler)[LR]\d$',
    stab=r'^(stabilizer|elevator)_[LR]$',
    cowl=r'^(engines|intake)_[LR]$',
    pylon=r'^pylon(Inner|Outer)_[LR]$',
    axes=[(11.7, -3.45), (20.7, -2.5)],
    wing_from=3.4,
    wing_tilt=0.35,
    fin_top=3.6,
    sweep=(0.62, 0.72, 0.95),
    hold=(4080, 6500, 5700, 6740),
    z_axis=1.0,
)


def cls(c, name, p, n):
    """chart and place in metres for triangles p (k,3,3) with flat directions n"""
    b = base(name)
    k = len(p)
    m = p.mean(1)
    chart = np.full(k, '', dtype='U12')
    uv = np.zeros((k, 3, 2))
    x, y, z = p[..., 0], p[..., 1], p[..., 2]

    def put(sel, ch, u, v):
        chart[sel] = np.asarray(ch)[sel] if not isinstance(ch, str) else ch
        uv[sel] = np.stack([u, v], -1)[sel]

    side = np.where(m[:, 0] < 0, -1, 1)
    s = side[:, None]
    LR = np.where(side < 0, 'L', 'R')

    def hull(sel):
        d = np.arctan2(x * s, y - c['mid'])
        d = np.where(d < -np.pi / 2, d + 2 * np.pi, d)
        put(sel, np.char.add('hull', LR), z, -(d * c['R']))

    def fin(sel):
        q = np.where(n[:, 0] < 0, 'finL', 'finR')
        put(sel, q, z + c['sweep'][1] * y, y)

    def wing(sel, what, sw):
        t = np.where(n[:, 1] >= 0, 'T', 'B')
        a = np.abs(x) + (0.9 * np.maximum(y - 0.75, 0) * (np.abs(x) > 14) if what == 'wing' and len(c['axes']) == 1 else 0)
        put(sel, np.char.add(np.char.add(what, LR), t), a * s, z + sw * np.abs(x))

    all_ = np.ones(k, bool)
    if re.match(c['hull'], b):
        far = (np.abs(m[:, 0]) > c['wing_from']) & (np.abs(n[:, 1]) > c['wing_tilt'])
        up = (m[:, 1] > c['fin_top']) & (np.abs(n[:, 0]) > 0.6) & (m[:, 2] < -12) & (np.abs(m[:, 0]) < 0.9)
        hull(all_)
        wing(far, 'wing', c['sweep'][0])
        fin(up)
    elif re.match(c['fin'], b):
        fin(all_)
    elif re.match(c['wing'], b):
        wing(all_, 'wing', c['sweep'][0])
    elif re.match(c['stab'], b):
        wing(all_, 'stab', c['sweep'][2])
    elif re.match(c['cowl'], b):
        ax = min(c['axes'], key=lambda a: abs(a[0] - np.abs(np.median(m[:, 0]))))
        dx = np.abs(x) - ax[0]
        dy = y - ax[1]
        mx, my = dx.mean(1), dy.mean(1)
        r = np.hypot(mx, my)
        a0 = np.arctan2(mx, my)
        a = np.arctan2(dx, dy)
        a = a0[:, None] + (a - a0[:, None] + np.pi) % (2 * np.pi) - np.pi
        out = (n[:, 0] * np.where(m[:, 0] < 0, -1, 1) * mx + n[:, 1] * my) / np.maximum(r, 1e-6)
        zz = z - (np.interp(ax[0], [11.7, 20.7], [0, -9]) if len(c['axes']) > 1 else 0)
        R = 1.05 if len(c['axes']) == 1 else 1.45
        put(all_, np.where(out > -0.15, 'cowlO', 'cowlI'), zz, a * R)
    elif re.match(c['pylon'], b):
        zz = z - (-9 if np.abs(np.median(m[:, 0])) > 16 else 0) * (len(c['axes']) > 1)
        put(all_, np.where(n[:, 0] * side > 0, 'pylonO', 'pylonI'), zz, y - (1.4 if np.abs(np.median(m[:, 0])) > 16 else 0))
    return chart, uv


def limits(w, area, cut=0.002):
    """The range that holds nearly all of the surface: a few stray triangles must not cost room."""
    out = []
    for hi in (0, 1):
        r = []
        for a in (0, 1):
            x = w[..., a].max(1) if hi else w[..., a].min(1)
            o = np.argsort(x)
            g = np.cumsum(area[o]) / area.sum()
            r.append(x[o][np.searchsorted(g, 1 - cut) if hi else np.searchsorted(g, cut)] + (0.04 if hi else -0.04))
        out.append(r)
    return np.array(out)


def pack(boxes, W, H, holds=()):
    """boxes: name -> (w,h). Places them by the lowest free spot (heights over 8 px columns). None if it doesn't fit."""
    cell = 8
    sky = np.zeros((H // cell, W // cell), bool)
    out = {}
    for x0, y0, x1, y1 in holds:
        sky[y0 // cell : -(-y1 // cell), x0 // cell : -(-x1 // cell)] = 1
    for n, (w, h) in sorted(boxes.items(), key=lambda b: -b[1][1] * 1000 - b[1][0]):
        cw, ch = -(-w // cell), -(-h // cell)
        S = np.pad(np.cumsum(np.cumsum(sky, 0, dtype='i4'), 1, dtype='i4'), ((1, 0), (1, 0)))
        if ch > sky.shape[0] or cw > sky.shape[1]:
            return None
        f = S[ch:, cw:] - S[:-ch, cw:] - S[ch:, :-cw] + S[:-ch, :-cw]
        ok = np.flatnonzero(f == 0)
        if not len(ok):
            return None
        y, x = divmod(ok[0], f.shape[1])
        sky[y : y + ch, x : x + cw] = 1
        out[n] = (x * cell, y * cell)
    return out


def islands(items, old):
    """Rectangles of the old sheet used by small parts. items: list of (v,t). Returns rects and for each item the rect of each triangle."""
    rects = []
    who = []
    for v, t in items:
        k = np.unique(np.round(v[:, 6:8] * old).astype('i8'), axis=0, return_inverse=True)[1].ravel()[t]
        g = coo_matrix((np.ones(2 * len(k)), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 2]])), (k.max() + 1,) * 2)
        l = connected_components(g, False)[1][k[:, 0]]
        uq, l = np.unique(l, return_inverse=True)
        l = l.ravel()
        q = v[:, 6:8][t] * old
        q[..., 1] = old - q[..., 1]
        lo, hi = q.min(1), q.max(1)
        a = np.full((len(uq), 2), 1e9)
        b = -a
        np.minimum.at(a, l, lo)
        np.maximum.at(b, l, hi)
        who.append(l + sum(map(len, rects)))
        rects.append(np.concatenate([np.floor(a) - 1, np.ceil(b) + 1], 1))
    R = np.concatenate(rects)
    R = np.clip(R, 0, old)
    m = np.arange(len(R))
    while 1:  # rectangles that overlap become one
        uq, ix = np.unique(m, return_inverse=True)
        lo = np.full((len(uq), 2), 1e9)
        hi = -lo
        np.minimum.at(lo, ix, R[:, :2])
        np.maximum.at(hi, ix, R[:, 2:])
        o = np.argsort(lo[:, 0])
        new = np.arange(len(uq))
        ch = False
        for i_, i in enumerate(o):
            for j in o[i_ + 1 :]:
                if lo[j, 0] >= hi[i, 0]:
                    break
                if lo[j, 1] < hi[i, 1] and hi[j, 1] > lo[i, 1]:
                    a, b = new[i], new[j]
                    if a != b:
                        new[new == b] = a
                        ch = True
        m = new[ix]
        if not ch:
            break
    return np.concatenate([lo, hi], 1).astype(int), [ix[w] for w in who]


def build(c, data, extra={}):
    """Returns the data with new places, the charts (name -> x,y,umin,vmin,density), the copied rectangles, and the same for the cockpit."""
    parts = {}
    keep = []
    deck = []
    ext = {}
    for n, (v, t, *_) in {**data, **{'+' + k: x for k, x in extra.items()}}.items():
        if not len(t) or FRAME.search(base(n)):
            continue
        if DECK.search(n):
            deck.append(n)
            continue
        if n[0] == '+':
            keep.append((n, np.arange(len(t))))
            continue
        p = v[:, :3][t].astype(float)
        f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        area = np.linalg.norm(f, axis=1)
        f /= np.maximum(area, 1e-12)[:, None]
        ch, uv = cls(c, n, p, f)
        parts[n] = (ch, uv)
        k = np.flatnonzero(ch == '')
        if len(k):
            keep.append((n, k))
        small = not re.match(r'\$d\d_', n)
        if small:
            for q in np.unique(ch[ch != '']):
                w = uv[ch == q]
                g = area[ch == q]
                w = limits(w, g)
                if q[:4] == 'hull':
                    w = np.clip(w, [-1e9, -np.pi * c['R'] - 0.8], [1e9, 0.8])
                if q[:4] == 'cowl':
                    R = 1.05 if len(c['axes']) == 1 else 1.45
                    w = np.clip(w, [-1e9, -np.pi * R - 0.3], [1e9, np.pi * R + 0.3])
                e = ext.setdefault(q, [w.min(0), w.max(0)])
                e[0] = np.minimum(e[0], w.min(0))
                e[1] = np.maximum(e[1], w.max(0))
    for q in ('hull', 'pylon'):
        pass
    get = lambda n: extra[n[1:]] if n[0] == '+' else data[n]
    kr, kw = islands([(get(n)[0], get(n)[1][k]) for n, k in keep], c['old'])
    print({q: np.round(e[1] - e[0], 1).tolist() for q, e in ext.items()})
    print('kept rects', len(kr), 'Mpx', ((kr[:, 2] - kr[:, 0]) * (kr[:, 3] - kr[:, 1])).sum() / 1e6)
    G = 6
    for dens in range(200, 50, -2):
        box = {q: (int((e[1][0] - e[0][0]) * dens) + 2 * G + 8, int((e[1][1] - e[0][1]) * dens) + 2 * G + 8) for q, e in ext.items()}
        box |= {f'#{i}': (r[2] - r[0] + 4, r[3] - r[1] + 4) for i, r in enumerate(kr)}
        if sum(w * h for w, h in box.values()) > N * N * 0.97:
            continue
        at = pack(box, N, N, [c['hold']] if c['hold'] else [])
        if at:
            break
    print('density', dens, 'px/m, filled', sum(w * h for w, h in box.values()) / N / N)
    charts = {q: (at[q][0] + G, at[q][1] + G, ext[q][0][0], ext[q][0][1], dens, box[q][0] - 2 * G, box[q][1] - 2 * G) for q in ext}
    copies = [(*r, at[f'#{i}'][0] + 2, at[f'#{i}'][1] + 2) for i, r in enumerate(kr)]
    where = {n: w for (n, _), w in zip(keep, kw)}
    dr = None
    done = {}
    fresh = {}
    if deck:
        dr, dw = islands([(get(n)[0], get(n)[1]) for n in deck], c['old'])
        for M in (2048, 4096, 8192):
            for H in (M // 2, M):
                da = pack({i: (r[2] - r[0] + 4, r[3] - r[1] + 4) for i, r in enumerate(dr)}, M, H)
                if da:
                    break
            if da:
                break
        print('cockpit sheet', M, H, 'rects', len(dr))
        dc = [(*r, da[i][0] + 2, da[i][1] + 2) for i, r in enumerate(dr)]

    def moved(v, t, rows, rect, cps, W, H):
        q = v[:, 6:8][t].astype(float) * c['old']
        q[..., 1] = c['old'] - q[..., 1]
        C = np.array(cps)[rect]
        q = q - C[:, None, :2] + C[:, None, 4:6]
        return np.stack([q[..., 0] / W, 1 - q[..., 1] / H], -1)

    for n, (v, t, *rest) in {**data, **{'+' + k: x for k, x in extra.items()}}.items():
        if n in deck:
            uv = moved(v, t, None, dw[deck.index(n)], dc, M, H)
        elif n in where or n in parts:
            uv = np.zeros((len(t), 3, 2))
            if n in parts:
                ch, m = parts[n]
                for q in np.unique(ch[ch != '']):
                    X, Y, a, b, d, w, h = charts[q]
                    s = ch == q
                    g = (m[s] - [a, b]) * d
                    g = np.clip(g, 0, [w, h])
                    uv[s] = np.stack([(g[..., 0] + X) / N, 1 - (g[..., 1] + Y) / N], -1)
            if n in where:
                k = np.arange(len(t)) if n[0] == '+' else np.flatnonzero(parts[n][0] == '')
                uv[k] = moved(v, t[k], None, where[n], copies, N, N)
        else:
            done[n] = (v, t, *rest)
            continue
        full = np.concatenate([v[t.ravel()][:, :6], uv.reshape(-1, 2)], 1).astype('f4')
        key = np.concatenate([t.reshape(-1, 1), np.round(uv.reshape(-1, 2) * N * 4)], 1)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        done[n] = (full[first], inv.reshape(-1, 3).astype('i4'), *rest)
    ex = {k[1:]: done.pop(k) for k in list(done) if k[0] == '+'}
    return done, ex, dict(charts=charts, copies=copies, hold=c['hold'], deck=dict(size=(M, H), copies=dc) if deck else None, density=dens)


if __name__ == '__main__':
    from load import load

    k = sys.argv[1]
    d = pickle.load(open(f'{WORK}/{k}.pkl', 'rb'))
    a, ex, info = build(P5 if k == 'p5' else YAL, d, load('neptune-gear.bin') if k == 'p5' else {})
    from covers import places

    if k == 'p5':
        ex = places(k, ex, info['charts'])
    else:
        a = places(k, a, info['charts'])
    print(sum(len(x[0]) for x in d.values()), '->', sum(len(x[0]) for x in a.values()))
    pickle.dump((a, ex, info), open(f'{WORK}/{k}_atlas.pkl', 'wb'))
    print(info['charts'], info['deck'] and info['deck']['size'])
