"""Gives the Praetor's right side a piece of the paint sheet of its own where the air force's name stands.
The mod lets both sides of the hull wear the same paint, so a name painted there reads backwards on the right. The faces under
the name on the right keep their shape and move to an empty spot of the sheet, onto a copy of their paint with the name turned."""
import json
import os
import pickle
import re

import numpy as np

from render import nrm, world

WORK = os.environ['LOOKS_WORK']
S = 4096
FRONT, MIDDLE, HEIGHT = 25.2, .75, .85          # the name's front end, height above the axis and size of its letters, in metres
LONGEST = 13.6
SPARE = 10          # paint kept around the moved faces, for the smaller sizes of the picture
FACES = re.compile('/fuselage_F(_lod1)?$')


def build():
    """The moved faces by part, and the pieces of paint to copy: (row, column, height, width, new row, new column)."""
    found = []
    for x in pickle.load(open(f'{WORK}/praetor/geo.pkl', 'rb')):
        if not x['path'].startswith('/Praetor/') or not FACES.search(x['path']):
            continue
        k = [i for i, m in enumerate(x['mats']) if m == 'Praetor_skin'][0]
        t, w = x['tris'][k], world(x)
        p, n = w[t], nrm(x)[t].mean(1)
        low, high = p.min(1), p.max(1)
        under = ((high[:, 1] > MIDDLE - HEIGHT * .6) & (low[:, 1] < MIDDLE + HEIGHT * .6) & (high[:, 2] > FRONT - LONGEST) & (low[:, 2] < FRONT + .1)
                 & (p[..., 0].mean(1) > 0) & (n[:, 0] > .1))
        i = np.where(under)[0]
        u = x['uv'][t[i]]
        found.append((x['path'], k, i, np.stack([(1 - u[..., 1]) * S, u[..., 0] * S], -1)))
    # Faces whose paint lies together move together.
    boxes = [[*q.min(0), *q.max(0)] for _, _, _, places in found for q in places]
    groups = []
    for b in boxes:
        near = [g for g in groups if g[0] < b[2] + 4 and g[1] < b[3] + 4 and g[2] > b[0] - 4 and g[3] > b[1] - 4]
        groups = [g for g in groups if g not in near] + [[min(g[0] for g in near + [b]), min(g[1] for g in near + [b]), max(g[2] for g in near + [b]), max(g[3] for g in near + [b])]]
    free = np.load(f'{WORK}/praetor/map.npz')['part'] == 0
    x, y, size = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'swatch.json')))['praetor']
    free[y - 8:y + 2 * size + 8, x - 2:x + 4 * size + 2] = False          # the fittings' colours
    pieces = []
    for g in sorted(groups):
        r, c = int(g[0]) - SPARE, int(g[1]) - SPARE
        h, w = min(int(g[2]) + SPARE, S) - r, min(int(g[3]) + SPARE, S) - c
        total = np.pad(np.cumsum(np.cumsum(~free, 0, dtype='i4'), 1), ((1, 0), (1, 0)))
        empty = total[h:, w:] - total[:-h, w:] - total[h:, :-w] + total[:-h, :-w] == 0
        rows, columns = np.nonzero(empty)
        assert len(rows), 'no room on the sheet'
        pieces.append((r, c, h, w, int(rows[0]), int(columns[0])))
        free[rows[0]:rows[0] + h, columns[0]:columns[0] + w] = False
    parts = {}
    for path, k, i, places in found:
        moves, at = [], places.mean(1)
        for r, c, h, w, r2, c2 in pieces:
            mine = (at[:, 0] > r) & (at[:, 0] < r + h) & (at[:, 1] > c) & (at[:, 1] < c + w)
            if mine.any():
                moves.append(((c2 - c) / S, (r - r2) / S, i[mine]))
        assert sum(len(m[2]) for m in moves) == len(i)
        parts[path] = (k, moves)
    return parts, pieces


def load():
    return pickle.load(open(f'{WORK}/praetor/moved.pkl', 'rb'))


def apply(xs):
    """The parts as the plugin makes them, for pictures."""
    parts, out = load()[0], []
    for x in xs:
        if x['path'] in parts:
            k, moves = parts[x['path']]
            t = x['tris'][k].copy()
            v, n, uv = [x['v']], [x['n']], [x['uv']]
            for dx, dy, i in moves:
                old = t[i].ravel()
                t[i] = np.arange(len(old)).reshape(-1, 3) + sum(map(len, v))
                v.append(x['v'][old]), n.append(x['n'][old]), uv.append(x['uv'][old] + (dx, dy))
            tris = list(x['tris'])
            tris[k] = t
            x = dict(x, v=np.concatenate(v), n=np.concatenate(n), uv=np.concatenate(uv), tris=tris)
        out.append(x)
    return out


def copy(image, turned):
    """Fills the pieces of an image of the sheet from the one with the name turned round."""
    for r, c, h, w, r2, c2 in load()[1]:
        image[r2:r2 + h, c2:c2 + w] = turned[r:r + h, c:c + w]


if __name__ == '__main__':
    made = build()
    pickle.dump(made, open(f'{WORK}/praetor/moved.pkl', 'wb'))
    print(*made[1], {p: [len(m[2]) for m in v[1]] for p, v in made[0].items()})
