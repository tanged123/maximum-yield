"""Better shapes for the coarsest parts of the P220, in place of the mod's own: engines, landing gear legs, radar and tail tips.

Painted surfaces keep the mod's faces and only get more of them, so every point stays on its spot of the paint sheet.
Everything is in the part's own axes, as Unity has them: x right, y up, z forward, clockwise faces in front.
"""
import numpy as np
from scipy.spatial import ConvexHull
import common
import gear_covers




class Build:
    """Collects faces for each material of a part, with a normal for every corner."""
    def __init__(self, parts):
        self.p, self.n, self.u, self.t, self.count = [], [], [], [[] for _ in range(parts)], 0

    def add(self, part, p, n, t, u=None):
        """Faces are turned to the side their normals point to."""
        p, n, t = np.asarray(p, float), np.asarray(n, float), np.asarray(t, int)
        f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        solid = np.linalg.norm(f, axis=1) > 1e-10
        t, f = t[solid], f[solid]
        wrong = (f * n[t].sum(1)).sum(1) < 0
        t[wrong] = t[wrong][:, ::-1]
        self.p.append(p)
        self.n.append(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9))
        self.u.append(np.zeros((len(p), 2)) if u is None else np.asarray(u, float))
        self.t[part].append(t + self.count)
        self.count += len(p)

    def put(self, part, p, n, u, t):
        """Faces that are ready as they are."""
        self.p.append(p), self.n.append(n), self.u.append(u)
        self.t[part].append(np.asarray(t) + self.count)
        self.count += len(p)

    def reshape(self, move):
        """Moves every point, and drops the faces that are pressed flat or turned over by it."""
        self.p = [move(p) for p in self.p]
        p, n = np.concatenate(self.p), np.concatenate(self.n)
        for faces in self.t:
            for i, t in enumerate(faces):
                f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
                faces[i] = t[(f * n[t].sum(1)).sum(1) > 1e-8]

    def keep(self, part, x, faces):
        """The mod's own faces, as they are."""
        used, t = np.unique(faces, return_inverse=True)
        self.put(part, x['v'][used], x['n'][used], x['uv'][used], t.reshape(-1, 3))

    def turned(self, part, profile, axis=(0, 0, 1), at=(0, 0, 0), sides=40, sharp=.8, ends=False):
        """A turned part: profile of (along the axis, radius), its outside to the left when walked along the axis."""
        a = np.asarray(axis, float) / np.linalg.norm(axis)
        side = np.cross(a, [0, 1, 0] if abs(a[1]) < .9 else [1, 0, 0])
        side /= np.linalg.norm(side)
        up = np.cross(a, side)
        q = np.asarray(profile, float)
        if ends:
            q = np.vstack([[q[0, 0], 0], q, [q[-1, 0], 0]])
        d = np.diff(q, axis=0)
        m = np.stack([-d[:, 1], d[:, 0]], 1)
        m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9)
        w = np.linspace(0, 2 * np.pi, sides + 1)
        ring = np.cos(w)[:, None] * side + np.sin(w)[:, None] * up
        for i in range(len(d)):
            ends_n = []
            for k in (i - 1, i + 1):
                ends_n.append(m[i] + m[k] if 0 <= k < len(d) and m[i] @ m[k] > sharp else m[i])
            p = np.concatenate([a * q[j, 0] + ring * q[j, 1] + at for j in (i, i + 1)])
            n = np.concatenate([a * e[0] + ring * e[1] for e in ends_n])
            k = np.arange(sides)
            self.add(part, p, n, np.concatenate([np.stack([k, k + 1, k + sides + 1], 1), np.stack([k + 1, k + sides + 2, k + sides + 1], 1)]))

    def rod(self, part, a, b, r, sides=12):
        a, b = np.asarray(a, float), np.asarray(b, float)
        length = np.linalg.norm(b - a)
        self.turned(part, [(0, r), (length, r)], b - a, a, sides, ends=True)

    def hose(self, part, points, r, sides=8, steps=8):
        """A tube through the points, bent smoothly."""
        q = np.asarray(points, float)
        e = np.vstack([2 * q[0] - q[1], q, 2 * q[-1] - q[-2]])
        s = np.linspace(0, 1, steps, endpoint=False)[:, None]
        c = [.5 * (2 * b + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s ** 2 + (3 * b - a - 3 * c + d) * s ** 3)
             for a, b, c, d in zip(e, e[1:], e[2:], e[3:])]
        c = np.vstack(c + [q[-1:]])
        d = np.gradient(c, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        side = np.cross(d[0], [.3, .2, .93])
        w = np.linspace(0, 2 * np.pi, sides + 1)
        N = []
        for k in range(len(c)):
            side = side - d[k] * (side @ d[k])
            side /= np.linalg.norm(side)
            N.append(np.cos(w)[:, None] * side + np.sin(w)[:, None] * np.cross(d[k], side))
        N = np.array(N)
        p = c[:, None] + N * r
        self.add(part, p.reshape(-1, 3), N.reshape(-1, 3), grid(len(c), sides + 1))

    def block(self, part, low, high, turn=None, at=(0, 0, 0), bevel=.12):
        """A box with cut edges."""
        low, high = np.asarray(low, float), np.asarray(high, float)
        c, h = (low + high) / 2, (high - low) / 2
        b = min(h) * bevel * 2
        turn = np.eye(3) if turn is None else turn
        corners = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float)
        faces = []
        for n in np.array([[x, y, z] for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if (x, y, z) != (0, 0, 0)], float):
            pts = []
            for s in corners:
                if any(n[i] and n[i] != s[i] for i in range(3)):
                    continue
                for i in range(3):                      # each corner of the box becomes three points
                    v = s * (h - b)
                    v[i] += s[i] * b
                    if n[i]:
                        pts.append(v)
            pts = np.unique(np.round(pts, 6), axis=0)
            faces.append((n, pts))
        for n, pts in faces:
            m = n / np.linalg.norm(n)
            e = np.cross(m, [.31, .77, .55])
            o = np.argsort(np.arctan2((pts - pts.mean(0)) @ np.cross(m, e), (pts - pts.mean(0)) @ e))
            pts = pts[o] + c
            if len(pts) > 2:
                self.add(part, pts @ turn.T + at, np.tile(m, (len(pts), 1)) @ turn.T, [(0, i, i + 1) for i in range(1, len(pts) - 1)])

    def done(self):
        return np.concatenate(self.p), np.concatenate(self.n), np.concatenate(self.u), [np.concatenate(t) if t else np.zeros((0, 3), int) for t in self.t]


