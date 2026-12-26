"""Paints the skin in metres on the aircraft: first python3 paint.py skin, then python3 paint.py maps|widow|ghost|raptor|heritage
The mod's own sheet stays for the bays, landing gear and cockpit; its outer skin only lends its wear and relief."""
import pickle
import re
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
from archive import WORK
from brush import *

S = 4096
METRE = 167.           # points of the sheet per metre of skin
AHEAD, BACK = .84, .79  # how much the wing's front and back edges run aft and forward per metre of span


def sheet(number, mode='RGB'):
    return np.asarray(Image.open(f'{WORK}/picture{number}.png').convert(mode).resize((S, S), Image.LANCZOS), 'f4')


class Skin:
    def __init__(self):
        m = np.load(f'{WORK}/place.npz')
        part, names = np.abs(m['part']), [str(n) for n in m['names']]
        self.base = sheet(0)
        soft = np.dstack([ndimage.uniform_filter(self.base[..., k], 31) for k in range(3)])
        light, blue = soft.mean(2), soft[..., 2] - soft[..., 0]
        grey = (light > 80) & (light < 155) & (blue > -2) & (blue < 24) & (part > 0)
        # A whole island of the sheet is skin when most of it is.
        outer = np.array([bool(re.search(r'^[^/]+/$|/(upper|lower|edge|hinge|bay_.|gun|gear:LandingGear_0[147])$', n)) for n in names])[part]
        islands, count = ndimage.label(outer & (part > 0))
        size = np.bincount(islands.ravel(), minlength=count + 1)
        share = np.bincount(islands.ravel(), grey.ravel(), count + 1) / np.maximum(size, 1)
        whole = (share > .8)[islands] & (islands > 0)
        some = (share > .15)[islands] & (islands > 0) & grey & (size > 4000)[islands] & ~whole
        paint = whole | ndimage.binary_opening(some, iterations=4)
        exhaust = Exhaust(m, names, part, paint)
        paint, self.exhaust = paint | exhaust.rim, exhaust
        self.paint = paint
        self.primer = np.array([bool(re.search(r'^(fuselage_F|intake_.|wingRoot_.|gearbay_.|wing1_.|\$)/$', n)) for n in names])[part]
        soft_edge = np.where(whole | exhaust.rim, 1., ndimage.gaussian_filter(paint.astype('f4'), 6) * (some | (part > 0)))
        far, (r, c) = ndimage.distance_transform_edt(~paint, return_indices=True)
        self.use = (far < 10) & ((part == 0) | paint)
        self.at = np.nonzero(self.use)
        r, c = r[self.at], c[self.at]
        self.cover = np.where(paint, soft_edge, 1.)[self.at].astype('f4')
        self.x, self.y, self.z = m['pos'][r, c].T
        self.nx, self.ny, self.nz = m['nor'][r, c].astype('f4').T
        part = part[r, c]
        kind = lambda rule: np.array([bool(re.search(rule, n)) for n in names])[part]
        self.tail = kind('^elevator')
        self.flat = kind('^wing|^flap|^aileron')
        self.door = kind('bay_|gear:')
        self.hull = ~self.tail & ~self.flat
        self.ax = np.abs(self.x)
        self.side = np.where(self.x < 0, -1, 1).astype('f4')
        # The old paint's wear: how much darker or lighter than its surroundings, without its blotches.
        light = np.where(exhaust.rim, soft.mean(2), self.base.mean(2))
        weight = paint.astype('f4')
        around = ndimage.uniform_filter(light * weight, 91) / np.maximum(ndimage.uniform_filter(weight, 91), 1e-3)
        self.wear = np.where(paint, light / np.maximum(around, 1), 1)[self.at].astype('f4')
        # Its relief, and the seams in it.
        n = sheet(2) / 127.5 - 1
        self.nxy = n[..., :2] * (1 - ndimage.gaussian_filter((exhaust.rim | exhaust.lining).astype('f4'), 1))[..., None]
        n = np.dstack([self.nxy, n[..., 2]])
        bend = np.abs(np.gradient(n[..., 0], axis=1) + -np.gradient(n[..., 1], axis=0))
        bend = ndimage.maximum_filter(bend, 3) * ndimage.binary_erosion(paint, iterations=4)
        self.groove = np.clip(bend * 9 * ~ndimage.binary_dilation(exhaust.rim, iterations=5) - .25, 0, 1)[self.at].astype('f4')

    def image(self, values, fill=0.):
        k = values.shape[1] if values.ndim > 1 else 1
        out = np.full((S, S, k), fill, 'f4')
        out[self.at] = values.reshape(-1, k)
        return out


