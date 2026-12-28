"""What the models of aircraft have in common on their way into a plugin's files: corners, levels of detail and pictures. A mesh is
four arrays: places, normals and places in the picture for each corner, and triangles. See black-widow/Model.cs for the reading side."""
import ctypes, struct
import etcpak
import meshoptimizer
import numpy as np
from PIL import Image


def picture(image):
    """As pack.texture does, but BC7, which keeps smooth paint free of coloured blocks."""
    size, data = image.width, b''
    image = image.transpose(Image.FLIP_TOP_BOTTOM)
    w = size
    while w >= 1:
        small = np.asarray(image if w == size else image.resize((w, w), Image.BOX))
        if w < 4:
            small = np.tile(small[:1, :1], (4, 4, 1))
        data += etcpak.compress_bc7(np.ascontiguousarray(small).tobytes(), max(w, 4), max(w, 4), None)
        w //= 2
    return struct.pack('<BHI', 7, size, len(data)) + data


def tangents(v, n, uv, t):
    """Along the picture's x on each corner, and which way its y goes. Corners where mirrored halves meet must be apart already."""
    a, b = v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]
    c, d = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]
    area = c[:, 0] * d[:, 1] - d[:, 0] * c[:, 1]
    turn = np.where(area < 0, -1., 1.)[:, None]
    along, up = (a * d[:, 1:] - b * c[:, 1:]) * turn, (b * c[:, :1] - a * d[:, :1]) * turn
    x, y = np.zeros_like(v), np.zeros_like(v)
    for k in range(3):
        np.add.at(x, t[:, k], along)
        np.add.at(y, t[:, k], up)
    x -= n * (x * n).sum(1, keepdims=True)
    size = np.linalg.norm(x, axis=1, keepdims=True)
    spare = np.cross(n, np.where(np.abs(n[:, 1:2]) < .9, [[0, 1, 0]], [[1, 0, 0]]))
    x = np.where(size > 1e-12, x / np.maximum(size, 1e-12), spare / np.maximum(np.linalg.norm(spare, axis=1, keepdims=True), 1e-9))
    return np.c_[x, np.where((np.cross(n, x) * y).sum(1) < 0, -1., 1.)]


def tidy(v, n, uv, t):
    """Shares equal corners, but keeps those apart where the picture is mirrored, and drops triangles without a face."""
    a, b = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]
    hand = np.repeat(a[:, 0] * b[:, 1] - b[:, 0] * a[:, 1] < 0, 3)
    corners = np.c_[v[t.ravel()], n[t.ravel()], uv[t.ravel()]]
    _, first, index = np.unique(np.c_[corners[:, :3].round(4), corners[:, 3:6].round(2), corners[:, 6:].round(5), hand], axis=0, return_index=True, return_inverse=True)
    t = index.reshape(-1, 3)
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    used, t = np.unique(t, return_inverse=True)
    corners = corners[first][used]
    return corners[:, :3], corners[:, 3:6], corners[:, 6:], t.reshape(-1, 3)


def simpler(v, n, uv, t, error, keep_rim=False):
    """For far away: fewer triangles, no further than `error` metres off. With keep_rim, open edges stay as they are, so that the light
    doesn't shine through between two parts that meet there."""
    floats, whole, size = ctypes.POINTER(ctypes.c_float), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t
    # The wrapper leaves out what the function takes, and without that ctypes passes sizes and fractions wrongly.
    function = meshoptimizer.simplifier.lib.meshopt_simplifyWithAttributes
    function.argtypes = [whole, whole, size, floats, size, size, floats, size, floats, size, ctypes.POINTER(ctypes.c_ubyte), size, ctypes.c_float, ctypes.c_uint, floats]
    function.restype = size
    index, out = t.ravel().astype('u4'), np.zeros(t.size, 'u4')
    looks = np.ascontiguousarray(np.c_[n, uv], 'f4')
    count = meshoptimizer.simplify_with_attributes(out, index, np.ascontiguousarray(v, 'f4'), looks, np.array([.004, .004, .004, .1, .1], 'f4'),
                                                   target_index_count=0, target_error=error, options=meshoptimizer.SIMPLIFY_ERROR_ABSOLUTE | (meshoptimizer.SIMPLIFY_LOCK_BORDER if keep_rim else 0))
    used, t = np.unique(out[:count], return_inverse=True)
    return v[used], n[used], uv[used], t.reshape(-1, 3)


def text(s):
    return struct.pack('<B', len(s)) + s.encode()


def shape(v, n, uv, t):
    assert len(v) < 65536
    return struct.pack('<ii', len(v), t.size) + np.c_[v, n, uv, tangents(v, n, uv, t)].astype('<f4').tobytes() + t.astype('<u2').tobytes()
