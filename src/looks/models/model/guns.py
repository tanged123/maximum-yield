"""Makes gunmageddon.looks: round barrels, posts and lamps for Gunmageddon's guns, and new wheels for those on trailers.

    python3 -I guns.py <Gunmageddon's .nobp file> <output folder>

With Gunmageddon Expansion, give the .nobp file that Expansion makes in its cache: it holds the guns of both.
Takes about 15 seconds. Needs numpy, scipy, Pillow, UnityPy and etcpak.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import numpy as np

import bundle
import looks
import wheel
from steelwork import UP, Steelwork, unit
from roundness import Rounder, pieces, weld

# The guns that Expansion adds with models of their own are fine as they are. Wrecks show the same meshes as the whole guns.
SKIP = re.compile("Stonehenge|R110AT|R230HE|JammingFacility|_Wreck$|Casing$|FlakAirburst|Impact")
WHEELS = re.compile(r"^(wheels|[fb][lr]_wheel)(_LOD\d)?$")
GREENS = (.215, .245, .215), (.29, .31, .255)       # of the light trailers and of the F-120's, as shown
SIDES = 28, 16, 10                                  # of a wheel near by, further away and far away
PAD = 48                                            # points of the concrete block under the R-230; the DP-127's has more
HALF_WIDTH = .27                                    # of the wheel that the sheet is painted for, as a share of its radius


def rounded(part):
    """The part with its tubes round, or nothing if it has none."""
    scale = np.linalg.norm(part.place[:3, :3], axis=0)
    rounder = Rounder(part.points * scale, part.normals, part.paint, part.submeshes)
    if not rounder.tubes: return None
    corners, submeshes = rounder.run()
    corners[:, :3] /= scale
    corners[:, 3:6] /= np.linalg.norm(corners[:, 3:6], axis=1, keepdims=True)      # slopes between two old ones came out shorter
    return looks.model(part.name, len(part.points), part.size, corners, submeshes)


def with_wheels(part):
    """New wheels in the places of the old ones, which are one mesh on the light trailers."""
    points = part.points @ part.place[:3, :3].T + part.place[:3, 3]
    triangles = np.vstack(part.submeshes)
    piece = pieces(weld(points), triangles)
    centres = {}
    for number in np.unique(piece):
        some = points[np.unique(triangles[piece == number])]
        low, high = some.min(0), some.max(0)
        centres.setdefault(tuple(np.sign((low + high) / 2)[[0, 2]]), []).append((low, high))
    back = np.linalg.inv(part.place)
    corners, faces, count = [], [], 0
    for number, boxes in enumerate(centres.values()):
        low, high = np.min([b[0] for b in boxes], axis=0), np.max([b[1] for b in boxes], axis=0)
        centre, half = (low + high) / 2, (high - low) / 2
        # an even-sided wheel is narrower across its flats than across its corners
        here = np.all(abs(points - centre) < half * 1.01, axis=1)
        radius = np.hypot(*(points[here] - centre)[:, 1:].T).max()
        far = int(part.name[-1]) if "_LOD" in part.name else 0
        some, triangles_of = wheel.build(half[0] / radius, SIDES[far], far)
        turn = turned(number * 1.1, centre[0] < 0)
        some[:, :3] = some[:, :3] @ turn.T * radius + centre
        some[:, :3] = some[:, :3] @ back[:3, :3].T + back[:3, 3]
        some[:, 3:6] = some[:, 3:6] @ turn.T @ np.linalg.inv(back[:3, :3])
        some[:, 3:6] /= np.linalg.norm(some[:, 3:6], axis=1, keepdims=True)
        corners.append(some)
        faces.append(triangles_of + count)
        count += len(some)
    return looks.model(part.name, len(part.points), part.size, np.vstack(corners), [np.vstack(faces)], sheet=0 if part.name.startswith("wheels") else 1)


def pad(part):
    """The bare block of concrete under the R-230 and its relatives with a foot, a low kerb, buttresses and steps. Nothing on it is high,
    because the guns turn close above. The pieces reach 3 m into the ground, for guns that stand on a slope."""
    w = Steelwork((.025, .025), (.80, .62))        # the picture's plain upper side, 40 m to the picture
    outline = np.array([[4, -7], [5, -5], [5, 5], [3, 10], [-3, 10], [-5, 5], [-5, -5], [-4, -7]], float)
    at = lambda p, y: np.array([p[0], y, p[1]])
    turns = np.roll(outline, -1, 0) - outline
    outs = np.stack([turns[:, 1], -turns[:, 0]], 1) / np.linalg.norm(turns, axis=1)[:, None]
    corner = [(outs[i - 1] + outs[i]) / (1 + outs[i - 1] @ outs[i]) for i in range(8)]
    ring = lambda far, y: [at(p + c * far, y) for p, c in zip(outline, corner)]
    # upright faces and slopes around the whole pad: a foot, and a kerb along the edge
    for (far, y), (far2, y2) in (((.9, -3), (.9, .22)), ((.9, .22), (0, .42)), ((.12, 1.72), (.12, 2.14)), ((.12, 2.14), (-.28, 2.14)), ((-.28, 2.14), (-.34, 2)), ((0, 1.6), (.12, 1.72))):
        low, high = ring(far, y), ring(far2, y2)
        for i in range(8):
            j, out = (i + 1) % 8, at(outs[i], 0)
            w.quad([low[i], low[j], high[j], high[i]], unit(out * (y2 - y) + UP * (far - far2)))
    for i, spots in ((1, (.12, .5, .88)), (2, (.5,)), (4, (.5,)), (5, (.12, .5, .88))):
        out, side = at(outs[i], 0), unit(at(turns[i], 0))
        for spot in spots:
            foot = at(outline[i] + turns[i] * spot, 0)
            a, b = side * .28, UP * 1.62
            wall, toe = foot + out * .1 + b, foot + out * .62 + UP * .25
            w.quad([wall - a, wall + a, toe + a, toe - a], unit(out * 1.37 + UP * .52))
            for s in (-1, 1): w.quad([foot + a * s + UP * .25, foot + a * s + b, wall + a * s, toe + a * s], side * s)
    # steps at the back, with a wall on each side, and a covered channel for the gun's cables
    for i in range(8): w.box([-.9, i * .25 - .3 if i else -3, -7 - (8 - i) * .32], [.9, (i + 1) * .25, -7 + .1])
    for s in (-1, 1):
        x, top, low = s * .9, [at((0, -6.95), 2.14), at((0, -9.7), .3)], [at((0, -6.95), -3), at((0, -9.7), -3)]
        for q in (x, x + s * .25): w.quad([p + [q, 0, 0] for p in (top[0], top[1], low[1], low[0])], [np.sign(q - x) or -s, 0, 0])
        w.quad([top[0] + [x, 0, 0], top[1] + [x, 0, 0], top[1] + [x + s * .25, 0, 0], top[0] + [x + s * .25, 0, 0]], unit([0, 2.75, -1.84]))
        w.quad([top[1] + [x, 0, 0], low[1] + [x, 0, 0], low[1] + [x + s * .25, 0, 0], top[1] + [x + s * .25, 0, 0]], [0, 0, -1])
    w.box([1.7, -3, -8.2], [2.9, .75, -6.9])
    w.box([1.85, .5, -7.35], [2.75, 2.2, -6.9])
    w.box([1.85, 1.9, -7.3], [2.75, 2.2, -3.6])
    return w.join(part)


def turned(angle, left):
    """Turns the wheel about its axle, so that the four don't look alike, and its outer side away from the trailer."""
    c, s = np.cos(angle), np.sin(angle)
    turn = np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
    return np.diag([-1., 1, -1]) @ turn if left else turn


def main():
    source, folder = sys.argv[1:3]
    models = {}         # guns share many parts, and the mod has a copy for each
    for part in bundle.parts(source, lambda name: not SKIP.search(name)):
        made = pad(part) if part.name == "base" and len(part.points) == PAD else with_wheels(part) if WHEELS.match(part.name) else None if "_LOD" in part.name else rounded(part)
        if made: models.setdefault((part.name, len(part.points), part.size), made)
    painted = [wheel.paint(HALF_WIDTH, green) for green in GREENS]
    pictures = [*(looks.colour(p[0]) for p in painted), looks.mask(painted[0][1]), looks.relief(painted[0][2])]
    looks.write(Path(folder) / "gunmageddon.looks", "Gunmageddon", pictures, [(0, 2, 3), (1, 2, 3)], list(models.values()))
    print(len(models), "models")


if __name__ == "__main__":
    main()
