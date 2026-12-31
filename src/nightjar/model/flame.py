"""The scramjets' flame: python3 flame.py <folder> writes flame.bin and flame-sheets.bin there.

It is cut into sheets the way the FR-88's is (src/peregrine/model/flame.py explains it), but has a shape of its own: `light` below starts
as the section of the XF-72's exhaust, wide with a flat top and round lower corners, fills it, and swells a little behind it."""
import json
import os
import struct
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
THEIRS = os.path.join(HERE, '..', '..', 'peregrine', 'model')

# What replaces the FR-88's shape. The middle of the opening is the origin, z points forward, in metres.
OURS = '''
CENTRE_X = CENTRE_Y = CENTRE_Z = 0.
WIDE, HIGH_, LENGTH = .70, .185, 30.             # half the opening's width and height
LOW, HIGH = np.array([-1.35, -.85, -32.5]), np.array([1.35, .75, 1.1])
SHEETS, PIXELS = (11, 13, 90), (76, 36, 504)


def light(x, y, z, moment, noise):
    """Light per metre at points relative to the middle of the opening, in red, green and blue."""
    d = np.maximum(-z, 0)
    share = np.clip(d / LENGTH, 0, 1)
    phase = d / 2.5 * (1 + .012 * d) + .42                        # the shock diamonds, further apart than behind smaller engines
    wave = np.cos(2 * np.pi * phase) * np.exp(-d / 11)
    round_ = smooth(d / 5)                                        # downstream the flow has forgotten the exhaust's shape
    wide = WIDE * (1 + .06 * smooth(d / 1.5) - .30 * smooth(d / 9)) * (1 + .03 * wave) * (1 - .55 * share)
    high = HIGH_ * (1 + 1.1 * smooth(d / 5)) * (1 + .07 * wave) * (1 - .45 * share)
    up = y + .010 * d * (1 - share)
    at = np.stack([x * 7 + 8, up * 9 + 20, d * 3.4 - moment * 24.])
    rough = ndimage.map_coordinates(noise, [at[0] % 48, at[1] % 48, at[2] % 96], order=1, mode='grid-wrap')
    # At the opening the corners below are rounded and those above nearly square. The sides lean in towards the bottom.
    lean = 1 - .05 * (1 - round_) * np.clip(1 - up / high, 0, 2)
    power = 2 + np.where(up > 0, 10., 3.) * (1 - round_)
    r = (np.abs(x / (wide * lean)) ** power + np.abs(up / high) ** power) ** (1 / power)
    r = r * (1 + .055 * rough * smooth(d / 2.5 + .1))
    life = np.exp(-(d / (LENGTH * .62)) ** 1.9) * smooth((.95 - z) / .7)
    saw, train = np.abs(2 * (phase % 1) - 1), np.exp(-d / 13)
    # The core is even across the opening, and gathers in the middle further back.
    even = smooth((1.04 - r) / .22) * (1 - smooth(d / 4)) + np.exp(-(r / .62) ** 2) * smooth(d / 4)
    glow = [(even * (1 + .22 * rough * smooth(d / 3)), (.17, .34, 1.25)),
            (smooth((1.02 - (r * 1.25 + saw)) / .42) * train * smooth(d / 1.2 + .2), (2.1, 1.6, 2.1)),        # shock diamonds
            (np.exp(-((r * .95 - saw) / .10) ** 2) * train * (r < 1.05) * smooth(d / 1.2), (.5, .56, .95)),   # and the lines between them
            (np.exp(-((r - .80) / .30) ** 2) * (1 + .42 * rough), (.16, .075, .59)),
            (np.exp(-(r / 1.4) ** 2) * smooth(d / 1.5), (.027, .018, .117)),
            (np.exp(-d / .9) * smooth((1.04 - r) / .25), (1.5, .80, .55))]                                   # hot gas in the opening
    total = sum(np.maximum(g, 0)[..., None] * np.array(c, np.float32) for g, c in glow)
    # It has to be dark at the sides of the box, or the sheets would show their edges.
    edge = 1.
    for v, low, high_ in ((x, LOW[0], HIGH[0]), (y, LOW[1], HIGH[1]), (z, LOW[2], HIGH[2])):
        edge = edge * smooth(np.minimum(v - low, high_ - v) / (.08 * min(1., high_ - low)))
    return (total * (life * edge)[..., None] * 2.1).astype(np.float32)


'''

if __name__ == '__main__':
    from PIL import Image

    target = sys.argv[1]
    sys.path.insert(0, THEIRS)
    import pack
    code = open(os.path.join(THEIRS, 'flame.py')).read()
    line = "if __name__ == '__main__':"
    assert code.count(line) == 1
    with tempfile.TemporaryDirectory() as work:
        ours = os.path.join(work, 'flame.py')
        with open(ours, 'w') as file:
            file.write(code.replace(line, OURS + line))
        subprocess.run([sys.executable, ours, work], check=True)
        f = json.load(open(os.path.join(work, 'flame.json')))
        data = b'NF72' + struct.pack('<3f3f3f3iiif', *f['centre'], *f['low'], *f['high'], *f['counts'], f['side'], f['frames'], f['most'])
        data += struct.pack('<i', len(f['sheets'])) + b''.join(struct.pack('<if4i', *sheet) for sheet in f['sheets'])
        pack.write(os.path.join(target, 'flame-sheets.bin'), data)
        pack.write(os.path.join(target, 'flame.bin'), pack.picture(Image.open(os.path.join(work, 'flame.png'))))
