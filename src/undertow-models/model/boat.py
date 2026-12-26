"""What Undertow's submarines share: a round hull with a blunt nose, a sail that grows out of it, and wings, blades and pods with
round edges. Every opening, hatch and mast stays where the mod expects it."""
import numpy as np

import shape
from airframe import Airframe, Piece, split
from shape import TURN, Body

PAINTED = ("Upper", "UpperEdge", "Lower", "LowerEdge", "Boot", "Deck", "DeckEdge", "Tide", "TideEdge", "Accent")
HIDDEN = ("Marks_Hull", "Marks_Sail", "SailPanel_Port", "SailPanel_Stbd")   # painted, or part of the new sail


class BoatHull(Body):
    ANGLES, STEP = 256, .25

    def top(self, x, z):
        """The height of the upper skin at these places."""
        x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
        middle = np.interp(z.ravel(), self.zs, self.mid[:, 1])
        y = middle + 1
        for _ in range(12):
            turn = np.arctan2(x.ravel(), y - middle)
            y = middle + self.at(self.new, z.ravel(), turn % TURN) * np.cos(turn)
        return y.reshape(x.shape)


class Sail:
    """base, top: (front, back, half width). The outline is blunt in front and slim behind. house: the block with the mast wells."""

    def __init__(self, hull, base, top, height, foot, house):
        self.hull, self.base, self.top, self.height, self.foot, self.house = hull, np.array(base, float), np.array(top, float), height, foot, house
        middle = (base[0] + base[1]) / 2
        self.deck = float(hull.top(0., middle))

    def at(self, y):
        t = np.clip((np.asarray(y, float) - self.deck) / (self.height - self.deck), 0, 1)
        t = t * (1.25 - .25 * t)
        return self.base + (self.top - self.base) * t[..., None]

    @staticmethod
    def outline(turn, form):
        """Points round one level: turn 0 is the front. Returns x and z."""
        front, back, wide = np.moveaxis(form, -1, 0)
        widest = back + .62 * (front - back)
        c, s = np.cos(turn), np.sin(turn)
        ahead = np.abs(c) ** .92
        z = np.where(c > 0, widest + (front - widest) * ahead, widest - (widest - back) * np.abs(c))
        x = wide * np.sign(s) * np.where(c > 0, np.abs(s) ** .95, np.abs(s) ** 1.2)
        return x, z

    def half_width(self, y, z):
        """How far the side lies from the middle at a place."""
        turns = np.linspace(0, np.pi, 90)
        x, along = self.outline(turns, np.broadcast_to(self.at(y), (90, 3)))
        return float(np.interp(z, along[::-1], x[::-1], 0, 0))

    def mesh(self, around, rows):
        turn = np.arange(around) * TURN / around
        rings, foot, bend = [], self.foot, .22

        def wall(y, out=0.):
            form = self.at(np.broadcast_to(y, (around,))) + np.array([1, -1, 1]) * np.reshape(out, (-1, 1))
            return np.stack(self.outline(turn, form), 1)

        for t in np.linspace(0, np.pi / 2, max(4, rows)):            # a round fillet between the hull and the sail
            out, up = foot * 1.3 * (1 - np.sin(t)), foot * (1 - np.cos(t))
            p = wall(self.deck, out)
            for _ in range(3):
                y = self.hull.top(p[:, 0], p[:, 1]) + up
                p = wall(y, out)
            rings.append(np.stack([p[:, 0], y - .06 * (t == 0), p[:, 1]], 1))
        start = y
        for u in np.linspace(0, 1, max(3, rows))[1:]:
            y = start + (self.height - bend - start) * u
            p = wall(y)
            rings.append(np.stack([p[:, 0], y, p[:, 1]], 1))
        form = self.at(self.height)
        for t in np.linspace(0, np.pi / 2, 4)[1:]:
            k = bend * (1 - np.cos(t))
            x, z = self.outline(turn, np.broadcast_to(form + np.array([-k, k, -k]), (around, 3)))
            rings.append(np.stack([x, np.full(around, self.height - bend + bend * np.sin(t)), z], 1))
        return rings

    def collar(self, around):
        """A round wall about the block of mast wells, up to the edge of its roof."""
        low, high, roof = self.house
        turn = np.arange(around) * TURN / around
        wide, middle, long = high[0], (low[1] + high[1]) / 2, (high[1] - low[1]) / 2

        def outline(inset, down):
            c, s = np.cos(turn), np.sin(turn)
            x, z = wide * 1.18 + .02 - inset, long + .75 * wide + .1 - 2 * inset
            return np.stack([x * np.sign(s) * np.abs(s) ** .4, np.full(around, roof - down), middle + z * np.sign(c) * np.abs(c) ** .4], 1)

        rings = [outline(0, roof - self.height + .1)] + [outline(.1 * (1 - np.cos(t)), .004 + .2 * (1 - np.sin(t))) for t in np.linspace(0, np.pi / 2, 5)]
        x, z = rings[-1][:, 0], rings[-1][:, 2] - middle
        reach = np.maximum(np.abs(x) / wide, np.abs(z) / long)
        rings.append(np.stack([x / reach, np.full(around, roof - .004), z / reach + middle], 1))
        return rings