class Exhaust:
    """The troughs behind the engines and their nozzle flaps. The mod has them in coarse square tiles; here they are plates of
    heat-stained metal, and the rims beside them belong to the painted skin."""
    MIDDLE, WIDE = 1.21, .445

    def __init__(self, m, names, part, paint):
        kind = lambda rule: np.array([bool(re.search(rule, n)) for n in names])[part]
        inside = kind(r'^(nozzle|engine|tail)(_.)?/$') & ~paint & (m['pos'][..., 2] < -5.7)
        off = np.abs(np.abs(m['pos'][..., 0]) - self.MIDDLE)
        self.rim = inside & (off > self.WIDE) & (m['nor'][..., 1] > .15)
        self.lining = inside & (off < self.WIDE + .06) & ~self.rim | kind('^nozzle_./nozzle')
        self.at = np.nonzero(self.lining)
        x, y, z = m['pos'][self.at].T
        flap = kind('^nozzle_./nozzle')[self.at]
        off = np.abs(np.abs(x) - self.MIDDLE)
        # Long plates, and joints across them that follow the back edge's angle.
        across = z - .8 * off
        joint = np.minimum(np.abs(off - .2), np.min([np.abs(across - at) * .78 for at in (-7.62, -8.55)], 0))
        self.seam = line(np.where(flap, 9, joint), .007, .006).astype('f4')
        # Soot at the nozzle, then the brown and faint blue of hot metal, and plain metal at the end.
        ramp = lambda *codes: np.stack([np.interp(-z, (6.5, 7.0, 7.6, 8.3, 9.1), [rgb(c)[k] for c in codes]) for k in range(3)], 1).astype('f4')
        c = ramp('121213', '26221f', '3d3530', '4a4644', '565656')
        streak = noise(x / .05, y / .05, z / 1.1, 71) + .6 * noise(x / .16, y / .16, z / 2.0, 72)
        cloud = noise(x / .5, y / .5, z / .8, 73)
        c = mix(c, rgb('3c4350'), .4 * step(.1, .55, cloud) * step(-6.9, -7.6, z))
        c = mix(c, rgb('5c4a38'), .35 * step(.05, .5, -cloud) * step(-6.9, -7.4, z) * step(-8.9, -8.2, z))
        c = c * (1 + .13 * streak)[:, None]
        c = mix(c, rgb('0e0e0f'), .5 * self.seam + .35 * step(.36, .45, off) * ~flap)
        self.colour = np.clip(np.where(flap[:, None], c * 1.25 + .02, c), 0, 1)
        self.shine = np.stack([np.full(len(z), .55, 'f4'), np.clip(.4 + .06 * streak - .1 * self.seam - .15 * step(-7.3, -6.7, z), .15, .6)], 1)

    def over(self, image, values):
        image[self.at] = values
        return image