def grid(rows, columns):
    k = (np.arange(rows - 1)[:, None] * columns + np.arange(columns - 1)).ravel()
    return np.concatenate([np.stack([k, k + 1, k + columns], 1), np.stack([k + 1, k + columns + 1, k + columns], 1)])


def finer(p, n, u, t, split, middle):
    """Cuts every edge that split(a, b) picks. An edge is judged and cut by its two ends alone, so no gaps open between faces."""
    e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
    e, back = np.unique(e, axis=0, return_inverse=True)
    back = back.reshape(3, -1).T
    cut = split(p[e[:, 0]], p[e[:, 1]], n[e[:, 0]], n[e[:, 1]])
    new = np.full(len(e), -1)
    new[cut] = len(p) + np.arange(cut.sum())
    a, b = e[cut, 0], e[cut, 1]
    q, m = middle(p[a], p[b], n[a], n[b])
    p, n, u = np.concatenate([p, q]), np.concatenate([n, m]), np.concatenate([u, (u[a] + u[b]) / 2])
    out = []
    for (i, j, k), (x, y, z) in zip(t, new[back]):
        marks = sum(int(m >= 0) for m in (x, y, z))
        if marks == 0:
            out.append((i, j, k))
        elif marks == 3:
            out += [(i, x, z), (x, j, y), (z, y, k), (x, y, z)]
        else:
            while not (x >= 0 and (marks == 1 or y >= 0)):
                i, j, k, x, y, z = j, k, i, y, z, x
            out += [(i, x, k), (x, j, k)] if marks == 1 else [(x, j, y), (i, x, y), (i, y, k)]
    return p, n, u, np.array(out)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def round_z(p, n, u, t, step, passes=3, curved=True):
    """Makes shapes that were turned around z truly round, and bends the profile between rings where the shading is smooth."""
    def polar(v):
        return np.hypot(v[:, 0], v[:, 1]), np.arctan2(v[:, 1], v[:, 0])

    def turn(a, b):
        return (b - a + np.pi) % (2 * np.pi) - np.pi

    spots = lambda v: [tuple(k) for k in np.round(v * 2000).astype(int)]
    normals = {}
    for k, m in zip(spots(p), n):
        normals.setdefault(k, []).append(m)
    hard = {k for k, m in normals.items() if min(np.array(m) @ m[0]) < .97}

    def soft(a, b):                                     # no edge of the shape at either end: there two faces would part
        return np.array([i not in hard and j not in hard for i, j in zip(spots(a), spots(b))], bool)

    def split(a, b, na, nb):
        (ra, wa), (rb, wb) = polar(a), polar(b)
        wide = np.abs(turn(wa, wb)) > np.radians(step)
        bent = curved & soft(a, b) & ((na * nb).sum(1) < np.cos(np.radians(9))) & ((na * nb).sum(1) > .3) & (np.linalg.norm(a - b, axis=1) > .04)
        return (wide | bent) & (np.minimum(ra, rb) > .02)

    def middle(a, b, na, nb):
        (ra, wa), (rb, wb) = polar(a), polar(b)
        w, r, z = wa + turn(wa, wb) / 2, (ra + rb) / 2, (a[:, 2] + b[:, 2]) / 2
        def flat(v, w):                                 # a normal as (outwards, around, along)
            return np.stack([v[:, 0] * np.cos(w) + v[:, 1] * np.sin(w), v[:, 1] * np.cos(w) - v[:, 0] * np.sin(w), v[:, 2]], 1)
        fa, fb = flat(na, wa), flat(nb, wb)
        m = unit(fa + fb)
        # a curve that leaves both ends at right angles to their normals
        d = np.stack([rb - ra, b[:, 2] - a[:, 2]], 1)
        ha, hb = unit(fa[:, [0, 2]]), unit(fb[:, [0, 2]])
        smooth = ((ha * hb).sum(1) > .5) & (np.abs(fa[:, 1]) < .3) & (np.abs(fb[:, 1]) < .3)
        bend = (-(d * ha).sum(1)[:, None] * ha + (d * hb).sum(1)[:, None] * hb) / 8 * -1
        bend[~smooth | ~soft(a, b)] = 0
        bend[np.abs(d[:, 1]) > np.abs(d[:, 0]), 1] = 0  # painted rings must stay in one plane
        if not curved:
            bend[:] = 0
        r, z = r + bend[:, 0], z + bend[:, 1]
        back = np.stack([m[:, 0] * np.cos(w) - m[:, 1] * np.sin(w), m[:, 0] * np.sin(w) + m[:, 1] * np.cos(w), m[:, 2]], 1)
        return np.stack([r * np.cos(w), r * np.sin(w), z], 1), back
    for _ in range(passes):
        p, n, u, t = finer(p, n, u, t, split, middle)
    return p, n, u, t


