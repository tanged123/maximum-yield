"""Reads the mod's model files: named sections with points, faces and a hull."""

import os
import struct
import numpy as np

WORK = os.environ['POEING_WORK']
R = WORK + '/'
# model, picture and the height of the ground under the wheels
PL = {
    'e9': dict(bin='eagle.bin', img='eagle.jpg', g=-3.21),
    'p5': dict(bin='neptune.bin', img='neptune.jpg', g=-4.07),
    'yal': dict(bin='shape.bin', img='paint.png', g=-5.8),
}


def load(f):
    b = open(R + f, 'rb').read()
    assert b[:4] == b'YAL1'
    o = 4

    def i32():
        nonlocal o
        v = struct.unpack_from('<i', b, o)[0]
        o += 4
        return v

    n = i32()
    out = {}
    for _ in range(n):
        l = 0
        s = 0
        while 1:
            c = b[o]
            o += 1
            l |= (c & 127) << s
            s += 7
            if c < 128:
                break
        k = b[o : o + l].decode()
        o += l
        m = i32()
        v = np.frombuffer(b, '<f4', m * 8, o).reshape(m, 8)
        o += m * 32
        c = i32()
        ix = np.frombuffer(b, '<i4', c, o).reshape(-1, 3)
        o += c * 4
        c = i32()
        h = np.frombuffer(b, '<f4', c * 3, o).reshape(-1, 3)
        o += c * 12
        c = i32()
        hi = np.frombuffer(b, '<i4', c, o).reshape(-1, 3)
        o += c * 4
        out[k] = (v, ix, h, hi)
    assert o == len(b)
    return out


if __name__ == '__main__':
    for f in sys.argv[1:]:
        d = load(f)
        print('==', f, len(d), sum(len(x[1]) for x in d.values()))
        for k, (v, ix, h, hi) in d.items():
            if k.startswith('$d') and k[2].isdigit():
                continue
            lo = v[:, :3].min(0) if len(v) else [0] * 3
            hi_ = v[:, :3].max(0) if len(v) else [0] * 3
            print(k, len(v), len(ix), np.round(lo, 2), np.round(hi_, 2))
