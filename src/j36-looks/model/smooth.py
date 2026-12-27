"""Makes the J-36's smoother surface: python3 -I smooth.py <the mod's .nobp file> <output folder>

The mod's pictures all show rows of rivets, bolted panels and zigzag joints. On the outer skin this keeps the curved shape, the long
seams (fainter) and the toothed ends of the belly bays, and evens out the rest. Camouflage, badges and lettering stay. So do the bays,
the landing gear and all other parts that share the pictures.
Writes one .bin file per picture, as src/shared/PackedPicture.cs reads it, and the same as .png to look at.
"""
import gzip
import struct
import sys
import cv2
import etcpak
import numpy as np
import UnityPy
from PIL import Image

SEAM_RELIEF, SEAM_SHADE = .55, .45   # what is left of the mod's depth and darkness
# Places are in points of the 2048 picture: left, top, right, bottom.
# The mod's pictures and what the plugin calls ours. Colours of the two liveries last.
PICTURES = {'BaseNormal': 'relief', 'AO': 'shade', 'MetallicSmoothness': 'gloss', 'BaseColor': 'colour', 'Mix2_BaseColor': 'colour2'}
# The grey radome from above and below, which has another colour than the rest of the skin.
RADOME = [(1690, 1190, 1865, 1370), (1090, 1650, 1310, 1810)]
# The short teeth at the ends of the belly bays.
TOOTHED_ENDS = [(495, 503, 930, 535), (495, 712, 930, 775), (630, 850, 775, 885)]


