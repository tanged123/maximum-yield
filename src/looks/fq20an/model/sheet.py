"""The closed nose's sheet of paint: what is the same under every livery, and where a livery's colours come from."""

import cv2
import numpy as np

from surface import BACK, FRONT, HALF, dense, inwards

SIZE = 1024
WIDE, LONG = 2 * HALF, FRONT - BACK
# The camouflage is worked out on a coarser grid first (NosePaint.cs).
GRID = 128


def rim(nose):
    """Points along the joint: where each is on our sheet, and where on the livery's the hull has its colour there, 2 cm inside the joint."""
    frame = nose.frame
    faces = frame.faces[np.cross(*(frame.points[frame.faces[:, i]] - frame.points[frame.faces[:, 0]] for i in (1, 2)))[:, 1] > 0]
    flat = dense(nose.joint, .05)[:, [0, 2]]
    found = []
    for p, to in zip(flat, inwards(flat)):
        for depth in (.02, .032, .01):
            at = _livery_place(frame, faces, p + to * depth)
            if at is not None:
                found.append((*nose.place(p)[0], *at))
                break
    return np.array(found, 'f4')


def _livery_place(frame, faces, p):
    for face in faces:
        a, b, c = frame.points[face][:, [0, 2]]
        d = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(d) < 1e-9:
            continue
        r = ((p[0] - a[0]) * (c[1] - a[1]) - (p[1] - a[1]) * (c[0] - a[0])) / d
        s = ((b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])) / d
        if r >= 0 and s >= 0 and r + s <= 1:
            return np.array([1 - r - s, r, s]) @ frame.places[face]
    return None


def grid(samples, seed=3):
    """Where each point of the coarse grid asks for its colour, in metres on the sheet. Away from the joint it is pushed about a
    little, so that the edges of the camouflage wander as they do on the hull instead of running straight across."""
    u, v = np.meshgrid(*[(np.arange(GRID) + .5) / GRID] * 2)
    at = np.stack([u, v], -1).reshape(-1, 2) * (WIDE, LONG)
    away = np.linalg.norm(at[:, None] - samples[None, :, :2] * (WIDE, LONG), axis=2).min(1)

    def waves(seed):
        coarse = np.random.default_rng(seed).normal(size=(12, 12)).astype('f4')
        return cv2.resize(coarse, (GRID, GRID), interpolation=cv2.INTER_CUBIC).ravel()
    return (at + np.stack([waves(seed), waves(seed + 1)], 1) * (np.clip(away / .25, 0, 1) * .07)[:, None]).astype('f4')


class Details:
    """Seams and hatches, drawn twice as large as the sheet. Widths are metres, so a seam is as wide across as along."""

    def __init__(self):
        k = self.k = SIZE * 2
        y, x = np.mgrid[0:k, 0:k]
        self.x, self.z = ((x + .5) / k - .5) * WIDE, (y + .5) / k * LONG + BACK
        self.tone, self.height, self.rough = (np.full((k, k), value, 'f4') for value in (1, 0, 0))

    def away(self, line):
        """How far each point is from a line."""
        far = np.full((self.k, self.k), 9., 'f4')
        for a, b in zip(np.array(line[:-1], float), np.array(line[1:], float)):
            d = b - a
            t = np.clip(((self.x - a[0]) * d[0] + (self.z - a[1]) * d[1]) / max(d @ d, 1e-12), 0, 1)
            far = np.minimum(far, np.hypot(self.x - a[0] - t * d[0], self.z - a[1] - t * d[1])).astype('f4')
        return far

    def inside(self, line):
        line = np.array(line, float)
        at = np.stack([(.5 + line[:, 0] / WIDE) * self.k, (line[:, 1] - BACK) / LONG * self.k], 1)
        mask = np.zeros((self.k, self.k), 'u1')
        cv2.fillPoly(mask, [np.round(at).astype('i4')], 1, cv2.LINE_AA)
        return mask.astype('f4')

    def seam(self, far, width=.004, dark=.30, tape=.03, light=.06):
        """A thin line with the smooth tape over it that stealth aircraft have."""
        over = np.clip((tape - far) / .003, 0, 1)
        self.tone *= (1 + light * over) * (1 - dark * np.clip(1 - far / width, 0, 1))
        self.rough += .05 * over
        self.height += .0002 * over - .0009 * np.clip(1 - far / (width * 1.3), 0, 1)

    def hatch(self, line, shade, **seam):
        self.tone *= 1 + shade * self.inside(line)
        self.seam(self.away(line + line[:1]), **seam)


def details(nose):
    """What the paint's colours are multiplied with, the relief and the gloss."""
    draw = Details()
    flat = nose.joint[:, [0, 2]]
    joint = np.stack([nose.along(flat), flat[:, 1]], 1)
    draw.seam(draw.away(np.concatenate([joint, joint[:1]])), width=.006, dark=.34, tape=.034, light=.07)

    def mirrored(line):
        return [(-x, z) for x, z in line]
    # The long hatch over the electronics, with toothed ends.
    half = [(0, 5.18), (.07, 5.10), (.14, 5.18), (.27, 5.0), (.33, 4.75), (.33, 4.0), (.24, 3.72), (.12, 3.60), (.06, 3.66), (0, 3.60)]
    draw.hatch(half + mirrored(half)[::-1], .035, tape=.026)
    # Two flush covers on each side.
    for line, shade in (([(.52, 4.62), (.60, 4.50), (.60, 4.22), (.52, 4.10), (.46, 4.22), (.46, 4.50)], -.045),
                        ([(.10, 5.78), (.20, 5.70), (.24, 5.52), (.16, 5.44), (.10, 5.52)], .04)):
        for side in (line, mirrored(line)):
            draw.hatch(side, shade, width=.003, dark=.24, tape=.014)
    # Where the nose cone begins, with a toothed line, but not on the skirt.
    half = [(0, 5.34), (.24, 5.29), (.32, 5.37), (.40, 5.30), (1.0, 5.46)]
    draw.seam(np.where(draw.inside(joint) > 0, draw.away(mirrored(half)[:0:-1] + half), 9), tape=.024)

    random, k = np.random.default_rng(5), draw.k

    def uneven(*size):
        return cv2.resize(random.normal(size=size).astype('f4'), (k, k), interpolation=cv2.INTER_CUBIC)
    draw.tone *= 1 + .010 * uneven(14, 14) + .008 * uneven(60, 60) + .006 * uneven(40, 300)
    tone, height, rough = (cv2.resize(a, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
                           for a in (draw.tone, cv2.GaussianBlur(draw.height, (0, 0), 1.2), draw.rough + .02 * uneven(30, 30)))
    slope = -np.gradient(height, axis=1) * SIZE / WIDE, -np.gradient(height, axis=0) * SIZE / LONG
    normal = np.dstack([*slope, np.ones_like(height)])
    normal = (normal / np.linalg.norm(normal, axis=-1, keepdims=True) * .5 + .5) * 255
    relief = np.dstack([normal.round(), np.full((SIZE, SIZE), 255)]).clip(0, 255).astype('u1')
    gloss = np.dstack([np.full((SIZE, SIZE, 3), 8), np.clip(94 - rough * 120, 0, 255)]).astype('u1')
    return tone, relief, gloss
