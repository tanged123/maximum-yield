"""Turns the eight- and ten-sided tubes of a model into round ones.

A tube is found by its rings: points on one plane that form a regular polygon. Every edge between two neighbouring points of a
ring becomes an arc, on both faces that share it, so nothing cracks. Everything else stays where it is, and the paint keeps its place.
"""
from collections import defaultdict

import numpy as np

SIDES = (8, 10, 12)
PAINT_INSET = .1    # the paint has worn edges where the old corners were; the arcs stay this far away from them


def segments(radius):
    """How many sides a tube of this radius in metres should have."""
    if radius < .045: return 0
    if radius < .12: return 16
    if radius < .35: return 24
    return 36


class Tube:
    """An axis and an even fan of directions around it. A point on the tube has a slot, the number of its direction."""

    def __init__(self, axis, centre, sides, phase):
        self.axis, self.centre, self.sides, self.phase = axis, centre, sides, phase
        self.across, self.up = plane(axis)
        self.slots, self.radii, self.heights = {}, {}, {}

    def finish(self):
        self.cuts = max(1, round(segments(max(self.radii.values())) / self.sides))

    def direction(self, slot):
        angle = self.phase + 2 * np.pi * slot / self.sides
        return np.cos(angle) * self.across + np.sin(angle) * self.up


def plane(axis):
    helper = np.eye(3)[np.argmin(abs(axis))]
    across = np.cross(axis, helper)
    across /= np.linalg.norm(across)
    return across, np.cross(axis, across)


def weld(points):
    """One number for every place. Points of a mesh are doubled where its paint or shading is cut."""
    return np.unique(points.round(4), axis=0, return_inverse=True)[1].ravel()


def pieces(places, corners):
    """The number of the loose piece that each triangle belongs to."""
    parent = np.arange(places.max() + 1)

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for a, b, c in places[corners]:
        parent[root(a)] = root(b)
        parent[root(b)] = root(c)
    return np.array([root(i) for i in places[corners[:, 0]]])


def tilted_axes(spots, places, corners):
    """The long and short directions of each loose piece, for tubes that don't lie along an axis of the model."""
    found = []
    piece = pieces(places, corners)
    for number in np.unique(piece):
        points = spots[np.unique(places[corners[piece == number]])]
        if len(points) < 12: continue
        spread, directions = np.linalg.eigh(np.cov(points.T))
        # only a direction that stands out is an axis of symmetry: the other two are alike
        for i, (j, k) in enumerate(((1, 2), (0, 2), (0, 1))):
            if abs(spread[j] - spread[k]) > .02 * spread[k]: continue
            axis = directions[:, i]
            if max(abs(axis)) > .9999 or any(abs(axis @ other) > .9999 for other in found): continue
            found.append(axis)
    return found


def find_tubes(spots, edges, axes):
    tubes = []
    for axis in axes:
        across, up = plane(axis)
        flat, height = np.c_[spots @ across, spots @ up], spots @ axis
        level = (height * 1000).round().astype(int)
        on_level, on_edge = defaultdict(list), defaultdict(list)
        for i, h in enumerate(level): on_level[h].append(i)
        for i, j in edges:
            if level[i] == level[j]: on_edge[level[i]].append((i, j))
        for h, ring_edges in on_edge.items():
            members = np.array(on_level[h])
            seen = []
            for i, j in ring_edges:
                middle, along = (flat[i] + flat[j]) / 2, flat[j] - flat[i]
                length = np.linalg.norm(along)
                for sides in SIDES:
                    radius = length / 2 / np.sin(np.pi / sides)
                    if not segments(radius) or len(members) < sides * .6: continue
                    for side in (1, -1):
                        centre = middle + side * np.array([-along[1], along[0]]) / length * radius * np.cos(np.pi / sides)
                        if any(s == sides and abs(r - radius) < .03 * radius and np.linalg.norm(c - centre) < .03 * radius for s, r, c in seen): continue
                        start = np.arctan2(*(flat[i] - centre)[::-1])
                        angles = start + 2 * np.pi * np.arange(sides) / sides
                        distance = np.linalg.norm(flat[members][:, None] - (centre + radius * np.c_[np.cos(angles), np.sin(angles)]), axis=2)
                        near = distance.min(0) < max(.001, .02 * radius)
                        if near.sum() < sides * .6: continue
                        seen.append((sides, radius, centre))
                        add_ring(tubes, axis, centre, sides, start, [(slot, members[distance[:, slot].argmin()]) for slot in range(sides) if near[slot]], radius, height)
    for tube in tubes: tube.finish()
    return tubes


