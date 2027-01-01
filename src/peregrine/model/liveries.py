"""Draws the FR-88's other liveries: python3 liveries.py <work> <emblem.png> <badges> [names] writes <work>/liveries/<name>/hull.png and
parts.png. Without names it draws all.

Each livery is a design seen from above, like plan.png, which also says where the edges, the wingtips and the exhausts are.
Both wings wear the same picture, so every design is symmetrical. The belly goes without the emblem, but the wings wear their badge
above and below.

BDF Grey and PALA Navy Splinter wear the grey badge of their side on both wings. The badges are the game's own, which are not in this
repository: <badges> is a folder with BDF_roundel_gray.png and PALA_roundel_gray.png.

Archer also has a paint for the Huntsmen that fly with the FR-88: liveries/Archer/huntsman.png, for the author's own aircraft."""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import cKDTree

import paint

SIDE = 4800
HERE = os.path.dirname(os.path.abspath(__file__))
EMBLEM = -3.4        # z of the emblem on the back
BADGE = 6.9, -5.25, 1.4       # x and z of the side's badge on the wings, and its width: clear of the plates that the wings slide under
# What the colours of plan.png stand for.
REGIONS = {'edge': (36, 38, 42), 'skin': (161, 164, 172), 'tip': (170, 34, 36), 'exhaust': (91, 90, 87)}

# The middle of the outer wing, x and z: the FR-88's and the Huntsman's.
WING_ROOT, WING_TIP = np.array([7.75, -5.75]), np.array([10.9, -8.3])
HUNTSMAN_ROOT, HUNTSMAN_TIP = np.array([6.9, -5.15]), np.array([9.4, -7.2])


def rgb(text):
    return (np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255) ** 2.2


def places():
    """x (from the middle, both sides alike) and z of every pixel of a design."""
    along = ((np.arange(SIDE) + .5) / SIDE - .5) * paint.SPAN
    return np.meshgrid(np.abs(along).astype(np.float32), -along.astype(np.float32))


def regions():
    plan = np.asarray(Image.open(f'{HERE}/plan.png').convert('RGB'), np.float32)
    nearest = np.argmin([((plan - np.array(colour)) ** 2).sum(-1) for colour in REGIONS.values()], 0)
    # Mixed pixels between skin and edge look like the exhaust, which lies in one place only.
    x, z = np.meshgrid(np.abs(np.linspace(-12, 12, len(plan))), np.linspace(12, -12, len(plan)))
    nearest[(nearest == 3) & ((z > -7) | (x > 4))] = 0
    masks = {}
    for i, name in enumerate(REGIONS):
        mask = Image.fromarray(((nearest == i) * 255).astype(np.uint8)).resize((SIDE, SIDE), Image.BICUBIC)
        masks[name] = np.asarray(mask, np.float32) / 255
    x, z = places()
    masks['spine'] = masks['tip'] * (x < 1)
    masks['tip'] = masks['tip'] - masks['spine']
    # Around the spine's line lies nothing but skin.
    here = (x < .3) & (z < -.5) & (z > -8.45)
    masks['edge'][here] = 0
    masks['exhaust'][here] = 0
    masks['skin'][here] = 1
    return masks


def soft(distance):
    """1 where the distance in metres is above 0, with an edge one pixel wide."""
    return np.clip(distance * SIDE / paint.SPAN + .5, 0, 1)


def put(design, colour, weight):
    design += (colour - design) * weight[..., None]


def ground(masks, skin, edge, exhaust='5B5A57'):
    design = np.empty((SIDE, SIDE, 3), np.float32)
    design[:] = rgb(edge)
    put(design, rgb(skin), np.maximum(masks['skin'], np.maximum(masks['tip'], masks['spine'])))
    put(design, rgb(exhaust), masks['exhaust'])
    return design


def wing_axis(x, z, root=WING_ROOT, tip=WING_TIP):
    """Metres along the outer wing towards its tip, and across it."""
    axis = (tip - root) / np.linalg.norm(tip - root)
    return (x - root[0]) * axis[0] + (z - root[1]) * axis[1], (x - root[0]) * -axis[1] + (z - root[1]) * axis[0]


