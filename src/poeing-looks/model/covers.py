"""Paints the gear's doors and panels as part of the skin around them, so that lines, stains and markings run through.

The mod gives them a picture of their own. Here they get the places on the sheet that the skin would have where they are with
the gear up, and prep.py poses them the same way, so paint.py treats them like any other stretch of skin.
"""

import re
import numpy as np
from atlas import P5, YAL, base, cls

SHEET = 8192  # the charts count in these, whatever the size of the picture
PLANE = {'p5': P5, 'yal': YAL}
PANEL = {
    'p5': re.compile(r'\$(fixed surround|strut cover|door) ([LRN])(\d?)$'),
    'yal': re.compile(r'\$door([NWB])([LR]?)([lr])$'),
    'e9': re.compile(r'(leafBase|leafTip|noseLong|noseShort|plate\w+)_([LR])$'),
}


def turn(v, axis, degrees, pivot):
    """points and normals of v turned about a line, the way Unity's AngleAxis does"""
    n = np.array(axis, float) / np.linalg.norm(axis)
    a = np.radians(degrees)
    k = np.array([[0, -n[2], n[1]], [n[2], 0, -n[0]], [-n[1], n[0], 0]])
    r = np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k
    v = np.array(v, float)
    v[:, :3] = (v[:, :3] - pivot) @ r.T + pivot
    v[:, 3:6] = v[:, 3:6] @ r.T
    return v


def gear_up(plane, name, v):
    """A panel's points with the gear up, or None if the section isn't a panel. The hinges are the mod's."""
    panel = PANEL[plane].match(base(name)) if plane in PANEL else None
    if not panel:
        return None
    side = -1 if panel.group(2) == 'L' else 1
    what = panel.group(1)
    if plane == 'p5' and what == 'strut cover' and panel.group(3) != '2':  # these two ride on the leg
        return turn(v, (0, 0, 1), -79 * side, (3.005 * side, -1.17, 0))
    if plane == 'e9' and what.startswith('plate'):  # these too
        return turn(v, (0, 0, 1), -90 * side, (3.3 * side, -0.985, -1.02))
    if plane == 'e9' and what == 'noseShort':
        return turn(v, (0.006 * side, 0.075, 1), -85 * side, (0.265 * side, -1.825, 15.91))
    return np.array(v, float)


def cut(p, v, t, x):
    """splits the faces that cross |x| = x, so that each lies in one chart. p: points with the gear up, v: points as stored"""
    p, v = list(p), list(v)
    made = {}

    def between(a, b):
        key = (min(a, b), max(a, b))
        if key not in made:
            f = (x - abs(p[key[0]][0])) / (abs(p[key[1]][0]) - abs(p[key[0]][0]))
            made[key] = len(p)
            for q in (p, v):
                q.append(q[key[0]] * (1 - f) + q[key[1]] * f)
        return made[key]

    faces = []
    for f in t.tolist():
        out = [abs(p[i][0]) > x for i in f]
        if sum(out) in (0, 3):
            faces.append(f)
            continue
        i = out.index(sum(out) == 1)  # the corner that is alone on its side
        a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
        ab, ac = between(a, b), between(a, c)
        faces += [[a, ab, ac], [ab, b, c], [ab, c, ac]]
    return np.array(p), np.array(v), np.array(faces, 'i4')


def places(plane, data, charts):
    """data with its panels on the skin's places of the sheet. Their inner sides keep the picture they had."""
    c = PLANE[plane]
    hull_name, wing_name = 'fuselage_F', {'p5': 'wing1a_R', 'yal': 'wing1_R'}[plane]
    wing_from = charts['wingRB'][2] + 0.02
    done = dict(data)
    for name, (v, t, *rest) in data.items():
        p = gear_up(plane, name, v)
        if p is None or not len(t):
            continue
        p, v, t = cut(p, np.array(v, float), t, wing_from)
        q = p[:, :3][t]
        f = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        f /= np.maximum(np.linalg.norm(f, axis=1), 1e-12)[:, None]
        skin = f[:, 1] < -0.1 if plane == 'yal' else np.ones(len(t), bool)  # the P-5's have no inner side
        wing = (np.abs(q[..., 0]).mean(1) > wing_from) & (np.abs(f[:, 1]) > c['wing_tilt'])
        chart, uv = cls({**c, 'wing_from': 99}, hull_name, q, f)  # the hull's place for all, then the wing's further out
        wing_chart, wing_uv = cls(c, wing_name, q, np.where(f[:, 1:2] < 0, f, -f))
        chart, uv = np.where(wing, wing_chart, chart), np.where(wing[:, None, None], wing_uv, uv)
        at = np.stack([v[t][..., 6] * SHEET, (1 - v[t][..., 7]) * SHEET], -1)
        for one in np.unique(chart[skin]):
            X, Y, a, b, density, w, h = charts[str(one)]
            i = skin & (chart == one)
            at[i] = np.clip((uv[i] - [a, b]) * density, 0, [w, h]) + [X, Y]
        at = np.stack([at[..., 0] / SHEET, 1 - at[..., 1] / SHEET], -1).reshape(-1, 2)
        points = np.concatenate([v[t.ravel()][:, :6], at], 1).astype('f4')
        points, which = np.unique(points, axis=0, return_inverse=True)
        done[name] = (points, which.reshape(-1, 3).astype('i4'), *rest)
    return done