def halves(x, i):
    """The mod's painted faces lie there twice, one looking out and one in. Each side is worked on by itself."""
    front = common.outer(x)[i]
    return [part(x, i, k) for k in ((front,) if common.FRONT_ONLY else (front, ~front)) if k.any()]


def part(x, i, faces=slice(None)):
    used, t = np.unique(x['tris'][i][faces], return_inverse=True)
    return x['v'][used], x['n'][used], x['uv'][used], t.reshape(-1, 3)


# --- engine -------------------------------------------------------------------------------------------------------------------
TEETH, RIM, DEPTH = 12, -2.04, .15

def soft_teeth(p):
    """The mod's nozzle ends in twelve pointed teeth. The same faces become low waves."""
    w = (np.degrees(np.arctan2(p[:, 1], p[:, 0])) % (360 / TEETH)) / (360 / TEETH)
    edge = .19 * (1 - np.abs(2 * w - 1))                 # how far the mod's tooth reaches at this angle
    k = np.clip((RIM - p[:, 2]) / np.maximum(edge, 1e-6), 0, 1) * (p[:, 2] < RIM - .001)
    out = p.copy()
    out[:, 2] = np.where(k > 0, RIM - k * (.04 + DEPTH * (.5 - .5 * np.cos(2 * np.pi * w))), p[:, 2])
    return out

def lip(p, n, u, t, columns=2):
    """The mod's lip is two cones. In their place comes a quarter of an ellipse from the rim to the cowl, on the same spots
    of the paint sheet. Returns what is left of the faces, and the new ones."""
    back, middle, front, rim, high = 1.55, 1.9, 2.0, .88, .21
    on_lip = (p[t][:, :, 2] > back - .005).all(1)
    turned = np.arctan2(p[:, 1], p[:, 0])
    fields = {}
    for f in t[on_lip]:
        w = np.unwrap(turned[f])
        band = p[f, 2].mean() > middle
        sector = int(np.floor(w.mean() / (2 * np.pi / 40))) % 40
        for v, a in zip(f, w):
            right = a > w.mean() - w.mean() % (2 * np.pi / 40) + np.pi / 40
            fields.setdefault((sector, band), {})[bool(right), bool(p[v, 2] > (middle + .05 if band else middle - .05))] = v
    out = Build(1)
    way = 1 if (n[t[on_lip]].mean(1) * p[t[on_lip]].mean(1) * [1, 1, 0]).sum() > 0 else -1
    for (sector, band), c in fields.items():
        a = (sector + np.linspace(0, 1, columns + 1)) * 2 * np.pi / 40
        k = 1 - (1 - np.linspace(0, 1, 7)) ** 2 if band else np.linspace(0, 1, 5)
        z = middle + (front - middle) * k if band else back + (middle - back) * k
        s, m = np.linspace(0, 1, columns + 1)[None, :, None], k[:, None, None]
        place = (1 - m) * ((1 - s) * u[c[False, False]] + s * u[c[True, False]]) + m * ((1 - s) * u[c[False, True]] + s * u[c[True, True]])
        e = np.sqrt(np.clip(1 - ((z - back) / (front - back)) ** 2, 0, 1))[:, None]
        r = rim + high * e
        P = np.stack([r * np.cos(a), r * np.sin(a), np.repeat(z[:, None], len(a), 1)], -1)
        N = np.stack([e / high * np.cos(a), e / high * np.sin(a), np.repeat(((z - back) / (front - back) ** 2)[:, None], len(a), 1)], -1) * way
        out.add(0, P.reshape(-1, 3), N.reshape(-1, 3), grid(len(k), len(a)), place.reshape(-1, 2))
    return t[~on_lip], out.done()


def finish(p, n, u, t):
    """Softens the teeth, after cutting them finely enough for a wave."""
    low = lambda a, b, na, nb: (np.minimum(a[:, 2], b[:, 2]) < RIM - .001) & (np.linalg.norm(a - b, axis=1) > .05)
    for _ in range(4):
        p, n, u, t = finer(p, n, u, t, low, lambda a, b, na, nb: ((a + b) / 2, unit(na + nb)))
    return soft_teeth(p), n, u, t

