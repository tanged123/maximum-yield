"""Makes the plugin's files for the closed nose: export.py <van.pkl, the game's FS-20 read out of its resources> <data/fq20an>"""

import gzip
import struct
import sys
from pathlib import Path

import numpy as np

import surface
import sheet


def block_compressed(picture):
    """BC7 with every smaller size, as shared/PackedPicture.cs reads it. The picture's first row is the lowest."""
    import etcpak
    from PIL import Image
    data, image, width = b'', Image.fromarray(picture, 'RGBA'), picture.shape[0]
    while True:
        full = -(-width // 4) * 4
        raw = np.pad(np.asarray(image), ((0, full - width), (0, full - width), (0, 0)), mode='edge')
        data += etcpak.compress_bc7(np.ascontiguousarray(raw).tobytes(), full, full, None)
        if width == 1:
            return struct.pack('<BHI', 7, picture.shape[0], len(data)) + data
        width //= 2
        image = image.resize((width, width), Image.BOX)


def lower(nose, game):
    """The points of the far-away shape that stand above the closed nose, and where they go."""
    far = surface.Part(game, 'cockpit_LOD1')
    points = np.unique(far.points.round(4), axis=0)
    points = points[surface.within(nose.joint[:, [0, 2]], points[:, [0, 2]])]
    height = nose.height(points[:, [0, 2]])
    down = points.copy()
    down[:, 1] = height
    over = points[:, 1] > height + .005
    return np.stack([points, down], 1)[over] - far.offset


def main(source, target):
    game = surface.load(source)
    nose = surface.Nose(game)
    points, normals, places, faces = nose.mesh()
    rim = sheet.rim(nose)
    tone, relief, gloss = sheet.details(nose)
    far = lower(nose, game)
    corners = faces.astype('<u2').ravel()
    data = b'FQN1' + struct.pack('<i', len(points))
    data += b''.join(a.astype('<f4').tobytes() for a in (points - nose.frame.offset, normals, places))
    data += struct.pack('<i', len(corners)) + corners.tobytes()
    data += struct.pack('<i', len(far)) + far.astype('<f4').tobytes()
    data += struct.pack('<2f', sheet.WIDE, sheet.LONG)
    data += struct.pack('<i', len(rim)) + rim.astype('<f4').tobytes()
    data += sheet.grid(rim).astype('<f4').tobytes()
    data += np.clip(tone * 128, 0, 255).round().astype('u1').tobytes()
    target = Path(target)
    target.mkdir(parents=True, exist_ok=True)
    for name, content in (('nose.bin', data), ('relief.bin', block_compressed(relief)), ('gloss.bin', block_compressed(gloss))):
        (target / name).write_bytes(gzip.compress(content, 9, mtime=0))
    print(f'{len(points)} points, {len(faces)} faces, {len(rim)} places along the joint, {len(far)} points of the far-away shape lowered')


if __name__ == '__main__':
    main(*sys.argv[1:])
