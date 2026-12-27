"""Seamless noise and small image helpers for the painted sheets."""
import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter


def cloud(h, w, cells, seed, octaves=4):
    """Soft noise around 0, about -1 to 1. cells: how many blobs (down, across) the largest octave has."""
    r, out, amp = np.random.default_rng(seed), np.zeros((h, w), np.float32), 1.0
    for o in range(octaves):
        a, b = max(1, int(cells[0] * 2 ** o)), max(1, int(cells[1] * 2 ** o))
        g = np.tile(r.normal(size=(min(a, h), min(b, w))).astype(np.float32), (3, 3))
        big = Image.fromarray(g).resize((w * 3, h * 3), Image.BICUBIC) if h * w < 300000 else None
        if big is None:                      # large sheets: draw at a quarter of the size
            q = Image.fromarray(g).resize((w * 3 // 4, h * 3 // 4), Image.BICUBIC).crop((w // 4, h // 4, w // 2, h // 2))
            out += amp * np.asarray(q.resize((w, h), Image.BICUBIC))
        else:
            out += amp * np.asarray(big.crop((w, h, 2 * w, 2 * h)))
        amp *= .55
    return out / 1.6


def blur(a, radius):
    size = 2 * radius + 1
    return uniform_filter(uniform_filter(a.astype(np.float32), size), size)


def relief(height, strength):
    """A normal map (red x to the right, green y up) from heights in pixels."""
    gy, gx = np.gradient(height.astype(np.float32) * strength)
    n = np.dstack([-gx, gy, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(np.round((n * .5 + .5) * 255).astype(np.uint8), "RGB")


def rgb(a):
    return Image.fromarray(np.clip(np.round(a), 0, 255).astype(np.uint8))


def step(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)