def weave(rings, close=False):
    """Triangles between rings of points, facing away from the middle. close: with a lid on the last ring."""
    rings = np.array(rings)
    k = np.arange(rings.shape[1])
    j = (k + 1) % len(k)
    out = []
    for a, b in zip(rings[:-1], rings[1:]):
        out += [np.stack([a[k], b[k], b[j]], 1), np.stack([a[k], b[j], a[j]], 1)]
    if close:
        middle = np.broadcast_to(rings[-1].mean(0), rings[-1].shape)
        out.append(np.stack([rings[-1][k], middle, rings[-1][j]], 1))
    out = np.concatenate(out)
    out = out[np.linalg.norm(np.cross(out[:, 1] - out[:, 0], out[:, 2] - out[:, 0]), axis=1) > 1e-9]
    outward = ((out.mean(1) - rings.reshape(-1, 3).mean(0)) * shape.face_normals(out)).sum()
    return out if outward > 0 else out[:, ::-1]


def panel(corners, axis, around, along, sunk=.5):
    """A wing like a flat one of the old model. axis: which way it points. Its root is moved into the hull by sunk metres."""
    p = np.unique(corners.reshape(-1, 3).round(4), axis=0)
    out, z = p @ axis, p[:, 2]
    near, far = out < out.min() + .35 * np.ptp(out), out > out.max() - .1
    root = p[near][z[near].argmax()], p[(out + .01 * z).argmin()]    # leading and trailing edge
    tip = p[far][z[far].argmax()], p[far][z[far].argmin()]
    root = [a - axis * sunk for a in root]
    return shape.foil(root, tip, .1, .1, around, along)


def blade(root, tip, turn, chord, sections, points, skew=.62, pitch=1.15):
    """One propeller blade about the z axis, starting at the middle (0, 0, 0)."""
    t = np.linspace(0, np.pi, points)
    x = (1 - np.cos(t)) / 2
    y = 5 * (.2969 * np.sqrt(x) - .126 * x - .3516 * x ** 2 + .2843 * x ** 3 - .1036 * x ** 4)
    ring = np.r_[np.stack([x - .5, y], 1), np.stack([x - .5, -y], 1)[-2:0:-1]]
    rows = []
    for s in np.linspace(0, 1, sections):
        r = root + (tip - root) * s
        slope = np.arctan2(pitch * tip * 2, TURN * max(r, .35 * tip))
        size = chord * (.62 + 1.1 * s - .5 * s ** 2) * np.sqrt(max(1 - s ** 5, .012))
        thick = size * (.16 - .1 * s)
        run, rise = ring[:, 0] * size * np.cos(slope) - ring[:, 1] * thick * np.sin(slope), ring[:, 0] * size * np.sin(slope) + ring[:, 1] * thick * np.cos(slope)
        angle = turn + skew * s ** 1.6 + run / max(r, .3 * tip)
        rows.append(np.stack([r * np.sin(angle), r * np.cos(angle), rise - .25 * chord * s ** 2], 1))
    return weave(rows, True)