def blur(a, size): return cv2.GaussianBlur(a, (0, 0), size)
def ramp(low, high, a):
    t = np.clip((a - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def seams(dark, length=17, least=170):
    """Drawn lines, 0 to 1. A row of dots is no line, and neither is a wide shadow."""
    q = (np.clip(dark, 0, 1) * 255).astype('u1')
    best = np.zeros_like(q)
    for angle in np.radians(np.arange(0, 180, 11.25)):
        line, c = np.zeros((length, length), 'u1'), length // 2
        dx, dy = np.cos(angle) * c, np.sin(angle) * c
        cv2.line(line, (round(c - dx), round(c - dy)), (round(c + dx), round(c + dy)), 1, 1)
        best = np.maximum(best, cv2.morphologyEx(q, cv2.MORPH_OPEN, line))
    best = cv2.subtract(best, cv2.morphologyEx(best, cv2.MORPH_OPEN, np.ones((13, 13), 'u1')))
    return large(best, 8, lambda s: np.hypot(s[:, 2], s[:, 3]) >= least)


def large(q, floor, wanted, reach=3):
    """Only the connected pieces that are wanted."""
    on = cv2.dilate((q > floor).astype('u1'), np.ones((reach, reach), 'u1'))
    _, label, stats, _ = cv2.connectedComponentsWithStats(on, connectivity=8)
    keep = wanted(stats)
    keep[0] = False
    return (q * keep[label]).astype('f4') / 255


def read(path):
    wanted = {f'J36_Skin_{name}_2K': name for name in PICTURES}
    found = {}
    for item in UnityPy.load(path).objects:
        if item.type.name == 'Texture2D' and (texture := item.read()).m_Name in wanted:
            found[wanted[texture.m_Name]] = np.asarray(texture.image.convert('RGBA'))
    missing = set(PICTURES) - set(found)
    if missing: sys.exit(f'not in the file: {", ".join(sorted(missing))}')
    return found


def write(image, path):
    """Block-compressed with every smaller size, bottom row first as Unity wants it."""
    image.save(path + '.png')
    image, data, size = image.transpose(Image.FLIP_TOP_BOTTOM), b'', image.width
    for width in (size >> level for level in range(size.bit_length())):
        small = np.asarray(image if width == size else image.resize((width, width), Image.BOX))
        if width < 4: small = np.tile(small[:1, :1], (4, 4, 1))
        side = max(width, 4)
        data += etcpak.compress_bc7(np.ascontiguousarray(small).tobytes(), side, side, None)
    with open(path + '.bin', 'wb') as file:
        file.write(gzip.compress(struct.pack('<BHI', 7, size, len(data)) + data, 6, mtime=0))


def main(source, target):
    old = read(source)
    ao = old['AO'][..., 0].astype('f4') / 255
    flat = cv2.morphologyEx(ao, cv2.MORPH_CLOSE, np.ones((17, 17), 'u1'))   # shade without lines and rivets

    # The outer skin is grey to blue-grey and in the open. Primer is beige, the bays are brown and dark.
    c = old['Mix2_BaseColor'][..., :3].astype('f4') / 255
    cool = ((c[..., 2] >= c[..., 0] - .012) & (c @ np.array([.3, .59, .11], 'f4') < .55)).astype('f4')
    for left, top, right, bottom in RADOME: cool[top:bottom, left:right] = np.maximum(cool, np.ptp(c, 2) < .035)[top:bottom, left:right]
    cool = cv2.morphologyEx(cv2.morphologyEx(cool, cv2.MORPH_CLOSE, np.ones((17, 17), 'u1')), cv2.MORPH_OPEN, np.ones((11, 11), 'u1'))
    skin = blur(cv2.erode(cool, np.ones((5, 5), 'u1')), 1.5) * ramp(.18, .45, flat)

    dark = np.clip(cv2.blur(ao, (33, 33)) - ao, 0, 1) * 2.2
    line = seams(dark)
    teeth = large((np.clip(dark, 0, 1) * 255).astype('u1'), 14, lambda s: s[:, 4] >= 90, reach=1)
    for left, top, right, bottom in TOOTHED_ENDS:
        line[top:bottom, left:right] = np.maximum(line, teeth)[top:bottom, left:right]
    around = lambda mask, reach: np.clip(blur(cv2.dilate(mask.astype('f4'), np.ones((reach, reach), 'u1')), .8), 0, 1)
    near = around(line > .03, 5)
    drawn = around(dark > .035, 11)   # every line and rivet with the wear beside it

    even = {name: np.dstack([blur(cv2.medianBlur(a[..., k], 25).astype('f4'), 2) for k in range(4)]) for name, a in old.items()}
    new = {
        # The slopes are in green and alpha.
        'BaseNormal': even['BaseNormal'] + (old['BaseNormal'] - even['BaseNormal']) * (near * SEAM_RELIEF)[..., None],
        'AO': np.repeat((flat * (1 - SEAM_SHADE * np.clip(line * 1.3, 0, .7)) * 255)[..., None], 4, 2),
        'MetallicSmoothness': even['MetallicSmoothness'],
    }
    for name in ('BaseColor', 'Mix2_BaseColor'):
        colour = old[name].astype('f4')
        # Without anything thinner than 6 points. A wider filter would round the corners of the camouflage.
        plain = np.dstack([cv2.medianBlur(old[name][..., k], 11) for k in range(4)]).astype('f4')
        lines = np.abs(colour - plain)[..., :3].max(2)
        # Lettering, badges and lamps stand out more than the wear along a joint.
        marking = around(lines > 27, 11)
        new[name] = colour + (plain - colour) * (drawn * (1 - .5 * near) * (1 - marking))[..., None]
    for name, called in PICTURES.items():
        out = old[name] + (new[name] - old[name]) * skin[..., None]
        if name != 'BaseNormal' and name != 'MetallicSmoothness': out[..., 3] = old[name][..., 3]
        write(Image.fromarray(np.clip(out + .5, 0, 255).astype('u1'), 'RGBA'), f'{target}/{called}')
    print(f'skin {skin.mean():.0%} of the picture, seams on {(near * skin > .5).sum() / max(1, (skin > .5).sum()):.1%} of it')


if __name__ == '__main__': main(*sys.argv[1:3])
