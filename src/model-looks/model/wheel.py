"""One wheel of a gun carriage: a tyre with a tread, a dished steel rim with eight bolts, and a brake drum behind it. All our own.

Lengths are shares of the radius (across the wheel: of half the width), so the same wheel fits every trailer. It turns about x,
and its outer side looks towards +x.
"""
import numpy as np
from scipy.ndimage import gaussian_filter

SHEET = 1024
TREAD = 256             # the sheet's lowest rows hold the tread, which goes round four times
ROUNDS = 4
MIDDLE, REACH = (384, 256 + 384), 372     # the sides of the wheel lie in a circle above it
BACK, BACK_REACH = (896, 256 + 128), 120  # the drum in a small one beside it
BOLTS, HOLES = 8, 8

# (across, radius), from the middle of the tread to the hub. A pair twice makes a sharp edge.
TYRE = [(0, 1), (.56, .996), (.8, .982), (.93, .945), (1, .87), (.985, .78), (.9, .69), (.84, .655)]
RIM = [(.84, .655), (.88, .64), (.8, .61), (.42, .575), (.34, .54), (.3, .47), (.46, .3), (.5, .235)]
HUB = [(.5, .235), (.78, .215), (.84, .195), (.84, .12), (.78, .1), (.78, 0)]
DRUM = [(-.84, .655), (-.88, .64), (-.8, .61), (-.4, .575), (-.4, .47), (-.78, .455), (-.82, .43), (-.82, 0)]


def lengths(profile, half_width):
    steps = np.diff(np.array(profile) * [half_width, 1], axis=0)
    return np.r_[0, np.cumsum(np.hypot(*steps.T))]


def side_radius(half_width):
    """Where each point of the outer side lies on the sheet: 0 in the middle, 1 at the shoulder of the tyre."""
    whole = TYRE[2:] + RIM[1:] + HUB[1:]
    along = lengths(whole, half_width)
    return whole, 1 - along / along[-1]


def turned(profile, sides, half_width, places, mirrored=False):
    """Turns a profile about x. places(row, angle share) gives the paint. Returns corners (n x 8) and triangles."""
    profile = np.array(profile, float)
    steps = np.diff(profile * [half_width, 1], axis=0)
    slopes = np.c_[-steps[:, 1], steps[:, 0]] / np.hypot(*steps.T)[:, None]     # outwards, for a profile that runs from the tread to the hub
    if mirrored: slopes = -slopes
    corners, faces = [], []
    for row in range(len(profile) - 1):
        near = []
        for end in (row, row + 1):
            # smooth towards the next strip unless it turns by more than about 35 degrees
            other = row - 1 if end == row else row + 1
            normal = slopes[row]
            if 0 <= other < len(slopes) and slopes[row] @ slopes[other] > .82: normal = slopes[row] + slopes[other]
            normal = normal / np.linalg.norm(normal)
            ring = []
            for k in range(sides + 1):
                angle = 2 * np.pi * k / sides
                c, s = np.cos(angle), np.sin(angle)
                across, radius = profile[end]
                ring.append(len(corners))
                corners.append([across * half_width, radius * c, radius * s, normal[0], normal[1] * c, normal[1] * s, *places(end, k / sides)])
            near.append(ring)
        for k in range(sides):
            a, b, c, d = near[0][k], near[0][k + 1], near[1][k + 1], near[1][k]
            if profile[row][1] > 0: faces.append((a, b, c))         # at the hub the ring is a point
            if profile[row + 1][1] > 0: faces.append((a, c, d))
    return np.array(corners), np.array(faces)


def on_circle(middle, reach, radius, share):
    angle = 2 * np.pi * share
    return (middle[0] + np.cos(angle) * radius * reach) / SHEET, (middle[1] + np.sin(angle) * radius * reach) / SHEET


def bolts(half_width, radius_at):
    """Eight hexagonal bolts on the dish."""
    corners, faces = [], []
    for number in range(BOLTS):
        turn = 2 * np.pi * (number + .5) / BOLTS
        middle = .36 * np.array([np.cos(turn), np.sin(turn)])
        base, top = .36 * half_width, .36 * half_width + .035
        ring = [middle + .024 * np.array([np.cos(a), np.sin(a)]) for a in 2 * np.pi * np.arange(6) / 6]
        paint = on_circle(MIDDLE, REACH, radius_at(.36), (number + .5) / BOLTS)
        for k in range(6):
            a, b = ring[k], ring[(k + 1) % 6]
            out = (a + b) / 2 - middle
            out /= np.linalg.norm(out)
            start = len(corners)
            corners += [[x, *p, 0, *out, *paint] for x, p in ((base, a), (base, b), (top, b), (top, a))]
            faces += [(start, start + 1, start + 2), (start, start + 2, start + 3)]
        start = len(corners)
        corners += [[top, *p, 1, 0, 0, *paint] for p in ring]
        faces += [(start, start + k, start + k + 1) for k in range(1, 5)]
    return np.array(corners), np.array(faces)


