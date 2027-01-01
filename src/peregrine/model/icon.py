"""Draws the aircraft from above for the map and the damage display: python3 icon.py <work> <data> writes icon.bin into <data>, where
wings.bin has to be already, and icon.png into <work> to look at.

It is the finished aircraft with its wings spread: the Huntsman's hull without the wings that ours replace, our own shapes and our
wings. icon.bin holds what is seen of each region of the damage display as a few flat triangles, and Pictures.cs draws both pictures
from them."""
import gzip
import os
import re
import struct
import sys

import numba
import numpy as np
import shapely
from PIL import Image, ImageDraw
from scipy import ndimage

import export
import pack

# The damage display is 270 units wide and high, and so are the numbers in icon.bin. The middle of the aircraft's length is a little
# behind its origin.
SIDE, UNITS_PER_METRE = 270., 11.9
FINE = 8            # points per unit while the regions are told apart
STRAIGHTEN = .4     # units that a border may move by
AIRCRAFT = 'Huntsmen'
# As in Airframe.cs: what our wings take the place of, and what moves by itself while they are spread.
OLD_WING = re.compile(r'^(NX_(Wing_(Root|Mid|Outer|LERX)|Elevon_(Inner|Outer|OuterUpper|OuterLower)|Slat_(Inner|Mid|Outer)|Tiperon)_[LR](_Mesh)?'
                      r'|(CS_Elevon_Outer(Upper|Lower)|FOLD_Tiperon)_[LR])$')
FLAP = re.compile('^(NX_(Elevon|Slat|Tiperon)|CS_Elevon|FOLD_Tiperon)_')
INSIDE = 'cap', 'mis', 'doo', 'bay', 'dom'


def carrier(name):
    """Airframe.CarrierOf, for the pieces of a wing that hang on no flap."""
    for start, part in (('NX_Wing_LERX', 'NX_Wing_LERX_'), ('NX_Wing_Root', 'NX_Wing_Root_'), ('NX_Wing_Mid', 'NX_Wing_Mid_')):
        if name.startswith(start):
            return part + name[-1]
    return 'NX_Wing_Outer_' + name[-1]


def wings(path):
    """Name, triangles and side of every piece in wings.bin that is always drawn."""
    d = gzip.open(path).read()
    assert d[:4] == b'PW02'
    at = 12

    def take(form):
        nonlocal at
        values = struct.unpack_from('<' + form, d, at)
        at += struct.calcsize('<' + form)
        return values if len(values) > 1 else values[0]

    stages = take('i')
    at += 4 * stages
    for _ in range(take('i')):
        name = take(f'{take("B")}s').decode()
        _, _, lining, side, corners, count = take('BBBbii')
        v = np.frombuffer(d, '<f4', corners * 8, at).reshape(-1, 8)[:, :3]
        t = np.frombuffer(d, '<u2', count, at + corners * 32).reshape(-1, 3)
        at += corners * 32 + count * 2
        bending = take('i')
        at += bending * (2 + 12 * stages)
        if not lining:
            yield name, v[t], side


def surfaces(work, data):
    """The triangles of each region, in metres."""
    hull = np.load(f'{work}/hull.npz')
    owner = dict(zip(hull['objects'].tolist(), hull['regions'].tolist()))
    found = {}

    def add(region, triangles):
        found.setdefault('$' if region == AIRCRAFT else region, []).append(triangles.astype(float))

    corners = hull['places'][hull['triangles']]
    for i, name in enumerate(hull['names'].tolist()):
        if not OLD_WING.match(name):
            add(owner[name], corners[hull['part'] == i])
    here = os.path.dirname(os.path.abspath(__file__))
    for name, _, v, _, _, t in export.shapes(np.load(f'{here}/parts.npz')).pieces:
        if name[:3] not in INSIDE and not OLD_WING.match(name):
            add(owner[name], v[t])
    for name, triangles, side in wings(f'{data}/wings.bin'):
        for left in (False, True):
            if side == (1 if left else -1):
                continue
            part = name.replace('*', 'L' if left else 'R')
            add(owner[part] if FLAP.match(part) else carrier(part), triangles * [-1, 1, 1] if left and side == 0 else triangles)
    return {name: np.concatenate(all_of_it) for name, all_of_it in sorted(found.items())}


