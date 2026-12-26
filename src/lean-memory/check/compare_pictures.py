"""Compress pictures with Encode, unpack them with texture2ddecoder and print the difference."""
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
        bgra = np.frombuffer(texture2ddecoder.decode_bc7(packed.read_bytes(), width, height), np.uint8)
    result = bgra.reshape(height, width, 4)[:, :, [2, 1, 0, 3]][:, :, :len(mode)]
    error = ((result.astype(np.int32) - pixels) ** 2).mean()
    quality = 10 * np.log10(255 ** 2 / max(error, 1e-9))
    worst = min(worst, quality)
    print(f"{Path(name).name}: {width}x{height} {mode}, {quality:.1f} dB, {time}")
sys.exit(worst < 38)
