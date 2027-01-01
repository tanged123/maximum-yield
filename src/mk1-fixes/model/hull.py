"""The Mk.1's new hull, from nose to nozzle collars: faceted bodies given by a few profiles along the aircraft, joined with narrow fillets.

Everything is in the aircraft's space in metres: x to the right, y up, z forwards. Only the right half is worked out and mirrored.
The profiles follow the size and layout of the mod's aircraft, because its cockpit, weapons and colliders stay where they are.
"""
from concurrent.futures import ProcessPoolExecutor

import numpy as np
import wings
from scipy.interpolate import PchipInterpolator
from skimage.measure import marching_cubes

# The wings start where the hull ends, at GLOVE.
GLOVE = 3.0
LOW, HIGH = np.array([0, -1.45, -9.95]), np.array([GLOVE, 1.65, 8.45])


def profile(*pairs, straight=-99):
    """A smooth line through (z, value) pairs, level beyond its ends. Behind `straight` it runs in straight pieces, with corners."""
    z, v = np.array(sorted(pairs), float).T
    line = PchipInterpolator(z, v)
    return lambda at: np.where(at < straight, np.interp(at, z, v), line(np.clip(at, z[0], z[-1])))


# Fuselage: half width, middle, top and bottom.
BODY_WIDE = profile((11.78, 0.004), (11.5, 0.135), (11, 0.315), (10.5, 0.455), (10, 0.57), (9.5, 0.665), (9, 0.745), (8.5, 0.805), (8, 0.845), (7, .855),
                    (6, .82), (5, .86), (3.6, 0.95), (-4.2, 0.95), (-7.5, 0.66), (-9, 0.36), (-10, 0.12), straight=3.6)
BODY_MID = profile((11.78, -0.41), (11, -0.385), (10, -0.31), (9, -0.2), (8, -.08), (7, .02), (6, .08), (4, .12), (0, .1), (-6, .06), (-8, .12),
                   (-10, .26))
BODY_TOP = profile((11.78, -0.405), (11.5, -0.32), (11, -0.125), (10.5, 0.045), (10, 0.195), (9.5, 0.325), (9, 0.44), (8.2, .60), (7.4, .78),
                   (6.5, .90), (5.4, 1.02), (4.6, 1.22), (3.7, 1.335), (0.2, 0.97), (-6, 0.64), (-9, 0.36), (-10, 0.3), straight=3.7)
BODY_LOW = profile((11.78, -0.415), (11.5, -0.48), (11, -0.62), (10.5, -0.72), (10, -0.795), (9.5, -0.845), (9, -0.875), (8, -.88), (7, -.82),
                   (6, -.76), (3.8, -0.56), (1.8, -0.54), (-3, -0.79), (-5, -0.79), (-8, -0.26), (-10, 0.2), straight=3.8)

# The canopy bubble on top of it.
GLASS_WIDE = profile((8.25, .02), (8, .15), (7.5, .32), (7, .425), (6.3, .50), (5.6, .525), (4.8, .50), (4, .40), (3.2, .22), (2.6, .05))
GLASS_TOP = profile((8.25, .56), (8, .70), (7.5, .98), (7, 1.21), (6.4, 1.43), (5.8, 1.545), (5.2, 1.56), (4.6, 1.50), (4, 1.42), (3.2, 1.31), (2.6, 1.2))

# The thin edge that runs from the nose along the intakes to the tail: its half width, middle and thickness at the root.
EDGE = profile((11.78, 0.0), (11.5, 0.135), (11, 0.315), (10.5, 0.455), (10, 0.57), (9.5, 0.665), (9, 0.745), (8.5, 0.805), (8, .845), (7, .93),
               (5.0, 1.13), (2.7, 2.06), (-0.4, 2.5), (-8.6, 2.84), (-9.3, 2.72), (-9.75, 2.5), (-10, 2.3), straight=7)
EDGE_MID = profile((11.78, -0.41), (11, -0.385), (10, -0.31), (9, -0.2), (8, -.09), (7, .0), (6, .06), (5, .09), (4, .10), (2, .12), (-4, .12),
                   (-10, .1))
EDGE_THICK = profile((11.78, 0.004), (11, 0.03), (9, 0.08), (6, .2), (3, .24), (0, .28), (-5, .3), (-8, .3), (-9.2, .2), (-10, .08))

