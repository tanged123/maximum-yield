"""Paints an aircraft anew: python skin.py <aircraft> <map|art|relief|gloss|livery>...

The mods' sheets are often 2048 pixels with faint, soft lines. These are 4096: the mod's own panel lines are drawn again sharp and get depth,
and rivets, plates, stencils and wear are added in metres on the aircraft. Where everything lies on the sheet stays the same.
A stealth aircraft or superplane has SMOOTH = True: thin clear seams with a strip of tape, flush hatches, dark sensors and edges, light wear,
and no rivets.
"map" must run first (after any change of shape), then "art"."""
import importlib
import os
import re
import sys

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from skimage.measure import points_in_poly

from b1paint import big, drawn
from lines import draw, strokes
from paint import S, line, mix, noise, rows, stamp, step, text
from raster import ras

WORK = os.environ['LOOKS_WORK']


def sheet(plane, name, mode='RGB'):
    return Image.open(f'{WORK}/{plane.NAME}/src/{name}').convert(mode)


def place(plane):
    """Where on the aircraft each point of the sheet lies, and whether hull paint belongs there."""
    pos, nor = np.zeros((S, S, 3), 'f4'), np.zeros((S, S, 3), 'f4')
    part, shared, hull = np.zeros((S, S), 'i2'), np.zeros((S, S), 'u1'), np.zeros((S, S), bool)
    names = ['']
    parts = plane.parts()
    # paint first: where a fitting shares a spot with the hull, the hull decides
    painted = [(x, mat, t) for x in parts for mat, t in zip(x['mats'], x['tris']) if mat in plane.SKIN]
    for x, mat, t in sorted(painted, key=lambda one: one[1] != plane.SKIN[0]):
        names.append(x['path'])
        world = x['v'] @ x['m'][:3, :3].T + x['m'][:3, 3]
        normal = smooth_unit(x['n'] @ np.linalg.inv(x['m'][:3, :3]))
        before = part == 0
        ras(world[t], normal[t], x['uv'][t] % 1.0000001, len(names) - 1, pos, nor, part, shared, S)
        if mat == plane.SKIN[0]:
            hull |= before & (part != 0)
    if plane.CAPS:          # faces that close a part towards the next one hold a pixel or two of its skin's edge: there the skin around them counts
        nor = np.where(hull[..., None], np.stack([nd.uniform_filter(nor[..., i] * hull, 11) for i in range(3)], 2), nor)
    np.savez(f'{WORK}/{plane.NAME}/map.npz', pos=pos, nor=smooth_unit(nor).astype('f2'), part=part, shared=shared, hull=hull, names=np.array(names))
    print('used', (part != 0).mean().round(3), 'hull', hull.mean().round(3), 'on several places', (shared > 0).mean().round(3))


