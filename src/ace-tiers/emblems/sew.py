"""Turns a flat drawing into thread: a few plain colours with smooth edges, each filled with stitches in its own direction.

Usage: sew.py <drawing.png> <name in patches.json> <out.png>
The squadron's "threads" in patches.json are the only colours that stay; the first is the cloth. Where the drawing's colours
are other ones, "drawn" names them in the same order. "place" scales the drawing and moves it right and down (in pixels of the
patch) where the frame would cut something off. Needs numpy and Pillow.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).parent
SIZE = 1024
SMOOTH = 5.0        # Pixels: shapes thinner than about this disappear. "smooth" in patches.json is for one emblem.
SMALLEST = 260      # Pixels: smaller patches of a colour join what is round them.
STITCH = 7.0        # Pixels from thread to thread.


def blur(mask, radius):
    picture = Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8))
    return np.asarray(picture.filter(ImageFilter.GaussianBlur(radius)), np.float32) / 255


def rgb(colours):
    return [np.array([int(c[i:i + 2], 16) for i in (1, 3, 5)], np.float32) for c in colours]


def placed(drawing, cloth, zoom, right, down):
    size = round(SIZE * zoom)
    sheet = Image.new("RGB", (SIZE, SIZE), tuple(int(v) for v in cloth))
    sheet.paste(drawing.resize((size, size), Image.LANCZOS), ((SIZE - size) // 2 + right, (SIZE - size) // 2 + down))
    return np.asarray(sheet, np.float32)


def colours_of(drawing, drawn, smooth):
    """The nearest of the colours for every pixel, with smooth borders between them."""
    near = np.stack([np.square(drawing - c).sum(2) for c in drawn]).argmin(0)
    return np.stack([blur(near == i, smooth) for i in range(len(drawn))]).argmax(0)


def pieces(labels):
    """Numbers every connected area. Passes the lowest number along rows and columns until nothing changes."""
    ids = np.arange(labels.size).reshape(labels.shape)
    same_down, same_right = labels[1:] == labels[:-1], labels[:, 1:] == labels[:, :-1]
    parent = ids.ravel().copy()

    def join(a, b):
        nonlocal parent
        while len(a):
            a, b = parent[a], parent[b]
            keep = a != b
            a, b = a[keep], b[keep]
            np.minimum.at(parent, np.maximum(a, b), np.minimum(a, b))
            while True:
                up = parent[parent]
                if np.array_equal(up, parent):
                    break
                parent = up

    join(ids[1:][same_down], ids[:-1][same_down])
    join(ids[:, 1:][same_right], ids[:, :-1][same_right])
    return parent.reshape(labels.shape)


def without_specks(labels, count):
    ids = pieces(labels)
    small = np.bincount(ids.ravel(), minlength=ids.size)[ids] < SMALLEST
    if not small.any():
        return labels
    votes = np.stack([blur((labels == i) & ~small, 14) for i in range(count)])
    return np.where(small, votes.argmax(0), labels)


def stitched(labels, threads):
    """Fills each colour with thread and raises it a little at its edge."""
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    out = np.zeros((SIZE, SIZE, 3), np.float32)
    for i, thread in enumerate(threads):
        mask = blur(labels == i, 0.8)
        turn = math.radians(20 + 47 * i)
        across, along = x * math.cos(turn) + y * math.sin(turn), y * math.cos(turn) - x * math.sin(turn)
        row = np.floor(across / STITCH)
        shade = 0.10 * np.sin(2 * math.pi * across / STITCH)
        shade -= 0.13 * (np.mod(along + row * 17, 46) < 2.5)      # Where one stitch ends and the next begins.
        if i == 0:
            shade *= 0.6
        else:
            shade += 0.05 * np.sin(row * 12.9898)                 # No two threads take the light alike.
        soft = blur(labels == i, 5)
        light = 0.5 * (np.roll(soft, (-4, -4), (0, 1)) - np.roll(soft, (4, 4), (0, 1)))
        out += mask[..., None] * thread * (1 + shade + (light if i else 0))[..., None]
    return out


def main():
    drawing, name, out = sys.argv[1:4]
    spec = json.loads((HERE / "patches.json").read_text())[name]
    threads, drawn = rgb(spec["threads"]), rgb(spec.get("drawn", spec["threads"]))
    picture = placed(Image.open(drawing).convert("RGB"), drawn[0], *spec.get("place", (1, 0, 0)))
    labels = without_specks(colours_of(picture, drawn, spec.get("smooth", SMOOTH)), len(drawn))
    Image.fromarray(np.clip(stitched(labels, threads), 0, 255).astype(np.uint8)).save(out)


if __name__ == "__main__":
    main()
