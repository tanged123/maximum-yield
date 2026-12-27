"""The Mk.1's wings, tails and canards: thin profiles with a round front edge over the mod's own outlines, so that lift, hinges and
colliders still fit. Each is described on a flat sheet: s runs along the span, z forwards, and the sheet is then set at its angle.
"""
import numpy as np
from scipy.spatial import Delaunay
from shapely import contains_xy
from shapely.geometry import Polygon

WING_Y = .135


class Sheet:
    """A flat lifting surface. front and back are (s, z) points from root to tip; depth is half its thickness there, as (s, metres)."""

    def __init__(self, front, back, depth, origin=(0, 0), along=(1, 0)):
        self.front, self.back, self.depth = (np.array(q, float) for q in (front, back, depth))
        self.origin, self.along = np.array(origin, float), np.array(along, float) / np.hypot(*along)

    def edges(self, s):
        return np.interp(s, *self.front.T), np.interp(s, *self.back.T)

    def thick(self, s, z):
        """Half the thickness. Below zero outside the outline."""
        a, b = self.edges(s)
        u = (a - z) / np.maximum(a - b, .05)
        inside = np.clip(u, 0, 1)
        # Round at the front, thickest at 40 %, a thin blunt back edge.
        shape = 2.598 * np.sqrt(inside) * (1 - inside) * .72 + .28 * np.sin(np.pi * inside ** .8)
        depth = np.interp(s, *self.depth.T)
        out = np.maximum(-u, u - 1)
        return np.where(out > 0, -out * (a - b), depth * shape + .006 * np.minimum(1, inside * 30))

    def place(self, s, z, h):
        """From the sheet to the aircraft's right side."""
        x, y = self.origin[0] + s * self.along[0] - h * self.along[1], self.origin[1] + s * self.along[1] + h * self.along[0]
        return np.stack([x, y, z], -1)

    def outline(self, low=None, high=None):
        low, high = self.front[0, 0] if low is None else low, self.front[-1, 0] if high is None else high
        cuts = lambda line: [q for q in line if low < q[0] < high]
        a, b = self.edges(np.array([low, high]))
        return Polygon([(low, a[0]), *cuts(self.front), (high, a[1]), (high, b[1]), *cuts(self.back)[::-1], (low, b[0])])

    def solid(self, shape, step=.12):
        """A closed piece of the surface: both sides and the wall around it. Returns points and triangles, right side."""
        line = np.array(shape.exterior.coords)[:-1]
        rim = []
        for a, b in zip(line, np.roll(line, -1, 0)):
            n = max(1, int(np.ceil(np.hypot(*(b - a)) / (step * 2))))
            rim += [a + (b - a) * k / n for k in range(n)]
        rim = np.array(rim)
        low, high = rim[:, 0].min(), rim[:, 0].max()
        inner = []
        for s in np.arange(low + step, high, step * 2.2):
            a, b = self.edges(s)
            for u in (.012, .035, .08, .15, .25, .38, .52, .66, .8, .92):
                inner.append((s, a + (b - a) * u))
        inner = np.array(inner).reshape(-1, 2)
        if len(inner):
            inner = inner[contains_xy(shape.buffer(-.012), inner[:, 0], inner[:, 1])]
        flat = np.concatenate([rim, inner])
        faces = Delaunay(flat).simplices
        middle = flat[faces].mean(1)
        faces = faces[contains_xy(shape, middle[:, 0], middle[:, 1])]
        a, b, c = (flat[faces[:, k]] for k in range(3))
        turn = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
        faces = faces[np.abs(turn) > 1e-7]
        turn = turn[np.abs(turn) > 1e-7]
        faces[turn < 0] = faces[turn < 0][:, ::-1]
        h = np.maximum(self.thick(flat[:, 0], flat[:, 1]), .003)
        up, down = self.place(flat[:, 0], flat[:, 1], h), self.place(flat[:, 0], flat[:, 1], -h)
        n, r = len(flat), len(rim)
        ring = np.arange(r)
        after = np.roll(ring, -1)
        if Polygon(rim).exterior.is_ccw:
            ring, after = after, ring
        wall = np.concatenate([np.stack([ring, after, after + n], 1), np.stack([ring, after + n, ring + n], 1)])
        # Seen from above s x z turns the other way round than x, y, z does.
        return np.concatenate([up, down]), np.concatenate([faces[:, ::-1], faces + n, wall])


