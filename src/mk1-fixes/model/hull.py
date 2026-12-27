"""The Mk.1's new hull, from nose to nozzle collars: rounded bodies given by a few profiles along the aircraft, melted together.

Everything is in the aircraft's space in metres: x to the right, y up, z forwards. Only the right half is worked out and mirrored.
The profiles follow the size and layout of the mod's aircraft, because its cockpit, weapons and colliders stay where they are.
"""
import numpy as np
import wings
from scipy.interpolate import PchipInterpolator
from skimage.measure import marching_cubes

# The wings start where the hull ends, at GLOVE.
GLOVE = 3.0
LOW, HIGH = np.array([0, -1.45, -9.95]), np.array([GLOVE, 1.65, 12.7])


def profile(*pairs):
    """A smooth line through (z, value) pairs, level beyond its ends."""
    z, v = np.array(sorted(pairs), float).T
    line = PchipInterpolator(z, v)
    return lambda at: line(np.clip(at, z[0], z[-1]))


# Fuselage: half width, middle, top and bottom.
BODY_WIDE = profile((12.75, .02), (12.6, .05), (12, .185), (11, .37), (10, .53), (9, .66), (8, .76), (7, .81), (6, .82), (5, .86), (4, .93), (3, .96), (2, .95),
                    (0, .92), (-2, .92), (-4, .95), (-6, .88), (-7.5, .66), (-9, .36), (-10, .12))
BODY_MID = profile((12.75, -.5), (12, -.49), (11, -.42), (10, -.32), (9, -.2), (8, -.08), (7, .02), (6, .08), (4, .12), (0, .1), (-6, .06), (-8, .12), (-10, .26))
BODY_TOP = profile((12.75, -.5), (12.6, -.46), (12, -.335), (11, -.11), (10, .13), (9, .38), (8.2, .60), (7.4, .78), (6.5, .90), (5.4, 1.02), (4.6, 1.22), (4, 1.33), (3, 1.30), (2, 1.18), (1, 1.04),
                   (0, .93), (-1, .86), (-3, .78), (-5, .70), (-7, .55), (-9, .36), (-10, .3))
BODY_LOW = profile((12.75, -.5), (12.6, -.54), (12, -.645), (11, -.79), (10, -.88), (9, -.91), (8, -.88), (7, -.82), (6, -.76), (5, -.68), (4, -.58), (3, -.54), (2, -.54), (1, -.58), (0, -.63),
                   (-1, -.68), (-3, -.78), (-5, -.78), (-6.5, -.62), (-8, -.26), (-9.2, .08), (-10, .2))

# The canopy bubble on top of it.
GLASS_WIDE = profile((8.25, .02), (8, .15), (7.5, .32), (7, .425), (6.3, .50), (5.6, .525), (4.8, .50), (4, .40), (3.2, .22), (2.6, .05))
GLASS_TOP = profile((8.25, .56), (8, .70), (7.5, .98), (7, 1.21), (6.4, 1.43), (5.8, 1.545), (5.2, 1.56), (4.6, 1.50), (4, 1.42), (3.2, 1.31), (2.6, 1.2))

# The thin edge that runs from the nose along the intakes to the tail: its half width, middle and thickness at the root.
EDGE = profile((12.7, .0), (12.2, .10), (12, .215), (11, .45), (10, .625), (9, .765), (8, .875), (7, .945), (6, 1.0), (5.2, 1.10), (4.4, 1.32), (3.6, 1.68), (3.0, 1.93), (2.4, 2.06), (1.6, 2.16), (.6, 2.36), (-.4, 2.5),
               (-2, 2.62), (-5, 2.75), (-7, 2.84), (-8.6, 2.84), (-9.3, 2.72), (-9.75, 2.5), (-10, 2.3))
EDGE_MID = profile((12.75, -.5), (12, -.49), (11, -.42), (10, -.32), (9, -.2), (8, -.09), (7, .0), (6, .06), (5, .09), (4, .10), (2, .12), (-4, .12), (-10, .1))
EDGE_THICK = profile((12.75, .03), (11, .09), (9, .15), (6, .2), (3, .24), (0, .28), (-5, .3), (-8, .3), (-9.2, .2), (-10, .08))

