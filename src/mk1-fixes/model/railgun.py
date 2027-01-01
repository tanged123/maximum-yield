"""Paints the Mk.1's railgun. The author's picture of it is almost black, on a surface as smooth as a mirror.

railgun.py <folder with the author's Gunpod_RAIL pictures> <folder for ours> [folder for the plugin's files]
His picture says what is armour, rail, fin and line. The colours, the metal and the gloss are ours. No lettering. The pictures
made from his don't belong in the public repository.
"""
import sys

import cv2
import numpy as np
from PIL import Image

SIZE = 1024
LOGOS = (300, 625, 360, 685), (412, 832, 462, 892), (190, 558, 212, 584), (62, 934, 84, 958)     # x and y of his letters, of 1000


def smooth(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def read(folder, name):
    return np.asarray(Image.open(f'{folder}/Gunpod_RAIL_{name}.png').convert('RGBA').resize((SIZE, SIZE)), np.float32) / 255


def without_letters(tone):
    """The letters are much brighter than the armour below them, which the picture is filled up with."""
    out = (np.clip(tone * 3, 0, 1) * 255).astype(np.uint8)
    mask = np.zeros_like(out)
    for x0, y0, x1, y1 in LOGOS:
        x0, y0, x1, y1 = (round(v * SIZE / 1000) for v in (x0, y0, x1, y1))
        mask[y0:y1, x0:x1] = (tone[y0:y1, x0:x1] > .24) * 255
    mask = cv2.dilate(mask, np.ones((5, 5), np.uint8))
    return cv2.inpaint(out, mask, 5, cv2.INPAINT_TELEA) / 255 / 3


def paint(source):
    colour = read(source, 'DefaultMaterial_BaseColor')[..., :3]
    openness, rough, _ = np.moveaxis(read(source, 'DefaultMaterial_OcclusionRoughnessMetallic')[..., :3], -1, 0)
    top = colour.max(-1)
    orange = smooth(.45, .75, (top - colour.min(-1)) / np.maximum(top, .02)) * smooth(.06, .14, top)
    tone = without_letters(colour.mean(-1))
    fin = smooth(.30, .42, tone) * (1 - orange)
    armour = smooth(.045, .10, tone) * (1 - fin) * (1 - orange)
    # Thin lines stay a line of colour. The long orange strips on the rails would be the loudest thing on the aircraft: they become bare metal.
    wide = cv2.dilate(cv2.erode((orange > .5).astype(np.uint8), np.ones((1, 13), np.uint8)), np.ones((1, 21), np.uint8)).astype(np.float32)
    line, strip = orange * (1 - wide), orange * wide

    layers = (  # weight, colour, metal, gloss
        (np.ones_like(tone), (.165, .170, .182), .50, .38),      # inside and between the rails: dark metal, not a hole
        (armour, (.405, .420, .440), .22, .42),                  # the housing, near the grey of the hull's lower side
        (fin, (.540, .505, .455), .85, .50),                     # cooling fins of warm bare metal
        (strip, (.460, .395, .325), .90, .55),                   # contact strips, tinted by heat
        (line, (.780, .360, .080), .05, .40),
    )
    out, metal, gloss = np.zeros(tone.shape + (3,)), np.zeros_like(tone), np.zeros_like(tone)
    for weight, c, m, g in layers:
        out += (np.array(c) - out) * weight[..., None]
        metal += (m - metal) * weight
        gloss += (g - gloss) * weight
    # His light and dark edges stay as light wear, and hollows are darker.
    soft = cv2.GaussianBlur(tone, (0, 0), 12)
    out *= (1 + np.clip((tone - soft) * 1.6, -.14, .16) * armour)[..., None]
    out *= (.68 + .32 * smooth(.15, .95, openness))[..., None]
    gloss *= .85 + .15 * smooth(.95, .55, rough)
    return np.clip(out, 0, 1), metal, np.clip(gloss, 0, 1), openness


def main(source, folder, files=None):
    colour, metal, gloss, openness = paint(source)
    byte = lambda a: np.round(np.clip(a, 0, 1) * 255).astype(np.uint8)
    zero = np.zeros_like(metal)
    pictures = {
        'rail_colour': Image.fromarray(byte(colour)),
        'rail_gloss': Image.fromarray(byte(np.dstack([metal, zero, zero, gloss])), 'RGBA'),
        'rail_shade': Image.fromarray(byte(.45 + .55 * np.dstack([openness] * 3))),
        # His seams and edges: x is in the alpha already, y in the green, as the game wants it.
        'rail_relief': Image.fromarray(byte(read(source, 'DefaultMaterial_Normal')), 'RGBA'),
    }
    for name, picture in pictures.items():
        picture.save(f'{folder}/{name}.png')
        if files:
            from export import packed, write
            write(f'{files}/{name}.bin', packed(picture))


if __name__ == '__main__':
    main(*sys.argv[1:])
