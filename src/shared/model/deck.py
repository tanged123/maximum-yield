"""Writes an aircraft's own cockpit into the files that shared/deck reads. A plane's model/cockpit.py fills a Deck with what its
author made, in the aircraft's axes and metres (x right, y up, z ahead), and calls write()."""
import collections, gzip, os, struct
import numpy as np
from PIL import Image
from meshes import picture, shape, text, tidy

LOOKS = ('solid', 'two sided', 'glass', 'screen', 'canopy')
DRIVES = ('stick', 'throttle', 'roll', 'pitch', 'heading', 'height', 'ground', 'speed', 'climb', 'mach', 'load', 'left engine', 'right engine', 'fuel',
          'clock', 'stick pitch', 'stick roll', 'pedals', 'lever')
PAGES = ('always', 'without camera', 'with camera')

# The game draws all pages of a cockpit's screens into one picture of this size. Its canvas has the middle at 0, 0.
CANVAS = np.array([1024., 512.])


def window(left, bottom, right, top):
    """A part of the game's screen picture, from canvas places to picture places: the lower left and the upper right corner."""
    return np.array([left, bottom]) / CANVAS + .5, np.array([right, top]) / CANVAS + .5


class Deck:
    def __init__(self, eye):
        self.eye, self.finishes, self.movers, self.pieces, self.pictures = eye, {}, {}, [], {}

    def finish(self, name, look='solid', colour='', relief='', gloss='', glow='', tint=(1, 1, 1, 1), light=(0, 0, 0), metal=0., smooth=.3):
        self.finishes[name] = (look, colour, relief, gloss, glow, tint, light, metal, smooth)

    def mover(self, name, drive, at, axis=(1, 0, 0), scale=(0, 1, 0, 0), endless=False, slides=False, parent=''):
        """scale: the value at both ends of a dial, and the angle in degrees (or the way in metres) there, counterclockwise seen along the axis."""
        self.movers[name] = (parent, drive, at, axis, slides, scale, endless)

    def piece(self, finish, v, n, uv, t, mover='', page='always'):
        self.pieces.append((finish, mover, page, v, n, uv, t))

    def screen(self, corners, part, page='always', finish='screen'):
        """A flat screen with a part of the game's picture on it (see window). Corners from the lower left clockwise, seen by the pilot."""
        corners, (low, high) = np.asarray(corners, float), part
        n = np.cross(corners[1] - corners[0], corners[3] - corners[0])
        n /= np.linalg.norm(n)
        uv = np.array([low, [low[0], high[1]], high, [high[0], low[1]]])
        if finish not in self.finishes:
            self.finish(finish, 'screen')
        self.piece(finish, corners, np.tile(n, (4, 1)), uv, np.array([[0, 1, 2], [0, 2, 3]]), page=page)

    def round_screen(self, middle, right, up, radius, part, page='always', finish='screen'):
        """A round screen with the middle of a part of the game's picture on it. right and up lie in its face, as the pilot sees it."""
        middle, right, up = (np.asarray(a, float) for a in (middle, right, up))
        right, up = right / np.linalg.norm(right), up / np.linalg.norm(up)
        angles, (low, high) = np.arange(49) * np.pi / 24, part
        disc = np.r_[[[0, 0]], np.c_[np.sin(angles), np.cos(angles)]]
        if finish not in self.finishes:
            self.finish(finish, 'screen')
        self.piece(finish, middle + radius * (disc[:, :1] * right + disc[:, 1:] * up), np.tile(np.cross(up, right), (50, 1)),
                   (low + high) / 2 + disc * (high - low) / 2, np.array([(0, i, i + 1) for i in range(1, 49)]), page=page)

    def second_stick(self, name, at, most=12):
        """The stick of the other seat, which follows the first one. The game itself moves only as many as the copied aircraft has."""
        self.mover(name + '_roll', 'stick roll', at, (0, 0, 1), (-1, 1, most, -most))
        self.mover(name, 'stick pitch', at, (1, 0, 0), (-1, 1, -most, most), parent=name + '_roll')

    def picture(self, name, image, size=None):
        image = image.convert('RGBA')
        self.pictures[name] = image if size in (None, image.width) else image.resize((size, size), Image.LANCZOS)

    def write(self, folder):
        finishes, movers = list(self.finishes), list(self.movers)
        data = struct.pack('<4si3fi', b'DECK', 1, *self.eye, len(finishes))
        for name, (look, colour, relief, gloss, glow, tint, light, metal, smooth) in self.finishes.items():
            assert all(p == '' or p in self.pictures for p in (colour, relief, gloss, glow)), name
            data += text(name) + struct.pack('<B', LOOKS.index(look)) + b''.join(map(text, (colour, relief, gloss, glow))) + struct.pack('<9f', *tint, *light, metal, smooth)
        data += struct.pack('<i', len(movers))
        for i, (name, (parent, drive, at, axis, slides, scale, endless)) in enumerate(self.movers.items()):
            carrier = movers.index(parent) if parent else -1
            assert carrier < i, name
            data += text(name) + struct.pack('<iB6fB4fB', carrier, DRIVES.index(drive), *at, *axis, slides, *scale, endless)
        # Everything of one material that moves together is one mesh.
        joined = collections.defaultdict(list)
        for finish, mover, page, *mesh in self.pieces:
            joined[movers.index(mover) if mover else -1, finishes.index(finish), PAGES.index(page)].append(mesh)
        packed, triangles = b'', 0
        for key, parts in sorted(joined.items()):
            starts = np.cumsum([0] + [len(part[0]) for part in parts])
            corners = tidy(*(np.concatenate([part[k] for part in parts]) for k in range(3)), np.concatenate([part[3] + start for part, start in zip(parts, starts)]))
            packed += struct.pack('<iiB', *key) + shape(*corners)
            triangles += len(corners[3])
        os.makedirs(folder, exist_ok=True)
        put(folder, 'deck', data + struct.pack('<i', len(joined)) + packed)
        used, memory = {p for finish in self.finishes.values() for p in finish[1:5] if p}, 0
        for name in sorted(used):
            body = picture(self.pictures[name])
            memory += len(body)
            put(folder, 'deck-' + name, body)
        print(f'{len(joined)} pieces, {triangles} triangles, {len(used)} pictures with {memory / 1e6:.1f} MB')


def put(folder, name, data):
    with open(os.path.join(folder, name + '.bin'), 'wb') as file:
        file.write(gzip.compress(data, 9, mtime=0))


def corners(v, closer=.0015):
    """The corners of a flat four-cornered screen from the lower left clockwise, seen by the pilot, a little closer than it was."""
    left, high = v[:, 0] < v[:, 0].mean(), v[:, 1] > v[:, 1].mean()
    c = np.array([v[left & ~high][0], v[left & high][0], v[~left & high][0], v[~left & ~high][0]])
    n = np.cross(c[1] - c[0], c[3] - c[0])
    return c + n / np.linalg.norm(n) * closer


def fitted(c, part):
    """The same screen, but only as wide or as high as the page's own proportions allow, in the middle."""
    low, high = part
    wide, tall = (high - low) * CANVAS
    across, up = np.linalg.norm(c[3] - c[0]), np.linalg.norm(c[1] - c[0])
    k = min(across / wide, up / tall)
    middle, x, y = c.mean(0), (c[3] - c[0]) * (k * wide / across) / 2, (c[1] - c[0]) * (k * tall / up) / 2
    return np.array([middle - x - y, middle - x + y, middle + x + y, middle + x - y])