def engine(x):
    b = Build(5)
    for p, n, u, t in halves(x, 0):
        rest, (q, m, v, f) = lip(p, n, u, t)
        b.put(0, q, m, v, f[0])
        used, rest = np.unique(rest, return_inverse=True)
        b.put(0, *finish(*round_z(p[used], n[used], u[used], rest.reshape(-1, 3), 4.6, 2)))
    for i in (1, 2, 3, 4):
        inner = (x['v'][x['tris'][2]][:, :, 2] > 1.9).all(1)      # the dark ring inside the lip gets the duct's colour
        q, m, v, f = part(x, i, ~inner if i == 2 else slice(None))
        if i == 1:
            b.put(1, *round_z(*part(x, 2, inner), 4.6, 2, False)) if inner.any() else None
        if i == 1:                                      # the duct shows behind the fan and in the nozzle
            q, m, v, f = round_z(q, m, v, f, 4.6, 2, False)
        b.put(i, q, m, v, f)
    # the core sticks out behind the fan nozzle: a tapered cowl with a thin lip, dark inside
    b.turned(2, [(z, r) for z, r in ((-2.62, .468), (-2.60, .478), (-2.45, .507), (-2.2, .552), (-1.95, .590), (-1.68, .615))], sides=64)
    b.turned(3, [(-1.60, .56), (-2.2, .50), (-2.62, .462), (-2.62, .468)][:3], sides=64)
    b.turned(2, [(-2.62, .462), (-2.62, .468)][::-1], sides=64)
    b.turned(2, [(-1.62, .60), (-1.62, .30)][::-1], sides=48)
    return b.done()

def cone(x):
    """The plug in the core nozzle. Its origin lies 1.93 m behind the engine's."""
    b = Build(len(x['tris']))
    s = np.linspace(0, 1, 16)
    b.turned(0, [(-1.0 + 1.53 * k, .035 + .365 * np.sin(k ** .72 * np.pi / 2)) for k in s], sides=48)
    b.turned(0, [(-1.03, .0), (-1.022, .022), (-1.0, .035)], sides=48)
    return b.done()

def fan(x, blades=22, tip=.915):
    """Wide blades with a swept leading edge, thin at the tip and twisted from the hub outwards."""
    b = Build(2)
    rows, cols = 13, 9
    s = np.linspace(0, 1, rows)
    r = .25 + (tip - .25) * s
    twist = np.radians(28 + 34 * s ** .8)                # from the axis
    chord = .23 + .10 * np.sin(np.pi * np.clip(s * .9, 0, 1)) - .02 * s
    sweep = .05 * np.sin(np.pi * s) - .055 * s ** 3      # forward in the middle, back at the tip
    thick = .020 * (1 - s) + .006
    c = np.linspace(-.5, .5, cols)
    camber = .06 * (1 - .55 * s)
    for k in range(blades):
        w0 = 2 * np.pi * k / blades
        faces = []
        for side in (1, -1):
            P = np.empty((rows, cols, 3))
            for i in range(rows):
                y = camber[i] * (1 - (2 * c) ** 2) * chord[i] * 2 + side * thick[i] * np.sqrt(np.clip(1 - (2 * c) ** 2, 0, 1)) * .5
                along = c * chord[i] * np.cos(twist[i]) - y * np.sin(twist[i])
                around = c * chord[i] * np.sin(twist[i]) + y * np.cos(twist[i])
                w = w0 + around / r[i]
                P[i] = np.stack([r[i] * np.cos(w), r[i] * np.sin(w), sweep[i] + along * .72], 1)
            N = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))
            m = P.mean(1, keepdims=True)
            away = np.stack([-np.sin(w0) * np.ones(rows), np.cos(w0) * np.ones(rows), -np.tan(twist) * .5], 1)[:, None]
            N = unit(N * np.sign((N * away).sum(-1, keepdims=True)) * side)
            faces.append((P, N))
        for P, N in faces:
            b.add(0, P.reshape(-1, 3), N.reshape(-1, 3), grid(rows, cols))
    b.turned(1, [(-.12, .285), (.10, .285)], sides=48)
    return b.done()