# Engine housings: from a square intake to a round tail.
DUCT_X = profile((2, 1.72), (0, 1.76), (-6, 1.78), (-10, 1.78))
DUCT_Y = profile((2, -.60), (.5, -.61), (-1, -.55), (-3, -.36), (-5, -.12), (-6.5, .05), (-8, .10), (-10, .105))
DUCT_WIDE = profile((2, .58), (.5, .62), (-2, .69), (-4, .75), (-6, .80), (-8, .79), (-9, .745), (-9.7, .69), (-10, .665))
DUCT_HIGH = profile((2, .58), (.5, .62), (-2, .66), (-4, .73), (-6, .79), (-8, .78), (-9, .74), (-9.7, .69), (-10, .665))
DUCT_SQUARE = profile((2, 5.5), (-1, 5), (-4, 3.4), (-6.5, 2.3), (-8, 2.05), (-10, 2))

# The two ramps on the back, over the engines, with the launch cells in their front slope.
RAMP_TOP = profile((-.4, .16), (-.9, .30), (-2, .56), (-3, .78), (-4, .98), (-4.9, 1.14), (-5.6, 1.21), (-6.6, 1.19), (-7.4, 1.08), (-8.2, .93), (-9, .82), (-9.6, .76))
RAMP_WIDE = profile((-.4, .30), (-1.5, .40), (-5, .47), (-7, .45), (-8.2, .38), (-9.6, .25))

# Middle, half width, back and front end, and roof of the bays of the nose wheels and of the main wheels.
BAYS = (0., .27, 4.42, 6.34, -.05), (1.85, .37, -4.42, -2.42, .02)
CELLS_WIDE, CELLS_MID, CELLS_LONG = .285, -3.1, 1.62


def grids(step):
    axes = [np.arange(a, b + step / 2, step, dtype=np.float32) for a, b in zip(LOW, HIGH)]
    return axes


def even(field, step):
    """Turns a field that is only right at zero into metres near its surface."""
    g = np.gradient(field, step)
    size = np.sqrt(g[0] ** 2 + g[1] ** 2 + g[2] ** 2)
    return np.clip(field / np.maximum(size, .15), -1.2, 1.2).astype(np.float32)


def melt(a, b, k):
    h = np.clip(k - np.abs(a - b), 0, None) / k
    return np.minimum(a, b) - h * h * k * .25


def cut(a, b, k=.0):
    return -melt(-a, b, k) if k else np.maximum(a, -b)


def round_body(x, y, z, cx, cy, wide, up, down, power_up, power_down):
    """Below zero inside. Every cross-section is a rounded box, more square with a higher power."""
    dx = np.abs(x - cx) / np.maximum(wide, 1e-3)
    dy = y - cy
    high = np.where(dy > 0, dy / np.maximum(up, 1e-3), -dy / np.maximum(down, 1e-3))
    p = np.where(dy > 0, power_up, power_down)
    r = (dx ** p + high ** p + 1e-12) ** (1 / p)
    return (r - 1) * np.maximum(np.minimum(wide, np.where(dy > 0, up, down)), .02)


def in_duct(p, n):
    """How deep a spot lies behind the intake's lip, for spots that face the hollow of the intake. Others get -1."""
    x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    wide, high = DUCT_WIDE(z), DUCT_HIGH(z)
    near = (np.abs(x - DUCT_X(z)) < wide - .02) & (np.abs(y - DUCT_Y(z)) < high + .07) & (y < .08) & (z > -2.6)
    faces = np.sign(p[..., 0] + 1e-9) * n[..., 0] * (DUCT_X(z) - x) + n[..., 1] * (DUCT_Y(z) - y) > .02
    r = round_body(x, y, z, DUCT_X(z), DUCT_Y(z), wide - .05, high - .05, high - .05, DUCT_SQUARE(z), DUCT_SQUARE(z))
    return np.where(near & faces & (r < .04), 1.05 + .62 * (y + .6) - .28 * (x - 1.72) - z, -1)