def shards(x, z, colours, seed, size):
    """Straight-edged fields, longer along the wing's leading edge than across it."""
    random = np.random.default_rng(seed)
    points = random.uniform((-1, -10), (13, 8), (int(14 * 18 / size ** 2), 2))
    turn = np.array([[.72, -.69], [.69 * 2.1, .72 * 2.1]])
    field = cKDTree(points @ turn.T).query(np.stack([x, z], -1).reshape(-1, 2) @ turn.T, workers=-1)[1].reshape(x.shape)
    return np.array([rgb(c) for c in colours])[random.integers(0, len(colours), len(points))[field]]


def treeline(x, z, at, seed):
    """Metres behind a row of fir tops that point ahead."""
    random = np.random.default_rng(seed)
    tops = np.cumsum(random.uniform(.55, 1.05, 24)) - .4
    height = random.uniform(.7, 1.5, 24)
    line = np.full_like(x, -99.)
    for top, tall in zip(tops, height):
        line = np.maximum(line, tall - np.abs(x - top) * 2.1)
    return at(x) + np.maximum(line, 0) - z


def archer(masks, x, z, wing=(WING_ROOT, WING_TIP), arrowhead='B5532F'):
    """Night and forest, a row of firs across the back, and an arrowhead on each wing, in rust red on the leader only."""
    design = ground(masks, '1B2422', '0E1312')
    skin = 1 - masks['edge'] - masks['exhaust']
    put(design, rgb('24312C'), skin * soft(treeline(x, z, lambda x: -.2 - .55 * x, 3)))
    put(design, rgb('31423A'), skin * soft(treeline(x, z, lambda x: -2.6 - .52 * x, 8)))
    along, across = wing_axis(x, z, *wing)
    put(design, rgb('E6DFCA'), skin * soft(.05 - np.abs(along - .2 - np.abs(across) * -.45)) * (x > 5))
    head = soft(along - .85 + np.abs(across) * .45)
    put(design, rgb(arrowhead), skin * head * (x > 5))
    return design


def huntsman_regions(work):
    """The Huntsman's outline from above, with a dark strip along its edges like the FR-88's."""
    data, small = np.load(f'{work}/hull.npz'), 2400
    corners = data['places'][data['triangles'][data['usual']]][..., [0, 2]]
    picture = Image.new('L', (small, small))
    pen = ImageDraw.Draw(picture)
    for triangle in (corners * [1, -1] / paint.SPAN + .5) * small:
        pen.polygon([tuple(p) for p in triangle], fill=1)
    outline = ndimage.binary_closing(np.asarray(picture) > 0, iterations=4)
    inside = ndimage.distance_transform_edt(outline) * paint.SPAN / small
    inside = np.asarray(Image.fromarray(inside.astype(np.float32)).resize((SIDE, SIDE), Image.BILINEAR))
    skin = soft(inside - .17)
    return {'skin': skin, 'edge': 1 - skin, 'tip': 0 * skin, 'spine': 0 * skin, 'exhaust': 0 * skin}


def emblem(design, picture, z, width, x=0, strength=1):
    """A badge with its middle at x and z, in metres."""
    badge = Image.open(picture).convert('RGBA')
    badge = badge.crop(badge.getbbox())
    wide = int(width / paint.SPAN * SIDE)
    tall = wide * badge.height // badge.width
    small = np.asarray(badge.resize((wide, tall), Image.LANCZOS), np.float32) / 255
    top, left = int((.5 - z / paint.SPAN) * SIDE) - tall // 2, int((.5 + x / paint.SPAN) * SIDE) - wide // 2
    here = design[top:top + tall, left:left + wide]
    here += (small[..., :3] ** 2.2 - here) * small[..., 3:] * strength