def spinner(x):
    """A pointed nose for the fan with the white curl that shows from afar whether it turns."""
    b = Build(2)
    rows, cols = 28, 64
    s = np.linspace(0, 1, rows)
    r = .285 * np.sin(np.pi / 2 * s ** .8)
    z = -.08 + .40 * (1 - s ** 1.7)
    dr, dz = np.gradient(r), np.gradient(z)
    curl = 2 * np.pi * 1.15 * s ** .8                    # the curl's middle, and half its width
    half = .02 + .42 * np.sin(np.pi * np.clip((s - .08) / .86, 0, 1)) ** .6
    m = 13                                               # columns within the curl; the grid follows it, so its edge is clean
    a = np.stack([c + np.r_[np.linspace(-h, h, m), np.linspace(h, 2 * np.pi - h, cols + 2 - m)[1:]] for c, h in zip(curl, half)])
    P = np.stack([r[:, None] * np.cos(a), r[:, None] * np.sin(a), np.repeat(z[:, None], cols + 1, 1)], -1)
    N = np.stack([-dz[:, None] * np.cos(a), -dz[:, None] * np.sin(a), np.repeat(dr[:, None], cols + 1, 1)], -1)
    t = grid(rows, cols + 1)
    k = t.min(1)
    white = (k % (cols + 1) < m - 1) & (k // (cols + 1) > 2) & (k // (cols + 1) < rows - 3)
    for part_, f in ((0, t[white]), (1, t[~white])):
        b.add(part_, P.reshape(-1, 3), N.reshape(-1, 3), f)
    return b.done()

def door(x, engine_at):
    """The reverser doors lie in the cowl and must be as round as it is."""
    off = x['m'][:3, 3] - engine_at
    turn = x['m'][:3, :3]
    b = Build(len(x['tris']))
    for p, n, u, t in halves(x, 0):
        p, n, u, t = round_z(p @ turn.T + off, n @ turn.T, u, t, 4.6, 2)
        b.put(0, (p - off) @ turn, n @ turn, u, t)
    b.put(1, *part(x, 1))
    return b.done()


# --- landing gear -------------------------------------------------------------------------------------------------------------
METAL, DARK = 0, 1

def fork(b, part_, a, c, wide, thin, hub):
    """One arm of the torque links: two bars that close towards c, with a bushing at a."""
    a, c = np.asarray(a, float), np.asarray(c, float)
    for s in (-1, 1):
        p, q = a + [s * wide, 0, 0], c + [s * wide * .35, 0, 0]
        d = unit(q - p)
        side = np.cross(d, [1, 0, 0])
        turn = np.stack([unit(np.cross(side, d)), unit(side), d], 1)
        L = np.linalg.norm(q - p)
        b.block(part_, (-thin * .5, -thin * 1.3, 0), (thin * .5, thin * 1.3, L), turn, p, .2)
    b.rod(part_, a - [wide * 1.35, 0, 0], a + [wide * 1.35, 0, 0], hub, 20)
    b.rod(part_, c - [wide * .7, 0, 0], c + [wide * .7, 0, 0], hub * .8, 20)

def main_leg(X, side):
    """The upper leg: a proper casting in place of the bare cylinder, and the panel that closes its slot. side: 1 for the right gear."""
    b = Build(3)
    M, D = 1, 2
    b.turned(M, [(-1.285, .112), (-1.285, .150), (-1.25, .158), (-1.20, .158), (-1.185, .146), (-1.16, .136), (-.98, .134), (-.965, .150), (-.90, .150), (-.885, .134),
                 (-.44, .134), (-.42, .152), (-.34, .152), (-.32, .136), (-.06, .140), (.02, .150), (.05, .150), (.05, .0)][::1], (0, 1, 0), sides=40)
    b.turned(M, [(-.21, .0), (-.21, .070), (-.19, .092), (.19, .092), (.21, .070), (.21, .0)], (0, 0, 1), sides=28)
    for y in (-.60, -.35):                              # lugs for the retraction jack and the side stay
        for s in (-1, 1):
            b.block(M, (s * .034 - .012, y - .062, -.20), (s * .034 + .012, y + .062, -.09), bevel=.2)
        b.rod(M, (-.062, y, -.17), (.062, y, -.17), .026, 16)
        b.turned(M, [(y - .07, .146), (y + .07, .146)], (0, 1, 0), sides=40, ends=True)
    # brackets between the leg and its cover
    for y in (-.83, -.22):
        b.block(M, (.10, y - .035, -.035) if side > 0 else (-.13, y - .035, -.035), (.13, y + .035, .035) if side > 0 else (-.10, y + .035, .035), bevel=.2)
    # lug for the torque links in front
    for s in (-1, 1):
        b.block(M, (s * .062 - .014, -1.27, .11), (s * .062 + .014, -1.17, .215), bevel=.2)
    b.rod(M, (-.09, -1.215, .185), (.09, -1.215, .185), .024, 16)
    # hydraulic lines down the leg, with clamps
    for k, a in enumerate((.075, .045, -.045, -.075)):
        z = -np.sqrt(.150 ** 2 - a * a) - .004
        b.hose(D, [(a, .02, z), (a, -.25, z), (a, -.60, z - .035), (a, -.95, z), (a, -1.24, z - .004)], .0085 if k % 3 else .012)
    for y in (-.12, -.47, -.78, -1.08):
        b.block(M, (-.095, y - .012, -.172), (.095, y + .012, -.128), bevel=.2)
    b.hose(D, [(side * -.12, -.10, .07), (side * -.142, -.40, .06), (side * -.142, -.80, .06), (side * -.13, -1.12, .09)], .011)
    b.reshape(lambda p: gear_covers.under_cover(p, side))
    gear_covers.cover(b, X, side)
    return b.done()

def main_axle(x, side):
    """What slides in the leg: chrome piston, axle, brakes and the torque links."""
    b = Build(2)
    b.turned(METAL, [(.10, .106), (1.27, .106), (1.27, .0)], (0, 1, 0), sides=36)
    b.turned(METAL, [(-.10, .0), (-.10, .085), (-.06, .118), (.10, .128), (.16, .122), (.19, .106)], (0, 1, 0), sides=36)
    b.turned(METAL, [(-.30, .0), (-.30, .050), (-.285, .060), (-.16, .066), (-.15, .088), (.15, .088), (.16, .066), (.285, .060), (.30, .050), (.30, .0)], (1, 0, 0), sides=28)
    for s in (-1, 1):
        # brake stack: carrier, discs and the ring of pistons
        for k in range(4):
            c = s * (.172 + .017 * k)
            b.turned(DARK, [(c - .0055, .11), (c - .0055, .268), (c + .0055, .268), (c + .0055, .11)], (1, 0, 0), sides=44)
        b.turned(METAL, [(s * .150 - .011, .08), (s * .150 - .011, .235), (s * .150 + .011, .235), (s * .150 + .011, .08)], (1, 0, 0), sides=44)
        for k in range(7):
            w = 2 * np.pi * (k + .5) / 7
            b.turned(METAL, [(0, .030), (.026, .030), (.034, .022), (.034, .0)], (-s, 0, 0), (s * .140, .185 * np.cos(w), .185 * np.sin(w)), 14)
        b.hose(DARK, [(s * .125, .16, -.09), (s * .16, .10, -.21), (s * .10, .30, -.20), (s * .05, .62, -.150), (s * .045, .93, -.130)], .010)
    # torque links: the knee points forward, as on the mod's leg
    for s in (-1, 1):
        b.block(METAL, (s * .062 - .014, .075, .09), (s * .062 + .014, .165, .20), bevel=.2)
    fork(b, METAL, (0, .12, .178), (0, .455, .345), .088, .026, .030)
    fork(b, METAL, (0, .790, .185), (0, .455, .345), .088, .026, .030)
    b.rod(DARK, (-.05, .455, .345), (.05, .455, .345), .034, 18)
    b.turned(METAL, [(-.135, .0), (-.135, .030), (-.10, .042), (-.09, .042)], (0, 1, 0), sides=20)   # jacking point
    return b.done()

def nose_leg(x):
    """The upper nose leg. The two lamps keep the mod's glass."""
    b = Build(2)
    b.keep(1, x, x['tris'][1])
    b.turned(0, [(-1.24, .078), (-1.24, .104), (-1.20, .112), (-1.13, .112), (-1.115, .100), (-.88, .098), (-.865, .114), (-.80, .114), (-.785, .098), (-.60, .098),
                 (-.585, .108), (-.33, .108), (-.315, .098), (-.05, .102), (.03, .108), (.05, .100), (.05, .0)], (0, 1, 0), sides=36)
    b.turned(0, [(-.32, .0), (-.32, .046), (-.30, .058), (-.20, .058), (-.19, .072), (.19, .072), (.20, .058), (.30, .058), (.32, .046), (.32, .0)], (1, 0, 0), sides=28)
    # drag brace forward and up, on the line of the mod's: two tubes that meet at the leg
    for s in (-1, 1):
        b.rod(0, (s * .045, -.745, .075), (s * .115, .262, .735), .027, 16)
        b.rod(0, (s * .100, .045, .592), (s * .062, -.30, .366), .013, 10)
    b.rod(0, (-.15, .262, .735), (.15, .262, .735), .034, 18)
    b.rod(0, (-.098, .01, .570), (.098, .01, .570), .020, 14)
    b.block(0, (-.07, -.80, .06), (.07, -.69, .125), bevel=.2)
    # steering: collar with a jack on each side
    for s in (-1, 1):
        b.rod(0, (s * .125, -.985, -.13), (s * .125, -.985, .10), .034, 18)
        b.rod(0, (s * .125, -.985, .10), (s * .125, -.985, .165), .016, 12)
    b.block(0, (-.135, -1.02, -.06), (.135, -.95, .06), bevel=.2)
    # lamp housings: a short barrel behind each glass and a bracket
    for s in (-1, 1):
        b.turned(0, [(.095, .0), (.095, .030), (.125, .058), (.200, .070), (.212, .070), (.212, .063), (.185, .062)], (0, 0, 1), (s * .12, -.45, 0), 32)
    b.block(0, (-.13, -.475, .085), (.13, -.425, .115), bevel=.2)
    # lug for the torque links behind, and the lines
    for s in (-1, 1):
        b.block(0, (s * .046 - .011, -1.22, -.16), (s * .046 + .011, -1.14, -.08), bevel=.2)
    for a in (.05, .018, -.018, -.05):
        b.hose(0, [(a, .02, -np.sqrt(.112 ** 2 - a * a)), (a, -.45, -.122), (a, -.90, -.128), (a, -1.18, -.118)], .0075)
    for y in (-.16, -.50, -.76):
        b.block(0, (-.066, y - .010, -.137), (.066, y + .010, -.090), bevel=.2)
    return b.done()

def nose_axle(x):
    b = Build(1)
    b.turned(0, [(.08, .073), (1.02, .073), (1.02, .0)], (0, 1, 0), sides=32)
    b.turned(0, [(-.075, .0), (-.075, .058), (-.045, .078), (.07, .086), (.12, .082), (.14, .073)], (0, 1, 0), sides=32)
    b.turned(0, [(-.335, .0), (-.335, .030), (-.325, .036), (-.12, .042), (-.11, .056), (.11, .056), (.12, .042), (.325, .036), (.335, .030), (.335, .0)], (1, 0, 0), sides=24)
    for s in (-1, 1):
        b.block(0, (s * .044 - .010, .055, -.15), (s * .044 + .010, .125, -.06), bevel=.2)
    fork(b, 0, (0, .09, -.128), (0, .42, -.262), .064, .020, .023)
    fork(b, 0, (0, .765, -.125), (0, .42, -.262), .064, .020, .023)
    b.block(0, (-.03, -.045, .05), (.03, .035, .125), bevel=.2)       # tow fitting
    b.rod(0, (-.045, -.005, .105), (.045, -.005, .105), .013, 12)
    return b.done()

def stay(x):
    """Folding side stay: a bar of I shape with bushings, as long as the mod's."""
    b = Build(len(x['tris']))
    L = x['v'][:, 2].max() - .065 if x['v'][:, 2].max() > .3 else .6
    b.block(0, (-.052, -.012, .04), (.052, .012, L - .04), bevel=.2)
    for s in (-1, 1):
        b.block(0, (s * .044 - .011, -.044, .05), (s * .044 + .011, .044, L - .05), bevel=.2)
    for z, r in ((0, .056), (L, .056)):
        b.turned(0, [(-.080, .0), (-.080, r * .55), (-.066, r), (.066, r), (.080, r * .55), (.080, .0)], (1, 0, 0), (0, 0, z), 24)
    return b.done()


# --- radar and tail -----------------------------------------------------------------------------------------------------------
def radar(x):
    """The radar's box ended in flat cuts. The same faces, cut finer, now close in a round nose at both ends."""
    b = Build(1)
    for half in halves(x, 0):
        b.put(0, *radar_side(x, *half))
    return b.done()

def radar_side(x, p, n, u, t):
    start, end, y0 = 3.0, 4.0, 1.06                     # the box narrows from here to there; the height of its middle
    tilt = level(x)                                     # it hangs a little nose down: work on it as if it were level
    p = p + p[:, 2:] * [0, tilt, 0]
    def split(a, b, na, nb):
        return (np.linalg.norm(a - b, axis=1) > .09) & (np.minimum(abs(a[:, 2]), abs(b[:, 2])) > start - .01)
    def middle(a, b, na, nb):
        return (a + b) / 2, unit(na + nb)
    for _ in range(5):
        p, n, u, t = finer(p, n, u, t, split, middle)
    far = np.abs(p[:, 2]) > start + .001
    hw, hh = np.abs(p[far, 0]).max(), p[far, 1].max() - y0
    q = p[far]
    x_, y_, z_ = q[:, 0] / hw, (q[:, 1] - y0) / hh, np.abs(q[:, 2])
    # how far from the middle line, as a share of the mod's outline at that place, and how far along the end
    w = np.arctan2(y_, x_)
    rim = np.array([outline(x, z, a, hw, hh, y0) for z, a in zip(z_, w)])
    share = np.clip(np.hypot(x_, y_) / rim, 0, 1)
    side = (z_ - start) / (end - start)
    on_end = z_ > end - .002
    k = np.where(on_end, .86 + .14 * (1 - share), .86 * side)   # 0 where the end begins, 1 at its tip
    k = np.clip(k, 0, 1)
    full = np.array([outline(x, start, a, hw, hh, y0) for a in w])
    a = k * np.pi / 2
    size = np.cos(a) ** .75
    out = np.stack([np.cos(w) * full * size * hw, y0 + np.sin(w) * full * size * hh, np.sign(q[:, 2]) * (start + (end - start) * np.sin(a) ** .9)], 1)
    p = p.copy()
    p[far] = out
    p = p - p[:, 2:] * [0, tilt, 0]
    size = np.linalg.norm(np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]), axis=1)
    t = t[size > 5e-7]                                  # what the new shape has squeezed flat
    return p, again(p, t, n, far), u, t


