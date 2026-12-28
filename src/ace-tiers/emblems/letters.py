"""Packs the letters that the plugin sews on emblems into ../fonts/patch-letters.bin.gz.

Usage: letters.py [out]
Every letter is a small picture of distances to its outline, so the plugin can draw it sharp at any size and with a border.
The file: number of fonts and of letters, then for each font and letter its code, width, step to the next one (in 1/64 of a
capital's height) and pixels. All pictures are ABOVE + HEIGHT + BELOW high; PatchLetters in ../PatchArt.cs has the same numbers.
A pixel of 128 is on the outline; each step is 1/16 of a pixel, higher inside. Needs numpy and Pillow.
"""
import gzip
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from lettering import PACKED, capital, load

HERE = Path(__file__).parent
LETTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'-.&"
HEIGHT = 64      # Pixels from the top of a capital to its foot.
MARGIN = 8       # Pixels on each side of a letter, for the border.
ABOVE = 28       # Pixels over a capital: some letters have a longer stem,
BELOW = 40       # and some a tail.
FINE = 4         # Drawn this much larger first.


def distance(inside):
    """Distance from every pixel to the nearest one that is set, looking no further than the margin."""
    reach = (MARGIN + 1) * FINE
    best = np.where(inside, 0.0, reach * reach)
    for axis in (0, 1):  # First along the columns, then along the rows.
        room = [(0, 0), (0, 0)]
        room[axis] = (reach, reach)
        padded = np.pad(best, room, constant_values=reach * reach)
        near = [np.take(padded, range(reach + off, reach + off + inside.shape[axis]), axis) + off * off for off in range(-reach, reach + 1)]
        best = np.minimum(best, np.min(near, 0))
    return np.sqrt(best)


def picture(font, letter):
    """The letter's width with its margins, its step and its distances."""
    step = font.getlength(letter)
    wide = max(round(step / FINE), -(-font.getbbox(letter, anchor="ls")[2] // FINE)) + 2 * MARGIN
    high = ABOVE + HEIGHT + BELOW
    sheet = Image.new("L", (wide * FINE, high * FINE))
    ImageDraw.Draw(sheet).text((MARGIN * FINE, (ABOVE + HEIGHT) * FINE), letter, fill=255, font=font, anchor="ls")
    inside = np.asarray(sheet) > 127
    far = (distance(~inside) - distance(inside)) / FINE
    small = far.reshape(high, FINE, wide, FINE).mean((1, 3))
    return wide, round(step / FINE), np.clip(128 + 16 * small, 0, 255).round().astype(np.uint8)


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE.parent / "fonts" / "patch-letters.bin.gz"
    data = bytearray(struct.pack("<BB", len(PACKED), len(LETTERS)))
    for name in PACKED:
        font = load(name, round(HEIGHT * FINE / capital(name)))
        for letter in LETTERS:
            wide, step, pixels = picture(font, letter)
            data += struct.pack("<HBB", ord(letter), wide, step) + pixels.tobytes()
    out.write_bytes(gzip.compress(bytes(data), mtime=0))


if __name__ == "__main__":
    main()
