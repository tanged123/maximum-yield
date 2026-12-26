"""Where on the aircraft each point of the paint sheet lies, with the landing gear's doors closed. Writes place.npz."""
import pickle
import numba as nb
import numpy as np
from archive import WORK, matrix
from gear import movement

SIZE = 4096


@nb.njit(cache=True)
def fill(P, N, UV, piece, pos, nor, part, twice, S):
    for i in range(len(P)):
        x, y = UV[i, :, 0] * S - .5, (1 - UV[i, :, 1]) * S - .5
        d = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
        if abs(d) < 1e-9:
            continue
        for r in range(max(0, int(np.floor(y.min())) - 1), min(S - 1, int(np.ceil(y.max())) + 1) + 1):
            for c in range(max(0, int(np.floor(x.min())) - 1), min(S - 1, int(np.ceil(x.max())) + 1) + 1):
                a = ((y[1] - y[2]) * (c - x[2]) + (x[2] - x[1]) * (r - y[2])) / d
                b = ((y[2] - y[0]) * (c - x[2]) + (x[0] - x[2]) * (r - y[2])) / d
                g = 1 - a - b
                low = min(a, b, g)
                inside = low >= -1e-4
                if not inside and low < -min(1.2 / np.sqrt(abs(d)), .5):
                    continue
                if part[r, c] > 0:
                    if inside:
                        e = 0.
                        for k in range(3):
                            e += (pos[r, c, k] - (a * P[i, 0, k] + b * P[i, 1, k] + g * P[i, 2, k])) ** 2
                        if e > .01:
                            twice[r, c] = 1
                    continue
                if part[r, c] < 0 and not inside:
                    continue
                for k in range(3):
                    pos[r, c, k] = a * P[i, 0, k] + b * P[i, 1, k] + g * P[i, 2, k]
                    nor[r, c, k] = a * N[i, 0, k] + b * N[i, 1, k] + g * N[i, 2, k]
                part[r, c] = piece[i] if inside else -piece[i]


if __name__ == '__main__':
    pieces, _ = pickle.load(open(f'{WORK}/pieces.pkl', 'rb'))
    move = movement()[0]
    S = SIZE
    pos, nor = np.zeros((S, S, 3), 'f4'), np.zeros((S, S, 3), 'f4')
    part, twice = np.zeros((S, S), 'i2'), np.zeros((S, S), 'u1')
    names = ['']
    # The outer skin comes first, so that where two pieces share paint the skin decides.
    for p in sorted(pieces, key=lambda p: (not p.get('hull'), p['holder'].startswith('gear:'))):
        if p['sheet'] != 'skin':
            continue
        v, n, uv, t = p['near']
        if p['holder'].startswith('gear:LandingGear'):
            row = move[p['holder'][5:]][0][0]
            m = matrix(row[3:])
            v, n = v @ m.T + row[:3], n @ m.T
        names.append(p['part'] + '/' + p['holder'])
        fill(v[t].astype('f8'), n[t].astype('f8'), uv[t].astype('f8') % 1.0000001, np.full(len(t), len(names) - 1), pos, nor, part, twice, S)
    nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6)
    print('used', (part != 0).mean(), 'shared', twice.mean())
    np.savez(f'{WORK}/place.npz', pos=pos, nor=nor.astype('f2'), part=part, twice=twice, names=np.array(names))
