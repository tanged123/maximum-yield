"""Paints the panels around and over the P-5's wheels like the skin beside them.

The mod gives them one flat grey. They get places in the hull's and wing's charts instead, moved to the nearest stretch
of skin, because no skin and so no paint lies under the panels themselves. Any livery made for the sheet then fits.
"""

import re
import numpy as np
from atlas import P5, cls
from load import WORK

SHEET = 8192  # the charts count in these, whatever the size of the picture
WING_FROM = 2.05  # the hull's skin ends here
HINGE, FOLD = np.array([3.005, -1.17, 0]), np.radians(79)  # the leg turns inwards when the gear goes up
PANEL = re.compile(r'\$(fixed surround|strut cover|door) ([LRN])(\d?)')


def gear_up(p, panel):
    """where a panel's points are with the gear up; the first two strut covers ride on the leg"""
    if panel.group(1) != 'strut cover' or panel.group(3) == '2':
        return p
    s = -1 if panel.group(2) == 'L' else 1
    a = -s * FOLD
    turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    pivot = HINGE * [s, 1, 1]
    return (p - pivot) @ turn.T + pivot


def repaint(gear, charts):
    m = np.load(f'{WORK}/p5_map.npz')
    n = int(m['N'])
    skin = np.zeros((n, n), bool)
    skin[m['r'], m['c']] = True
    faces = []
    for name, (v, t, *_) in gear.items():
        panel = PANEL.match(name)
        if not panel:
            continue
        p = gear_up(v[:, :3].astype(float), panel)[t]
        f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        f /= np.maximum(np.linalg.norm(f, axis=1), 1e-12)[:, None]
        chart, uv = cls(P5, 'fuselage_F', p, f)
        wing_chart, wing_uv = cls(P5, 'wing1a_R', p, f)
        out = np.abs(p[..., 0]).mean(1) > WING_FROM
        faces.append((name, np.where(out, wing_chart, chart), np.where(out[:, None, None], wing_uv, uv)))

    def places(chart, uv, move):
        x, y, u, w, density, width, height = charts[chart]
        q = (uv + move - [u, w]) * density
        inside = ((q >= 0) & (q <= [width, height])).all((1, 2))
        return q + [x, y], inside

    moves = {}
    for nose, chart in sorted({(name.startswith('$door'), c) for name, cs, _ in faces for c in cs}):
        uv = np.concatenate([u[c == chart] for name, c, u in faces if name.startswith('$door') == nose])
        uv = np.concatenate([uv, uv.mean(1, keepdims=True)], 1)
        # along the aircraft, and on the wing also outwards, since its skin starts a little further out than the panels
        if chart.startswith('hull'):
            tries = [(z, 0) for z in np.arange(-4, 4, 0.05)]
        else:
            tries = [(x if chart.startswith('wingR') else -x, z) for x in np.arange(0, 2, 0.05) for z in np.arange(-3, 3, 0.05)]
        for move in sorted(tries, key=lambda t: np.hypot(*t)):
            q, inside = places(chart, uv, move)
            i = (q * n / SHEET).astype(int).clip(0, n - 1)
            if inside.all() and skin[i[..., 1], i[..., 0]].mean() > 0.995:
                moves[nose, chart] = move
                break
        else:
            raise ValueError(f'no stretch of skin on {chart} is long enough')
    print('gear panels moved by', {f"{'nose' if nose else 'main'} {c}": np.round(x, 2).tolist() for (nose, c), x in moves.items()}, 'm')
    done = dict(gear)
    for name, chart, uv in faces:
        v, t, *rest = gear[name]
        q = np.zeros_like(uv)
        for c in np.unique(chart):
            q[chart == c] = places(c, uv[chart == c], moves[name.startswith('$door'), c])[0]
        q = np.stack([q[..., 0] / SHEET, 1 - q[..., 1] / SHEET], -1).reshape(-1, 2)
        points = np.concatenate([v[t.ravel()][:, :6], q], 1).astype('f4')
        points, places_ = np.unique(points, axis=0, return_inverse=True)
        done[name] = (points, places_.reshape(-1, 3).astype('i4'), *rest)
    return done