# For each distance: which points stay of the tread's profile, the outer side's, the back's and the drum's. None is all of them.
FAR = [None, ([0, 2, 4], [0, 2, 5, 8, 11, 14, 17], [0, 2, 5], [0, 3, 5, 7]), ([0, 4], [0, 2, 8, 17], None, [0, 7])]


def build(half_width, sides, far=0):
    """half_width: as a share of the radius. far: 0 near by, 1 and 2 simpler ones for a distance.

    Returns corners (position, normal, place) and triangles, clockwise from outside."""
    whole, radius = side_radius(half_width)
    radius_at = lambda r: float(np.interp(-r, [-p[1] for p in whole], radius))
    parts = []

    def add(part, profile, places, mirrored=False):
        keep = range(len(profile)) if far == 0 else FAR[far][part]
        if keep: parts.append(turned([profile[i] for i in keep], sides, half_width, lambda end, share: places(keep[end], share), mirrored))

    crown = [(-x, r) for x, r in TYRE[2:0:-1]] + TYRE[:3]
    across, drum = lengths(crown, half_width), lengths(DRUM, half_width)
    side = lambda end, share: on_circle(MIDDLE, REACH, radius[end], share)
    # this strip runs from the back to the front, the others from the tread inwards
    add(0, crown, lambda end, share: (share * ROUNDS, (4 + across[end] / across[-1] * (TREAD - 8)) / SHEET))
    add(1, whole, side)
    add(2, [(-x, r) for x, r in TYRE[2:]], side, True)
    add(3, DRUM, lambda end, share: on_circle(BACK, BACK_REACH, 1 - drum[end] / drum[-1], share), True)
    if far == 0: parts.append(bolts(half_width, radius_at))
    corners, faces, count = [], [], 0
    for some, triangles in parts:
        corners.append(some)
        faces.append(triangles + count)
        count += len(some)
    corners, faces = np.vstack(corners), np.vstack(faces)
    # clockwise seen from outside, as the shading says
    a, b, c = (corners[faces[:, k]] for k in range(3))
    inwards = np.einsum('ij,ij->i', np.cross(b[:, :3] - a[:, :3], c[:, :3] - a[:, :3]), a[:, 3:6] + b[:, 3:6] + c[:, 3:6]) < 0
    faces[inwards] = faces[inwards][:, ::-1]
    return corners, faces


def noise(shape, size, seed, wrap=False):
    field = np.random.default_rng(seed).normal(size=shape)
    field = gaussian_filter(field, size, mode='wrap' if wrap else 'reflect')
    return field / field.std()