WING = Sheet(front=[(1.4, .95), (2.2, .32), (3.0, -.36), (6.12, -2.90), (6.2, -2.90), (9.0, -5.38), (9.28, -5.80)],
             back=[(1.4, -3.6), (3.0, -4.62), (5.2, -5.56), (8.67, -6.57), (9.28, -6.42)],
             depth=[(1.4, .15), (3, .115), (6, .07), (9, .03), (9.28, .008)], origin=(0, WING_Y))
FLAP = [(3.13, -4.69), (3.27, -3.98), (5.16, -4.66), (5.03, -5.50)]
AILERON = [(5.47, -5.66), (5.40, -5.28), (8.45, -6.10), (8.55, -6.56)]
ELEVATOR = Sheet(front=[(0, -4.95), (.12, -5.0), (3.0, -8.42), (3.06, -8.55)], back=[(0, -8.75), (.1, -8.8), (1.56, -10.08), (3.06, -9.5)],
                 depth=[(0, .075), (3.06, .015)], origin=(2.86, -.025), along=(.992, -.128))
TAIL = Sheet(front=[(-.25, -5.1), (0, -5.45), (2.95, -9.02), (3.06, -9.25)], back=[(-.25, -9.3), (.2, -9.45), (1.5, -10.72), (1.62, -10.74), (2.8, -10.24), (3.06, -10.05)],
             depth=[(-.25, .10), (0, .095), (3.06, .015)], origin=(2.22, .40), along=(.614, .789))
RUDDER_LOW = [(.24, -8.78), (.24, -9.49), (1.47, -10.69), (1.47, -9.95)]
RUDDER_HIGH = [(1.66, -10.02), (1.66, -10.72), (2.80, -10.24), (2.80, -9.66)]
CANARD = Sheet(front=[(0, 2.86), (.06, 2.86), (1.60, 1.10), (1.64, 1.02)], back=[(0, 1.17), (1.60, .57), (1.64, .60)], depth=[(0, .05), (1.64, .012)],
               origin=(2.1, .05), along=(.947, .322))
VENTRAL = Sheet(front=[(0, -5.6), (1.0, -6.75), (1.05, -6.9)], back=[(0, -8.1), (1.05, -7.7)], depth=[(0, .05), (1.05, .012)], origin=(2.18, -.50), along=(.42, -.907))


def hinged(whole, *moving, gap=.006):
    """The fixed part with a narrow gap around each moving one."""
    for piece in moving:
        whole = whole.difference(Polygon(piece).buffer(gap, join_style=2))
    return whole


def right_side():
    """All pieces of the right side by the mod's part names (without the R)."""
    trim = lambda sheet, piece: Polygon(piece).intersection(sheet.outline())
    pieces = {
        'wing': (WING, hinged(WING.outline(3.0), FLAP, AILERON)), 'aileronFlap': (WING, trim(WING, FLAP)), 'aileron': (WING, trim(WING, AILERON)),
        'elevator': (ELEVATOR, ELEVATOR.outline()), 'vstab': (TAIL, hinged(TAIL.outline(), RUDDER_LOW, RUDDER_HIGH)),
        'rudderLower': (TAIL, trim(TAIL, RUDDER_LOW)), 'rudderUpper': (TAIL, trim(TAIL, RUDDER_HIGH)), 'canard': (CANARD, CANARD.outline()), 'ventral': (VENTRAL, VENTRAL.outline()),
    }
    out = {}
    for name, (sheet, shape) in pieces.items():
        parts = [q for q in (shape.geoms if hasattr(shape, 'geoms') else [shape]) if q.area > .02]
        points, faces, n = [], [], 0
        for q in parts:
            p, t = sheet.solid(q.simplify(.002))
            points.append(p); faces.append(t + n); n += len(p)
        out[name] = np.concatenate(points), np.concatenate(faces)
    return out
