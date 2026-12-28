"""Packs the letters that the plugin sews on emblems into ../fonts/patch-letters.bin.gz.

Usage: letters.py [out]
Every letter is a small picture of distances to its outline, so the plugin can draw it sharp at any size and with a border.
The file: letter height, then for each letter its code, width, step to the next one (in 1/64 of a letter's height) and pixels.
A pixel of 128 is on the outline; each step is 1/16 of a pixel, higher inside. Needs numpy and Pillow.
"""
import gzip
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).parent
LETTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'-.&"
HEIGHT = 64      # Pixels from the top of a capital to its foot.
MARGIN = 8       # Pixels round each letter, for the border.
FINE = 4         # Drawn this much larger first.


def distance(inside):
    """Distance from every pixel to the nearest one that is set, looking no further than the margin."""
    reach = (MARGIN + 1) * FINE
    padded = np.pad(inside, reach)
    rows, columns = inside.shape
    best = np.full(inside.shape, float(reach * reach))
    for down in range(-reach, reach + 1):
        for right in range(-reach, reach + 1):
            far = down * down + right * right
            if far < reach * reach:
                near = padded[reach + down:reach + down + rows, reach + right:reach + right + columns]
                best = np.where(near & (far < best), far, best)
    return np.sqrt(best)


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE.parent / "fonts" / "patch-letters.bin.gz"
    font = ImageFont.truetype(str(HERE / "Graduate-Regular.ttf"), 1000)
    capital = font.getbbox("H", anchor="ls")
    font = ImageFont.truetype(str(HERE / "Graduate-Regular.ttf"), round(1000 * HEIGHT * FINE / -capital[1]))
    data = bytearray(struct.pack("<BB", HEIGHT + 2 * MARGIN, len(LETTERS)))
    for letter in LETTERS:
        step = font.getlength(letter)
        wide = round(step / FINE) + 2 * MARGIN
        sheet = Image.new("L", (wide * FINE, (HEIGHT + 2 * MARGIN) * FINE))
        ImageDraw.Draw(sheet).text((MARGIN * FINE, (MARGIN + HEIGHT) * FINE), letter, fill=255, font=font, anchor="ls")
        inside = np.asarray(sheet) > 127
        far = (distance(~inside) - distance(inside)) / FINE
        small = far.reshape(HEIGHT + 2 * MARGIN, FINE, wide, FINE).mean((1, 3))
        data += struct.pack("<HBB", ord(letter), wide, round(step / FINE))
        data += np.clip(128 + 16 * small, 0, 255).round().astype(np.uint8).tobytes()
    out.write_bytes(gzip.compress(bytes(data), mtime=0))


if __name__ == "__main__":
    main()
