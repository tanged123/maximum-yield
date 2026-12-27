"""Finds for every texel of a sheet the place on the aircraft it covers: position, direction and section."""

import sys
import re
import pickle
import numpy as np
from load import WORK
from numba import njit
from geo import SKIP
from load import PL


@njit(cache=True)
def fill(uv, p, n, t, sec, N, pos, nor, own, far, hull):
    for f in range(len(t)):
        a, b, c = t[f]
        x0, y0, x1, y1, x2, y2 = uv[a, 0], uv[a, 1], uv[b, 0], uv[b, 1], uv[c, 0], uv[c, 1]
        d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(d) < 1e-7:
            continue
        for y in range(max(0, int(np.floor(min(y0, y1, y2) - 1))), min(N - 1, int(max(y0, y1, y2) + 1)) + 1):
            for x in range(max(0, int(np.floor(min(x0, x1, x2) - 1))), min(N - 1, int(max(x0, x1, x2) + 1)) + 1):
                r = ((x - x0) * (y2 - y0) - (x2 - x0) * (y - y0)) / d
                s = ((x1 - x0) * (y - y0) - (x - x0) * (y1 - y0)) / d
                e = 0.02
                if r >= -e and s >= -e and r + s <= 1 + e:
                    q = (
                        np.hypot(
                            p[a, 0] + (p[b, 0] - p[a, 0]) * r + (p[c, 0] - p[a, 0]) * s, p[a, 1] + (p[b, 1] - p[a, 1]) * r + (p[c, 1] - p[a, 1]) * s
                        )
                        if hull
                        else 0.0
                    )
                    if own[y, x] != 65535 and q < far[y, x] + 0.02:
                        continue  # of hull plates behind each other the outermost counts
                    far[y, x] = q
                    own[y, x] = sec[f]
                    for k in range(3):
                        pos[y, x, k] = p[a, k] + (p[b, k] - p[a, k]) * r + (p[c, k] - p[a, k]) * s
                        nor[y, x, k] = np.int8(max(-127, min(127, 127 * (n[a, k] + (n[b, k] - n[a, k]) * r + (n[c, k] - n[a, k]) * s))))


HULL = re.compile(r'^(nose|cockpit|fuselage_.*|tail|tailcone|Darkreach|FastBomber1|B52)$')
OUT = re.compile(r'^\$d\d_|flightdeck|\$deck|\$column|wheelGrip|hrottle|pedal|Handle|Lever|CDU|navlens|\$liner|\$inside|structure|wingframe')


def centre(n, v):
    """From the middle line of the hull or the engine to each point."""
    if re.search('^(engine|intake)', n):
        return v[:, :2] - (v[:, :2].min(0) + v[:, :2].max(0)) / 2
    return v[:, :2] * [1, 1]


def bake(k, N, data=None, panels=None):
    """panels: a pattern for the sections that count before all others. The last result marks the edges of these."""
    data = data or pickle.load(open(f'{WORK}/{k}.pkl', 'rb'))
    names = [n for n in data if not OUT.search(n) and len(data[n][1])]
    names.sort(key=lambda n: bool(re.search(r'R\d?$', n)))  # the left side first where both share a place
    pos = np.zeros((N, N, 3), 'f4')
    nor = np.zeros((N, N, 3), 'i1')
    own = np.full((N, N), 65535, 'u2')
    far = np.zeros((N, N), 'f4')
    jobs = []
    for i, n in enumerate(names):
        v, t = data[n][:2]
        uv = np.stack([v[:, 6] * N - 0.5, (1 - v[:, 7]) * N - 0.5], 1).astype('f8')
        jobs.append((i, uv, v, t.astype('i8'), (v[:, 3:5][t].mean(1) * centre(n, v)[t].mean(1)).sum(1) > 0))
    for outer in (True, False):  # the outside first, where an inner wall shares its place
        for i, uv, v, t, out in jobs:
            q = t[out == outer]
            fill(uv, v[:, :3], v[:, 3:6], q, np.full(len(q), i), N, pos, nor, own, far, outer and bool(HULL.match(names[i])))
    rim = np.zeros((N, N), bool)
    if panels:
        far[:] = -1
        on = np.zeros((N, N), 'i4')
        for i, uv, v, t, out in jobs:
            if panels.match(names[i]):
                faces = t[v[:, 4][t].mean(1) < 0.1]  # not their inner sides
                fill(uv, v[:, :3], v[:, 3:6], faces, np.full(len(faces), i), N, pos, nor, own, far, False)
        on[own < 65535] = 1
        is_panel = np.array([bool(panels.match(n)) for n in names] + [False] * (65536 - len(names)))
        on[is_panel[own]] = 2 + own[is_panel[own]]
        for axis in (0, 1):
            for step in (1, -1):
                other = np.roll(on, step, axis)
                rim |= (on > 1) & (other > 0) & (other != on)
    return names, pos, nor, own, rim


if __name__ == '__main__':
    from PIL import Image

    k = sys.argv[1]
    names, pos, nor, own, _ = bake(k, 2048)
    c = np.random.default_rng(1).integers(60, 255, (65536, 3)).astype('u1')
    c[65535] = 0
    Image.fromarray(c[own]).resize((1000, 1000)).save(f'{WORK}/own_{k}.jpg')
    print(k, 'used', (own < 65535).mean())
