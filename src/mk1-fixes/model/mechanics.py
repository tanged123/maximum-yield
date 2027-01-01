"""The Mk.1's nozzles, intake faces and landing gear, all in the aircraft's space, gear down, right side.

Every piece is points, triangles and the name of the finish it gets on the second sheet (see paint.py). The game shows only the side of a
triangle from which its corners run clockwise, so all faces have to look outwards: cross(b - a, c - a) points at the viewer.
"""
import numpy as np

ENGINE_X, ENGINE_Y = 1.78, .105
# The jets for the hover, in bays of their own: middle, top, radius of the mouth and depth.
LIFT_JETS = (.44, .10, 2.97, .268, .54), (1.78, -.30, -6.40, .33, .36)
NOSE_LEG, MAIN_LEG = np.array([0, -.374, 4.6]), np.array([1.85, -.706, -4.25])


class Kit:
    def __init__(self):
        self.points, self.faces, self.finish, self.count = [], [], [], 0

    def add(self, points, faces, finish):
        points, faces = np.asarray(points, float).reshape(-1, 3), np.asarray(faces, int).reshape(-1, 3)
        self.points.append(points); self.faces.append(faces + self.count); self.finish += [finish] * len(faces); self.count += len(points)
        return self

    def turned(self, start, along, sides, finish, *profile, first=0., last=2 * np.pi, inside=False):
        """A part from a lathe: (distance along the line, radius) pairs. Each ring has its own corners where the finish needs a hard edge.
        It is seen from outside where the profile runs along the line, and a disc drawn from its middle outwards from behind.
        `inside` turns that round."""
        start, along = np.array(start, float), np.array(along, float) / np.linalg.norm(along)
        across = np.cross(along, [0, 1, 0] if abs(along[1]) < .9 else [1, 0, 0]); across /= np.linalg.norm(across)
        third = np.cross(along, across)
        a = np.linspace(first, last, sides + 1)
        rings = np.stack([start + along * d + r * (np.cos(a)[:, None] * across + np.sin(a)[:, None] * third) for d, r in profile])
        n = sides + 1
        i, j = np.meshgrid(np.arange(len(profile) - 1), np.arange(sides), indexing='ij')
        q = (i * n + j).ravel()
        faces = np.concatenate([np.stack([q, q + 1, q + n + 1], 1), np.stack([q, q + n + 1, q + n], 1)])
        return self.add(rings, faces[:, ::-1] if inside else faces, finish)

    def rod(self, a, b, radius, finish, sides=10):
        a, b = np.array(a, float), np.array(b, float)
        d = np.linalg.norm(b - a)
        return self.turned(a, b - a, sides, finish, (0, 0), (0, radius), (d, radius), (d, 0))

    def box(self, middle, size, finish, turn=None):
        c = np.array([[x, y, z] for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]) * size
        if turn is not None:
            c = c @ np.asarray(turn).T
        f = [[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]]
        mirrored = turn is not None and np.linalg.det(turn) < 0
        return self.add(c + middle, np.array(f)[:, ::-1] if mirrored else f, finish)

    def done(self):
        return np.concatenate(self.points), np.concatenate(self.faces), np.array(self.finish)


def engine():
    """The collar between the hull and the nozzle, the flame tube and the face of the turbine."""
    k, c = Kit(), (ENGINE_X, ENGINE_Y, 0)
    back = (0, 0, -1)
    at = lambda z: (ENGINE_X, ENGINE_Y, z)
    k.turned(at(-9.1), back, 48, 'dark', (0, .60), (.50, .605), (.505, .655), (.62, .655), (.625, .635))
    k.turned(at(-9.71), back, 48, 'blue', (0, .640), (.05, .650), (.30, .632), (.31, .615))
    k.turned(at(-10.02), back, 48, 'dark', (0, .60), (.0, .50), (-.9, .52), (-1.6, .50))
    k.turned(at(-8.45), back, 48, 'glow', (0, .0), (-.10, .14), (-.02, .20), (0, .50), inside=True)
    for i in range(18):
        a = 2 * np.pi * i / 18
        d = np.array([np.cos(a), np.sin(a), 0])
        side = np.array([-np.sin(a), np.cos(a), 0])
        turn = np.stack([side, d, [0, 0, 1]], 1)
        k.box(np.array(at(-8.52)) + d * .34, (.018, .30, .16), 'dark', turn)
    k.turned(at(-8.62), back, 24, 'metal', (0, .33), (0, .355), (.03, .355), (.03, .33), (0, .33))
    return k.done()


