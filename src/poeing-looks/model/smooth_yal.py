"""Takes the dents out of the YAL-1: its hull and wings are measured as height maps, and points near the smooth map come to lie in it."""

import numpy as np
from scipy.ndimage import median_filter, gaussian_filter, map_coordinates, distance_transform_edt
from numba import njit


@njit(cache=True)
def raster(u, h, t, W, H, out):
    for a, b, c in t:
        x0, y0, x1, y1, x2, y2 = u[a, 0], u[a, 1], u[b, 0], u[b, 1], u[c, 0], u[c, 1]
        d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(d) < 1e-9:
            continue
        for y in range(max(0, int(np.ceil(min(y0, y1, y2)))), min(H - 1, int(max(y0, y1, y2))) + 1):
            for x in range(max(0, int(np.ceil(min(x0, x1, x2)))), min(W - 1, int(max(x0, x1, x2))) + 1):
                s = ((x - x0) * (y2 - y0) - (x2 - x0) * (y - y0)) / d
                r = ((x1 - x0) * (y - y0) - (x - x0) * (y1 - y0)) / d
                if s >= -1e-6 and r >= -1e-6 and s + r <= 1.000001:
                    z = h[a] + (h[b] - h[a]) * s + (h[c] - h[a]) * r
                    if z > out[y, x] or out[y, x] < -1e8:
                        out[y, x] = z


import re
from scipy.ndimage import binary_erosion

STEP = 0.03


class Map:
    """A surface as heights over a plane. to: points -> (along, across, height); back: the same way round; way: height direction."""

    def __init__(s, data, pick, to, box, median, gauss, wrap=False, rim=0.2):
        (a0, a1), (b0, b1) = box
        s.a0, s.b0, s.to = a0, b0, to
        s.H, s.W = int((a1 - a0) / STEP) + 1, int((b1 - b0) / STEP) + 1
        m = np.full((s.H, s.W), -1e9)
        for n, (v, t, *_) in data.items():
            if len(t) and pick(n):
                u = to(v[:, :3].astype(float))
                q = np.stack([(u[:, 1] - b0) / STEP, (u[:, 0] - a0) / STEP], 1)
                t = t.astype('i8')
                if wrap:
                    t = t[np.ptp(q[:, 0][t], axis=1) < s.W / 2]
                raster(q, u[:, 2], t, s.W, s.H, m)
        s.seen = m > -1e8
        i = distance_transform_edt(~s.seen, return_indices=True)[1]
        m = m[tuple(i)]
        k = 4
        f = m[::k, ::k]  # the median at a quarter of the resolution
        e = 30 if wrap else 0  # both ends of a turn meet
        f = np.pad(f, ((0, 0), (e, e)), mode='wrap')
        f = median_filter(f, size=[int(w / STEP / k) | 1 for w in median], mode='nearest')
        f = gaussian_filter(f, [g / STEP / k for g in gauss], mode='nearest')[:, e : f.shape[1] - e]
        g = np.mgrid[0 : s.H, 0 : s.W] / k
        s.map = map_coordinates(f, g, order=1, mode='nearest')
        s.map = gaussian_filter(s.map, k / 2)
        s.ok = binary_erosion(s.seen, iterations=int(rim / STEP), border_value=1).astype(float)
        s.raw = m

    def at(s, g, u, order=1):
        return map_coordinates(g, [(u[:, 0] - s.a0) / STEP, (u[:, 1] - s.b0) / STEP], order=order, mode='nearest')


def polar(R):
    def to(p):
        a = np.arctan2(p[:, 0], p[:, 1])
        return np.stack([p[:, 2], a * R, np.hypot(p[:, 0], p[:, 1])], 1)

    return to


HULL = re.compile(r'^(\$d\d_)?(tail|nose|cockpit|fuselage_FF|fuselage_F|FastBomber1|fuselage_R|cheek_..|nozzles_.|\$bailDoor.|\$door...?)$')
WING = re.compile(r'^(\$d\d_)?(wingtip|wing2|wing1|wingroot|aileron|flap|\$spoiler)_?[LR]\d?$')


def dedent(data, near=0.09):
    base = lambda rx: lambda n: bool(rx.match(n)) and not re.match(r'\$d\d_', n)
    R = 3.0
    maps = [('hull', HULL, Map(data, base(HULL), polar(R), ((-28, 30.2), (-np.pi * R, np.pi * R)), (1.0, 1.0), (0.25, 0.2), True, 0.0), None)]
    for side in (-1, 1):
        for up in (1, -1):
            to = (lambda s, h: lambda p: np.stack([p[:, 2], p[:, 0] * s, p[:, 1] * h], 1))(side, up)
            maps.append(
                (
                    f'wing{side}{up}',
                    WING,
                    Map(
                        data,
                        (lambda b, s: lambda n: b(n) and (n.rstrip('0123456789')[-1] == 'L') == (s < 0))(base(WING), side),
                        to,
                        ((-17, 14), (4.2, 32)),
                        (0.8, 1.3),
                        (0.12, 0.4),
                    ),
                    (side, up),
                )
            )
    done = dict(data)
    moved = 0
    for n, (v, t, *rest) in data.items():
        for name, rx, m, way in maps:
            if not rx.match(n) or way and (n.rstrip('0123456789')[-1] == 'L') != (way[0] < 0):
                continue
            v = v.astype('f8').copy() if v.dtype != 'f8' else v
            p = v[:, :3]
            u = m.to(p)
            h = m.at(m.map, u)
            e = 0.05
            da = (m.at(m.map, u + [e, 0, 0]) - m.at(m.map, u - [e, 0, 0])) / 2 / e
            db = (m.at(m.map, u + [0, e, 0]) - m.at(m.map, u - [0, e, 0])) / 2 / e
            if way:
                normal = np.stack([-db * way[0], np.full(len(u), way[1]), -da], 1)
                out = np.array([0, way[1], 0.0])
            else:
                a = u[:, 1] / R
                s, c = np.sin(a), np.cos(a)
                k = db * R / np.maximum(h, 0.1)
                normal = np.stack([s - c * k, c + s * k, -da], 1)
                out = np.stack([s, c, 0 * s], 1)
            normal /= np.linalg.norm(normal, axis=1, keepdims=True)
            d = h - u[:, 2]
            w = np.clip((near - np.abs(d)) / (near * 0.35), 0, 1) * np.clip(m.at(m.ok, u) * 2 - 1, 0, 1)
            w = w * ((v[:, 3:6] * normal).sum(1) > 0.45)
            if way is None:
                w = w * np.clip((30 - np.abs(u[:, 0])) * 2, 0, 1)
            v[:, :3] = p + out * (d * w)[:, None]
            q = v[:, 3:6] * (1 - w[:, None]) + normal * w[:, None]
            v[:, 3:6] = q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)
            moved += (w > 0.5).sum()
        done[n] = (v.astype('f4'), t, *rest)
    print('settled', moved, 'of', sum(len(x[0]) for x in data.values()))
    return done