def level(x):
    v = x['v']
    front, back = (v[np.abs(v[:, 2] - z) < .01, 1] for z in (3, -3))
    return (back.mean() - front.mean()) / 6


def outline(x, z, a, hw, hh, y0, cache={}):
    """Distance from the middle line to the mod's surface at the place z in the direction a, both scaled to the box."""
    if 'r' not in cache:
        v = x['v'] + x['v'][:, 2:] * [0, level(x), 0]
        cache['r'] = []
        for r in (3.0, 3.5, 4.0):
            q = v[np.abs(np.abs(v[:, 2]) - r) < .01]
            c = np.stack([q[:, 0] / hw, (q[:, 1] - y0) / hh], 1)
            w = np.linspace(-np.pi, np.pi, 181)
            d = np.stack([np.cos(w), np.sin(w)], 1)
            h = ConvexHull(c).equations                 # n.x + o <= 0
            s = d @ h[:, :2].T
            cache['r'].append((r, w, np.where(s > 1e-9, -h[:, 2] / np.maximum(s, 1e-9), np.inf).min(1)))
    rs = cache['r']
    return np.interp(z, [r for r, _, _ in rs], [np.interp(a, w, d) for _, w, d in rs])


def again(p, t, n, where):
    """New normals for the moved points, the same for all points in one place."""
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    if (f * n[t].sum(1)).sum() < 0:
        f = -f
    key = np.unique(np.round(p * 2000).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)
    s = np.zeros((key.max() + 1, 3))
    for k in range(3):
        np.add.at(s, key[t[:, k]], f)
    out = n.copy()
    out[where] = unit(s[key])[where]
    return out


