"""Reads the author's Nightjar out of Boscali Summer: python3 source.py <the mod's BoscaliSummer.Nightjar.MeshRefit resource> writes
$NIGHTJAR_WORK/author.pkl, and raw.npz, the height of its belly every 2 cm, which engines.py grows the new engines out of.

The file is gzipped: hinges, materials, then the meshes with places in 16 bits, normals in two bytes and triangles as differences.
Places are in metres on the aircraft: x right, y up, z ahead."""
import gzip, io, os, pickle, struct, sys
import numba as nb
import numpy as np
from engines import H, WORK, X0, Z0, unit

SKIN = ('Blue titanium', 'Thermal RCC')      # the materials of the hull; the rest is fittings


def normals(two):
    """Directions folded onto a square."""
    x, y = two.reshape(2, -1) / 127.
    z = 1 - abs(x) - abs(y)
    sign = lambda a: np.where(a >= 0, 1, -1)
    return unit(np.stack([np.where(z < 0, (1 - abs(y)) * sign(x), x), np.where(z < 0, (1 - abs(x)) * sign(y), y), z], 1))


def read(path):
    """The hinges by name, the materials (name, linear colour, metal, roughness) and the meshes (part, material, points, normals, triangles)."""
    read = io.BytesIO(gzip.open(path).read()).read
    whole = lambda: struct.unpack('<i', read(4))[0]
    numbers = lambda n: struct.unpack(f'<{n}f', read(4 * n))

    def running():
        value = shift = 0
        while True:
            byte = read(1)[0]
            value |= (byte & 127) << shift
            shift += 7
            if byte < 128:
                return value

    text = lambda: read(running()).decode()
    read(4)
    hinges = {text(): numbers(6) for _ in range(whole())}
    materials = [(text(), numbers(3), *numbers(2)) for _ in range(whole())]
    meshes = []
    for _ in range(whole()):
        name, _, material, corners, count, bounds = text(), read(1), read(1)[0], whole(), whole(), numbers(6)
        points = np.stack([np.frombuffer(read(2 * corners), '<u2') for _ in range(3)], 1) / 65535 * bounds[3:] + bounds[:3]
        n = normals(np.frombuffer(read(2 * corners), 'i1'))
        steps = np.array([running() for _ in range(count)])
        meshes.append((name, materials[material][0], points, n, np.cumsum((steps >> 1) ^ -(steps & 1)).reshape(-1, 3)))
    return hinges, materials, meshes


@nb.njit
def lower(triangles, belly):
    rows, columns = belly.shape
    for t in triangles:
        x, z = (t[:, 0] - X0) / H - .5, (t[:, 2] - Z0) / H - .5
        d = (z[1] - z[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (z[0] - z[2])
        if abs(d) < 1e-7:
            continue
        for r in range(max(0, int(z.min())), min(rows - 1, int(z.max()) + 1) + 1):
            for c in range(max(0, int(x.min())), min(columns - 1, int(x.max()) + 1) + 1):
                a = ((z[1] - z[2]) * (c - x[2]) + (x[2] - x[1]) * (r - z[2])) / d
                b = ((z[2] - z[0]) * (c - x[2]) + (x[0] - x[2]) * (r - z[2])) / d
                if min(a, b, 1 - a - b) >= -1e-3:
                    belly[r, c] = min(belly[r, c], a * t[0, 1] + b * t[1, 1] + (1 - a - b) * t[2, 1])


if __name__ == '__main__':
    author = read(sys.argv[1])
    os.makedirs(WORK, exist_ok=True)
    pickle.dump(author, open(f'{WORK}/author.pkl', 'wb'))
    belly = np.full((1080, 640), 9.)
    for name, material, points, _, triangles in author[2]:
        if material in SKIN and not any(word in name for word in ('@', '|', '#', 'amage', 'Gear_', 'Booster', 'elevator')):
            lower(points[triangles], belly)
    # The two sides are the same but for a few millimetres.
    np.savez(f'{WORK}/raw.npz', lo=np.minimum(belly, belly[:, ::-1]))