def add_ring(tubes, axis, centre, sides, phase, points, radius, height):
    """Rings on one axis belong to one tube when their corners point the same way."""
    step = 2 * np.pi / sides
    for tube in tubes:
        if tube.axis is not axis or tube.sides != sides or np.linalg.norm(tube.centre - centre) > .02 * radius: continue
        turn = (phase - tube.phase) / step
        if abs(turn - round(turn)) > .03: continue
        break
    else:
        tube = Tube(axis, centre, sides, phase)
        tubes.append(tube)
        turn = 0
    for slot, point in points:
        tube.slots[point], tube.radii[point], tube.heights[point] = (slot + round(turn)) % sides, radius, height[point]


class Rounder:
    """points: positions in metres (n x 3), normals, places of the paint (n x 2) of one mesh; submeshes: its lists of triangles."""

    def __init__(self, points, normals, paint, submeshes):
        self.corners = np.hstack([points, normals, paint]).astype(float)
        self.places = weld(points)
        self.submeshes = submeshes
        everything = np.vstack(submeshes)
        self.spots = np.zeros((self.places.max() + 1, 3))
        self.spots[self.places] = points
        ends = np.sort(np.vstack([self.places[everything[:, [0, 1]]], self.places[everything[:, [1, 2]]], self.places[everything[:, [2, 0]]]]), axis=1)
        edges = np.unique(ends[ends[:, 0] != ends[:, 1]], axis=0)
        axes = [*np.eye(3), *tilted_axes(self.spots, self.places, everything)]
        self.tubes = [tube for tube in find_tubes(self.spots, edges, axes) if tube.cuts > 1]
        self.arcs = {}
        for i, j in edges:
            for tube in self.tubes:
                if i in tube.slots and j in tube.slots:
                    step = (tube.slots[j] - tube.slots[i]) % tube.sides
                    if step in (1, tube.sides - 1):
                        self.arcs[i, j] = tube if step == 1 else None
                        self.arcs[j, i] = tube if step != 1 else None
                        break

    def arc_tube(self, i, j):
        """The tube on which these two places are neighbours, and whether i comes first."""
        if (i, j) not in self.arcs: return None, True
        return (self.arcs[i, j], True) if self.arcs[i, j] else (self.arcs[j, i], False)

    def on_arc(self, tube, first, second, share):
        """The point at this share of the way from one place to the next, moved out onto the circle, and its direction outwards."""
        i, j = self.places[first], self.places[second]
        outwards = tube.direction(tube.slots[i] + share)
        radius = tube.radii[i] + (tube.radii[j] - tube.radii[i]) * share
        height = tube.heights[i] + (tube.heights[j] - tube.heights[i]) * share
        return tube.centre[0] * tube.across + tube.centre[1] * tube.up + outwards * radius + tube.axis * height, outwards

    def strip(self, tube, low, high):
        """A side of the tube: from the corners in low (one or two, on one direction) to those in high (on the next one)."""
        rows = []
        for k in range(tube.cuts + 1):
            share = k / tube.cuts
            paint_share = PAINT_INSET + share * (1 - 2 * PAINT_INSET)
            row = []
            for end in range(max(len(low), len(high))):
                first, second = low[min(end, len(low) - 1)], high[min(end, len(high) - 1)]
                a, b = self.corners[first], self.corners[second]
                position, outwards = self.on_arc(tube, first, second, share)
                normal = a[3:6] + (b[3:6] - a[3:6]) * share
                middle = tube.direction(tube.slots[self.places[first]] + .5)
                along = np.clip(normal @ tube.axis / max(np.linalg.norm(normal), 1e-9), -1, 1)
                normal = np.sign(normal @ middle) * np.sqrt(1 - along ** 2) * outwards + along * tube.axis
                row.append(np.r_[position, normal, a[6:] + (b[6:] - a[6:]) * paint_share])
            rows.append(row)
        for k in range(tube.cuts):
            before, after = rows[k], rows[k + 1]
            if len(low) == 1 and k == 0: yield before[0], after[0], after[1]
            elif len(high) == 1 and k == tube.cuts - 1: yield before[0], after[0], before[1]
            else:
                yield before[0], after[0], after[1]
                yield before[0], after[1], before[1]

    def flat(self, triangle):
        """Any other face: its edges may be arcs, and it fills up to them."""
        outline = []
        for a, b in zip(triangle, np.roll(triangle, -1)):
            outline.append(self.corners[a])
            tube, forwards = self.arc_tube(self.places[a], self.places[b])
            if tube is None: continue
            for k in range(1, tube.cuts):
                share = k / tube.cuts
                point = self.corners[a] + (self.corners[b] - self.corners[a]) * share
                point[:3] = (self.on_arc(tube, a, b, share) if forwards else self.on_arc(tube, b, a, 1 - share))[0]
                outline.append(point)
        if len(outline) == 3: return [outline]
        points = self.corners[triangle][:, :3]
        return clip_ears(outline, np.cross(points[1] - points[0], points[2] - points[0]))

    def sides_of(self, triangles):
        """Splits the triangles into sides of tubes (tube, low corners, high corners), two triangles in one where they fit, and the rest."""
        sides, rest, open_sides = [], [], defaultdict(list)
        for triangle in triangles:
            places = self.places[triangle]
            if len(set(places)) < 3: continue
            found = [self.arc_tube(places[k], places[(k + 1) % 3]) for k in range(3)]
            tubes = [tube for tube, _ in found if tube is not None]
            slots = [tubes[0].slots[place] for place in places] if len(tubes) == 2 and tubes[0] is tubes[1] else []
            if len(set(slots)) != 2:        # no tube, or three corners in a row on the lid of one
                rest.append(triangle)
                continue
            tube = tubes[0]
            start = next(s for s in slots if (s + 1) % tube.sides in slots)
            low, high = [c for c, s in zip(triangle, slots) if s == start], [c for c, s in zip(triangle, slots) if s != start]
            for number, (other_low, other_high) in enumerate(open_sides[id(tube), start]):
                if len(low) == len(other_low): continue
                pair, lone = (low, high) if len(low) == 2 else (high, low)
                other_pair, other_lone = (other_low, other_high) if len(other_low) == 2 else (other_high, other_low)
                if lone[0] in other_pair and other_lone[0] in pair and self.level(triangle, [*other_low, *other_high]):
                    del open_sides[id(tube), start][number]
                    # the shared edge runs from other_lone to lone; the far ends face each other
                    a = [c for c in pair if c != other_lone[0]][0]
                    b = [c for c in other_pair if c != lone[0]][0]
                    near, far = [other_lone[0], a], [b, lone[0]]
                    sides.append((tube, near, far) if len(low) == 2 else (tube, far, near))
                    break
            else:
                open_sides[id(tube), start].append((low, high))
        by_id = {id(tube): tube for tube in self.tubes}
        for (tube, _), left in open_sides.items(): sides += [(by_id[tube], low, high) for low, high in left]
        return sides, rest

    def level(self, one, other):
        normals = []
        for triangle in (one, other):
            a, b, c = self.corners[triangle][:, :3]
            normal = np.cross(b - a, c - a)
            normals.append(normal / max(np.linalg.norm(normal), 1e-12))
        return abs(normals[0] @ normals[1]) > .999

    def run(self):
        """Returns the new corners (n x 8) and the lists of triangles."""
        corners, submeshes = [], []
        for triangles in self.submeshes:
            faces = []
            sides, rest = self.sides_of(triangles)
            for tube, low, high in sides: faces += [facing(face) for face in self.strip(tube, low, high)]
            for triangle in rest: faces += self.flat(triangle)
            faces = np.array(faces)
            area = np.linalg.norm(np.cross(faces[:, 1, :3] - faces[:, 0, :3], faces[:, 2, :3] - faces[:, 0, :3]), axis=1)
            faces = faces[area > 1e-9]
            submeshes.append(np.arange(len(faces) * 3).reshape(-1, 3) + sum(map(len, corners)))
            corners.append(faces.reshape(-1, 8))
        return shared(np.vstack(corners), submeshes)


