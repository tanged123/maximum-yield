"""Paints the aircraft: python3 paint.py <work> writes hull.png, hull_gloss.png, parts.png and gloss.png there.

The design is drawn once, looking down on the whole aircraft (plan.png). The Huntsman's hull has its own picture, in which every
piece of skin has its own place, so the design is carried over triangle by triangle. How light or dark the author's picture is at
that place shades the new colour, which keeps every seam and hatch where the relief has it. Our own parts take the design as it is."""
import os
import sys

import numba
import numpy as np
from PIL import Image
from scipy import ndimage

from joint import off_tail, outside_cut, smooth, tail_of_hull

SIDE = 4096          # of the hull's picture, like the author's
SPAN = 24.           # metres that plan.png shows, with the aircraft's origin in the middle
PARTS = 2048
BACK = .3            # metres: along the middle, the back lies above this height and the belly below it
PARTS_DARKER = .9    # our own parts have no seams to darken them
PAINTED = 28         # of 255: how metallic the author's painted skin is
# Around the exhausts the author's skin is bare metal in patches of several tones, and our humps end in the middle of it.
HOODS = 3.5, -3.4    # our paint has one tone from the middle to this x, behind this z

# Places in the free corner of the parts' picture, in metres: plain patches for small things, and what the swing wing's plates wear
# (wings.py). That is the hull's own skin where they lie, seen from above and from below, moved to this corner.
PATCHES = {'dark': (6.5, 2.6), 'glass': (7.5, 2.6), 'bay': (8.5, 2.6), 'tip': (9.5, 2.6), 'edge': (10.5, 2.6)}
PATCH_COLOURS = {'dark': (.004, .004, .005), 'glass': (.05, .008, .008), 'bay': (.05, .052, .055), 'tip': (.17, .16, .15), 'edge': (.0159, .0168, .0203)}
PATCH_GLOSS = {'dark': (0, .2), 'glass': (.6, .92), 'bay': (.2, .3), 'tip': (.1, .4), 'edge': (0, .5)}
PLATE = 3.3, 6.0, -7.3, .7                               # x and z of the skin that the plates wear
PLATE_TOP, PLATE_BOTTOM = (2.95, 10.9), (5.80, 10.9)


# The author painted "FR-80" on the skin: left, top, right, bottom in the hull's picture.
LETTERS = ((178, 3122, 254, 3320), (3378, 3030, 3452, 3222))


def linear(picture):
    return (np.asarray(picture.convert('RGB'), np.float32) / 255) ** 2.2


def to_picture(colour):
    return Image.fromarray((np.clip(colour, 0, 1) ** (1 / 2.2) * 255 + .5).astype(np.uint8))


@numba.njit(cache=True)
def carry(places, uv, triangles, side, x, z, hits):
    """For every pixel of the hull's picture, which x and z of the aircraft it shows."""
    for a, b, c in triangles:
        ax, ay, bx, by, cx, cy = uv[a, 0] * side, uv[a, 1] * side, uv[b, 0] * side, uv[b, 1] * side, uv[c, 0] * side, uv[c, 1] * side
        area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(area) < 1e-6:
            continue
        for j in range(max(0, int(min(ay, by, cy)) - 1), min(side, int(max(ay, by, cy)) + 2)):
            for i in range(max(0, int(min(ax, bx, cx)) - 1), min(side, int(max(ax, bx, cx)) + 2)):
                px, py = i + .5, j + .5
                v = ((px - ax) * (cy - ay) - (cx - ax) * (py - ay)) / area
                w = ((bx - ax) * (py - ay) - (px - ax) * (by - ay)) / area
                if v < -.001 or w < -.001 or v + w > 1.001:
                    continue
                u = 1 - v - w
                x[j, i] = u * places[a, 0] + v * places[b, 0] + w * places[c, 0]
                z[j, i] = u * places[a, 2] + v * places[b, 2] + w * places[c, 2]
                hits[j, i] += 1


def sample(plan, x, z):
    """plan.png has the nose up; row 0 of what comes out is the bottom one."""
    n = plan.shape[0]
    at = [(1 - (z / SPAN + .5)) * n - .5, (x / SPAN + .5) * n - .5]
    return np.stack([ndimage.map_coordinates(plan[..., i], at, order=1, mode='nearest') for i in range(3)], -1)