# Engine housings: from a square intake to a round tail.
DUCT_X = profile((2, 1.72), (0, 1.76), (-6, 1.78), (-10, 1.78))
DUCT_Y = profile((2, -.60), (.5, -.61), (-1, -.55), (-3, -.36), (-5, -.12), (-6.5, .05), (-8, .10), (-10, .105))
DUCT_WIDE = profile((2, .58), (.5, .62), (-2, .69), (-4, .75), (-6, .80), (-8, .79), (-9, .745), (-9.7, .69), (-10, .665))
DUCT_HIGH = profile((2, .58), (.5, .62), (-2, .66), (-4, .73), (-6, .79), (-8, .78), (-9, .74), (-9.7, .69), (-10, .665))
DUCT_SQUARE = profile((2, 5.5), (-1, 5), (-4, 3.4), (-6.5, 2.3), (-8, 2.05), (-10, 2))

# Corners of the cross-sections, see faceted(): the back with its flat top and a faint ridge, the belly, the housings and the ramps.
BACK = (1, 0), (profile((9.8, .655), (7.2, .86), (4.4, .88), (2.6, .80), (-10, .78)), .55), (.46, .95), (0, 1)
BELLY = (1, 0), (profile((9.5, .73), (6, .84), (2, .88), (-10, .88)), .60), (.55, 1), (0, 1)
HOUSING = (1, 0), (1, .62), (.70, 1), (0, 1)
RAMP = (1, 0), (1, .80), (.78, 1), (0, 1)

# The two ramps on the back, over the engines, with the launch cells in their front slope.
RAMP_TOP = profile((-.4, .16), (-.9, .30), (-2, .56), (-3, .78), (-4, .98), (-4.9, 1.14), (-5.6, 1.21), (-6.6, 1.19), (-7.4, 1.08), (-8.2, .93), (-9, .82), (-9.6, .76))
RAMP_WIDE = profile((-.4, .30), (-1.5, .40), (-5, .47), (-7, .45), (-8.2, .38), (-9.6, .25))

# Middle, half width, back and front end, and roof of the bays of the nose wheels, of the main wheels and of the lift jets in front and behind.
BAYS = (0., .27, 4.42, 6.34, -.05), (1.85, .37, -4.42, -2.42, .02), (.44, .31, 2.52, 3.42, .12), (1.78, .385, -6.95, -5.85, -.27)
CELLS_WIDE, CELLS_MID, CELLS_LONG = .285, -3.1, 1.62


def grids(step):
    axes = [np.arange(a, b + step / 2, step, dtype=np.float32) for a, b in zip(LOW, HIGH)]
    return axes


def even(field, step):
    """Turns a field that is only right at zero into metres near its surface."""
    g = np.gradient(field, step)
    size = np.sqrt(g[0] ** 2 + g[1] ** 2 + g[2] ** 2)
    return np.clip(field / np.maximum(size, .15), -1.2, 1.2).astype(np.float32)


def mix(a, b, part):
    return a + (b - a) * part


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