def details(s):
    """Seams, rivets and the strips of tape over the joints, all along the angles of the wing's edges."""
    n = len(s.x)
    seam, rivet, tape = np.zeros(n, 'f4'), np.zeros(n, 'f4'), np.zeros(n, 'f4')
    u, w = s.z + AHEAD * s.ax, s.z - BACK * s.ax      # constant along lines parallel to the front and the back edge
    k1, k2 = 1 / np.hypot(1, AHEAD), 1 / np.hypot(1, BACK)
    flat = s.flat & (np.abs(s.ny) > .5)
    dots = lambda along: rows(along, .085) < .0075

    def cut(d, along, where, strong=1., taped=0.):
        nonlocal seam, rivet, tape
        seam = np.maximum(seam, line(d, .012, .006) * where * strong)
        rivet = np.maximum(rivet, line(np.abs(d) - .035, .015, .004) * dots(along) * where * strong)
        if taped:
            tape = np.maximum(tape, line(d, .1, .006) * where * taped)

    wing = flat & (s.ax > 1.75)
    for at, strong, taped in ((1.42, 1, 1), (.35, .7, 0), (-.95, .8, .6)):
        cut((u - (2.45 + .84 * 1.5 - 1.42 + at - .55)) * k1, w, wing, strong, taped)
    for at, strong, taped in ((-3.95, .8, .6), (-5.0, .55, 0)):
        cut((w - at) * k2, u, wing & (u < 2.6), strong, taped)
    for x in (2.62, 3.5, 4.72, 5.62):
        cut(s.ax - x, s.z, wing, .6)
    # The hull's frames zigzag between the same two angles.
    saw = lambda every: np.abs((s.ax / every + .5) % 1 - .5) * every * 2 * .8
    around = np.arctan2(s.y - .1, s.ax) * np.hypot(s.y - .1, s.ax)
    for z, every, strong, taped in ((8.62, .5, 1, 1), (7.95, 5, .5, 0), (4.62, .55, .9, 1), (3.3, 5, .5, 0), (2.05, .6, .8, .8), (.72, 5, .5, 0),
                                    (-.62, .62, .9, 1), (-1.95, 5, .5, 0), (-3.12, .62, .8, .8), (-4.5, 5, .5, 0), (-5.62, .5, .9, 1)):
        d = s.z - z + (saw(every) if every < 5 else 0) * (np.abs(s.ny) > .35)
        cut(d * .8, around, s.hull & ~s.door, strong, taped)
    for x in (.34, .95):
        cut(s.ax - x, s.z, s.hull & ~s.door & (np.abs(s.ny) > .55) & (s.z < 4.6) & (s.z > -7.5), .45)
    # Tails: along their own two edges.
    out = np.hypot(s.ax - 2.39, s.y - .05)
    cut((s.z + 7.75 + .62 * (out - 1.7) + .0) * .8, out, s.tail, .7, .6)
    cut(out - .55, s.z, s.tail, .7)
    cut(out - 1.75, s.z, s.tail, .7, .5)
    # Hatches: diamonds with their corners fore and aft.
    rng = np.random.default_rng(23)
    spots = [(rng.uniform(.0, 1.6), rng.uniform(-5.5, 8.0), rng.choice([-1, 1]), rng.choice([.13, .18, .26])) for _ in range(20)]
    spots += [(rng.uniform(2.2, 5.4), None, rng.choice([-1, 1]), rng.choice([.12, .17])) for _ in range(10)]
    for x, z, up, r in spots:
        z = z if z is not None else rng.uniform(1.6 - .84 * (x - 1.8) - 3, 1.4 - .84 * (x - 1.8))
        i = np.where((np.abs(s.z - z) < .5) & (np.abs(s.ax - x) < .4) & (s.ny * up > .35) & ~s.door & ~s.tail)[0]
        far, wide = np.abs(s.z[i] - z), np.abs(s.ax[i] - x)
        d = np.maximum(far * .77 + wide * .64, wide * 1.25) - r
        clear = d > .02
        seam[i] = np.maximum(seam[i] * clear, .85 * line(d, .012, .006))
        rivet[i] = np.maximum(rivet[i] * clear, .8 * line(d + .03, .014, .004) * (dots(s.z[i]) | dots(s.x[i])))
        tape[i] *= clear
    clean = np.clip(1 - s.groove, 0, 1)
    return dict(seam=seam, rivet=rivet * clean, tape=tape * clean, u=u, w=w, around=around)


def tones(s, d):
    """A slightly different shade for each panel."""
    a = np.where(s.flat, np.floor(d['u'] / 1.07) * 13 + np.floor(s.ax / .95) * 5, np.floor((s.z + .62) / 1.31) * 17 + np.floor(s.ax / .61) * 3)
    a = a + (s.ny > 0) * 101 + s.side * 211 + s.tail * 57
    return np.clip(np.random.default_rng(5).normal(size=8191).astype('f4')[a.astype(int) % 8191], -1.6, 1.6)


def camo(s, scale, seed):
    X, Y, Z = s.x / scale, s.y / scale, s.z / (scale * 1.3)
    return noise(X, Y, Z, seed) + .22 * noise(X * 2.3, Y * 2.3, Z * 2.3, seed + 1)


def words(s, colour, words_, where, z, up, height, ink, strength=.9, turn=0.):
    """A line of text on both sides, reading from the left on each. 'up' is the height above its middle line."""
    image = text(words_)
    face = np.where(s.nx < 0, -1, 1)
    stamp(colour, where, (s.z - z) * face, up, image, height * image.width / image.height, ink, strength)


SCHEMES = {
    'widow': dict(dirt=.55, grime='141517', ink='777c81', gloss=.0),
    'ghost': dict(dirt=.7, grime='33363a', ink='4b5157', gloss=.0),
    'raptor': dict(dirt=.6, grime='2b2e32', ink='3a4046', gloss=.03),
    'heritage': dict(dirt=.35, grime='08090a', ink='a3231d', gloss=.24)}


