"""open edges of the outer skin that were closed before, and the reverse"""

import pickle, numpy as np, sys
from smooth import weld
from collections import Counter
from shapes import SKIN


def openedges(f):
    X = [x for x in pickle.load(open(f, 'rb')) if SKIN(x)]
    W = [x['v'] + x['m'][:3, 3] for x in X]
    I = weld(W)
    P = {}
    C = Counter()
    for w, i, x in zip(W, I, X):
        for a, p in zip(i, w):
            P[a] = p
        for t in i[x['tris'][0]]:
            for a, b in ((0, 1), (1, 2), (2, 0)):
                if t[a] != t[b]:
                    C[tuple(sorted((t[a], t[b])))] += 1
    e = [k for k, n in C.items() if n == 1]
    return np.array([[P[a], P[b]] for a, b in e])


for f in ('kr/geo.pkl', 'kr/shaped.pkl'):
    e = openedges(f)
    L = np.linalg.norm(e[:, 0] - e[:, 1], axis=1)
    m = e.mean(1)
    print(f, 'open edges', len(e), 'length m', L.sum().round(1), 'forward of -1:', L[m[:, 2] > -1].sum().round(1))
    k = (m[:, 2] > 1.5) & (m[:, 1] > -1.1) & (m[:, 0] < -0.1)
    print(np.round(e[k][:14], 3).tolist())
