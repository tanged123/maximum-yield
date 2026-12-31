"""The YF-23's own cockpit, from the mod's model: python3 cockpit.py <output folder>. Needs archive.extract() first (see README.md).

The mod's cockpit comes from Ace Combat 7, where its screens and the attitude indicator are drawings. Here the two large screens and
the small one below show the game's pages, and the attitude indicator and the stick move."""
import os, sys
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import archive
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
from deck import Deck, window  # noqa: E402

# Ace Combat's camera for this cockpit, but closer to the headrest and higher, so that the panel doesn't cover the horizon.
FROM_CAMERA = np.array([0, .06, -.28])

# The pages of the KR-67's screen picture: the radar map, the middle of the targeting camera, weapons with fuel and flight data, and
# the flight data alone. See Deck.screen.
MAP, CAMERA = window(-372, -128, 12, 256), window(-419, -113, -65, 240)
SYSTEMS, FLIGHT = window(24, -256, 511, 256), window(266, -246, 510, -38)

# Where the author's two large screens lie in the sheet, and the empty one between the knees.
LEFT, RIGHT, LOWER = ((0, 0), (.142, .141)), ((.142, 0), (.283, .141)), ((.284, .037), (.383, .105))


def islands(v, t):
    """For each triangle, the number of the loose piece it belongs to."""
    _, same = np.unique(v.round(4), axis=0, return_inverse=True)
    a, b, c = same.ravel()[t].T
    n = same.max() + 1
    _, piece = connected_components(coo_matrix((np.ones(2 * len(t)), (np.r_[a, b], np.r_[b, c])), (n, n)), False)
    return piece[a]


def face(v, uv, t, area, inset=0., closer=.001):
    """The corners of the flat screen that is drawn in this area of the sheet, from the lower left clockwise, a little closer to the pilot."""
    (u0, w0), (u1, w1) = area
    inside = ((uv[t] >= np.array([u0, w0]) - 1e-4) & (uv[t] <= np.array([u1, w1]) + 1e-4)).all((1, 2))
    points = np.unique(v[t[inside]].reshape(-1, 3).round(4), axis=0)
    assert 4 <= len(points) <= 8 and np.ptp(points[:, 0]) > .05, len(points)
    x0, x1 = points[:, 0].min(), points[:, 0].max()
    low, high = points[points[:, 1].argmin()], points[points[:, 1].argmax()]
    up = np.array([0, high[1] - low[1], high[2] - low[2]])
    out = np.cross(up, [1, 0, 0])
    out /= np.linalg.norm(out)
    x0, x1, low = x0 + inset, x1 - inset, low + out * closer
    return np.array([[x0, *low[1:]], [x0, *(low + up)[1:]], [x1, *(low + up)[1:]], [x1, *low[1:]]]), inside


def narrower(corners, part):
    """The same screen with the page's own proportions, in the middle."""
    low, high = part
    wide, tall = (high - low) * [1024, 512]
    k = min(1, np.linalg.norm(corners[1] - corners[0]) * wide / tall / np.linalg.norm(corners[3] - corners[0]))
    middle = corners[:, 0].mean()
    return np.c_[middle + (corners[:, 0] - middle) * k, corners[:, 1:]]


def sheets(deck):
    load = lambda name: Image.open(f'{archive.WORK}/{name}.png')
    colour = np.asarray(load('picture1').convert('RGB')).astype(float) / 255
    metal, rough, glow = np.moveaxis(np.asarray(load('picture5').convert('RGB')).astype(float) / 255, 2, 0)
    full = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255).round().astype('u1'))
    deck.picture('panel', full(colour))
    deck.picture('panel-relief', load('picture4'))
    deck.picture('panel-gloss', full(np.dstack([metal, metal, metal, 1 - rough])))
    # The needles' marks and the red text shine. Everything that does lies in the lower left quarter of the sheet.
    deck.picture('panel-glow', full(colour * np.minimum(1, glow * 1.6)[..., None]), 1024)


