"""Paints the skin in metres on the aircraft: first python3 paint.py skin, then python3 paint.py maps|widow|ghost|raptor|heritage
The mod's own sheet stays for the bays, landing gear and cockpit. The outer skin is that of a stealth aircraft, clean but not bare: no
rivets, but thin clear seams under strips of tape, flush hatches with pointed or toothed ends, dark sensors and edges, and light wear."""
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
        self.door = kind('/bay_|/gear:')
        self.hull = ~self.tail & ~self.flat
        self.ax = np.abs(self.x)
        self.side = np.where(self.x < 0, -1, 1).astype('f4')
        # The mod's relief has rivets and plates all over, so the skin starts out smooth.
        n = sheet(2) / 127.5 - 1
        bare = ndimage.gaussian_filter((paint | exhaust.lining).astype('f4'), 1)
        self.nxy = n[..., :2] * (1 - np.clip(bare * 1.5, 0, 1))[..., None]
        # How far each point of a part that moves is from that part's own edge.
        gap = np.full((S, S), 9., 'f4')
        for i, name in enumerate(names):
            if re.search(r'/(upper|lower|edge|bay_.|gear:LandingGear_0[147])$|^aileron_./hinge$', name):
                own = m['part'] == i
                gap = np.where(own, ndimage.distance_transform_edt(np.pad(own, 1))[1:-1, 1:-1] / METRE, gap)
        self.gap = gap[self.at].astype('f4')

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


# Hatches: how far ahead and how far out (on the hull's sides: up) the middle is, length, width, and whether the ends have teeth.
HATCHES = {
    'top': [(3.35, .60, .62, .34, 0), (.60, .50, .72, .30, 1), (-1.95, 1.20, .95, .50, 0), (-2.05, .36, .60, .24, 0), (-4.40, 1.20, .85, .46, 1),
            (-4.50, 2.02, .60, .28, 0), (-4.45, .36, .55, .22, 0), (.80, 2.12, .70, .30, 0), (-2.90, 3.00, .70, .32, 1), (-1.95, 3.65, .45, .20, 0),
            (-1.30, 5.20, .45, .20, 0)],
    'below': [(7.05, .50, .46, .18, 0), (-.05, 1.25, .75, .34, 1), (-2.10, 1.15, .85, .40, 0), (-4.35, .72, .85, .44, 1), (-4.50, 1.85, .60, .28, 0),
              (-.95, 2.95, .50, .26, 0), (-2.75, 3.00, .75, .32, 1), (-1.30, 5.20, .45, .20, 0)],
    'side': [(5.45, .24, .52, .20, 0), (3.25, .30, .62, .24, 1), (8.10, .20, .30, .13, 0)]}
# Flat windows of the sensors, dark: the same without teeth.
SENSORS = {'top': [(-5.25, .60, .30, .11)], 'below': [(8.10, .30, .30, .11), (-5.20, 1.25, .30, .11)], 'side': [(7.86, .40, .26, .08)]}


def outline(u, v, long, wide, toothed=False):
    """How far points are from the outline of a hatch around the middle, both ends in a point or two teeth; below 0 inside."""
    u, v = np.abs(u), np.abs(v)
    tip = min((.18 if toothed else .35) * wide, .2 * long)
    slope = tip / (wide / 4 if toothed else wide / 2)
    end = u - long / 2 + (np.abs(v - wide / 4) if toothed else v) * slope
    return np.maximum(end / np.hypot(1, slope), v - wide / 2)


def faces(s):
    """The three ways to look at the aircraft for placing things: which points belong to it, and how far up or out they are."""
    free = ~s.door & ~s.tail
    return {'top': ((s.ny > .3) & free, s.ax), 'below': ((s.ny < -.3) & free, s.ax), 'side': (s.hull & free & (np.abs(s.nx) > .3) & (s.y > .03), s.y)}