def smooth_unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def without(plane, a):
    """The livery without the marks that are drawn anew: the paint around them closes over."""
    for x0, y0, x1, y1 in plane.REDRAWN:
        box = np.s_[y0 // 2 - 12:y1 // 2 + 12, x0 // 2 - 12:x1 // 2 + 12]
        part = a[box]
        grey = part.mean(2)
        old = nd.binary_dilation(grey > np.median(grey) + 5, iterations=4)
        old[[0, 1, -2, -1]] = old[:, [0, 1, -2, -1]] = False
        rows, columns = nd.distance_transform_edt(old, return_distances=False, return_indices=True)
        filled = part[rows, columns]
        smooth = np.stack([nd.gaussian_filter(filled[..., i], 3) for i in range(3)], 2)
        a[box] = np.where(old[..., None], smooth, part)
    return a


def colours(plane, livery):
    """A livery apart: its plain colours without lines and dirt, and the marks on it."""
    a = without(plane, np.array(sheet(plane, livery), 'f4'))
    # A part's colour runs on past its edge first, or its pointed corners would take the colour beside it on the sheet.
    used = nd.binary_erosion(np.load(f'{WORK}/{plane.NAME}/map.npz')['part'][::2, ::2] != 0)
    rows, columns = nd.distance_transform_edt(~used, return_distances=False, return_indices=True)
    spread = a[rows, columns]
    flat = np.stack([nd.median_filter(spread[..., i], 15) for i in range(3)], 2)
    ratio = (a + 4) / (flat + 4)
    chroma = (a - a.mean(2, keepdims=True)) - (flat - flat.mean(2, keepdims=True))
    marks = (ratio.mean(2) > 1.22) | (np.abs(chroma).max(2) > 14)
    marks = nd.binary_dilation(nd.binary_opening(marks, iterations=1) | (ratio.mean(2) > 1.5), iterations=1) | plane.written(livery)
    return a, cornered(spread, flat) if plane.CORNERS else flat, marks


def cornered(a, flat):
    """The wide filter that takes the lines out also rounds the corners of a camouflage. Near an edge, each point takes whichever paint around it
    is closest to what the mod shows there."""
    shown = np.stack([nd.median_filter(a[..., i], 3) for i in range(3)], 2)
    best, off = flat.copy(), np.abs(shown - flat).max(2)
    for far in (3, 6, 9):
        for angle in np.arange(0, 2 * np.pi, np.pi / 8):
            other = np.roll(flat, (round(far * np.sin(angle)), round(far * np.cos(angle))), (0, 1))
            away = np.abs(shown - other).max(2)
            closer = away + 4 < off
            best[closer], off[closer] = other[closer], away[closer]
    return np.stack([nd.median_filter(best[..., i], 3) for i in range(3)], 2)


def redrawn(plane, ratio):
    """The mod's lines, clean and about 2 cm wide. What only one half of the aircraft has clearly, the other gets too."""
    m = np.load(f'{WORK}/{plane.NAME}/map.npz')
    solid = drawn(ratio)
    found = strokes(nd.gaussian_filter(np.clip(1 - solid, 0, 1), 1.), *plane.FAINT, nd.distance_transform_edt(m['hull']))
    lines = draw(found, S, 2.2)
    if plane.MIDDLE:
        columns = (2 * plane.MIDDLE - np.arange(S)).clip(0, S - 1).astype(int)
        twin = np.abs(m['pos'][:, columns] * np.array([-1, 1, 1], 'f4') - m['pos']).max(2) < .03
        twin &= (m['part'] != 0) & (m['part'][:, columns] != 0)
        near = nd.maximum_filter(lines, 13)          # not beside a line that is already there
        lines = np.maximum(lines, np.where(twin & (near < .1), lines[:, columns], 0))
        print('halves that match', twin.mean().round(3))
    return lines


def common(plane):
    """How much darker than the paint around it several liveries are at the same place. Lettering and the edges of a camouflage differ
    between them, so only lines and stains are left."""
    dark = 1.
    for name in plane.DRAWINGS:
        tone = np.asarray(sheet(plane, name).convert('L'), 'f4')
        dark = np.minimum(dark, 1 - (tone + 2) / (nd.median_filter(tone, plane.AROUND) + 2))
    return np.where(plane.written(plane.PLAIN), 0, dark).clip(0)


def sharpened(plane, ratio):
    """Lines that are clean but faint: only the darkest middle of each counts, which makes it thin and sharp."""
    m = np.load(f'{WORK}/{plane.NAME}/map.npz')
    dark = (1 - drawn(ratio)).clip(0)
    most = nd.maximum_filter(dark, 5)
    lines = step(.6, .9, dark / np.maximum(most, 1e-4)) * step(*plane.FAINT, most) * (.4 + .5 * step(.05, .16, most))
    lines = nd.grey_closing(lines, 7)          # where two lines cross it is darker, which thins them out beside the crossing
    blots, count = nd.label(lines > .1, np.ones((3, 3)))
    size = np.bincount(blots.ravel(), minlength=count + 1)
    size[0] = 0
    return (lines * (size[blots] > 110) * m['hull']).astype('f4')


def seen(view, at, facing):
    """How far forward and how far out (or up) points lie as seen from above, below or the side, and how much their surface faces that way.
    'around' runs around the hull: metres from its top, at 1 m from its middle. Both sides of the aircraft count as one."""
    out = np.abs(at[:, 0])
    across, toward = {'above': (out, facing[:, 1]), 'below': (out, -facing[:, 1]), 'side': (at[:, 1], np.abs(facing[:, 0])),
                      'around': (np.arctan2(out, at[:, 1]), np.ones(len(at), 'f4'))}[view]
    return np.stack([at[:, 2], across], 1), toward


def laid(plane, ratio):
    """Lines that plane.LAID gives in metres on the aircraft, for a mod whose own are too rough to follow. They run straight on across parts,
    and both sides match. Each group is seen from one view and lies on the parts whose names fit."""
    m = np.load(f'{WORK}/{plane.NAME}/map.npz')
    lines = np.zeros((S, S), 'f4')
    rows_, columns = np.nonzero(m['hull'])
    at, facing = m['pos'][rows_, columns], m['nor'][rows_, columns].astype('f4')
    names = m['names'][np.abs(m['part'][rows_, columns])]
    found = np.zeros(len(at), 'f4')
    for view, parts, strength, strokes_ in plane.LAID:
        flat, toward = seen(view, at, facing)
        fits = np.isin(names, [n for n in m['names'] if re.search(parts, n)]) & (toward > .35)
        here = np.nonzero(fits)[0]
        place = flat[here]
        for points in strokes_:
            for a, b in zip(np.array(points, 'f4'), np.array(points[1:], 'f4')):
                near = np.nonzero(((place > np.minimum(a, b) - .03) & (place < np.maximum(a, b) + .03)).all(1))[0]
                along = b - a
                if not along.any():
                    continue
                t = np.clip((place[near] - a) @ along / (along @ along), 0, 1)
                away = np.linalg.norm(place[near] - a - t[:, None] * along, axis=1)
                np.maximum.at(found, here[near], strength * (1 - step(.005, .013, away)))
    lines[rows_, columns] = found
    return lines


def art(plane):
    """Reads the mod's drawing: panel lines, dirt and marks."""
    m = np.load(f'{WORK}/{plane.NAME}/map.npz')
    a, flat, marks = colours(plane, plane.PLAIN)
    base = np.median(flat[::2, ::2][m['hull'][::4, ::4]], 0)
    # lamps, vents and fittings that the hull's own faces show
    odd = nd.binary_opening(np.abs(nd.median_filter(a.mean(2), 5) - base.mean()) > 26, iterations=2)
    for x0, y0, x1, y1 in plane.FITTINGS:
        odd[y0 // 2:y1 // 2, x0 // 2:x1 // 2] = True
    solid = nd.binary_dilation(odd, iterations=3)
    bare = solid.copy()
    ratio = a.mean(2) / np.maximum(nd.gaussian_filter(np.where(solid | marks, base.mean(), a.mean(2)), 14), 1)
    ratio[solid | marks] = 1
    dirt = nd.gaussian_filter(np.where(solid | marks, base.mean(), a.mean(2)), 1.6) / base.mean()
    if plane.DRAWINGS:
        ratio = 1 - common(plane)
    lines = {'traced': redrawn, 'sharpened': sharpened, 'laid': laid}[plane.LINES](plane, ratio)
    np.savez(f'{WORK}/{plane.NAME}/art.npz', lines=lines.astype('f2'), dirt=np.asarray(Image.fromarray(dirt.astype('f4')).resize((S, S), Image.BICUBIC)).astype('f2'),
             solid=big(bare * 255.).clip(0, 255).astype('u1'), base=base)
    print('lines', (lines > .3).mean().round(4), 'solid', bare.mean().round(3), 'base', base)


class Hull:
    """Every painted point of the sheet, with its place on the aircraft in metres."""

    def __init__(self, plane):
        m, drawing = np.load(f'{WORK}/{plane.NAME}/map.npz'), np.load(f'{WORK}/{plane.NAME}/art.npz')
        far, (r, c) = nd.distance_transform_edt(m['part'] == 0, return_indices=True)
        self.use = far < 9
        self.at = np.nonzero(self.use)
        near = r[self.use], c[self.use]
        self.part = np.abs(m['part'][near])
        self.names = m['names']
        self.plane, self.smooth = plane, plane.SMOOTH
        self.x, self.y, self.z = m['pos'][near].T
        self.nx, self.ny, self.nz = m['nor'][near].astype('f4').T
        self.side = np.where(self.x < 0, -1, 1).astype('f4')
        self.ax = np.abs(self.x)
        solid = drawing['solid'][self.at] / 255.
        self.hull = m['hull'][near] * (1 - solid)
        self.solid = solid
        self.lines, self.dirt = drawing['lines'][self.at].astype('f4') * self.hull, drawing['dirt'][self.at].astype('f4')
        self.base = drawing['base'] / 255
        self.shared = nd.binary_dilation(m['shared'] > 0, iterations=3)[self.at]
        self.old = 0.          # where the mod's own paint stays, from 0 to 1
        self.fittings = np.zeros(len(self.x), 'f4')          # and where it goes back onto paint of ours
        plane.regions(self)
        self.detail()

    def named(self, pattern):
        return np.array([bool(re.search(pattern, n)) for n in self.names])[self.part]

    def image(self, values, fill=0.):
        out = np.full((S, S) + values.shape[1:], fill, 'f4')
        out[self.at] = values
        return out

    def detail(self):
        """Seams, rivets and plates. Lengths are in metres, except along the mod's own lines, where they are in pixels of about 7 mm."""
        seam = np.zeros(len(self.x), 'f4')
        for along, every, start, where in self.stations:
            seam = np.maximum(seam, .55 * line(rows(along - start, every), .016) * where)
        clear = nd.distance_transform_edt(self.image(self.lines) < .3)[self.at]
        self.seam = seam = seam * step(2, 9, clear) * self.hull

        # a row of rivets on both sides of every line
        drawing = self.image(np.maximum(self.lines, seam))
        soft = nd.gaussian_filter(drawing, 1.5)
        gy, gx = np.gradient(soft)
        blur = lambda v: nd.gaussian_filter(v, 6.)
        angle = .5 * np.arctan2(2 * blur(gx * gy), blur(gx * gx) - blur(gy * gy)) + np.pi / 2
        away, (r, c) = nd.distance_transform_edt(drawing < .3, return_indices=True)
        angle, away, r, c = angle[r, c][self.at], away[self.at], self.at[0], self.at[1]
        run = c * np.cos(angle) + r * np.sin(angle)
        self.rivets = np.exp(-((away - 5.5) ** 2 + rows(run, 13.) ** 2) / 1.1).astype('f4') * self.hull * ~self.move

        # plates between the lines, each a little lighter or darker
        closed = nd.binary_dilation(drawing > .22, iterations=1) | (self.image(self.hull) < .5)
        plate, count = nd.label(~closed)
        size = np.bincount(plate.ravel(), minlength=count + 1)
        size[0] = 0
        _, (r, c) = nd.distance_transform_edt(plate == 0, return_indices=True)
        plate = plate[r, c][self.at]
        tone = np.random.default_rng(5).normal(size=count + 1).clip(-1.6, 1.6).astype('f4')
        # both halves of the aircraft match
        weight = np.maximum(np.bincount(plate, minlength=count + 1), 1)
        middle = np.stack([np.bincount(plate, v, count + 1) / weight for v in (self.x, self.y, self.z)], 1)
        away, twin = cKDTree(middle).query(middle * [-1, 1, 1])
        tone = np.where(away < .12, tone[np.maximum(twin, np.arange(count + 1))], tone)
        self.tone = tone[plate] * np.where(size[plate] > 400000, .3, 1.)
        self.shade = (nd.gaussian_filter(self.image(np.maximum(self.lines, .7 * self.seam)), 5.) * 2.6)[self.at] * self.hull          # the game's own paint darkens beside a line too
        self.wear = noise(self.x / .35, self.y / .35, self.z / 3.5, 11)          # drawn out along the flow
        self.grain = noise(self.x / .17, self.y / .17, self.z / .24, 12)
        self.tape = self.sensor = self.edge = self.streak = np.zeros_like(self.seam)
        if self.smooth:
            self.quiet()

    def quiet(self):
        """What a stealth aircraft has instead of rivets and dirt: tape over the seams, sensors behind dark windows, and edges that swallow radar."""
        self.rivets = np.zeros_like(self.seam)
        self.tone, self.wear, self.grain = .75 * self.tone, .6 * self.wear, .5 * self.grain
        drawn_ = self.image(self.lines) > .2
        away = nd.distance_transform_edt(~drawn_)[self.at] * self.plane.PIXEL
        self.tape = (1 - step(.026, .034, away)) * (1 - step(.1, .4, self.lines)) * self.hull
        streaks = noise(self.x / .045, self.y / .045, self.z / .9, 14)          # thin and drawn out along the flow, close to the seams
        self.streak = step(.05, .5, streaks) * (1 - step(.05, .45, away)) * self.hull
        self.shade = np.zeros_like(self.seam)

        at, facing = np.stack([self.x, self.y, self.z], 1), np.stack([self.nx, self.ny, self.nz], 1)
        self.sensor = np.zeros_like(self.seam)
        for view, parts, shapes in self.plane.SENSORS:
            flat, toward = seen(view, at, facing)
            here = np.nonzero(self.named(parts) & (toward > .35) & (self.hull > .5))[0]
            for shape in shapes:
                self.sensor[here[points_in_poly(flat[here], shape)]] = 1

        self.edge = np.zeros_like(self.seam)
        for view, parts, wide in self.plane.EDGES:
            flat, toward = seen(view, at, facing)
            cell = .02
            low = flat.min(0) - 1.
            spot = ((flat - low) / cell).astype(int)
            outline = np.zeros(spot.max(0) + 50, bool)
            outline[tuple(spot.T)] = True
            if view != 'side':          # the two halves of the aircraft meet in the middle, which is no edge
                outline[:, :int(-low[1] / cell) + 3] |= outline[:, int(-low[1] / cell) + 3][:, None]
            outline = nd.binary_closing(outline, iterations=3)
            rim = nd.distance_transform_edt(outline) * cell
            depth = nd.map_coordinates(rim, ((flat - low) / cell).T, order=1)
            self.edge = np.maximum(self.edge, (1 - step(wide - .01, wide + .01, depth)) * self.named(parts) * self.hull)


def save(plane, name, image):
    os.makedirs(f'{WORK}/{plane.NAME}/new', exist_ok=True)
    Image.fromarray((image * 255).round().clip(0, 255).astype('u1')).save(f'{WORK}/{plane.NAME}/new/{name}.png', compress_level=1)
    print(name, flush=True)


def crisp(image, blur):
    """Draws the soft edges of a camouflage sharp, also between tones that hardly differ. blur is how wide they are, in pixels."""
    if not blur:
        return image
    out = []
    for i in range(3):
        soft = nd.gaussian_filter(image[..., i], blur / 5)
        low, high = (nd.uniform_filter(f(soft, 2 * blur + 1), blur) for f in (nd.minimum_filter, nd.maximum_filter))
        wide = np.maximum(high - low, 1e-3)
        out.append(soft + (low + wide * step(.36, .64, (soft - low) / wide) - soft) * step(4, 9, wide))
    return np.stack(out, 2)


def even(flat):
    """Plain paint without its stains: what hardly differs from the paint in a wide circle around it takes that paint's tone. Stripes stay."""
    around = np.stack([np.asarray(Image.fromarray(flat[::4, ::4, i].clip(0, 255).astype('u1')).filter(ImageFilter.MedianFilter(25)).resize(flat.shape[1::-1], Image.BICUBIC), 'f4')
                       for i in range(3)], 2)
    apart = nd.gaussian_filter(np.abs(flat - around).max(2), 1)
    return around + (flat - around) * step(12, 22, apart)[..., None]


def relief(plane, h):
    height = -(.006 if h.smooth else .0075) * h.lines - .003 * h.shade - .0045 * h.seam + .0013 * h.rivets + .0012 * h.tone * h.hull + .0008 * h.wear * h.hull
    height = nd.gaussian_filter(h.image(height), .7)
    down, right = np.gradient(height, plane.PIXEL)
    inside = nd.binary_erosion(h.use, iterations=2)
    old, even = np.asarray(sheet(plane, plane.RELIEF)), 127.5
    keep = .25          # the mod's own relief has the same lines, but soft
    if h.smooth:          # its lines and rivets go altogether, the wide bevels along the edges of the hull stay
        even = big(np.stack([nd.median_filter(old[..., i], 13) for i in range(3)], 2), False)
        keep = 0
    old = big(old, False)
    old = (even + (old - even) * (1 - (1 - keep) * h.image(h.hull))[..., None]) / 127.5 - 1
    x, y = old[..., 0] - right * inside, old[..., 1] + down * inside
    z = 1 / np.sqrt(1 + x * x + y * y)
    save(plane, 'relief', np.stack([x * z, y * z, z], 2) * .5 + .5)


def gloss(plane, h):
    """Metal in the first three channels, smoothness in the last, as the game's aircraft shader reads it."""
    old = big(np.asarray(sheet(plane, plane.GLOSS, 'RGBA')), False) / 255
    metal, shine = old[..., 0][h.at], old[..., 3][h.at]
    ours = np.clip(.36 + .045 * h.tone + .07 * h.wear + .05 * h.grain - .14 * h.lines - .08 * h.seam + .05 * h.rivets - .08 * h.edge - .05 * h.streak + .2 * h.sensor, .14, .55)
    shine = shine + (ours - shine) * h.hull
    metal = metal * (1 - .5 * h.hull)
    whole = old.copy()
    whole[..., :3] = h.image(np.repeat(metal[:, None], 3, 1)) + (~h.use)[..., None] * old[..., :3]
    whole[..., 3] = h.image(shine) + ~h.use * old[..., 3]
    save(plane, 'gloss', whole)


def shade(plane, h):
    """The mod's shading without its lines and rivets, and a little of it in our seams."""
    old = np.asarray(sheet(plane, plane.SHADE).convert('L'))
    even = nd.minimum_filter(nd.maximum_filter(old, 17), 17)
    soft = nd.gaussian_filter(even.astype('f4'), 4)
    ours = big(np.repeat(soft[..., None], 3, 2), False)[..., 0] / 255
    whole = big(np.repeat(old[..., None], 3, 2), False)[..., 0] / 255
    whole[h.at] += (ours[h.at] * (1 - .3 * h.lines) - whole[h.at]) * h.hull
    save(plane, 'shade', np.repeat(whole[..., None], 3, 2))


def livery(plane, h, name):
    file, look = plane.LIVERIES[name]
    if look.get('ready'):          # our own paint, 4096 pixels wide and without lines
        whole = np.asarray(sheet(plane, file), 'f4') / 255
        paint, kept = whole[h.at], 0.
        whole[h.at] = mix(paint, (big(np.array(sheet(plane, plane.PLAIN), 'f4')).clip(0, 255) / 255)[h.at], h.fittings)
    else:
        a, flat, marks = colours(plane, file)
        whole = big(a, least=16).clip(0, 255) / 255
        if look.get('plain'):
            paint = (big(even(flat)).clip(0, 255) / 255)[h.at]
        else:
            paint = (crisp(big(flat).clip(0, 255), plane.BLUR) / 255)[h.at]
        kept = big(marks * 255.).clip(0, 255)[h.at] / 255
    grime = np.array(look['grime'], 'f4')
    colour = plane.marks(h, paint, look, stamp, text)
    worn = 1 + (h.dirt - 1) * plane.DIRT * (.5 if h.smooth else 1)
    colour = colour * (worn * (1 + look['plates'] * h.tone + .05 * h.wear + .025 * h.grain + .07 * h.tape))[:, None]
    colour = mix(colour, grime, .2 * h.edge + .12 * look['dirt'] * h.streak)
    colour = mix(colour, grime, np.clip((.74 if h.smooth else .66) * h.lines + .26 * h.shade + .42 * h.seam + .24 * h.rivets, 0, .88))
    runs = step(.1, .5, noise(h.x * 3.6, h.y * 3.6, h.z / 2.4, 13))
    colour = mix(colour, grime, (.06 if h.smooth else .16) * look['dirt'] * runs)
    colour = mix(colour, np.array([.035, .038, .043], 'f4'), .92 * h.sensor)
    keep = np.clip(np.maximum(np.maximum(1 - h.hull, kept), h.old), 0, 1)[:, None]
    whole[h.at] = np.clip(colour, 0, 1) * (1 - keep) + whole[h.at] * keep
    save(plane, name, whole)


def main(name, todo):
    plane = importlib.import_module(name)
    if 'map' in todo:
        place(plane)
    if 'art' in todo:
        art(plane)
    todo = [t for t in todo if t not in ('map', 'art')]
    if todo:
        h = Hull(plane)
        for what in todo:
            {'relief': relief, 'gloss': gloss, 'shade': shade}.get(what, lambda p, q: livery(p, q, what))(plane, h)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