def tub(eye):
    """Dark walls behind the author's, whose gaps would show the sky, up to just below the windows. Seen from inside."""
    (x, y0, y1, z0, z1) = .5, .16, .60, 4.95, 7.95
    p = np.array([[a, b, c] for a in (-x, x) for b in (y0, y1) for c in (z0, z1)])
    sides = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 2, 6, 4), (1, 5, 7, 3), (0, 4, 5, 1)]
    v, n, t = [], [], []
    for side in sides:
        q = p[list(side)]
        normal = np.cross(q[1] - q[0], q[2] - q[0])
        normal /= np.linalg.norm(normal)
        if normal @ (np.array([0, .4, 6.4]) - q.mean(0)) < 0:
            q, normal = q[::-1], -normal
        t += [[len(v), len(v) + 1, len(v) + 2], [len(v), len(v) + 2, len(v) + 3]]
        v += list(q)
        n += [normal] * 4
    return np.array(v), np.array(n), np.zeros((len(v), 2)), np.array(t)


def build():
    cockpit = archive.load()['Cockpit']
    still = dict(cockpit, clip={})
    places = {p['name']: m for p, m in zip(cockpit['pivots'], archive.poses(still, 0))}
    deck = Deck(places['CP_Cam'][:3, 3] + FROM_CAMERA)
    sheets(deck)
    deck.finish('panel', colour='panel', relief='panel-relief', gloss='panel-gloss', glow='panel-glow', light=(1.2, 1.2, 1.2))
    deck.finish('combiner', 'glass', tint=(.55, .8, .7, .07), smooth=.9)
    deck.finish('canopy', 'canopy')
    deck.finish('dark', tint=(.012, .013, .015, 1), smooth=.1)
    deck.piece('dark', *tub(deck.eye))

    deck.mover('stick', 'stick', (0, .43, 6.841))
    # The ball leans the other way than the aircraft, and its face moves down when the nose goes up.
    deck.mover('horizon_roll', 'roll', places['AttitudeIndZ'][:3, 3], (0, 0, 1), (0, 360, 0, 360), endless=True)
    deck.mover('horizon_pitch', 'pitch', places['AttitudeIndXZ'][:3, 3], (1, 0, 0), (-90, 90, 90, -90), parent='horizon_roll')

    for name, material, v, n, uv, t in archive.parts(still, 0):
        if name in ('AttitudeIndXZ', 'AttitudeIndZ'):
            deck.piece('panel', v, n, uv, t, 'horizon_pitch' if name.endswith('XZ') else 'horizon_roll')
        elif name != 'Body' or 'Decal' in material or 'Instr_Glass' in material:
            continue    # what turned on the drawn screens, and the hull, which the plugin has its own of
        elif 'HUD_Glass' in material:
            deck.piece('combiner', v, n, uv, t)
        elif 'CP_Glass' in material:
            deck.piece('canopy', v, n, uv, t)
        elif 'Instr' in material:
            deck.piece('panel', v, n, uv, t)
        else:
            left, drawn_left = face(v, uv, t, LEFT)
            right, drawn_right = face(v, uv, t, RIGHT)
            lower, _ = face(v, uv, t, LOWER, .004, .002)
            deck.screen(left, MAP, 'without camera')
            deck.screen(left, CAMERA, 'with camera')
            deck.screen(right, SYSTEMS)
            deck.screen(narrower(lower, FLIGHT), FLIGHT)
            piece = islands(v, t)
            stick = np.zeros(len(t), bool)
            for i in range(piece.max() + 1):
                p = v[t[piece == i]].reshape(-1, 3)
                if len(p) and np.abs(p[:, 0]).max() < .07 and p[:, 1].min() > .42 and p[:, 1].max() < .63 and 6.8 < p[:, 2].min() and p[:, 2].max() < 6.95:
                    stick |= piece == i
            assert 900 < stick.sum() < 2500, stick.sum()
            deck.piece('panel', v, n, uv, t[stick], 'stick')
            deck.piece('panel', v, n, uv, t[~stick & ~drawn_left & ~drawn_right])
    return deck


if __name__ == '__main__':
    build().write(sys.argv[1])