@numba.njit
def highest(triangles, labels, size):
    """Which region is on top at each point, from above; -1 for none. Triangles are in points, with the height last."""
    top, seen = np.full((size, size), -1e9), np.full((size, size), -1)
    for i in range(len(triangles)):
        (ax, ay, az), (bx, by, bz), (cx, cy, cz) = triangles[i]
        whole = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
        if abs(whole) < 1e-9:
            continue
        for y in range(max(int(min(ay, by, cy)), 0), min(int(max(ay, by, cy)) + 1, size)):
            for x in range(max(int(min(ax, bx, cx)), 0), min(int(max(ax, bx, cx)) + 1, size)):
                px, py = x + .5, y + .5
                b = ((px - ax) * (cy - ay) - (py - ay) * (cx - ax)) / whole
                c = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / whole
                if b < 0 or c < 0 or b + c > 1:
                    continue
                height = az + b * (bz - az) + c * (cz - az)
                if height > top[y, x]:
                    top[y, x], seen[y, x] = height, labels[i]
    return seen


def tidy(seen, count):
    """Closes holes, and gives specks to the region around them."""
    inside = ndimage.binary_fill_holes(ndimage.binary_closing(seen >= 0, iterations=4))
    sure = np.zeros_like(inside)
    for label in range(count):
        here = ndimage.binary_opening(seen == label, iterations=4)
        islands, _ = ndimage.label(here)
        sizes = np.bincount(islands.ravel())
        sizes[0] = 0
        if sizes.max() == 0:
            raise ValueError(f'region {label} can\'t be seen from above')
        sure |= (sizes > .1 * sizes.max())[islands]
    nearest = ndimage.distance_transform_edt(~sure, return_distances=False, return_indices=True)
    return np.where(inside, seen[tuple(nearest)], -1)


def flat(seen, label):
    """A region as one shape, still with the steps of the points."""
    rows = []
    for y in np.flatnonzero((seen == label).any(1)):
        edges = np.flatnonzero(np.diff(np.concatenate([[False], seen[y] == label, [False]]).astype(int)))
        rows += [shapely.box(x0, y, x1, y + 1) for x0, x1 in edges.reshape(-1, 2)]
    return shapely.union_all(rows)


def make(work, data):
    """The triangles of each region in units of the damage display, from its middle, with the nose up."""
    metres = surfaces(work, data)
    z = np.concatenate([t[..., 2].ravel() for t in metres.values()])
    middle = (z.min() + z.max()) / 2
    print(f'{z.max() - z.min():.1f} m long, middle at {middle:.2f}')
    size = int(SIDE * FINE)
    points = np.concatenate(list(metres.values()))
    points = np.stack([(points[..., 0] * UNITS_PER_METRE + SIDE / 2) * FINE, ((points[..., 2] - middle) * UNITS_PER_METRE + SIDE / 2) * FINE, points[..., 1]], -1)
    seen = tidy(highest(points, np.repeat(np.arange(len(metres)), [len(t) for t in metres.values()]), size), len(metres))
    # Neighbours keep a common border while their steps are straightened.
    outlines = shapely.coverage_simplify([flat(seen, label) for label in range(len(metres))], STRAIGHTEN * FINE)
    return {name: np.array([np.array(t.exterior.coords)[:3] for t in shapely.constrained_delaunay_triangles(outline).geoms]) / FINE - SIDE / 2
            for name, outline in zip(metres, outlines)}


def draw(shapes, side=256, fine=4):
    mark = Image.new('L', (side * fine, side * fine))
    pen = ImageDraw.Draw(mark)
    for triangles in shapes.values():
        for t in triangles:
            pen.polygon([(float(x / SIDE + .5) * side * fine, float(.5 - y / SIDE) * side * fine) for x, y in t], fill=255)
    return mark.resize((side, side), Image.BOX)


def write(shapes, target):
    data = b'PI01' + struct.pack('<i', len(shapes))
    for name, triangles in shapes.items():
        data += pack.text(name) + struct.pack('<i', len(triangles)) + triangles.astype('<f4').tobytes()
    pack.write(target, data)


if __name__ == '__main__':
    work, data = sys.argv[1:]
    shapes = make(work, data)
    print({name: len(t) for name, t in shapes.items()})
    write(shapes, f'{data}/icon.bin')
    draw(shapes).save(f'{work}/icon.png')
