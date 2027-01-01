"""The Cordium exhaust: python3 flame.py <folder> writes flame.bin and flame-sheets.bin there.

It is cut into sheets the way the FR-88's flame is (src/peregrine/model/flame.py explains it), but has a shape of its own: `light` below is
a round amber jet with a train of shock diamonds, two bright strands that wind around its core, and a few sparks carried along in it.
The engines and the lift jets all show this one flame, at their own size, length and brightness (see Jets.cs)."""
import json
import os
import struct
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
THEIRS = os.path.join(HERE, '..', '..', 'peregrine', 'model')

# What replaces the FR-88's shape. The middle of the nozzle's mouth is the origin, z points forward, in metres.
OURS = '''
CENTRE_X = CENTRE_Y = CENTRE_Z = 0.
MOUTH, LENGTH = .46, 17.                         # the nozzle's radius, and how far the flame reaches
LOW, HIGH = np.array([-.95, -.95, -18.]), np.array([.95, .95, .7])
SHEETS, PIXELS = (11, 11, 70), (56, 56, 504)


def light(x, y, z, moment, noise):
    """Light per metre at points relative to the middle of the mouth, in red, green and blue."""
    d = np.maximum(-z, 0)
    share = np.clip(d / LENGTH, 0, 1)
    phase = d / 1.55 * (1 - .010 * d) + .40                       # the shock diamonds
    train = np.exp(-d / 7.5)
    wave = np.cos(2 * np.pi * phase) * train
    at = np.stack([x * 11 + 8, y * 11 + 20, d * 4.2 - moment * 24.])
    rough = ndimage.map_coordinates(noise, [at[0] % 48, at[1] % 48, at[2] % 96], order=1, mode='grid-wrap')
    wide = MOUTH * (.97 + .10 * smooth(d / 1.2) + .07 * wave) * (1 - .50 * share)
    across = np.hypot(x, y)
    r = across / wide * (1 + .07 * rough * smooth(d / 2.5))
    life = np.exp(-(d / (LENGTH * .58)) ** 1.8) * smooth((.62 - z) / .6)
    saw = np.abs(2 * (phase % 1) - 1)
    # Two strands wind around the core. They turn by a quarter of their way from one moment to the next.
    turn = np.arctan2(y, x) - 1.9 * d - moment * np.pi / 4
    strand = np.exp(-((r - .60) / .15) ** 2) * np.clip(np.cos(2 * turn), 0, 1) ** 5 * smooth(d / 1.0) * np.exp(-d / 6.)
    sparks = ndimage.map_coordinates(noise, [(x * 46 + 5) % 48, (y * 46 + 31) % 48, (d * 5.5 - moment * 24.) % 96], order=1, mode='grid-wrap')
    sparks = smooth((sparks - 2.35) / .7) * smooth(d / 2.5) * (r < 1.25)
    glow = [(np.exp(-(r / .60) ** 2) * (1 + .20 * rough * smooth(d / 3)), (1.55, .44, .030)),
            (smooth((1.0 - (r * 1.3 + saw)) / .42) * train * smooth(d / .5 + .2), (3.2, 1.65, .42)),        # shock diamonds
            (np.exp(-((r * .95 - saw) / .10) ** 2) * train * (r < 1.05) * smooth(d / .8), (1.2, .46, .08)),   # and the lines between them
            (strand, (2.6, 1.05, .20)),
            (np.exp(-((r - .82) / .26) ** 2) * (1 + .40 * rough), (.80, .13, .006)),
            (np.exp(-(r / 1.45) ** 2) * smooth(d / 1.), (.095, .020, .004)),
            (sparks, (2.6, 1.15, .32)),
            (np.exp(-d / .55) * smooth((1.03 - across / MOUTH) / .25), (1.7, .95, .36))]                     # hot gas in the mouth
    total = sum(np.maximum(g, 0)[..., None] * np.array(c, np.float32) for g, c in glow)
    # It has to be dark at the sides of the box, or the sheets would show their edges.
    edge = smooth((.95 - np.maximum(np.abs(x), np.abs(y))) / .12) * smooth((z - LOW[2]) / 1.) * smooth((HIGH[2] - z) / .1)
    return (total * (life * edge)[..., None] * .95).astype(np.float32)


'''


def code():
    """The FR-88's script with our flame in it."""
    text = open(os.path.join(THEIRS, 'flame.py')).read()
    line = "if __name__ == '__main__':"
    assert text.count(line) == 1
    return text.replace(line, OURS + line)


if __name__ == '__main__':
    from PIL import Image

    target = sys.argv[1]
    sys.path.insert(0, THEIRS)
    import pack
    with tempfile.TemporaryDirectory() as work:
        ours = os.path.join(work, 'flame.py')
        with open(ours, 'w') as file:
            file.write(code())
        subprocess.run([sys.executable, ours, work], check=True)
        f = json.load(open(os.path.join(work, 'flame.json')))
        data = b'MK1F' + struct.pack('<3f3f3f3iiif', *f['centre'], *f['low'], *f['high'], *f['counts'], f['side'], f['frames'], f['most'])
        data += struct.pack('<i', len(f['sheets'])) + b''.join(struct.pack('<if4i', *sheet) for sheet in f['sheets'])
        pack.write(os.path.join(target, 'flame-sheets.bin'), data)
        pack.write(os.path.join(target, 'flame.bin'), pack.picture(Image.open(os.path.join(work, 'flame.png'))))
