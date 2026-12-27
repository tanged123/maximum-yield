"""Turns a soft line drawing into clean strokes: finds the middle of each line, drops the frayed bits, closes small gaps and draws it again straight."""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from skimage.filters import apply_hysteresis_threshold
from skimage.measure import approximate_polygon
from skimage.morphology import remove_small_objects, skeletonize

AROUND = [(-1, 0), (0, 1), (1, 0), (0, -1), (-1, 1), (1, 1), (1, -1), (-1, -1)]


def pieces(middle):
    """The drawing as pieces between crossings: for each its points in order, and which crossing it touches at either end (-1 for none)."""
    count = nd.convolve(middle.astype('u1'), np.ones((3, 3), 'u1'), mode='constant') - 1
    cross, crossings = nd.label(middle & (count > 2), np.ones((3, 3)))
    centre = np.array(nd.center_of_mass(cross > 0, cross, range(1, crossings + 1))).reshape(-1, 2)
    label, found = nd.label(middle & (cross == 0), np.ones((3, 3)))
    rows, columns = np.nonzero(label)
    order = np.argsort(label[rows, columns], kind='stable')
    rows, columns = rows[order], columns[order]
    ends = np.cumsum(np.bincount(label[rows, columns], minlength=found + 1))
    out = []
    for k in range(1, found + 1):
        points = list(zip(rows[ends[k - 1]:ends[k]].tolist(), columns[ends[k - 1]:ends[k]].tolist()))
        left = set(points)
        beside = lambda p: [(p[0] + a, p[1] + b) for a, b in AROUND if (p[0] + a, p[1] + b) in left]
        start = min(points, key=lambda p: len(beside(p)))
        path = [start]
        left.discard(start)
        while (near := beside(path[-1])):
            path.append(near[0])
            left.discard(near[0])
        touch = [max(cross[max(r - 1, 0):r + 2, max(c - 1, 0):c + 2].max(), 0) - 1 for r, c in (path[0], path[-1])]
        out.append((np.array(path, float), touch))
    return out, centre


def tidy(middle, fray):
    """Drops short bits that hang loose on one side, a few times over, because that lets others grow together."""
    for _ in range(3):
        found, centre = pieces(middle)
        keep = np.zeros_like(middle)
        for path, touch in found:
            loop = len(path) > 20 and np.hypot(*(path[0] - path[-1])) < 3
            if len(path) < fray and min(touch) < 0 and not loop:
                continue
            keep[tuple(path.astype(int).T)] = True
        for r, c in centre.round().astype(int):
            keep[r - 1:r + 2, c - 1:c + 2] |= middle[r - 1:r + 2, c - 1:c + 2]
        middle = skeletonize(nd.binary_closing(np.pad(keep, 3), np.ones((3, 3)))[3:-3, 3:-3])
    return middle


def strokes(dark, low, high, rim, fray=34, slack=2.4, gap=46):
    """dark: how much darker than the paint; rim: how far from the rim of the painted area, because dirt along a rim is no line. Returns strokes as lists of points (row, column)."""
    found = remove_small_objects(nd.binary_closing(apply_hysteresis_threshold(dark, low, high), iterations=2), max_size=300)
    found, centre = pieces(tidy(skeletonize(found), fray))
    out, loose = [], []
    for path, touch in found:
        if len(path) < 4 or (rim[tuple(path.astype(int).T)] < 20).mean() > .55:
            continue
        head = [centre[touch[0]]] if touch[0] >= 0 else []
        tail = [centre[touch[1]]] if touch[1] >= 0 else []
        loop = len(path) > 20 and np.hypot(*(path[0] - path[-1])) < 3
        smooth = nd.uniform_filter1d(path, 7, axis=0, mode='wrap' if loop else 'nearest')
        if not loop:
            smooth[0], smooth[-1] = path[0], path[-1]
        line = approximate_polygon(np.concatenate([np.array(head).reshape(-1, 2), smooth, smooth[:1] if loop else np.array(tail).reshape(-1, 2)]), 1. if loop else slack)
        if len(line) < 2:
            continue
        out.append(line)
        if not loop:
            loose += [(len(out) - 1, 0, line[0], line[0] - line[1])] * int(touch[0] < 0) + [(len(out) - 1, -1, line[-1], line[-1] - line[-2])] * int(touch[1] < 0)
    # a loose end runs on in its own direction until it meets something close by
    if loose:
        sample = [np.concatenate([a + (b - a) * np.linspace(0, 1, max(2, int(np.hypot(*(b - a)) / 2)))[:, None] for a, b in zip(line, line[1:])]) for line in out]
        owner = np.concatenate([np.full(len(s), i) for i, s in enumerate(sample)])
        sample = np.concatenate(sample)
        tree = cKDTree(sample)
        for i, end, at, way in loose:
            way = way / max(np.hypot(*way), 1e-6)
            near = np.array([k for k in tree.query_ball_point(at, gap) if owner[k] != i])
            if not len(near):
                continue
            off = sample[near] - at
            ahead, aside = off @ way, np.abs(off @ [-way[1], way[0]])
            good = (ahead > 0) & (aside < 3 + .06 * ahead)
            if good.any():
                out.append(np.array([at, sample[near[good][np.argmin(ahead[good])]]]))
    return out


def draw(lines, size, width):
    """Even strokes, drawn at twice the size so that slanting ones come out smooth."""
    image = Image.new('L', (size * 2, size * 2))
    pen = ImageDraw.Draw(image)
    for line in lines:
        pen.line([(c * 2 + 1, r * 2 + 1) for r, c in line], fill=255, width=max(1, round(width * 2)), joint='curve')
    return np.asarray(image.resize((size, size), Image.BOX), 'f4') / 255