def nozzle(petals=12):
    """Two rows of petals that close towards the back, with a pointed end each, and the seals between them."""
    k = Kit()
    for i in range(petals):
        for row, (z0, z1, tip, r0, r1, wide, finish, shift) in enumerate((
                (-9.98, -10.46, -10.62, .622, .560, .93, 'blue', 0), (-10.25, -10.86, -11.02, .578, .470, .90, 'steel', .5), (-9.98, -10.80, -10.90, .575, .468, .98, 'dark', 0))):
            middle, half = 2 * np.pi * (i + shift) / petals, np.pi / petals * wide
            steps = np.linspace(-1, 1, 5)
            z_line = np.linspace(0, 1, 5)
            outer, inner = [], []
            for u in z_line:
                for v in steps:
                    end = z1 + (tip - z1) * (1 - abs(v))
                    z = z0 + (end - z0) * u
                    f = (z0 - z) / (z0 - tip)
                    r = r0 + (r1 - r0) * f ** 1.4
                    a = middle + half * v
                    outer.append((ENGINE_X + r * np.cos(a), ENGINE_Y + r * np.sin(a), z))
                    inner.append((ENGINE_X + (r - .018) * np.cos(a), ENGINE_Y + (r - .018) * np.sin(a), z))
            n = 25
            p = np.array(outer + inner)
            faces = []
            for a in range(4):
                for b in range(4):
                    q = a * 5 + b
                    faces += [[q, q + 5, q + 6], [q, q + 6, q + 1], [q + n, q + 1 + n, q + 6 + n], [q + n, q + 6 + n, q + 5 + n]]
            rim = [0, 1, 2, 3, 4, 9, 14, 19, 24, 23, 22, 21, 20, 15, 10, 5]
            for a, b in zip(rim, rim[1:] + rim[:1]):
                faces += [[a, b, b + n], [a, b + n, a + n]]
            k.add(p, faces, finish)
    k.turned((ENGINE_X, ENGINE_Y, -9.95), (0, 0, -1), 48, 'dark', (0, .50), (.35, .53), (.8, .462), inside=True)
    return k.done()


def lift_jet(x, top, z, size, deep):
    """A short round nozzle in a bay, pointing straight down, with guide vanes and a glowing throat. Its mouth is `deep` below `top`."""
    k, down = Kit(), (0, -1, 0)
    at = lambda share: (x, top - deep * share, z)
    ring = lambda *pairs: [(deep * a, size * b) for a, b in pairs]
    k.turned(at(0), down, 40, 'steel', *ring((0, .74), (.55, .80), (.82, .97), (1, 1)))
    k.turned(at(1), down, 40, 'blue', *ring((0, 1), (0, .94), (-.16, .77), (-.60, .69), (-.94, .71)))
    k.turned(at(.16), down, 40, 'glow', (0, 0), (-.01, size * .3), (0, size * .71), inside=True)
    k.turned(at(.62), down, 32, 'metal', (0, size * 1.06), (0, size * 1.16), (.05, size * 1.16), (.05, size * .95))
    for i in range(9):
        a = 2 * np.pi * i / 9
        d, side = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        k.box(np.array(at(.46)) + d * size * .45, (.012, deep * .28, size * .60), 'dark', np.stack([side, [0, 1, 0], d], 1))
    k.turned(at(.30), down, 16, 'dark', (0, size * .19), (deep * .28, size * .17), (deep * .44, 0))
    # The two struts that hold it.
    for side in (-1, 1):
        k.rod((x - size * 1.12, top - deep * .25, z + side * size * 1.25), (x + size * 1.12, top - deep * .25, z + side * size * 1.25), .022, 'white', 10)
        k.rod((x, top - deep * .25, z + side * size * 1.25), (x, top - deep * .40, z + side * size * .76), .03, 'metal', 10)
    return k.done()


