"""The closed nose: one smooth surface over the hole that the canopy and its frame leave. Places are metres in the aircraft:
x to the right, y up, z forward."""

import pickle
from collections import Counter, defaultdict

import bpy  # noqa: F401  mathutils comes with it
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from scipy.interpolate import CubicHermiteSpline, RBFInterpolator

# The sheet of paint: from back to front, and from the middle to the edge along the skin.
BACK, FRONT, HALF = 3.10, 6.40, 1.18
# The line of the back, from the hull behind the canopy down to the nose: where, how high, how steep.
SPINE = CubicHermiteSpline([3.25, 6.05], [.992, .372], [-.02, -.315])


class Part:
    """One mesh of the game's FS-20, in the aircraft's own places."""

    def __init__(self, game, name):
        found = next(p for p in game['P']['SmallFighter1'][0] if p['path'].split('/')[-1] == name)
        mesh, place = game['G'][found['mesh']], found['M']
        self.offset = place[:3, 3]
        self.points = mesh['v'] @ place[:3, :3].T + self.offset
        self.normals = mesh['n'][:, :3] @ np.linalg.inv(place[:3, :3])
        self.places = np.asarray(mesh['uv'])[:, :2] if mesh['uv'] is not None else None
        self.faces = np.asarray(mesh['t'][0])


def load(path):
    with open(path, 'rb') as file:
        return pickle.load(file)


def weld(points, faces, step=1e-3):
    """Joins points in the same place, so that only real edges are left."""
    _, index = np.unique(np.round(points / step).astype(int), axis=0, return_inverse=True)
    index = index.ravel()
    joined = np.zeros((index.max() + 1, 3))
    joined[index] = points
    faces = index[faces]
    a, b, c = faces.T
    return joined, faces[(a != b) & (b != c) & (a != c)]


def edges(faces):
    """The closed lines along which a surface ends, the longest first."""
    sides = Counter(map(tuple, np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])))
    following = defaultdict(list)
    for a, b in sides:
        if (b, a) not in sides:
            following[a].append(b)
    lines = []
    while following:
        line = [next(iter(following))]
        while following.get(line[-1]):
            after = following[line[-1]].pop()
            if not following[line[-1]]:
                del following[line[-1]]
            if after == line[0]:
                break
            line.append(after)
        else:
            following.pop(line[-1], None)
        lines.append(line)
    return sorted(lines, key=len, reverse=True)


def dense(line, step):
    """A closed line with a point at least every step."""
    found = []
    for a, b in zip(line, np.roll(line, -1, 0)):
        count = max(1, int(np.ceil(np.linalg.norm(b - a) / step)))
        found += [a + (b - a) * i / count for i in range(count)]
    return np.array(found)


def inwards(line):
    """Seen from above, which way the inside is at each point of a closed line."""
    x, z = line.T
    along = np.roll(line, -1, 0) - np.roll(line, 1, 0)
    along /= np.linalg.norm(along, axis=1)[:, None]
    turn = np.sign(np.sum(x * np.roll(z, -1) - np.roll(x, -1) * z))
    return np.stack([-along[:, 1], along[:, 0]], 1) * turn


def within(line, points):
    """Which points are inside a closed line."""
    inside = np.zeros(len(points), bool)
    for a, b in zip(line, np.roll(line, -1, 0)):
        crosses = (a[1] > points[:, 1]) != (b[1] > points[:, 1])
        rise = np.where(crosses, b[1] - a[1], 1)
        inside ^= crosses & (points[:, 0] < (b[0] - a[0]) * (points[:, 1] - a[1]) / rise + a[0])
    return inside