def tip(x, sign):
    """Closes a tail tip with a round edge in place of the mod's flat cut."""
    b = Build(len(x['tris']))
    v = x['v']
    far = (v[:, 0] * sign).max()
    at_end = lambda t: ((v[t][:, :, 0] * sign) > far - .012).all(1)
    for i, t in enumerate(x['tris']):
        if common.FRONT_ONLY:
            t = t[common.outer(x)[i]]
        b.keep(i, x, t[~at_end(t)] if i == 0 else t)
    keep = x['tris'][0][~at_end(x['tris'][0])]
    rim = np.unique(keep[(v[keep][:, :, 0] * sign) > far - .012])
    q, uv = v[rim], x['uv'][rim]
    # once around the rim, by angle in a frame where it is a circle
    c, h = (q[:, 1:].max(0) + q[:, 1:].min(0)) / 2, np.ptp(q[:, 1:], axis=0) / 2
    w = np.arctan2((q[:, 1] - c[0]) / h[0], (q[:, 2] - c[1]) / h[1])
    one = np.unique(np.round(q * 2000).astype(int), axis=0, return_index=True)[1]
    one = one[np.argsort(w[one])]
    q, uv = q[one], uv[one]
    # the upper and lower edge meet in the middle between them
    line = np.interp(q[:, 2], *camber(q))
    steps = np.linspace(0, np.pi / 2, 7)
    bulge = h[0] * 1.1 * np.sqrt(np.clip(np.abs(q[:, 1] - line) / h[0], 0, 1))
    P = np.stack([np.stack([q[:, 0] + sign * np.sin(a) * bulge, line + (q[:, 1] - line) * np.cos(a), q[:, 2]], 1) for a in steps])
    P = np.concatenate([P, P[:, :1]], 1)
    U = np.repeat(np.concatenate([uv, uv[:1]])[None], len(steps), 0)
    N = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))
    inside = np.stack([np.full(len(q), sign * (far - .05)), line, q[:, 2]], 1)
    N *= np.sign((N * (P - np.concatenate([inside, inside[:1]])[None])).sum(-1, keepdims=True))
    N = np.where(np.linalg.norm(N, axis=-1, keepdims=True) > 1e-9, N, [sign, 0, 0])
    b.add(0, P.reshape(-1, 3), N.reshape(-1, 3), grid(*P.shape[:2]), U.reshape(-1, 2))
    return b.done()