def scheme(s, name):
    n, plain = len(s.x), lambda code: np.broadcast_to(rgb(code), (len(s.x), 3)).copy()
    edge = lambda v, soft=.02: step(-soft, soft, v)
    if name == 'widow':
        c = plain('35383c')
        c = mix(c, rgb('3d4145'), edge(camo(s, 2.6, 31) - .1, .16) * .8)
    if name == 'ghost':
        c = plain('7b848c')
        c = mix(c, rgb('5a656f'), edge(camo(s, 2.9, 41) - .02, .035))
        c = mix(c, rgb('8b949b'), step(-.1, -.45, s.ny) * .7)
    if name == 'raptor':
        c = plain('626970')
        c = mix(c, rgb('4a5158'), edge(camo(s, 2.7, 51) - .05, .06) * step(-.35, .05, s.ny))
    if name == 'heritage':
        c = plain('17181a')
    return c


def marks(s, c, name, cfg):
    ink = rgb(cfg['ink'])
    up, down = s.ny > .4, s.ny < -.4
    where = {'l': s.flat & up & (s.x < 0), 'r': s.flat & down & (s.x > 0)}
    white = name == 'heritage'
    badge = rgb('8f9499') if white else ink
    roundel = star()
    stamp(c, where['l'], s.x + 3.75, s.z + .95, roundel, 1.9, badge, .85)
    stamp(c, where['r'], -(s.x - 3.75), s.z + .95, roundel, 1.9, badge, .85)
    side = s.hull & (np.abs(s.nx) > .3) & ~s.door
    face = np.where(s.nx < 0, -1, 1)
    stamp(c, side & (s.y > -.12), (s.z - 4.15) * face, (s.y - .42) * 1.25, roundel, 1.0, badge, .85)
    # The tails stand at 47 degrees: how far out along them counts as up.
    out = np.hypot(s.ax - 2.39, s.y - .05)
    number = {'widow': '87-0800', 'ghost': '87-0801', 'raptor': '94 0023', 'heritage': '94 0061'}[name]
    if name in ('raptor', 'heritage'):
        words(s, c, {'raptor': 'WA', 'heritage': 'BW'}[name], s.tail, -7.75, out - 1.30, .52, ink)
        words(s, c, 'AF ' + number, s.tail, -7.75, out - .86, .15, ink)
    else:
        words(s, c, number, s.tail, -7.7, out - 1.12, .22, ink)
        words(s, c, 'YF-23', s.tail, -7.7, out - 1.5, .3, ink)
    words(s, c, 'U.S. AIR FORCE', side & (s.y > -.1), 7.15 - .15, s.y - .22, .13, badge, .85)
    if name == 'heritage':
        band = line(out - 2.35, .22, .008) * s.tail
        c = mix(c, ink, band)
    if name in ('widow', 'heritage'):
        red = rgb('8e1f1b')
        belly = s.hull & down
        stamp(c, belly, -s.x, s.z + 1.0, hourglass(), 1.0, red, .92)
    # Small warnings beside the seat, the gear and the bays.
    small = badge * .9 + .05
    words(s, c, 'DANGER  EJECTION SEAT', side & (s.y > .2), 5.75, s.y - .5, .05, small, .8)
    words(s, c, 'NO STEP', s.flat & up & False, 0, s.y, .06, small)
    stamp(c, s.flat & up, (s.x + 2.95), (s.z - 1.35 + .84 * (s.ax - 2.95)), text('NO STEP'), .5, small, .7)
    stamp(c, s.flat & up, (s.x - 2.95), (s.z - 1.35 + .84 * (s.ax - 2.95)), text('NO STEP'), .5, small, .7)
    return c


