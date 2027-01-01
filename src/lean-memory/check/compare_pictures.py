"""Compress pictures with Encode, unpack them with texture2ddecoder and print the difference."""
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
import texture2ddecoder
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
encoder = sys.argv[1]
worst = 100.0
faults = 0


def unpack(blocks, width, height):
    bgra = np.frombuffer(texture2ddecoder.decode_bc7(blocks, width, height), np.uint8)
    return bgra.reshape(height, width, 4)[:, :, [2, 1, 0, 3]]


def check_black():
    """Opaque black has to stay 0: a mask for glowing lights multiplies even 1 of 255 into a tint."""
    global faults
    pixels = np.zeros((16, 16, 3), np.uint8)
    pixels[8:10, 8:10] = 255  # a lamp in one of the blocks
    pixels[0:4, 8:12] = 200
    with tempfile.TemporaryDirectory() as folder:
        raw, packed, mended = Path(folder, "in.raw"), Path(folder, "out.bc7"), Path(folder, "mended.bc7")
        pixels.tofile(raw)
        subprocess.run([encoder, raw, "16", "16", "rgb", packed], check=True, capture_output=True)
        new = unpack(packed.read_bytes(), 16, 16)
        # The same blocks as versions before 1.14.1 wrote them: an opaque black end had its lowest bit set.
        old = bytearray()
        for at in range(0, len(packed.read_bytes()), 16):
            low, high = struct.unpack("<QQ", packed.read_bytes()[at:at + 16])
            if not low & (127 << 7 | 127 << 21 | 127 << 35):
                low |= 1 << 63
            if not low & (127 << 14 | 127 << 28 | 127 << 42):
                high |= 1
            old += struct.pack("<QQ", low, high)
        Path(folder, "old.bc7").write_bytes(old)
        subprocess.run([encoder, "mend", Path(folder, "old.bc7"), mended], check=True)
        same = mended.read_bytes() == packed.read_bytes()
    dark = pixels[:, :, 0] == 0
    results = {
        "opaque black stays 0": new[dark][:, :3].max() == 0,
        "the rest stays opaque and bright": new[~dark].min() >= 199 and new[:, :, 3].min() >= 254,
        "the old version's black was 1": unpack(bytes(old), 16, 16)[dark][:, :3].max() == 1,
        "old files are mended to the same": same,
    }
    for what, good in results.items():
        print(("ok    " if good else "FAIL  ") + what)
        faults += not good


check_black()
for name in sys.argv[2:]:
    image = Image.open(name)
    mode = "RGBA" if image.mode == "RGBA" else "RGB"
    width, height = (min(side, 4096) // 4 * 4 for side in image.size)
    pixels = np.asarray(image.convert(mode).crop((0, 0, width, height)))
    with tempfile.TemporaryDirectory() as folder:
        raw, packed = Path(folder, "in.raw"), Path(folder, "out.bc7")
        pixels.tofile(raw)
        time = subprocess.run([encoder, raw, str(width), str(height), mode.lower(), packed],
                              check=True, capture_output=True, text=True).stdout.strip()
        result = unpack(packed.read_bytes(), width, height)[:, :, :len(mode)]
    error = ((result.astype(np.int32) - pixels) ** 2).mean()
    quality = 10 * np.log10(255 ** 2 / max(error, 1e-9))
    worst = min(worst, quality)
    print(f"{Path(name).name}: {width}x{height} {mode}, {quality:.1f} dB, {time}")
sys.exit(worst < 38 or faults > 0)