def camber(q):
    """Middle line between the upper and lower edge of a tip, as places and heights."""
    z = np.linspace(q[:, 2].min(), q[:, 2].max(), 24)
    ends = np.interp(q[:, 2], [q[:, 2].min(), q[:, 2].max()], [q[q[:, 2].argmin(), 1], q[q[:, 2].argmax(), 1]])
    up, down = q[q[:, 1] >= ends], q[q[:, 1] <= ends]
    up, down = up[np.argsort(up[:, 2])], down[np.argsort(down[:, 2])]
    return z, (np.interp(z, up[:, 2], up[:, 1]) + np.interp(z, down[:, 2], down[:, 1])) / 2


def all_shapes():
    """Every new shape by the name of the part that gets it."""
    X = {}
    for x in common.O + common.G:
        X.setdefault(x['path'].split('/')[-1], x)
    out = {}
    for k in ('1', '2'):
        at = X['engine_' + k]['m'][:3, 3]
        out['engine_' + k] = engine(X['engine_' + k])
        out['nozzle_' + k] = cone(X['nozzle_' + k])
        for d in '1234':
            out[f'reverserDoor_{k}_{d}'] = door(X[f'reverserDoor_{k}_{d}'], at)
    out['P220_fan_mesh'], out['P220_spinner_mesh'] = fan(X['P220_fan_mesh']), spinner(X['P220_spinner_mesh'])
    for s, sign in (('L', -1), ('R', 1)):
        out['gear_' + s] = main_leg(X, sign)
        out[f'gear_{s}_unsprung'] = main_axle(X[f'gear_{s}_unsprung'], sign)
        out[f'gearSideStayUpper_{s}_mesh'] = stay(X[f'gearSideStayUpper_{s}_mesh'])
        belly = X['belly_A' + s]
        hull, rubber = Build(1), Build(1)
        gear_covers.well(hull, belly, sign), gear_covers.seal(rubber, belly, sign)
        out['belly_A' + s], out['wheel_seal_' + s] = hull.done(), rubber.done()
        out['hstabtip_' + s] = tip(X['hstabtip_' + s], sign)
        out[f'elevtip_{s}_visible'] = tip(X[f'elevtip_{s}_visible'], sign)
    out['gear_F_sprung'], out['gear_F_unsprung'] = nose_leg(X['gear_F_sprung']), nose_axle(X['gear_F_unsprung'])
    out['Radome'] = radar(X['Radome'])
    return out


if __name__ == '__main__':
    for name, (p, n, u, t) in all_shapes().items():
        print(f'{name:28} {len(p):6} points {[len(f) for f in t]}', np.round(p.min(0), 2), np.round(p.max(0), 2), '' if np.isfinite(p).all() and np.isfinite(n).all() else 'bad')
