"""Turns around faces that the mod's models have inside out. They showed as holes: at the P-5's left wing root and beside two of
the YAL-1's fairings under the wing."""

import re
import numpy as np

ROOT = re.compile(r'^(\$d\d_)?Darkreach$')  # the mod's name for the middle of the P-5's hull, with the wing roots
FAIRING = re.compile(r'^(\$d\d_)?(wing1|wingroot)_[LR]$')
FAIRING_X = 8.8  # metres from the middle of the YAL-1 to the middle of this fairing


def wrong_at_root(n, m):
    """The wing's underside must look down and its top up. n: directions, m: middles of the faces."""
    x, y, z = m.T
    root = (np.abs(x) > 1.95) & (np.abs(x) < 3.5) & (np.abs(z) < 5) & (np.abs(n[:, 1]) > 0.5)
    return root & (((y < -1.2) & (n[:, 1] > 0)) | ((y > -1.0) & (y < 0) & (n[:, 1] < 0)))


def wrong_at_fairing(n, m):
    """The fairing's sides must look away from its middle."""
    x, y, z = m.T
    side = np.sign(x)
    off = x * side - FAIRING_X
    on = (np.abs(off) < 0.9) & (np.abs(off) > 0.12) & (z > -5) & (z < 4) & (y < -1.7) & (np.abs(n[:, 0]) > 0.35)
    return on & (n[:, 0] * side * off < 0)


def turn_around(plane, data):
    pattern, wrong_in = {'p5': (ROOT, wrong_at_root), 'yal': (FAIRING, wrong_at_fairing)}[plane]
    done = dict(data)
    for name, (v, t, *rest) in data.items():
        if not pattern.match(name) or not len(t):
            continue
        p = v[:, :3][t].astype(float)
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        area = np.linalg.norm(n, axis=1)
        n /= np.maximum(area, 1e-12)[:, None]
        wrong = wrong_in(n, p.mean(1))
        if not wrong.any():
            continue
        if name[0] != '$':
            print(name, 'faces turned around:', wrong.sum())
        corners = v[t[wrong].ravel()].copy()
        # each point looks the way its faces do on average, so that the skin stays smooth
        _, point = np.unique(np.round(corners[:, :3], 3), axis=0, return_inverse=True)
        point = point.ravel()
        ways = np.zeros((point.max() + 1, 3))
        np.add.at(ways, point, np.repeat(-n[wrong] * area[wrong][:, None], 3, axis=0))
        corners[:, 3:6] = (ways / np.maximum(np.linalg.norm(ways, axis=1), 1e-12)[:, None])[point]
        t = t.copy()
        t[wrong] = (np.arange(len(corners)).reshape(-1, 3) + len(v))[:, ::-1]
        done[name] = (np.concatenate([v, corners]).astype(v.dtype), t, *rest)
    return done