def paint(half_width, green):
    """The sheet for a rim of this green (0 to 1, as shown). Returns colour, mask (metal, shade, nothing, gloss) and relief (normal map), rows from the bottom."""
    colour, height = np.zeros((SHEET, SHEET, 3)), np.zeros((SHEET, SHEET))
    metal, shade, gloss = (np.zeros((SHEET, SHEET)) for _ in range(3))
    shade[:] = 1
    green, rubber = np.array(green), np.array([.125, .125, .13])
    dust, steel = np.array([.36, .33, .27]), np.array([.40, .40, .40])
    ys, xs = np.mgrid[:SHEET, :SHEET] + .5
    fine, coarse = noise((SHEET, SHEET), 1.2, 1), noise((SHEET, SHEET), 14, 2)

    # The tread: two rows of slanted blocks with a wavy middle rib.
    u, v = xs[:TREAD] / SHEET, ys[:TREAD] / TREAD
    pitch = 14
    side = abs(v - .5) * 2
    slant = np.where(v > .5, 0, .5) + side * .55
    groove = abs(((u * pitch + slant) % 1) - .5) * 2         # 1 in the gap between blocks
    gap = np.clip((groove - .60) / .10, 0, 1) * np.clip((side - .17) / .05, 0, 1)
    rib = np.clip(1 - abs(side - .15 - .035 * np.sign(np.sin(2 * np.pi * u * pitch))) / .035, 0, 1)
    depth = np.maximum(gap, rib)
    height[:TREAD] = -9 * gaussian_filter(depth, 1, mode=('nearest', 'wrap'))
    worn = noise((TREAD, SHEET), 10, 3, wrap=True)
    base = rubber * (1 + .10 * worn[..., None])
    mud = np.clip(.16 + .10 * worn + .45 * depth, 0, .62)[..., None]
    colour[:TREAD] = base * (1 - mud) + dust * .75 * mud
    shade[:TREAD] = 1 - .55 * gaussian_filter(depth, 2, mode=('nearest', 'wrap'))
    gloss[:TREAD] = .16

    # The outer side.
    whole, radius = side_radius(half_width)
    far = np.hypot(xs - MIDDLE[0], ys - MIDDLE[1]) / REACH
    turn = np.arctan2(ys - MIDDLE[1], xs - MIDDLE[0])
    real = np.interp(far, radius[::-1], [p[1] for p in whole][::-1])         # the true radius
    index = np.interp(far, radius[::-1], np.arange(len(whole))[::-1])        # which stretch of the profile
    circle = (far < 1.02) & (ys > TREAD)
    tyre = circle & (index < len(TYRE) - 3)
    rim = circle & ~tyre
    ribs = np.exp(-((real - .90) / .006) ** 2) + np.exp(-((real - .71) / .006) ** 2) + .7 * np.exp(-((real - .735) / .004) ** 2)
    lugs = np.clip((np.cos(turn * pitch * ROUNDS) - .1) * 4, 0, 1) * np.clip((real - .925) / .01, 0, 1)
    height[tyre] = (4 * ribs + 5 * lugs)[tyre]
    dirt = np.clip(.10 + .09 * coarse + .30 * np.clip((real - .86) / .12, 0, 1), 0, .5)[..., None]
    side_paint = rubber * (1 + .05 * coarse[..., None] + .10 * ribs[..., None]) * (1 - dirt) + dust * .8 * dirt
    colour[tyre] = side_paint[tyre]
    gloss[tyre] = .22
    shade[tyre] = (1 - .35 * np.clip((.70 - real) / .05, 0, 1))[tyre]

    sector = ((turn / (2 * np.pi) * HOLES) % 1 - .5) * 2 * np.pi / HOLES * real    # distance from the middle of the nearest hole, along the circle
    hole = np.hypot(sector / .062, (real - .50) / .030)
    opening = np.clip((1.08 - hole) / .16, 0, 1)
    lip = np.exp(-((hole - 1.35) / .22) ** 2)
    bolt_sector = (((turn / (2 * np.pi) * BOLTS) % 1) - .5) * 2 * np.pi / BOLTS * real
    seat = np.hypot(bolt_sector, real - .36)
    height[rim] = (-10 * opening + 3 * lip + 2 * np.clip((.045 - seat) / .008, 0, 1))[rim]
    grime = np.clip(.10 + .09 * coarse + .32 * np.exp(-((real - .56) / .05) ** 2) + .25 * np.exp(-((real - .235) / .02) ** 2), 0, .55)[..., None]
    face = green * (1 + .06 * coarse[..., None] + .03 * fine[..., None]) * (1 - grime) + dust * .55 * grime
    edge = np.maximum.reduce([np.exp(-((real - r) / .006) ** 2) for r in (.645, .215, .195)])
    chips = np.clip((edge * 1.5 + .55 * coarse + .8 * fine - 2.0) * 3, 0, 1)
    face = face * (1 - chips[..., None]) + steel * chips[..., None]
    face = face * (1 - opening[..., None]) + .015 * opening[..., None]
    colour[rim] = face[rim]
    metal[rim] = (.7 * chips)[rim]
    gloss[rim] = (.36 + .15 * chips - .3 * opening)[rim]
    deep = np.exp(-((real - .555) / .045) ** 2) * .5 + np.exp(-((real - .24) / .03) ** 2) * .45 + .3 * np.exp(-((seat - .03) / .012) ** 2)
    shade[rim] = np.clip(1 - deep, .3, 1)[rim]

    # The drum behind the wheel.
    small = np.hypot(xs - BACK[0], ys - BACK[1]) / BACK_REACH
    drum = (small < 1.06) & (xs > 768)
    cast = np.array([.16, .16, .155]) * (1 + .12 * coarse[..., None] + .05 * fine[..., None])
    outer = np.clip((small - .72) / .03, 0, 1)[..., None]
    colour[drum] = (cast * (1 - outer) + green * .8 * outer)[drum]
    gloss[drum] = .25
    shade[drum] = np.clip(1 - .6 * np.exp(-((small - .62) / .10) ** 2), .3, 1)[drum]
    height[drum] = (3 * np.exp(-((small - .3) / .02) ** 2))[drum]

    grown = ~(circle | drum | (ys < TREAD))
    colour[grown], gloss[grown] = rubber, .2
    height += .25 * fine
    down, across = np.gradient(gaussian_filter(height, .7))
    slope = np.dstack([-across * .45, -down * .45, np.ones_like(across)])
    slope /= np.linalg.norm(slope, axis=2, keepdims=True)
    return np.clip(colour, 0, 1), np.dstack([metal, shade, np.zeros_like(metal), gloss]), slope * .5 + .5