class Nose:
    def __init__(self, game):
        self.frame = Part(game, 'canopyFrame')
        points, faces = weld(self.frame.points, self.frame.faces)
        normals = np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]])
        normals /= np.linalg.norm(normals, axis=1)[:, None] + 1e-12
        outside = faces[normals[:, 1] > .12]
        self.joint = points[edges(outside)[0]]
        self.skin = points[outside]
        self.surface = self._surface()

    def _frame_height(self, x, z):
        for a, b, c in self.skin:
            d = (b[0] - a[0]) * (c[2] - a[2]) - (b[2] - a[2]) * (c[0] - a[0])
            if abs(d) < 1e-9:
                continue
            p = ((x - a[0]) * (c[2] - a[2]) - (z - a[2]) * (c[0] - a[0])) / d
            q = ((b[0] - a[0]) * (z - a[2]) - (b[2] - a[2]) * (x - a[0])) / d
            if p >= -1e-6 and q >= -1e-6 and p + q <= 1 + 1e-6:
                return a[1] + p * (b[1] - a[1]) + q * (c[1] - a[1])
        return None

    def _surface(self):
        """It meets the hull at the joint with the slope that the frame has there, so the light runs on without an edge."""
        ring = dense(self.joint, .05)
        flat = ring[:, [0, 2]]
        known = [(*p, y) for p, y in zip(flat, ring[:, 1])]
        for depth in (.03, .06):
            for x, z in flat + inwards(flat) * depth:
                y = self._frame_height(x, z)
                if y is not None:
                    known.append((x, z, y))
        known += [(0, z, float(SPINE(z))) for z in np.arange(3.35, 6.0, .1)]
        known = np.array(known)
        known = known[np.unique(known[:, :2].round(4), axis=0, return_index=True)[1]]
        on_spine = (known[:, 0] == 0) & (known[:, 1] > 3.3) & (known[:, 1] < 6.05)
        return RBFInterpolator(known[:, :2], known[:, 2], kernel='thin_plate_spline', smoothing=np.where(on_spine, 1e-3, 1e-5))

    def height(self, flat):
        return self.surface(np.atleast_2d(flat))

    def along(self, flat):
        """How far from the middle a point is, measured along the skin."""
        flat = np.atleast_2d(flat)
        steps = np.linspace(0, 1, 25)
        x = np.outer(flat[:, 0], steps)
        y = self.height(np.stack([x.ravel(), np.repeat(flat[:, 1], 25)], 1)).reshape(-1, 25)
        return np.sign(flat[:, 0]) * np.hypot(np.diff(x, axis=1), np.diff(y, axis=1)).sum(1)

    def place(self, flat):
        """Where a point is on the sheet of paint."""
        return np.stack([.5 + self.along(flat) / (2 * HALF), (np.atleast_2d(flat)[:, 1] - BACK) / (FRONT - BACK)], 1)

    def mesh(self, step=.07):
        """Points, normals, places on the sheet and faces. A skirt goes 35 mm down at the joint, so that no light comes through a crack."""
        ring = dense(self.joint, .055)
        flat, count = ring[:, [0, 2]], len(ring)
        half = np.arange(0, .9, step)
        x, z = np.meshgrid(np.concatenate([-half[:0:-1], half]), np.arange(3.17 + step, FRONT, step))
        grid = np.stack([x.ravel(), z.ravel()], 1)
        away = np.min(np.linalg.norm(grid[:, None] - flat[None], axis=2), axis=1)
        grid = grid[within(flat, grid) & (away > step * .55)]
        around = [(i, (i + 1) % count) for i in range(count)]
        found, _, faces, *_ = delaunay_2d_cdt([Vector(p) for p in np.concatenate([flat, grid])], around, [], 0, 1e-5)
        found, faces = np.array([tuple(p) for p in found]), np.array(faces)
        if len(found) != count + len(grid):
            raise ValueError('the joint crosses itself')
        faces = faces[within(flat, found[faces].mean(1))]
        y = self.height(found)
        y[:count] = ring[:, 1]
        points = np.stack([found[:, 0], y, found[:, 1]], 1)

        e = .004
        slope = [(self.height(found + d) - self.height(found - d)) / 2 / e for d in (np.array([e, 0]), np.array([0, e]))]
        normals = np.stack([-slope[0], np.ones(len(found)), -slope[1]], 1)
        normals /= np.linalg.norm(normals, axis=1)[:, None]
        # At the joint the light has to fall as on the hull beside it.
        for i in range(count):
            far = np.linalg.norm(self.frame.points - ring[i], axis=1) + (self.frame.normals[:, 1] <= .1) * 9
            near = np.argsort(far)[:3]
            near = near[self.frame.normals[near] @ normals[i] > .8]
            if len(near):
                mean = (self.frame.normals[near] / (far[near] + .01)[:, None]).sum(0)
                normals[i] = mean / np.linalg.norm(mean)
        places = self.place(found)

        inner = inwards(flat)
        low = ring - normals[:count] * .035
        low[:, [0, 2]] += inner * .006
        out = np.stack([-inner[:, 0], np.zeros(count), -inner[:, 1]], 1)
        a = np.arange(count) + len(points)
        b = np.roll(a, -1)
        skirt = np.concatenate([np.stack([a, b, b + count], 1), np.stack([a, b + count, a + count], 1)])
        points = np.concatenate([points, ring, low])
        normals = np.concatenate([normals, out, out])
        places = np.concatenate([places, places[:count], places[:count]])
        faces = np.concatenate([faces, skirt])
        corners = points[faces]
        turned = np.sum(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]) * normals[faces].mean(1), 1) < 0
        faces[turned] = faces[turned][:, ::-1]
        return points, normals, places, faces
