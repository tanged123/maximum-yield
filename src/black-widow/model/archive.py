"""Reads the model inside the mod: python3 -c "import archive; archive.extract(<the mod's DLL>)" unpacks it into $WIDOW_WORK.

Everything after `actor` is in the game's axes and metres: x right, y up, z ahead, triangles clockwise seen from outside."""
import gzip, os, struct
import numpy as np

WORK = os.environ['WIDOW_WORK']
SCALE = 9.994672861797913       # the mod stretches its model to 20.54 m
SHIFT = np.array([0, 0, -.30])  # puts wheels, wings and cockpit where the KR-67 has its own


def extract(dll):
    """The mod's files are .NET resources: a length and then the bytes. Finds them by how they begin."""
    data = open(dll, 'rb').read()
    pictures = []
    at = 0
    while True:
        gz, png = data.find(b'\x1f\x8b\x08', at), data.find(b'\x89PNG\r\n\x1a\n', at)
        found = min((i for i in (gz, png) if i >= 0), default=-1)
        if found < 4:
            break
        size, = struct.unpack_from('<I', data, found - 4)
        at = found + 4
        if size < 1000 or found + size > len(data):
            continue
        body = data[found:found + size]
        if found == gz:
            try:
                body = gzip.decompress(body)
            except (OSError, EOFError):
                continue
            if body[:7] == b'YF23ARC':
                open(f'{WORK}/airframe.arc', 'wb').write(body)
        else:
            pictures.append(body)
        at = found + size
    for i, body in enumerate(pictures):
        open(f'{WORK}/picture{i}.png', 'wb').write(body)
    print('unpacked', len(pictures), 'pictures')


class _Reader:
    def __init__(self, data):
        self.data, self.at = data, 8

    def numbers(self, form):
        values = struct.unpack_from('<' + form, self.data, self.at)
        self.at += struct.calcsize('<' + form)
        return values

    def number(self):
        return self.numbers('i')[0]

    def text(self):
        size = self.data[self.at]
        self.at += 1 + size
        return self.data[self.at - size:self.at].decode()

    def floats(self, rows, columns):
        values = np.frombuffer(self.data, '<f4', rows * columns, self.at).reshape(rows, columns).astype('f8')
        self.at += rows * columns * 4
        return values


def _mesh(data):
    assert data[:8] == b'YF23MESH'
    _, count, corners = struct.unpack_from('<iii', data, 9)
    points = np.frombuffer(data, '<f4', count * 8, 21).astype('f8')
    v, n, uv = points[:count * 3].reshape(-1, 3), points[count * 3:count * 6].reshape(-1, 3), points[count * 6:].reshape(-1, 2)
    return v, n, uv * [1, -1] + [0, 1], np.frombuffer(data, '<i4', corners, 21 + count * 32).reshape(-1, 3)


def load():
    r = _Reader(open(f'{WORK}/airframe.arc', 'rb').read())
    _, count = r.numbers('ii')
    actors = {}
    for _ in range(count):
        name, pivots, parts, clips = r.text(), [], [], {}
        for _ in range(r.number()):
            pivot, parent, place = r.text(), r.number(), r.numbers('10f')
            pivots.append(dict(name=pivot, parent=parent, at=np.array(place[:3]), turn=np.array(place[3:7]), size=np.array(place[7:])))
        for _ in range(r.number()):
            part, pivot, material, size = r.text(), r.number(), r.text(), r.number()
            parts.append(dict(name=part, pivot=pivot, material=material, mesh=_mesh(r.data[r.at:r.at + size])))
            r.at += size
        for _ in range(r.number()):
            clip, (frames, tracks) = r.text(), r.numbers('ii')
            clips[clip] = {r.number(): (r.floats(frames, 3), r.floats(frames, 4)) for _ in range(tracks)}
        actors[name] = dict(pivots=pivots, parts=parts, clip=next(iter(clips.values()), {}))
    return actors


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


# From the model's axes (ahead, up, right; units) to the game's.
AXES = np.eye(4)
AXES[:3, :3] = np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]]) * SCALE
AXES[:3, 3] = SHIFT


def poses(actor, frame):
    """Where each pivot is at a frame of the actor's animation, from the pivot's own axes to the game's."""
    out = []
    for i, p in enumerate(actor['pivots']):
        at, turn = p['at'], p['turn']
        if i in actor['clip']:
            places, turns = actor['clip'][i]
            a = int(frame)
            b, f = min(a + 1, len(places) - 1), frame - a
            at = places[a] * (1 - f) + places[b] * f
            turn = turns[a] * (1 - f) + turns[b] * f * (1 if turns[a] @ turns[b] >= 0 else -1)
            turn = turn / np.linalg.norm(turn)
        m = np.eye(4)
        m[:3, :3] = matrix(turn) * p['size']
        m[:3, 3] = at
        out.append(m if p['parent'] < 0 else out[p['parent']] @ m)
    return [AXES @ m for m in out]


def parts(actor, frame):
    """All parts in place: name, material, points, normals, uv, triangles."""
    at = poses(actor, frame)
    for p in actor['parts']:
        m = at[p['pivot']] if p['pivot'] >= 0 else AXES
        v, n, uv, t = p['mesh']
        n = n @ np.linalg.inv(m[:3, :3])
        yield p['name'], p['material'], v @ m[:3, :3].T + m[:3, 3], n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), uv, t[:, ::-1]
