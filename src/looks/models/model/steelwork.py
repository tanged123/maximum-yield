"""Small things that show how large something is: beams, railings, ladders, stairs, doors and pipes."""
import numpy as np

import looks

UP = np.array([0., 1, 0])


def unit(v): return np.asarray(v, float) / np.linalg.norm(v)


class Steelwork:
    """Collects corners and triangles. All lengths are in metres."""

    def __init__(self, scale=(1 / 12, 1 / 40), start=(0, .3)):
        """scale: how much of the picture a metre takes, along a piece and across it. start: the place in the picture where each piece begins."""
        self.scale, self.start = scale, start
        self.corners, self.triangles, self.count = [], [], 0

    def quad(self, points, normals):
        """Four points in order, with one normal for all or one for each."""
        points = np.asarray(points, float)
        normals = np.broadcast_to(np.asarray(normals, float), (4, 3))
        if np.cross(points[1] - points[0], points[2] - points[0]) @ normals.sum(0) < 0: points, normals = points[::-1], normals[::-1]
        along = unit(points[1] - points[0])
        across = np.cross(normals[0], along)
        flat = np.stack([(points - points[0]) @ along, (points - points[0]) @ across], 1) * self.scale + self.start
        self.corners.append(np.hstack([points, normals, flat]))
        self.triangles.append(np.array([[0, 1, 2], [0, 2, 3]]) + self.count)
        self.count += 4

    def beam(self, a, b, width=.08, height=None, up=UP, ends=False):
        a, b, height = np.asarray(a, float), np.asarray(b, float), height or width
        forward = unit(b - a)
        side = np.cross(up, forward)
        side = unit(side if np.linalg.norm(side) > .05 else np.cross([0, 0, 1.], forward))
        top = np.cross(forward, side)
        s, t = side * width / 2, top * height / 2
        ring = [s + t, s - t, -s - t, -s + t]
        for i, normal in enumerate((side, -top, -side, top)):
            j = (i + 1) % 4
            self.quad([a + ring[i], b + ring[i], b + ring[j], a + ring[j]], normal)
        if ends:
            self.quad([a + r for r in ring], -forward)
            self.quad([b + r for r in ring], forward)

    def box(self, low, high):
        low, high = np.minimum(low, high).astype(float), np.maximum(low, high).astype(float)
        middle = (low + high) / 2
        self.beam([low[0], middle[1], middle[2]], [high[0], middle[1], middle[2]], high[2] - low[2], high[1] - low[1], ends=True)

    def pipe(self, points, radius, sides=8):
        for a, b in zip(points, points[1:]):
            a, b = np.asarray(a, float), np.asarray(b, float)
            forward = unit(b - a)
            side = unit(np.cross(forward, UP if abs(forward[1]) < .9 else [1, 0, 0]))
            top = np.cross(forward, side)
            ring = [np.cos(t) * side + np.sin(t) * top for t in np.linspace(0, 2 * np.pi, sides + 1)]
            for p, q in zip(ring, ring[1:]): self.quad([a + p * radius, b + p * radius, b + q * radius, a + q * radius], [p, p, q, q])

    def drum(self, foot, radius, height, sides=16):
        """A standing cylinder with a lid."""
        foot = np.asarray(foot, float)
        self.pipe([foot, foot + UP * height], radius, sides)
        rim = [foot + UP * height + radius * np.array([np.cos(t), 0, np.sin(t)]) for t in np.linspace(0, 2 * np.pi, sides + 1)]
        for i in range(0, sides, 2): self.quad([foot + UP * height, rim[i], rim[i + 1], rim[i + 2]], UP)

    def railing(self, points, gap=2.4, height=1.1, up=UP):
        points = [np.asarray(p, float) for p in points]
        for a, b in zip(points, points[1:]):
            count = max(1, round(np.linalg.norm(b - a) / gap))
            for i in range(count + (b is points[-1])): self.beam(a + (b - a) * i / count, a + (b - a) * i / count + up * height, .08)
            self.beam(a + up * height, b + up * height, .08, up=up)
            self.beam(a + up * height * .55, b + up * height * .55, .06, up=up)
            self.beam(a + up * .08, b + up * .08, .03, .16, up=up)

    def deck(self, low, high, thickness=.14):
        """A flat walkway. low and high are two opposite corners of its upper face."""
        self.box([low[0], low[1] - thickness, low[2]], [high[0], low[1], high[2]])

    def ladder(self, foot, head, out, cage=True):
        """Climbs from foot to head on the side of a wall that faces out."""
        foot, head = np.asarray(foot, float), np.asarray(head, float)
        climb = unit(head - foot)
        out = unit(np.asarray(out, float) - climb * (np.asarray(out, float) @ climb))
        side, length = np.cross(climb, out), np.linalg.norm(head - foot)
        foot = foot + out * .22
        for s in (-.3, .3): self.beam(foot + side * s, foot + side * s + climb * (length + 1.1), .07, .1, up=out)
        for h in np.arange(.4, length, .4): self.beam(foot + climb * h - side * .3, foot + climb * h + side * .3, .045)
        for h in np.arange(1.5, length, 3): self.beam(foot + climb * h - out * .3, foot + climb * h, .7, .06, up=climb)
        if not cage: return
        bow = [side * .3 * k + out * d for k, d in ((-1, 0), (-1.45, .4), (-.75, .78), (.75, .78), (1.45, .4), (1, 0))]
        for h in np.arange(2.4, length + 1, 1.5):
            for p, q in zip(bow, bow[1:]): self.beam(foot + climb * h + p, foot + climb * h + q, .035, .07, up=climb)
        for p in bow[1:-1]: self.beam(foot + climb * 2.4 + p, foot + climb * (length + 1) + p, .05)

    def stairs(self, foot, head, width):
        """One straight flight. foot and head are in the middle of the lowest and the highest step."""
        foot, head = np.asarray(foot, float), np.asarray(head, float)
        run = head - foot
        flat = unit(run * [1, 0, 1])
        side, steps = np.cross(UP, flat), round(run[1] / .24)
        for i in range(1, steps + 1):
            middle = foot + run * i / steps
            self.beam(middle - side * width / 2, middle + side * width / 2, .3, .05)
        for s in (-width / 2, width / 2):
            self.beam(foot + side * s, head + side * s, .06, .32)
            self.railing([foot + side * s, head + side * s])

    def louvre(self, middle, out, width, height):
        """A framed air intake on a wall."""
        middle, out = np.asarray(middle, float), unit(out)
        side = np.cross(UP, out)
        for s in (-1, 1):
            self.beam(middle + side * s * width / 2 - UP * height / 2, middle + side * s * width / 2 + UP * height / 2, .14, .3, up=out)
            self.beam(middle - side * width / 2 + UP * s * height / 2, middle + side * width / 2 + UP * s * height / 2, .3, .14)
        for h in np.arange(-height / 2 + .3, height / 2 - .1, .3):
            a, b = middle - side * width / 2 + UP * h, middle + side * width / 2 + UP * h
            self.quad([a + out * .16, b + out * .16, b + UP * .24 + out * .02, a + UP * .24 + out * .02], unit(out + UP * .5))

    def door(self, middle, out, width, height, ribs):
        """middle is at the door's foot. A frame, a leaf with ribs and a small roof."""
        middle, out = np.asarray(middle, float), unit(out)
        side = np.cross(UP, out)
        self.beam(middle + UP * height / 2 - out * .05, middle + UP * height / 2 + out * .07, width, height, ends=True)
        for s in (-1, 1): self.beam(middle + side * s * width / 2, middle + side * s * width / 2 + UP * height, .2, .5, up=out)
        self.beam(middle - side * (width / 2 + .3) + UP * (height + .15) + out * .4, middle + side * (width / 2 + .3) + UP * (height + .15) + out * .4, 1.1, .12, ends=True)
        for i in range(ribs):
            h = height * (i + .5) / ribs
            self.beam(middle - side * width * .45 + UP * h + out * .09, middle + side * width * .45 + UP * h + out * .09, .08, .14)

    def join(self, part):
        """The part's model with these pieces added to its first material. The pieces are placed as the prefab stands."""
        own = np.vstack(self.corners)
        back = np.linalg.inv(part.place)
        own[:, :3] = own[:, :3] @ back[:3, :3].T + back[:3, 3]
        own[:, 3:6] = own[:, 3:6] @ part.place[:3, :3]
        own[:, 3:6] /= np.linalg.norm(own[:, 3:6], axis=1, keepdims=True)
        corners = np.vstack([np.hstack([part.points, part.normals, part.paint]), own])
        first, *others = part.submeshes
        return looks.model(part.name, len(part.points), part.size, corners, [np.vstack([first, *(t + len(part.points) for t in self.triangles)]), *others])