def faceted(x, y, z, cx, cy, wide, up, down, above, below, bevel=.012):
    """Below zero inside, in metres. Every cross-section is a polygon with narrow bevels. Its corners are given for the upper and
    the lower half from the side to the middle, as parts of the half width and of the height. A width may change along the aircraft."""
    dx, wide, total = np.abs(x - cx), np.maximum(wide, 1e-3), None
    for corners, side, height in ((above, 1, np.maximum(up, 1e-3)), (below, -1, np.maximum(down, 1e-3))):
        points = [((a(z) if callable(a) else a) * wide, b * height) for a, b in corners]
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            a, b = y1 - y0, x0 - x1
            face = (a * (dx - x0) + b * (side * (y - cy) - y0)) / np.hypot(a, b)
            total = face if total is None else -melt(-total, -face, bevel)
    return total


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
    body = np.float32(faceted(ax, Y, z, 0, mid, BODY_WIDE(z), top - mid, mid - low, BACK, BELLY))
    glass = f(round_body(ax, Y, z, 0, .5, GLASS_WIDE(z), np.maximum(GLASS_TOP(z) - .5, .02), .4, 2.15, 2))
    glass = np.maximum(glass, np.maximum(z - 8.25, 2.6 - z))
    # In front of the cockpit the body's own corner is the edge.
    width = EDGE(z) * np.interp(z, [7.0, 8.2], [1, .78])
    across = np.clip(ax / np.maximum(width, 1e-3), 0, 3)
    lens = EDGE_THICK(z) * (1 - across ** 1.6) + .024 * np.clip((11.9 - z) / .8, .4, 1)
    edge = f(np.maximum(np.abs(Y - EDGE_MID(z)) - np.maximum(lens, -.6), ax - width))
    # Behind the engines' middle the edge ends in a point between the nozzles, and slants back outside of them.
    end = np.where(ax < 1.4, -9.0 - .75 * (1 - ax / 1.1), -9.35 + .9 * (ax - 2.4))
    edge = np.maximum(edge, (end - z) * .8)
    housing = ax, Y, z, DUCT_X(z), DUCT_Y(z), DUCT_WIDE(z), DUCT_HIGH(z), DUCT_HIGH(z)
    duct = np.float32(mix(faceted(*housing, HOUSING, HOUSING), round_body(*housing, 2, 2), np.clip((-6.2 - z) / 3, 0, 1)))
    # The intake's mouth leans forwards at the top and outwards.
    lean = (z - (1.05 + .62 * (Y + .6) - .28 * (ax - 1.72))) / 1.21
    duct = np.maximum(-melt(-duct, -lean.astype(np.float32), .05), -9.72 - z)
    ramp_height = np.maximum(RAMP_TOP(z) - .0, .02)
    lean_side = RAMP_WIDE(z) * (1.12 - .32 * np.clip(Y / np.maximum(ramp_height, .1), 0, 1.3))
    ramp = np.float32(faceted(ax, Y, z, 1.74, 0, lean_side, ramp_height, .3, RAMP, RAMP))
    ramp = np.maximum(ramp, np.maximum(z + .4, -9.6 - z))

    whole = melt(body, edge, .03)
    # Between the nozzles it thins out to a sharp rear edge.
    wedge = np.abs(Y - .13) - .022 - .24 * np.maximum(z - end, 0) ** .8
    behind = np.maximum(wedge, (end - z) * .8)
    whole, edge = (np.where((ax < 1.4) & (z < -6), -melt(-a, -behind, .04), a).astype(np.float32) for a in (whole, edge))
    whole = melt(whole, melt(duct, edge, .03), .03)
    whole = melt(whole, ramp, .03)
    # The launch cells lie in a shallow tray in the slope of each ramp.
    tray = np.maximum(np.maximum(np.abs(ax - 1.74) - CELLS_WIDE, np.abs(z - CELLS_MID) - CELLS_LONG), np.maximum(-(ramp + .025), .2 - Y))
    whole = cut(whole, tray.astype(np.float32))
    whole = melt(whole, glass, .03)
    wing = np.maximum(np.abs(Y - wings.WING_Y) - wings.WING.thick(np.maximum(ax, 1.5), z), 1.4 - ax)
    whole = melt(whole, f(wing), .04)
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
    return whole.astype(np.float32)


def nose(back):
    """The right half of the nose from `back` to its tip, as corners of triangles. Its cross-sections are plain polygons, so it is
    laid from section to section along their corners. That keeps every edge a clean line, which the grid of the hull can't."""
    along = np.append(np.arange(back, 11.6, .1), [11.65, 11.75])
    rings = []
    for z in along:
        wide, mid = BODY_WIDE(z), BODY_MID(z)
        upper, lower = ([[(a(z) if callable(a) else a) * wide, mid + b * height] for a, b in corners]
                        for corners, height in ((BACK, BODY_TOP(z) - mid), (BELLY, BODY_LOW(z) - mid)))
        points = np.array(upper[::-1] + lower[1:], float)
        ring = [points[0]]
        for before, here, after in zip(points, points[1:], points[2:]):
            for other in before, after:
                length = np.linalg.norm(other - here)
                ring.append(here + (other - here) * min(.007 / length, .2))
        rings.append(np.c_[np.array(ring + [points[-1]]), np.full(2 * len(points) - 2, z)])
    rings.append(np.broadcast_to([0, -.41, 11.85], rings[0].shape))
    faces = []
    for a, b in zip(rings, rings[1:]):
        faces += [np.stack([a[:-1], a[1:], b[1:]], 1), np.stack([a[:-1], b[1:], b[:-1]], 1)]
    c = np.concatenate(faces)
    normal = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    c = c[np.linalg.norm(normal, axis=1) > 1e-10]
    outwards = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    if (outwards[:, 0] * c[:, :, 0].mean(1)).sum() < 0:
        c = c[:, ::-1]
    return c


def build(step=.03, bays=True):
    axes = grids(step)
    # In slices along the aircraft, each on a processor of its own. They overlap, because the slope at a slice's end is less exact.
    n, over = len(axes[2]), 4
    ends = np.linspace(0, n, 9).astype(int)
    jobs = [((*axes[:2], axes[2][max(a - over, 0):b + over]), step, bays) for a, b in zip(ends, ends[1:])]
    with ProcessPoolExecutor(4) as pool:
        parts = list(pool.map(field, *zip(*jobs)))
    f = np.concatenate([part[..., min(a, over):min(a, over) + b - a] for part, a, b in zip(parts, ends, ends[1:])], 2)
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