def black_arrow(masks, x, z):
    """Two near blacks and one thin red line."""
    design = ground(masks, '26282C', '121316', '4A4744')
    skin = 1 - masks['edge'] - masks['exhaust']
    put(design, rgb('33363B'), skin * soft(z + 1.6 + .55 * x) * (x < 12))
    along, _ = wing_axis(x, z)
    put(design, rgb('C22A26'), masks['spine'] * soft(.05 - x))
    put(design, rgb('C22A26'), skin * soft(.045 - np.abs(along + .35)))
    put(design, rgb('17181B'), skin * soft(along + .1) * (x > 5))
    return design


def winter_splinter(masks, x, z):
    design = ground(masks, 'A9B1B8', '2A2F36')
    skin = 1 - masks['edge'] - masks['exhaust']
    fields = shards(x, z, ('5E6D7C', 'C3C9CD', 'A3ADB6', '7F8D9A', 'A3ADB6'), 36, 1.9)
    design += (fields - design) * skin[..., None]
    return design


def midnight_gold(masks, x, z):
    design = ground(masks, '1F3154', '10151F')
    skin = 1 - masks['edge'] - masks['exhaust']
    put(design, rgb('16233F'), skin * soft(-(z + 2.2 + .69 * x)))
    along, _ = wing_axis(x, z)
    gold = rgb('C9962F')
    put(design, gold, skin * soft(along + .1) * (x > 5))
    put(design, gold, skin * soft(.05 - np.abs(along + .36)))
    put(design, gold, skin * soft(.06 - np.abs(z + 2.2 + .69 * x)) * (x < 5.6))
    return design


def boscali(masks, x, z):
    """Two greys: the nose and the leading edges lighter than the back."""
    design = ground(masks, '7A858C', '33393E')
    skin = 1 - masks['edge'] - masks['exhaust']
    put(design, rgb('626D75'), skin * soft(-(z - .6 + .55 * x)))
    return design


def primeva(masks, x, z):
    """Three blue greys with straight edges."""
    design = ground(masks, '5D7180', '252C33')
    skin = 1 - masks['edge'] - masks['exhaust']
    fields = shards(x, z, ('43535F', '788C99', '5D7180', '43535F', '5D7180'), 71, 2.4)
    design += (fields - design) * skin[..., None]
    return design


if __name__ == '__main__':
    work, badge, badges = sys.argv[1:4]
    wanted = {'Archer': archer, 'Black Arrow': black_arrow, 'Winter Splinter': winter_splinter, 'Midnight Gold': midnight_gold,
              'BDF Grey': boscali, 'PALA Navy Splinter': primeva}
    sides = {'BDF Grey': 'BDF_roundel_gray.png', 'PALA Navy Splinter': 'PALA_roundel_gray.png'}
    only = sys.argv[4:] or list(wanted)
    masks, (x, z) = regions(), places()
    for name in only:
        draw = wanted[name]
        folder = f'{work}/liveries/{name}'
        os.makedirs(folder, exist_ok=True)
        design = draw(masks, x, z)
        below = design
        if name == 'Archer':
            design = design.copy()
            emblem(design, badge, EMBLEM, 1.6)
        if name in sides:
            design = design.copy()
            for side in (-1, 1):
                emblem(design, os.path.join(badges, sides[name]), BADGE[1], BADGE[2], side * BADGE[0], .9)
        paint.to_picture(design).resize((1200, 1200)).save(f'{folder}/plan.jpg')
        # The wings are lower than the middle of the back, so only one of the two designs can have something on them.
        painted = paint.hull(work, design, None if name in sides else below)
        painted.save(f'{folder}/hull.png', compress_level=1)
        paint.parts(design if name in sides else below, paint.plates(work, paint.linear(painted)))[0].save(f'{folder}/parts.png', compress_level=1)

    if 'Archer' not in only:
        sys.exit()
    design = archer(huntsman_regions(work), x, z, (HUNTSMAN_ROOT, HUNTSMAN_TIP), '4C6357')
    below = design.copy()
    emblem(design, badge, EMBLEM, 1.6)
    paint.to_picture(design).resize((1200, 1200)).save(f'{work}/liveries/Archer/huntsman.jpg')
    paint.hull(work, design, below, painted=False).save(f'{work}/liveries/Archer/huntsman.png', compress_level=1)