def intake_face():
    """The first fan, deep in the intake."""
    k = Kit()
    c = np.array([1.77, -.50, -2.30])
    k.turned(c, (0, 0, 1), 32, 'dark', (-.06, .56), (.10, .56), (.10, .52), (-.06, .52))
    k.turned(c, (0, 0, 1), 20, 'metal', (0, .17), (.10, .13), (.18, .06), (.21, 0))
    for i in range(20):
        a = 2 * np.pi * i / 20
        d, side = np.array([np.cos(a), np.sin(a), 0]), np.array([-np.sin(a), np.cos(a), 0])
        p = [c + d * .16 - side * .02, c + d * .16 + side * .03 + (0, 0, -.05), c + d * .53 + side * .10 + (0, 0, -.06), c + d * .53 - side * .05 + (0, 0, .02)]
        k.add(p, [[0, 1, 2], [0, 2, 3], [0, 2, 1], [0, 3, 2]], 'metal')
    return k.done()


def wheel(k, middle, radius, width, side):
    """A tyre with three grooves on a dished rim, seen from the side it faces."""
    w = width / 2
    axis = (side, 0, 0)
    tyre = [(-w * .72, radius * .62), (-w * .96, radius * .70), (-w, radius * .82), (-w * .84, radius * .95), (-w * .62, radius * .992)]
    tread = []
    for g in (-.38, 0, .38):
        tread += [((g - .06) * w, radius), ((g - .05) * w, radius * .972), ((g + .05) * w, radius * .972), ((g + .06) * w, radius)]
    k.turned(middle, axis, 32, 'rubber', *tyre, *tread, *[(-d, r) for d, r in tyre[::-1]])
    for s in (1, -1):
        k.turned(middle, (side * s, 0, 0), 28, 'rim', (w * .70, radius * .635), (w * .80, radius * .60), (w * .72, radius * .55), (w * .40, radius * .44), (w * .36, radius * .24),
                 (w * .66, radius * .20), (w * .74, radius * .12), (w * .74, 0))
        for i in range(8):
            a = 2 * np.pi * i / 8
            at = np.array(middle) + np.array([side * s * w * .37, np.cos(a) * radius * .335, np.sin(a) * radius * .335])
            k.turned(at, (side * s, 0, 0), 8, 'hole', (0.004, 0), (0.004, radius * .062), inside=True)


def tube(k, top, bottom, x, z, r, finish, *bumps):
    """An upright tube with collars: (height below the top, extra radius, length)."""
    profile = [(0, 0), (0, r)]
    for at, extra, long in bumps:
        profile += [(at, r), (at, r + extra), (at + long, r + extra), (at + long, r)]
    d = top - bottom
    k.turned((x, top, z), (0, -1, 0), 20, finish, *profile, (d, r), (d, 0))


