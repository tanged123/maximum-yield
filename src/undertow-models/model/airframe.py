"""What all aircraft share: takes Undertow's own shape apart, and gives each piece its new form on the tube or wing it belongs to."""
import numpy as np

import shape


class Piece:
    """Connected triangles. key: the same for this piece at every level of detail. body: the tube it lies on. skin: it is that
    tube's outside. density: how fine its paint must be."""

    def __init__(self, part, materials, corners, normals, body=None, skin=False, density=1., key=None):
        self.part, self.materials, self.corners, self.normals = part, materials, corners, normals
        self.body, self.skin, self.density, self.key = body, skin, density, key


def loose(entry):
    """An entry of the refit file as triangles, with the name of each one's material."""
    corners = np.concatenate([entry["v"][t] for _, t in entry["tris"]]).astype(float) + np.array(entry["pivot"], float)
    names = np.concatenate([[m.split("_", 1)[1]] * len(t) for m, t in entry["tris"]])
    return corners, names


def split(corners):
    """The number of the connected piece that each loose triangle belongs to."""
    return shape.pieces(corners.reshape(-1, 3), np.arange(len(corners) * 3).reshape(-1, 3))


def tip(body, reach, front, sides, rows, sunk=0.):
    """A round end for a tube, as loose triangles. front: at its largest z. sunk: how far it
    starts inside the tube."""
    turn, end = np.arange(sides) * shape.TURN / sides, -1 if front else 0
    edge = body.at(body.new, np.full(sides, body.zs[end]), turn)
    way = np.stack([np.sin(turn), np.cos(turn)], 1) * edge[:, None]
    start = body.zs[end] + (-sunk if front else sunk)
    rings = [np.concatenate([body.mid[end] + way * np.cos(t), np.full((sides, 1), start + (reach if front else -reach) * np.sin(t))], 1)
             for t in np.linspace(0, np.pi / 2 - .02, rows)]
    out = [[rings[0][i], rings[0][i + 1], rings[0][0]] for i in range(1, sides - 1)]     # closed at the back, where a coarser tube shows it
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            out += [[a[i], b[j], a[j]], [a[i], b[i], b[j]]]
    out = np.array(out)
    away = out.mean(1) - np.r_[body.mid[end], start + (.01 if front else -.01)]
    wrong = (away * shape.face_normals(out)).sum(1) < 0
    out[wrong] = out[wrong][:, ::-1]
    return out


def sized(corners, count):
    """The first connected piece with that many triangles."""
    which = split(corners)
    return corners[which == np.flatnonzero(np.bincount(which) == count)[0]]