def weather(s, d, c, cfg):
    dirt, grime, n = cfg['dirt'], rgb(cfg['grime']), noise
    broad, fine = n(s.x / 1.1, s.y / 1.1, s.z / 2.2, 11), n(s.x / .16, s.y / .16, s.z / .3, 12)
    c = c * (1 + .028 * tones(s, d) + .09 * dirt * broad + .05 * dirt * fine)[:, None]
    c = mix(c, c * 1.0 + .022, d['tape'] * .8)
    c = c * np.clip(1 + (s.wear - 1) * .85, .35, 1.15)[:, None]
    c = mix(c, np.array([.6, .6, .59], 'f4'), .045 * step(.3, .95, s.ny))
    c = mix(c, grime, np.clip(d['seam'] * .62 + s.groove * .5, 0, .8))
    c = mix(c, grime, d['rivet'] * .34)
    # Dirt drags aft from the joints and gathers under the engines.
    streak = step(.1, .5, n(s.x / .11, s.y / .11, s.z / 1.9, 13))
    c = mix(c, grime, dirt * .22 * streak * step(-.95, .6, -s.ny * .7 + .2))
    c = mix(c, grime, dirt * .4 * step(-5.6, -8.4, s.z) * s.hull * (.6 + .4 * streak))
    chip = step(.16, .32, n(s.x / .07, s.y / .07, s.z / .07, 15) + .3 * broad)
    front = np.where(s.flat, step(.10, .0, 3.9 - d['u'] - .02), 0) * (s.ax > 1.8)
    c = mix(c, np.array([.5, .51, .52], 'f4'), .22 * chip * front * dirt)
    return np.clip(c, 0, 1), broad, fine


def maps(s, d):
    height = -.0030 * d['seam'] + .0009 * d['rivet'] + .0007 * d['tape'] + .0016 * noise(s.x / .8, s.y / .8, s.z / .8, 40)
    h = ndimage.gaussian_filter(s.exhaust.over(s.image(height)[..., 0], -.002 * s.exhaust.seam), .6)
    inside = ndimage.binary_erosion(s.use, iterations=2) | ndimage.binary_erosion(s.exhaust.lining, iterations=2)
    gx, gy = np.zeros_like(h), np.zeros_like(h)
    gx[:, 1:-1], gy[1:-1] = (h[:, 2:] - h[:, :-2]) / 2 * METRE, (h[2:] - h[:-2]) / 2 * METRE
    nx, ny = -gx * inside + s.nxy[..., 0] * 1.15, gy * inside + s.nxy[..., 1] * 1.15
    nz = 1 / np.sqrt(1 + nx ** 2 + ny ** 2)
    Image.fromarray((np.dstack([nx * nz, ny * nz, nz]) * 127.5 + 127.5).round().astype('u1')).save(f'{WORK}/relief.png', compress_level=1)


def gloss(s, d, broad, fine, shine):
    old = sheet(3) / 255
    metal, smooth = old[..., 0].copy(), 1 - old[..., 1]
    own = .43 + shine + .03 * tones(s, d) + .07 * broad + .05 * fine - .12 * d['seam'] - .1 * s.groove + .05 * d['tape'] + (s.wear - 1) * .25
    skin = s.image(np.stack([np.full(len(own), .12, 'f4'), np.clip(own, .15, .85)], 1))
    k = s.image(s.cover)[..., 0]
    metal, smooth = metal * (1 - k) + skin[..., 0] * k, smooth * (1 - k) + skin[..., 1] * k
    metal, smooth = s.exhaust.over(np.dstack([metal, smooth]), s.exhaust.shine).transpose(2, 0, 1)
    return np.dstack([metal, metal, metal, smooth])


def save(image, path):
    Image.fromarray((image * 255).round().clip(0, 255).astype('u1')).save(path, compress_level=1)


if __name__ == '__main__':
    if 'skin' in sys.argv:
        s = Skin()
        pickle.dump((s, details(s)), open(f'{WORK}/skin.pkl', 'wb'), 4)
        sys.exit()
    s, d = pickle.load(open(f'{WORK}/skin.pkl', 'rb'))
    for name in sys.argv[1:]:
        if name == 'maps':
            maps(s, d)
            continue
        cfg = SCHEMES[name]
        c = marks(s, scheme(s, name), name, cfg)
        c, broad, fine = weather(s, d, c, cfg)
        k = s.image(s.cover)
        # The bare yellow primer over the intakes becomes dark metal.
        b = s.base / 255
        primer = np.clip((b[..., 0] - b[..., 2] - .12) * 9, 0, 1) * (np.abs(b[..., 0] - .45) < .2) * s.primer
        b = b * (1 - primer[..., None]) + (b.mean(2) * .55)[..., None] * np.array([1, 1.01, 1.04], 'f4') * primer[..., None]
        out = s.exhaust.over(b * (1 - k) + s.image(c) * k, s.exhaust.colour)
        save(out, f'{WORK}/{name}.png')
        if name in ('widow', 'heritage'):
            save(gloss(s, d, broad, fine, cfg['gloss']), f'{WORK}/gloss{"" if name == "widow" else "_" + name}.png')
        print(name, flush=True)