def nose_gear():
    """Strut, piston and wheels, named after the mod's parts that they take the place of."""
    x, z = 0, 4.578
    strut, piston, axle, wheels = Kit(), Kit(), Kit(), Kit()
    tube(strut, -.36, -1.42, x, z, .075, 'white', (.10, .025, .12), (.52, .02, .05), (.96, .022, .08))
    strut.rod((-.17, -.42, z), (.17, -.42, z), .05, 'white', 14)
    for s in (-1, 1):
        strut.rod((s * .055, -1.12, z + .02), (s * .15, -.45, z + .55), .028, 'white')
        strut.rod((s * .10, -.62, z - .06), (s * .10, -1.18, z - .06), .010, 'dark', 6)
    strut.rod((-.15, -.45, z + .55), (.15, -.45, z + .55), .024, 'white')
    strut.box((0, -1.10, z + .10), (.10, .10, .07), 'white')
    for s in (-1, 1):
        strut.turned((s * .10, -.92, z + .075), (0, 0, 1), 16, 'rim', (0, 0), (0, .062), (.07, .062), (.07, .05))
        strut.turned((s * .10, -.92, z + .135), (0, 0, 1), 16, 'lamp', (0, 0), (0, .05), inside=True)
    tube(piston, -1.30, -2.52, x, z, .046, 'chrome')
    # The scissor links in front of the piston.
    for s in (-1, 1):
        piston.rod((s * .05, -1.46, z - .05), (s * .035, -1.86, z - .27), .017, 'white', 8)
        piston.rod((s * .035, -1.86, z - .27), (s * .05, -2.28, z - .05), .017, 'white', 8)
    piston.rod((-.06, -1.86, z - .27), (.06, -1.86, z - .27), .020, 'metal', 8)
    tube(piston, -2.24, -2.60, x, z, .066, 'white', (.10, .018, .05))
    axle.rod((-.24, -2.59, z), (.24, -2.59, z), .034, 'metal', 14)
    for s in (-1, 1):
        wheel(wheels, (s * .165, -2.59, z), .31, .155, s)
    return {'VTOL_Cylinder_F': strut.done(), 'VTOL_Piston_F': piston.done(), 'VTOL_PadAxle_F': axle.done(), 'VTOL_PadCarrier_F': wheels.done()}


def main_gear():
    x, z = MAIN_LEG[0], -3.828
    strut, piston, axle, wheels = Kit(), Kit(), Kit(), Kit()
    inner = x - .17
    tube(strut, -.66, -1.76, inner, z, .10, 'white', (.10, .03, .14), (.60, .022, .06), (1.0, .028, .09))
    strut.rod((inner - .17, -.74, z), (inner + .32, -.74, z), .065, 'white', 14)
    strut.rod((inner, -1.42, z - .04), (inner + .02, -.76, z - .50), .040, 'white')
    strut.rod((inner + .02, -.76, z - .50), (inner + .02, -.94, z - .38), .055, 'white')
    strut.rod((inner - .13, -.86, z + .03), (inner - .13, -1.55, z + .03), .012, 'dark', 6)
    strut.rod((inner + .115, -.90, z + .06), (inner + .115, -1.50, z + .06), .012, 'dark', 6)
    tube(piston, -1.60, -2.30, inner, z, .066, 'chrome')
    for s in (-1, 1):
        piston.rod((inner + s * .06, -1.70, z + .07), (inner + s * .04, -1.98, z + .30), .022, 'white', 8)
        piston.rod((inner + s * .04, -1.98, z + .30), (inner + s * .06, -2.28, z + .07), .022, 'white', 8)
    piston.rod((inner - .08, -1.98, z + .30), (inner + .08, -1.98, z + .30), .026, 'metal', 8)
    tube(piston, -2.16, -2.52, inner, z, .092, 'white', (.12, .02, .06))
    axle.rod((inner - .10, -2.45, z), (x + .20, -2.45, z), .05, 'metal', 14)
    # The brake pack on the inner side of the wheel.
    axle.turned((x - .10, -2.45, z), (1, 0, 0), 24, 'dark', (0, 0), (0, .20), (.07, .20), (.07, 0))
    wheel(wheels, (x + .10, -2.45, z), .45, .29, 1)
    return {'VTOL_Cylinder_R': strut.done(), 'VTOL_Piston_R': piston.done(), 'VTOL_PadAxle_R': axle.done(), 'VTOL_PadCarrier_R': wheels.done()}