def field(axes, step, bays=True):
    X, Y, Z = np.meshgrid(*axes, indexing='ij', sparse=True)
    ax = np.abs(X)
    z = Z
    top, low, mid = BODY_TOP(z), BODY_LOW(z), BODY_MID(z)
    f = lambda *a: even(np.broadcast_to(np.asarray(a[0], np.float32), [len(q) for q in axes]).copy(), step)
    square = np.interp(z, [-8, -5, 1, 4, 9], [2.2, 3.4, 3.2, 2.4, 2.1])
    body = f(round_body(ax, Y, z, 0, mid, BODY_WIDE(z), top - mid, mid - low, 2.0, square))
    glass = f(round_body(ax, Y, z, 0, .5, GLASS_WIDE(z), np.maximum(GLASS_TOP(z) - .5, .02), .4, 2.15, 2))
    glass = np.maximum(glass, np.maximum(z - 8.25, 2.6 - z))
    width = EDGE(z)
    across = np.clip(ax / np.maximum(width, 1e-3), 0, 3)
    lens = EDGE_THICK(z) * (1 - across ** 2.4) + .034
    edge = f(np.maximum(np.abs(Y - EDGE_MID(z)) - np.maximum(lens, -.6), ax - width))
    # Behind the engines' middle the edge ends in a point between the nozzles, and slants back outside of them.
    end = np.where(ax < 1.4, -9.0 - .75 * (1 - ax / 1.1), -9.35 + .9 * (ax - 2.4))
    edge = np.maximum(edge, np.maximum(z - 12.3, (end - z) * .8))
    duct = f(round_body(ax, Y, z, DUCT_X(z), DUCT_Y(z), DUCT_WIDE(z), DUCT_HIGH(z), DUCT_HIGH(z), DUCT_SQUARE(z), DUCT_SQUARE(z)))
    # The intake's mouth leans forwards at the top and outwards.
    lean = (z - (1.05 + .62 * (Y + .6) - .28 * (ax - 1.72))) / 1.21
    duct = np.maximum(-melt(-duct, -lean.astype(np.float32), .05), -9.72 - z)
    ramp_height = np.maximum(RAMP_TOP(z) - .0, .02)
    lean_side = RAMP_WIDE(z) * (1.12 - .32 * np.clip(Y / np.maximum(ramp_height, .1), 0, 1.3))
    ramp = f(round_body(ax, Y, z, 1.74, 0, lean_side, ramp_height, .3, 9., 4.))
    ramp = np.maximum(ramp, np.maximum(z + .4, -9.6 - z))

    whole = melt(body, edge, .22)
    # Between the nozzles it thins out to a sharp rear edge.
    wedge = np.abs(Y - .13) - .022 - .24 * np.maximum(z - end, 0) ** .8
    behind = np.maximum(wedge, (end - z) * .8)
    whole, edge = (np.where((ax < 1.4) & (z < -6), -melt(-a, -behind, .04), a).astype(np.float32) for a in (whole, edge))
    whole = melt(whole, melt(duct, edge, .10), .16)
    whole = melt(whole, ramp, .08)
    # The launch cells lie in a shallow tray in the slope of each ramp.
    tray = np.maximum(np.maximum(np.abs(ax - 1.74) - CELLS_WIDE, np.abs(z - CELLS_MID) - CELLS_LONG), np.maximum(-(ramp + .025), .2 - Y))
    whole = cut(whole, tray.astype(np.float32))
    whole = melt(whole, glass, .03)
    wing = np.maximum(np.abs(Y - wings.WING_Y) - wings.WING.thick(np.maximum(ax, 1.5), z), 1.4 - ax)
    whole = melt(whole, f(wing), .16)
    # A channel keeps the inner side of the intakes off the fuselage, for the slow air along it.
    gap = np.maximum(np.maximum(np.abs(ax - 1.045) - .045, Y - (-.10)), np.maximum(z - 1.8, -(z + 1.6)))
    whole = cut(whole, gap.astype(np.float32), .03)
    # The hollow of the intake, narrowing to the engine face.
    inner = f(round_body(ax, Y, z, DUCT_X(z), DUCT_Y(z) , DUCT_WIDE(z) - .05, DUCT_HIGH(z) - .05, DUCT_HIGH(z) - .05, DUCT_SQUARE(z), DUCT_SQUARE(z)))
    inner = np.maximum(inner, np.maximum(-2.4 - z, Y - (.02 + .0 * z)))
    whole = cut(whole, inner, .03)
    # The wheel bays.
    for x0, wide, z0, z1, roof in BAYS if bays else ():
        bay = np.maximum(np.maximum(np.abs(ax - x0) - wide, np.maximum(z - z1, z0 - z)), Y - roof)
        whole = cut(whole, bay.astype(np.float32))
    # Open behind the engine housings, where the nozzles sit.
    tail = np.maximum(np.hypot(ax - 1.78, Y - .105) - .60, z + 9.15)
    whole = np.maximum(whole, -tail)
    return np.maximum(whole, z - 12.62).astype(np.float32)


def build(step=.03, bays=True):
    axes = grids(step)
    f = field(axes, step, bays)
    points, faces, _, _ = marching_cubes(f, 0, spacing=(step,) * 3)
    points += LOW
    return points, faces, f


if __name__ == '__main__':
    import sys
    p, t, _ = build(float(sys.argv[2]) if len(sys.argv) > 2 else .04)
    for q, f in wings.right_side().values():
        t = np.concatenate([t, f + len(p)])
        p = np.concatenate([p, q])
    print(len(p), len(t))
    np.savez(sys.argv[1], p=p, t=t)
