"""Shapes for the inside of a cockpit: boxes, turned parts, tubes, switches, knobs and lamps. The game's axes (right, up, forward), metres.

A Kit collects faces. Each has a paint, a colour's name that cabin_painter.py knows, or 'panel' with its place on the sheet of
cabin_labels.py, and belongs to a group, which moves as one.
"""
import math
import numpy as np


class Kit:
    def __init__(self):
        self.v, self.f = [], []                     # points; (corners, paint, uv or None, smooth, group)
        self.group = 'tub'                          # what is added next belongs to this

    def add(self, pts, faces, paint, uv=None, smooth=False, at=None):
        pts = np.asarray(pts, float)
        if at is not None: pts = at(pts)
        o = len(self.v); self.v += pts.tolist()
        for i, f in enumerate(faces): self.f.append(([o + q for q in f], paint, None if uv is None else uv[i], smooth, self.group))

    def box(self, lo, hi, paint, at=None, bevel=.0, top=None):
        """A box; the upper edges are cut by bevel. top = (paint, uv corners) for its upper face."""
        (a, b, c), (d, e, g) = lo, hi; k = min(bevel, (d - a) / 2.2, (g - c) / 2.2, (e - b))
        p = [(a, b, c), (d, b, c), (d, b, g), (a, b, g), (a, e - k, c), (d, e - k, c), (d, e - k, g), (a, e - k, g),
             (a + k, e, c + k), (d - k, e, c + k), (d - k, e, g - k), (a + k, e, g - k)]
        side = [(0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        if k > 0: side += [(4, 8, 9, 5), (5, 9, 10, 6), (6, 10, 11, 7), (7, 11, 8, 4)]
        self.add(p, side + [(0, 1, 2, 3)], paint, at=at)
        self.add(p, [(8, 11, 10, 9)], top[0] if top else paint, [top[1]] if top else None, at=at)

    def lathe(self, prof, paint, at=None, n=16, caps=True):
        """prof = (radius, height) from bottom to top, about the upward axis"""
        p = [(r * math.cos(2 * math.pi * j / n), h, r * math.sin(2 * math.pi * j / n)) for r, h in prof for j in range(n)]
        m = len(prof); f = [(i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n) for i in range(m - 1) for j in range(n)]
        self.add(p, f, paint, smooth=True, at=at)
        if caps: self.add(p[(m - 1) * n:], [tuple(range(n))[::-1]], paint, at=at)

    def tube(self, path, r, paint, n=8, at=None):
        path = np.asarray(path, float); d = np.gradient(path, axis=0); d /= np.linalg.norm(d, axis=1)[:, None]
        up = np.array([0, 1, 0]) if abs(d[0][1]) < .9 else np.array([1, 0, 0]); p = []
        for c, t in zip(path, d):
            s = np.cross(up, t); s /= np.linalg.norm(s); u = np.cross(t, s); up = u
            p += [c + r * (math.cos(2 * math.pi * j / n) * s + math.sin(2 * math.pi * j / n) * u) for j in range(n)]
        m = len(path); f = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(m - 1) for j in range(n)]
        self.add(p, f, paint, smooth=True, at=at)
        self.add(p[:n], [tuple(range(n))[::-1]], paint, at=at); self.add(p[-n:], [tuple(range(n))], paint, at=at)


def place(x, y, z, pitch=0., roll=0., yaw=0.):
    """Local (right, up, forward) to the aircraft. pitch lifts the front."""
    cp, sp, cr, sr, cy, sy = math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll), math.cos(yaw), math.sin(yaw)
    P = np.array([[1, 0, 0], [0, cp, sp], [0, -sp, cp]]); R = np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]]); Y = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    M = Y @ P @ R
    return lambda p: np.asarray(p) @ M.T + (x, y, z)


def chain(outer, inner): return lambda p: outer(inner(p))


def switch(k, at, up=True, guard=None, tall=.017):
    k.lathe([(.0062, 0), (.0062, .003), (.004, .0045)], 'metal', at, 6)
    a = chain(at, place(0, .003, 0, .42 if up else -.42)); k.lathe([(.0016, 0), (.0021, tall * .7), (.0028, tall), (.0018, tall + .002)], 'metal', a, 8)
    if guard: k.box((-.008, .002, -.013), (.008, .016, .013), guard, at, .003)


def knob(k, at, r=.011, h=.014, paint='black'):
    k.lathe([(r * 1.25, 0), (r * 1.25, .002), (r, .003), (r * .93, h), (r * .75, h + .0015)], paint, at, 18); k.box((-.0012, h, 0), (.0012, h + .0024, r * .9), 'white', at)


def lamp(k, at, paint): k.lathe([(.0065, 0), (.0065, .003), (.0052, .0045), (.0045, .008), (.002, .0098)], paint, at, 12)


def screws(k, at, w, d):
    for x in (-w, w):
        for z in (-d, d): k.lathe([(.0036, 0), (.0034, .0012)], 'metal', chain(at, place(x, 0, z)), 8)


def beside(face, x, z): return chain(face, place(x, 0, z))


def grip(k, g):
    """A stick's handle, 15 cm tall, with trigger and buttons"""
    k.lathe([(.017, -.006), (.02, 0), (.0195, .012), (.0165, .02), (.0185, .04), (.0175, .058), (.019, .078), (.0165, .094), (.021, .105), (.0245, .116), (.0245, .134), (.02, .143), (.01, .147)], 'black', g, 20)
    k.box((-.0215, .104, -.016), (.0215, .137, .024), 'black', g, .006); k.lathe([(.0058, 0), (.0058, .004), (.0035, .006)], 'red', chain(g, place(-.009, .1455, -.006)), 12)
    k.lathe([(.0045, 0), (.006, .003), (.006, .006)], 'grey', chain(g, place(.009, .1455, -.002)), 10); k.box((-.0045, .085, .018), (.0045, .115, .031), 'red', g, .003); k.box((-.004, .02, .02), (.004, .098, .026), 'metal', g, .002)


def plate(k, at, w, d, uv, h=.012):
    """A panel w by d (halves) with labels on its face, let into what it stands on. Returns where the face lies."""
    u0, v0, u1, v1 = uv
    k.box((-w, -.002, -d), (w, h, d), 'dark', at, .0025, ('panel', [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]))
    face = chain(at, place(0, h, 0)); screws(k, face, w - .008, d - .008); return face