def lathe(profile, middle, around):
    """A body of revolution along z. profile: (z, radius) from the front."""
    turn = np.arange(around) * TURN / around
    return weave([np.stack([middle[0] + r * np.sin(turn), middle[1] + r * np.cos(turn), np.full(around, z)], 1) for z, r in profile])


class Boat(Airframe):
    FIT = ((.75, 3.2), (1.5, 8.), (3., 18.))
    LOOSER = 1.8
    NEAR = .2
    SMALLEST = (0, 1., 3.)
    HULL = ("Hull",)
    RIGID = 1.2
    BANDS = ()                                                       # where the skin is divided for the sheet
    ROUNDING = 20., 4., .4                                           # degrees round it, metres along it, how far corners may be cut
    NOSE = 6.
    FRONT = 0.                                                       # the skin ahead of this has no openings, and is made anew
    SAIL = ()                                                        # base, top, height, foot
    BADGE = 0., 0.                                                   # height and length of its middle on the sail
    BLADES = 0, 0.                                                   # how many, and the width of one

    def bodies(self, parts):
        corners, names = parts["Hull"]
        which = split(corners)
        skin = (which == np.bincount(which).argmax()) & ~np.isin(names, ("Well", "Cover"))
        around, along, sink = self.ROUNDING
        hull = BoatHull(corners[skin], around, along, sink, ends=(1., 0), nose=self.NOSE)
        house = parts["Sail_MastHouse"][0].reshape(-1, 3)
        self.sail = Sail(hull, *self.SAIL, house=(house.min(0)[[0, 2]], house.max(0)[[0, 2]], house[:, 1].max()))
        self.old_sail = np.concatenate([parts["Sail"][0], parts["Sail_MastHouse"][0]])
        self.badge_size = np.ptp(parts["Badge_Stbd"][0][:, :, 1]) / 2
        return {"hull": hull}

    def _pieces(self, parts, level, smallest, found):
        names = lambda m: np.where(np.isin(m, PAINTED), "Skin", m)
        parts = {p: (c, names(m)) for p, (c, m) in parts.items() if p not in HIDDEN and not p.endswith(("_Up", "_Right"))}
        badges = {p: parts.pop(p) for p in list(parts) if p.startswith("Badge")}
        out = super()._pieces(parts, level, smallest, found)
        return out + [self._badge(p, c, m, (c.reshape(-1, 3).min(0) + c.reshape(-1, 3).max(0)) / 2) for p, (c, m) in badges.items()]

    def _badge(self, part, c, m, pivot):
        """The badge moves to a smoother place on the sail. The plugin moves its pivot by the same way."""
        y, z = self.BADGE
        side = 1 if part.endswith("Stbd") else -1
        moved = c - pivot
        slope = (self.sail.half_width(y + .3, z) - self.sail.half_width(y - .3, z)) / .6
        lean = (self.sail.half_width(y, z + .3) - self.sail.half_width(y, z - .3)) / .6
        depth = moved[:, :, 0] * 0 + side * (.02 + slope * moved[:, :, 1] + lean * moved[:, :, 2])
        moved = np.stack([depth, moved[:, :, 1], moved[:, :, 2]], 2) + pivot
        return Piece(part, m, moved, shape.smooth_normals(moved, 42))

    def badge_pivot(self, part):
        """Where the plugin puts the pivot of Badge_Port, Badge_Port_Up and the like."""
        y, z = self.BADGE
        side = 1 if "Stbd" in part else -1
        size = self.badge_size
        if part.endswith("_Up"):
            y += size
        if part.endswith("_Right"):
            z += side * size
        return side * self.sail.half_width(y, z), y, z

    def _surface(self, y, z, side):
        """The place of the old sail's side at a height and a length, or None."""
        t = self.old_sail
        a, b, c = (t[:, i][:, [1, 2]] for i in range(3))
        cross = lambda p, q: p[:, 0] * q[:, 1] - p[:, 1] * q[:, 0]
        at = np.array([[y, z]])
        whole = cross(b - a, c - a)
        ok = np.abs(whole) > 1e-9
        whole = np.where(ok, whole, 1)
        u, v = cross(at - a, c - a) / whole, cross(b - a, at - a) / whole
        hit = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        if not hit.any():
            return None
        x = t[hit, 0, 0] + u[hit] * (t[hit, 1, 0] - t[hit, 0, 0]) + v[hit] * (t[hit, 2, 0] - t[hit, 0, 0])
        return (x * side).max() * side

    def _piece(self, part, m, c, count, reach, level, found):
        body, p = found["hull"], c.reshape(-1, 3)
        mid = (p.min(0) + p.max(0)) / 2
        around, rows = ((56, 9), (28, 5), (14, 3))[level]
        plain = lambda t, name, crease=40: Piece(part, np.full(len(t), name), t, shape.smooth_normals(t, crease))
        if part == "Hull" and count > 1000:
            skin = ~np.isin(m, ("Well", "Cover"))
            s, on = shape.mend(c[skin], np.arange(skin.sum()))
            for z in (*self.BANDS, self.FRONT):
                s, on = shape.cut_plane(s, on, 2, z)
            s = s[s.mean(1)[:, 2] < self.FRONT]
            band = np.searchsorted(self.BANDS, s.mean(1)[:, 2])
            out = [self._fitted(part, np.full((band == b).sum(), "Skin"), s[band == b], body, "hull", level, True) for b in range(len(self.BANDS) + 1)]
            out.append(self._bow(part, body, level))
            inner, who = shape.mend(c[~skin], np.flatnonzero(~skin))
            wells = self._fitted(part, m[who], inner, body, "hull", level, True)
            wells.skin, wells.density = False, .15
            p = wells.corners.reshape(-1, 3)
            r, a, middle = body.polar(p)
            r = np.minimum(r, body.at(body.new, p[:, 2], a) - .035)      # no rim stands out of the skin
            wells.corners = np.c_[middle + r[:, None] * np.stack([np.sin(a), np.cos(a)], 1), p[:, 2]].reshape(-1, 3, 3)
            return out + [wells]
        if part == "Sail":
            if count < 100:
                return []
            made = plain(weave(self.sail.mesh(around, rows), True), "Skin", 50)
            q = made.corners.reshape(-1, 3)
            edge = q[:, 1] < self.sail.hull.top(q[:, 0], q[:, 2]) - .03          # shaded like the hull where it leaves it
            made.normals = np.where(edge[:, None], body.normal(q), made.normals.reshape(-1, 3)).reshape(-1, 3, 3)
            return [made]
        if part == "Sail_MastHouse":
            return [plain(weave(self.sail.collar(around)), "Skin", 50), Piece(part, m, c, shape.smooth_normals(c, 40))]
        if part.startswith(("SternPlane", "BowPlane", "SailPlane")) and count < 50:
            middle = np.array([0, np.interp(mid[2], body.zs, body.mid[:, 1]) if not part.startswith("SailPlane") else mid[1], mid[2]])
            axis = mid - middle
            axis = np.eye(3)[np.abs(axis).argmax()] * np.sign(axis[np.abs(axis).argmax()]) if min(abs(axis[:2])) < .3 * max(abs(axis[:2])) else np.array([*np.sign(axis[:2]), 0]) / 2 ** .5
            return [plain(panel(c, axis, (20, 12, 8)[level], (5, 3, 2)[level], .9), "Skin", 50)]
        if part == "TowedArrayPod":
            half, z0, z1 = max(np.ptp(p, 0)[:2]) / 2, p[:, 2].min(), p[:, 2].max()
            t = np.linspace(0, 1, (22, 12, 7)[level])
            return [plain(lathe([(z1 - (z1 - z0) * s, half * (1.02 * np.sqrt(np.clip(1 - (1 - s / .3) ** 2, 0, 1)) if s < .3 else .28 + .74 * np.cos((s - .3) / .7 * np.pi / 2) ** .9)) for s in t], mid, (28, 16, 8)[level]), "Skin")]
        if part.startswith("Propeller") and count < 300:
            return []                                                # new blades: see added
        above = part.startswith("UTD_") and mid[1] > self.sail.deck + .45 and self.sail.base[1] - 1 < mid[2] < self.sail.base[0] + 1
        if above:
            return self._on_sail(part, m, c, mid)
        if part.startswith("UT_Hatch_VLS"):                          # bent like the frame it lies in
            return [self._fitted(part, m, c, body, "hull", level)]
        if part.startswith(("Hull", "UTD_", "Flank", "UT_Hatch")) or part == "UT_TowPort" and mid[1] < self.sail.deck + .5 and abs(mid[0]) > 1:
            return super()._piece(part, m, c, count, reach, level, found)
        return [Piece(part, m, c, shape.smooth_normals(c, 42))]

    def _bow(self, part, body, level):
        around, along = ((72, 16), (36, 8), (18, 4))[level]
        turn = np.arange(around + 1) * TURN / around
        z = self.FRONT + (body.z1 - self.FRONT) * np.sin(np.linspace(0, np.pi / 2, along + 1))
        z[0] -= .12
        rings = []
        for i, k in enumerate(z):
            r = body.at(body.new, np.full(len(turn), k), turn % TURN) * (.9993 if i == 0 else 1)
            middle = [np.interp(k, body.zs, body.mid[:, j]) for j in (0, 1)]
            rings.append(np.stack([middle[0] + r * np.sin(turn), middle[1] + r * np.cos(turn), np.full(len(turn), k)], 1))
        out = []
        for a, b in zip(rings[:-1], rings[1:]):
            out += [np.stack([a[:-1], b[:-1], b[1:]], 1), np.stack([a[:-1], b[1:], a[1:]], 1)]
        out = np.concatenate(out)
        out = np.where(((out.mean(1) - rings[0].mean(0)) * shape.face_normals(out)).sum(1)[:, None, None] > 0, out, out[:, ::-1])
        return Piece(part, np.full(len(out), "Skin"), out, body.normal(out.reshape(-1, 3)).reshape(-1, 3, 3), "hull", True)

    def _on_sail(self, part, m, c, mid):
        side = np.sign(mid[0]) or 1.
        old = self._surface(mid[1], mid[2], side)
        roof = self.sail.house[2]
        if old is None or abs(abs(old) - abs(mid[0])) > .5 or mid[1] > roof - .05:
            return [Piece(part, m, c, shape.smooth_normals(c, 42))]
        if mid[1] > self.sail.height:
            return []                                                # windows of the old block; the new ones are painted
        moved = c + np.array([side * self.sail.half_width(mid[1], mid[2]) - old, 0, 0])
        return [Piece(part, m, moved, shape.smooth_normals(moved, 42))]

    def owner(self, part, corners, count, material):
        return "hull", False

    def left_out(self, part, corners, count, material):
        return False

    def added(self, found, level):
        out = []
        for part, (hub, tip, middle) in self.props.items():
            count, chord = self.BLADES
            turns = np.arange(count) * TURN / count
            for i, a in enumerate(turns):
                t = blade(hub, tip, a, chord, (11, 6, 4)[level], (8, 5, 4)[level]) + middle
                out.append(Piece(part, np.full(len(t), "UTD_Bronze"), t, shape.smooth_normals(t, 50), key=(part, "blade", i)))
        return out

    def geometry(self, parts, level=0):
        self.props = {}
        for part in ("Propeller", "Propeller_2"):
            if part not in parts:
                continue
            c = parts[part][0]
            which = split(c)
            sizes = np.bincount(which)
            hub = c[which == sizes.argmax()].reshape(-1, 3)
            middle = (hub.min(0) + hub.max(0)) / 2
            blades = c[which != sizes.argmax()].reshape(-1, 3)
            reach = np.hypot(*(blades[:, :2] - middle[:2]).T)
            middle[2] = (blades[:, 2].min() + blades[:, 2].max()) / 2
            near = hub[np.abs(hub[:, 2] - middle[2]) < .6]
            self.props[part] = np.hypot(*(near[:, :2] - middle[:2]).T).max() * .8, reach.max(), middle
        return super().geometry(parts, level)