def facing(face):
    """The game shows the side from which a face runs clockwise. The shading says which side that has to be."""
    a, b, c = face
    outside = np.cross(b[:3] - a[:3], c[:3] - a[:3]) @ (a[3:6] + b[3:6] + c[3:6]) > 0
    return [a, b, c] if outside else [a, c, b]


def shared(corners, submeshes):
    """Uses a corner again wherever it is the same."""
    _, first, number = np.unique((corners * np.r_[[1e4] * 3, [200] * 3, [8192] * 2]).round().astype(np.int64), axis=0, return_index=True, return_inverse=True)
    return corners[first], [number.ravel()[triangles] for triangles in submeshes]


def clip_ears(outline, normal):
    """Cuts a flat outline into triangles."""
    across, up = plane(normal / max(np.linalg.norm(normal), 1e-12))
    flat = np.array([[p[:3] @ across, p[:3] @ up] for p in outline])
    cross = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    left, faces = list(range(len(outline))), []
    way = np.sign(sum(cross(flat[0], flat[i], flat[i + 1]) for i in range(1, len(flat) - 1)))
    while len(left) > 3:
        best = None
        for k in range(len(left)):
            i, j, l = left[k - 1], left[k], left[(k + 1) % len(left)]
            size = way * cross(flat[i], flat[j], flat[l])
            if size <= 1e-12: continue
            if any(min(way * cross(flat[i], flat[j], flat[p]), way * cross(flat[j], flat[l], flat[p]), way * cross(flat[l], flat[i], flat[p])) > 1e-12 for p in left if p not in (i, j, l)): continue
            shape = size / max(np.sum((flat[i] - flat[l]) ** 2), np.sum((flat[i] - flat[j]) ** 2), np.sum((flat[j] - flat[l]) ** 2))
            if best is None or shape > best[0]: best = (shape, k, (i, j, l))
        if best is None: break      # nothing left but a line
        faces.append([outline[i] for i in best[2]])
        del left[best[1]]
    faces.append([outline[i] for i in left[:3]])
    return faces