def details(s):
    """The seams of a stealth aircraft: thin and clear, in the angles of the wing's edges, and enough of them to show its size."""
    u, w = s.z + AHEAD * s.ax, s.z - BACK * s.ax      # constant along lines parallel to the front and the back edge
    away = np.abs(s.gap - .006)                       # how far the nearest seam is
    seam = line(away, .012, .005)

    def join(d, where, strong):
        nonlocal seam, away
        seam, away = np.maximum(seam, line(d, .012, .005) * where * strong), np.where(where, np.minimum(away, np.abs(d)), away)
    # Sawtooth joints around the hull: the radome, the canopy's rear, the bays' ends and the engine covers.
    sheets = np.zeros(len(s.z), int)
    saw = lambda every: np.abs((s.ax / every + .5) % 1 - .5) * every * 2 * .8
    for z, every, strong, wide in ((8.62, .5, 1, 9), (4.62, .55, .85, 9), (2.05, .6, .8, 9), (-.62, .62, .9, .93), (-3.12, .62, .8, 9), (-5.62, .5, 1, 9)):
        d = s.z - z + saw(every) * (np.abs(s.ny) > .35)
        join(d * .8, s.hull & ~s.door & (s.ax < wide), strong)
        sheets += d > 0
    # The wing's skin comes in large sheets with a joint before the tip, the tail's in a middle between two edges.
    wing = s.flat & (np.abs(s.ny) > .5) & (s.ax > 1.75) & (s.gap > 1)
    along, across = np.hypot(1, AHEAD), np.hypot(1, BACK)
    join((u - 2.03) / along, wing, .85)
    join((w + 3.95) / across, wing & (u < 2.03), .85)
    join((u - .30) / along, wing & (w < -3.95), .75)
    join((w + 5.90) / across, wing & (u > 2.03) & (s.ax < 6.02), .75)
    join(s.ax - 6.02, wing, .85)
    out = np.hypot(s.ax - 2.39, s.y - .05)
    join(out - .55, s.tail, .9)
    join((u + 4.10) / along, s.tail & (out > .55), .8)
    join((w + 11.75) / across, s.tail & (out > .55), .8)
    lids, sensor = np.zeros(len(s.z), int), np.zeros(len(s.z), 'f4')
    for face, (where, side) in faces(s).items():
        for z, at, long, wide, toothed in HATCHES[face]:
            near = where & (np.abs(s.z - z) < long) & (np.abs(side - at) < wide)
            d = outline(s.z - z, side - at, long, wide, toothed)
            join(d, near, .9)
            lids[near & (d < 0)] = lids.max() + 1
        for z, at, long, wide in SENSORS[face]:
            near = where & (np.abs(s.z - z) < long) & (np.abs(side - at) < wide)
            sensor = np.maximum(sensor, (1 - step(-.004, .004, outline(s.z - z, side - at, long, wide))) * near)
    # The outermost centimetres of wings and tails swallow radar and are darker.
    rim = lambda front, back: np.minimum((front - u) / along, (w - back) / across)
    edge = 1 - step(.055, .065, np.where(s.tail, rim(-3.55, -12.55), np.where(s.flat & (s.ax > 1.3), rim(4.50, -7.55), 9)))
    tape = (1 - step(.026, .034, away)) * (1 - step(.1, .4, seam))
    streak = step(.05, .5, noise(s.x / .045, s.y / .045, s.z / .9, 14)) * (1 - step(.05, .45, away))
    return dict(seam=seam.astype('f4'), u=u, w=w, sheets=sheets, lids=lids, sensor=sensor, edge=edge.astype('f4'), tape=tape.astype('f4'), streak=streak.astype('f4'))


def tones(s, d):
    """A barely different shade for each large sheet of skin."""
    a = np.where(s.flat, np.floor((d['u'] - 2.03) / 2.4) * 13 + (d['w'] > -3.95) * 5, d['sheets'] * 17)
    a = a + (s.ny > 0) * 101 + s.side * 211 * s.flat + s.tail * 57 + d['lids'] * 307
    return np.clip(np.random.default_rng(5).normal(size=8191).astype('f4')[a.astype(int) % 8191], -1.4, 1.4)


def camo(s, scale, seed):
    X, Y, Z = s.x / scale, s.y / scale, s.z / (scale * 1.3)
    return noise(X, Y, Z, seed) + .22 * noise(X * 2.3, Y * 2.3, Z * 2.3, seed + 1)


def words(s, colour, words_, where, z, up, height, ink, strength=.9, turn=0.):
    """A line of text on both sides, reading from the left on each. 'up' is the height above its middle line."""
    image = text(words_)
    face = np.where(s.nx < 0, -1, 1)
    stamp(colour, where, (s.z - z) * face, up, image, height * image.width / image.height, ink, strength)


SCHEMES = {
    'widow': dict(seam=.95, dirt=.55, grime='101113', ink='777c81', gloss=.0),
    'ghost': dict(seam=.74, dirt=.7, grime='33363a', ink='4b5157', gloss=.0),
    'raptor': dict(seam=.78, dirt=.6, grime='2b2e32', ink='3a4046', gloss=.03),
    'heritage': dict(seam=.95, dirt=.35, grime='040405', ink='a3231d', gloss=.24)}


def scheme(s, name):
    n, plain = len(s.x), lambda code: np.broadcast_to(rgb(code), (len(s.x), 3)).copy()
    edge = lambda v, soft=.02: step(-soft, soft, v)
    if name == 'widow':
        c = plain('35383c')
        c = mix(c, rgb('3d4145'), edge(camo(s, 2.6, 31) - .1, .16) * .8)
    if name == 'ghost':
        c = plain('7b848c')
        c = mix(c, rgb('5a656f'), edge(camo(s, 2.9, 41) - .02, .015))
        c = mix(c, rgb('8b949b'), step(-.1, -.45, s.ny) * .7)
    if name == 'raptor':
        c = plain('626970')
        c = mix(c, rgb('4a5158'), edge(camo(s, 2.7, 51) - .05, .02) * step(-.35, .05, s.ny))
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
    return c


def weather(s, d, c, cfg):
    dirt, grime, n = cfg['dirt'], rgb(cfg['grime']), noise
    broad, fine = n(s.x / 1.6, s.y / 1.6, s.z / 3.2, 11), n(s.x / .16, s.y / .16, s.z / .3, 12)
    c = c * (1 + .026 * tones(s, d) + .07 * d['tape'] + .08 * dirt * broad + .025 * dirt * fine)[:, None]
    c = mix(c, np.array([.6, .6, .59], 'f4'), .03 * step(.3, .95, s.ny))
    c = mix(c, grime, .2 * d['edge'] + .14 * dirt * d['streak'])
    c = mix(c, grime, d['seam'] * cfg['seam'])
    c = mix(c, rgb('090a0b'), .92 * d['sensor'])
    # Only the skin around the engines darkens.
    c = mix(c, grime, dirt * .3 * step(-5.8, -8.6, s.z) * s.hull)
    return np.clip(c, 0, 1), broad, fine


def maps(s, d):
    height = -.0025 * d['seam']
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
    own = .43 + shine + .02 * tones(s, d) + .04 * broad + .01 * fine - .1 * d['seam'] - .06 * d['edge'] - .04 * d['streak'] - .2 * d['sensor']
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