def one_tone(light, x, z, height, hits):
    """The author's lightness without the patches of different tone around the exhausts. Seams and other fine lines stay."""
    lines = light / np.maximum(ndimage.grey_closing(light, 11), 1e-3)
    usual = np.interp(PARTS_DARKER, [.45, 1.4], [0, .16])
    here = np.minimum.reduce([(HOODS[0] - abs(x)) / .2, HOODS[1] - z, (height - .1) / .1])
    here = np.where(hits > 0, smooth(np.clip(here, 0, 1)), 0)
    return light + (usual * lines - light) * here


def hull_gloss(work):
    """How metallic (red) and smooth (alpha) the hull is: the author's, but painted all over. Paint on bare metal looks grey."""
    gloss = np.array(Image.open(f'{work}/ms.png').convert('RGBA'))
    gloss[..., :3] = np.minimum(gloss[..., :3], PAINTED)
    # It has only broad surfaces and seams, so half the size will do.
    return Image.fromarray(gloss, 'RGBA').resize((SIDE // 2, SIDE // 2), Image.BOX)


def hull(work, plan, below=None, painted=True):
    """The hull's picture. The belly takes the design from `below`, if there is one. Not `painted` is the Huntsman, with its bare metal."""
    data = np.load(f'{work}/hull.npz')
    x, z = np.zeros((SIDE, SIDE), np.float32), np.zeros((SIDE, SIDE), np.float32)
    hits = np.zeros((SIDE, SIDE), np.int32)
    carry(data['places'], data['uv'], data['triangles'][data['usual']], SIDE, x, z, hits)
    print(f'{(hits > 0).mean():.0%} of the picture used')
    author = linear(Image.open(f'{work}/skin.png'))[::-1]
    light = author @ np.array([.2126, .7152, .0722], np.float32)
    for left, top, right, bottom in LETTERS:
        here = light[SIDE - bottom:SIDE - top, left:right]
        here[here > np.median(here) * 1.12] = np.median(here)
    height, ignored = np.zeros((SIDE, SIDE), np.float32), np.zeros((SIDE, SIDE), np.float32)
    carry(np.repeat(data['places'][:, 1:2], 3, 1), data['uv'], data['triangles'][data['usual']], SIDE, height, ignored, np.zeros_like(hits))
    if painted:
        light = one_tone(light, x, z, height, hits)
    shade = np.interp(light, [0, .16], [.45, 1.4])
    colour = sample(plan, x, z)
    if below is not None:
        colour = np.where((height < BACK)[..., None], sample(below, x, z), colour)
    colour *= shade[..., None]
    # A little beyond each piece, so that no seam shows where the graphics card mixes neighbouring pixels.
    _, nearest = ndimage.distance_transform_edt(hits == 0, return_indices=True)
    return to_picture(colour[nearest[0], nearest[1]][::-1])


@numba.njit(cache=True)
def seen(places, uv, triangles, picture, up, x, z, colour, height):
    """The hull with its picture, looked at from above (up = 1) or from below (-1), at these places along x and z."""
    side = picture.shape[0]
    dx, dz = x[1] - x[0], z[1] - z[0]
    for t in triangles:
        ax, az, bx, bz, cx, cz = places[t[0], 0], places[t[0], 2], places[t[1], 0], places[t[1], 2], places[t[2], 0], places[t[2], 2]
        area = (bx - ax) * (cz - az) - (cx - ax) * (bz - az)
        if abs(area) < 1e-10:
            continue
        for i in range(max(0, int(np.ceil((min(ax, bx, cx) - x[0]) / dx))), min(len(x) - 1, int((max(ax, bx, cx) - x[0]) / dx)) + 1):
            for j in range(max(0, int(np.ceil((min(az, bz, cz) - z[0]) / dz))), min(len(z) - 1, int((max(az, bz, cz) - z[0]) / dz)) + 1):
                v = ((x[i] - ax) * (cz - az) - (cx - ax) * (z[j] - az)) / area
                w = ((bx - ax) * (z[j] - az) - (x[i] - ax) * (bz - az)) / area
                u = 1 - v - w
                if u < 0 or v < 0 or w < 0:
                    continue
                y = up * (u * places[t[0], 1] + v * places[t[1], 1] + w * places[t[2], 1])
                if y > height[i, j]:
                    height[i, j] = y
                    s = u * uv[t[0], 0] + v * uv[t[1], 0] + w * uv[t[2], 0]
                    r = u * uv[t[0], 1] + v * uv[t[1], 1] + w * uv[t[2], 1]
                    colour[i, j] = picture[min(side - 1, max(0, int((1 - r) * side))), min(side - 1, max(0, int(s * side)))]


def plates(work, painted):
    """What the plates above and below wear: the painted hull there, without the slots and stencils of the flap beyond the cut."""
    data = np.load(f'{work}/hull.npz')
    wanted = [i for i, name in enumerate(data['names']) if any(part in name for part in ('Wing_', 'Slat_', 'Elevon_Inner', 'Elevon_Outer_')) and '_R' in name]
    t = data['triangles'][data['usual'] & np.isin(data['part'], wanted)]
    x, z = np.arange(PLATE[0], PLATE[1], SPAN / PARTS / 2), np.arange(PLATE[2], PLATE[3], SPAN / PARTS)
    grid = np.meshgrid(x, z, indexing='ij')
    both = []
    for up in (1, -1):
        colour, height = np.zeros((len(x), len(z), 3), np.float32), np.full((len(x), len(z)), -9.)
        seen(data['places'], data['uv'], t, painted, up, x, z, colour, height)
        nearest = ndimage.distance_transform_edt(height < -8, return_distances=False, return_indices=True)
        colour = colour[nearest[0], nearest[1]]
        usual = np.median(colour[(grid[0] > 4.3) & (grid[0] < 5) & (grid[1] < -5.7) & (grid[1] > -6.3)], 0)
        beyond = smooth(outside_cut(*grid) / .22) * np.clip((-5.12 - grid[1]) / .15, 0, 1)
        ahead_of_tail = -((grid[0] - 4) * off_tail[0] + (grid[1] - tail_of_hull(4)) * off_tail[1])
        clear = np.maximum(beyond, smooth((.42 - ahead_of_tail) / .10))
        both.append(colour + (usual - colour) * clear[..., None])
    return both


def parts(plan, plate_colours):
    """Half the aircraft: x from the middle to 12 m, z from the tail up."""
    x, z = np.meshgrid((np.arange(PARTS) + .5) / PARTS * SPAN / 2, (np.arange(PARTS) + .5) / PARTS * SPAN - SPAN / 2)
    colour = sample(plan, x, z) * PARTS_DARKER
    gloss = np.zeros((PARTS, PARTS, 4), np.float32)
    gloss[..., 3] = .5
    for skin, shift in zip(plate_colours, (PLATE_TOP, PLATE_BOTTOM)):
        px, pz = x - shift[0], z - shift[1]
        here = (px > PLATE[0]) & (px < PLATE[1]) & (pz > PLATE[2]) & (pz < PLATE[3])
        at = [(px[here] - PLATE[0]) / (SPAN / PARTS / 2), (pz[here] - PLATE[2]) / (SPAN / PARTS)]
        colour[here] = np.stack([ndimage.map_coordinates(skin[..., i], at, order=1, mode='nearest') for i in range(3)], -1)
    for name, (px, pz) in PATCHES.items():
        here = (abs(x - px) < .4) & (abs(z - pz) < .4)
        colour[here] = PATCH_COLOURS[name]
        gloss[here] = (PATCH_GLOSS[name][0], 0, 0, PATCH_GLOSS[name][1])
    return to_picture(colour[::-1]), Image.fromarray((gloss[::-1] * 255).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    folder = sys.argv[1]
    design = linear(Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'plan.png')))
    painted = hull(folder, design)
    painted.save(f'{folder}/hull.png', compress_level=1)
    hull_gloss(folder).save(f'{folder}/hull_gloss.png', compress_level=1)
    colours, shine = parts(design, plates(folder, linear(painted)))
    colours.save(f'{folder}/parts.png', compress_level=1)
    shine.save(f'{folder}/gloss.png', compress_level=1)
