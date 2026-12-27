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
from roundness import Rounder, pieces, weld

# The guns that Expansion adds with models of their own are fine as they are. Wrecks show the same meshes as the whole guns.
SKIP = re.compile("Stonehenge|R110AT|R230HE|JammingFacility|_Wreck$|Casing$|FlakAirburst|Impact")
WHEELS = re.compile(r"^(wheels|[fb][lr]_wheel)(_LOD\d)?$")
GREENS = (.215, .245, .215), (.29, .31, .255)       # of the light trailers and of the F-120's, as shown
SIDES = 28, 16, 10                                  # of a wheel near by, further away and far away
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


def turned(angle, left):
    """Turns the wheel about its axle, so that the four don't look alike, and its outer side away from the trailer."""
    c, s = np.cos(angle), np.sin(angle)
    turn = np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
    return np.diag([-1., 1, -1]) @ turn if left else turn


def main():
    source, folder = sys.argv[1:3]
    models = {}         # guns share many parts, and the mod has a copy for each
    for part in bundle.parts(source, lambda name: not SKIP.search(name)):
        made = with_wheels(part) if WHEELS.match(part.name) else None if "_LOD" in part.name else rounded(part)
        if made: models.setdefault((part.name, len(part.points), part.size), made)
    painted = [wheel.paint(HALF_WIDTH, green) for green in GREENS]
    pictures = [*(looks.colour(p[0]) for p in painted), looks.mask(painted[0][1]), looks.relief(painted[0][2])]
    looks.write(Path(folder) / "gunmageddon.looks", "Gunmageddon", pictures, [(0, 2, 3), (1, 2, 3)], list(models.values()))
    print(len(models), "models")


if __name__ == "__main__":
    main()