class Airframe:
    """One aircraft. A subclass names its tubes and says what lies on them. Pieces are recognised by their number of triangles."""

    FIT = ((.2, .5), (.42, 1.3), (.8, 3.))                           # longest edge round a tube and along it, for each level of detail
    LOOSER = 1.                                                      # how much longer those edges may be on details
    NEAR = .03                                                       # how close to the old skin something must lie to belong to it
    SMALLEST = (0, .3, .9)                                           # details smaller than this are left out
    NAME = ""                                                        # as in the name of Undertow's file
    ROUND = ()                                                       # (part, triangles) of pieces that only need rounder edges
    SHARED = ()                                                      # parts whose right one is the left one's mirror image
    MOVES = ()                                                       # parts that cast no lasting shadow
    SHEETS = ()                                                      # flat parts and the axis that they are seen along
    HULL = ()                                                        # parts that make up the hull's skin
    RIGID = 0.                                                       # smaller details move without bending
    WHOLE = ()                                                       # (part, triangles) of larger ones that do the same
    KEPT = {}                                                        # (part, triangles): a material in a tube's skin that stays where it is
    THIN = ()                                                        # tubes whose skin needs no back
    COARSE = {}                                                      # (part, triangles): share of the usual fineness of paint
    CREASE = {}                                                      # part: the angle up to which its edges are shaded round, if not 42 degrees
    SCREEN = 1e9                                                     # beyond this z the windscreen takes the old outline as here

    def bodies(self, parts):
        raise NotImplementedError

    def owner(self, part, corners, count, material):
        """The body that a connected piece sits on, and whether it is that body's own skin."""
        raise NotImplementedError

    def left_out(self, part, corners, count, material):
        """Details that are painted instead."""
        return material == "Mark"

    def made(self, part, materials, corners, count, reach, level):
        """A piece that gets a form of its own, or None."""
        return None

    def added(self, found, level):
        """Pieces that the old model doesn't have."""
        return []

    def geometry(self, parts, level=0):
        """All pieces at one level of detail as loose triangles in the aircraft's frame, and the bodies they lie on."""
        found = self.bodies(parts)
        out = self._pieces(parts, level, self.SMALLEST[level], found)
        lost = {p for p in parts if p not in {q.part for q in out}}  # a part of small pieces only
        return out + self._pieces({p: parts[p] for p in lost}, level, 0, found) + self.added(found, level), found

    def _pieces(self, parts, level, smallest, found):
        out = []
        for part, (corners, names) in parts.items():
            if part.startswith(("Badge", "Interior")) or part.endswith("_R") and part.startswith(self.SHARED):
                continue
            which = split(corners)
            for i in range(which.max() + 1):
                mine = which == i
                c, m = corners[mine], names[mine]
                count, one = mine.sum(), m[0] if (m == m[0]).all() else ""
                if self.left_out(part, c, count, one):
                    continue
                reach = np.linalg.norm(c.reshape(-1, 3).max(0) - c.reshape(-1, 3).min(0))
                if reach < smallest:
                    continue
                made = self._piece(part, m, c, count, reach, level, found)
                for k, p in enumerate(made):
                    p.key = part, i, k
                    p.density *= self.COARSE.get((part, count), 1.)
                    if level == 0 and (part, count) in self.ROUND:
                        p.corners, p.normals = shape.bend(p.corners, p.normals)
                        p.materials = np.tile(p.materials, 4)
                out += made
        return out

    def _piece(self, part, m, c, count, reach, level, found):
        """One connected piece of the old model in its new shape. The skin of a tube gives two: its outside and its back."""
        kept = m == self.KEPT.get((part, count))
        if kept.any():
            rest = self._piece(part, m[~kept], c[~kept], -count, reach, level, found)
            return rest + [Piece(part, m[kept], c[kept], shape.smooth_normals(c[kept], 42))]
        own = self.made(part, m, c, count, reach, level)
        if own is not None:
            return [own]
        name, skin = self.owner(part, c, count, m[0] if (m == m[0]).all() else "")
        if name is None:
            return [Piece(part, m, c, shape.smooth_normals(c, self.CREASE.get(part, 42)))]
        body = found[name]
        if isinstance(body, shape.Plane):
            new, who, normals = body.fit(c, skin, level)
            return [Piece(part, m[who], new, normals)]
        if not skin and (reach < self.RIGID or (part, count) in self.WHOLE):
            way = self._shift(c, body)
            return [Piece(part, m, c + way, shape.smooth_normals(c + way, 42), name)]
        if not skin:
            return [self._fitted(part, m, c, body, name, level)]
        p = c.mean(1)
        _, turn, _ = body.polar(p)
        inside = (shape.face_normals(c)[:, :2] * np.stack([np.sin(turn), np.cos(turn)], 1)).sum(1) < -.25
        out = [self._fitted(part, m[~inside], c[~inside], body, name, level, True)]
        if inside.any() and level == 0 and name not in self.THIN:                         # the back of the skin, seen through an open door or when it breaks
            back = self._fitted(part, m[inside], c[inside], body, name, 1, True)
            back.corners = back.corners - .03 * body.normal(back.corners.reshape(-1, 3)).reshape(-1, 3, 3)
            back.skin, back.density = False, .15
            out.append(back)
        return out

    @staticmethod
    def _shift(c, body):
        """The way that the skin below a detail moves."""
        p = c.reshape(-1, 3)
        mid = (p.min(0) + p.max(0))[None] / 2
        return body.move(mid) - mid

    def _fitted(self, part, m, c, body, name, level, skin=False):
        """Divides a piece finely enough to bend, and moves it to its body's new outline."""
        flat = shape.face_normals(c)
        if skin:
            c, who = shape.cut_plane(c, np.arange(len(c)), 0, body.mid[:, 0].mean())
            m, flat = m[who], flat[who]
        wide, long = (np.array(self.FIT[level]) * (1 if skin else self.LOOSER)).tolist()
        if part == "Canopy" and level == 0:
            wide, long = .1, .4

        def too_long(a, b):
            (ra, ta, _), (rb, tb, _) = body.polar(a), body.polar(b)
            turn = np.abs((ta - tb + np.pi) % shape.TURN - np.pi)
            return (np.minimum(ra, rb) * turn / wide) ** 2 + ((a[:, 2] - b[:, 2]) / long) ** 2 > 1

        c, who = shape.split_long(c, too_long)
        m, flat = m[who], flat[who]
        p = c.reshape(-1, 3)
        there = False
        if skin and name == "hull" and part in self.HULL:
            moved, there = body.settle(p, self.NEAR)
            there = there.reshape(-1, 3).all(1, keepdims=True)
        else:
            moved = body.move(p, self.SCREEN if part == "Canopy" else 1e9)
        moved = moved.reshape(-1, 3, 3)
        normals = shape.smooth_normals(moved, 35)
        if skin:                                                     # where a face lies in the skin, it takes the skin's own direction
            smooth = body.normal(p).reshape(-1, 3, 3)
            along = (smooth * flat[:, None]).sum(2)
            r, a, _ = body.polar(p)
            near = (r > .9 * body.at(body.old, p[:, 2], a)).reshape(-1, 3)
            lies = near & ((np.abs(along).min(1, keepdims=True) > .72) | there)
            normals = np.where(lies[:, :, None], smooth * np.where(along < 0, -1, 1)[:, :, None], normals)
        if part == "Canopy":                                         # its frames lie on the skin, not half in it
            moved = moved + .012 * body.push(p)[1].reshape(-1, 3, 3)
        return Piece(part, m, moved, normals, name, skin)
