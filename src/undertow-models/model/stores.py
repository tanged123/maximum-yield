"""Finer paint for Undertow's 24 torpedoes, depth charges, missiles and decoys, made from the mod's own sheets (MIT):
one file each, stores/<id>.bin.

    python stores.py <folder with the mod's resources> <output folder> [ids]

The mod's sheets have no relief and one flat gloss. This adds sunken seams, raised rivets and hatches, worn edges, streaks and
stains. They are stored compressed: 58 MB for all in memory in place of the mod's 600.
"""
import glob
import gzip
import io
import os
import struct
import sys
from multiprocessing import Pool

import numpy as np
from PIL import Image
from scipy.ndimage import median_filter

from noise import blur, cloud, relief, rgb, step
from pack import COLOUR, MASK, RELIEF, texture, write


def sheet(path):
    """Undertow keeps its sheets as PNG or in a packing of its own (StoreAtlas.cs)."""
    d = open(path, "rb").read()
    d = gzip.decompress(d) if d[:2] == b"\x1f\x8b" else d
    if d[:4] != b"UTP1":
        return Image.open(io.BytesIO(d)).convert("RGBA")
    w, h = struct.unpack(">II", d[20:28])
    n, = struct.unpack_from("<H", d, 41)
    at = 43 + 4 * n
    colours = np.frombuffer(d, "<u4", n, 43)
    following = []
    for _ in range(n):
        k = d[at]
        following.append(struct.unpack_from(f"<{k}H", d, at + 1))
        at += 1 + 2 * k
    codes = np.frombuffer(d, "u1", w * h // 2, at)
    rare = iter(np.frombuffer(d[at + w * h // 2:], "<u2").tolist())
    ranks = np.stack([codes & 15, codes >> 4], 1).reshape(-1).tolist()
    out, last = [0] * (w * h), 0
    for i, rank in enumerate(ranks):
        last = next(rare) if rank == 15 else following[last][rank]
        out[i] = last
    return Image.fromarray(colours[np.array(out)].astype("<u4").view("u1").reshape(h, w, 4).copy(), "RGBA")


def improve(colour, mask, seed):
    if colour.width > 2048:
        size = (2048, colour.height // (colour.width // 2048))
        colour, mask = colour.resize(size, Image.BOX), mask.resize(size, Image.BOX)
    a, m = np.asarray(colour).astype(np.float32)[..., :3], np.asarray(mask).astype(np.float32) / 255
    h, w = a.shape[:2]
    body = np.arange(h) < h * .74                                    # the hull lies on top, below it are plain swatches for small parts
    rows = int(h * .74)
    light = a.mean(2)
    # Seams are thin dark lines all the way round. Along the hull the sheet's u runs, round it v.
    line = np.median(light[:rows], 0)
    drop = median_filter(line, 15) - line
    seam = np.where(drop > 14, 1.0, 0.0).astype(np.float32)
    metal, gloss = m[..., 0].copy(), m[..., 3].copy()
    rivet = ((metal > .35) & (median_filter(metal, (1, 11)) < .2) & body[:, None]).astype(np.float32)
    height = -2.6 * np.repeat(blur(np.repeat(seam[None], 3, 0), 1)[1][None], h, 0) * body[:, None]
    height = height + 2.4 * blur(rivet, 1)
    near = blur(np.repeat(seam[None], 9, 0), 6)[4]
    near = np.repeat((near / max(near.max(), 1e-6))[None], h, 0)

    broad, fine = cloud(h, w, (3, 6), seed), cloud(h, w, (24, 48), seed + 1)
    streak = cloud(h, w, (90, 4), seed + 2)
    on = body[:, None].astype(np.float32)
    a *= (1 + on * (.045 * broad + .03 * fine + .045 * streak))[..., None]
    grime = step(near + .35 * fine + .2 * streak, .55, 1.35) * on
    a *= (1 - .30 * grime)[..., None]
    stain = step(cloud(h, w, (10, 12), seed + 3), .75, 1.7) * on
    a = a * (1 - .16 * stain)[..., None]
    chip = step(near * .9 + .75 * cloud(h, w, (60, 120), seed + 4, 3), 1.35, 1.5) * on      # bare metal where the paint has gone beside seams
    a = a * (1 - chip)[..., None] + np.array((158, 160, 160), np.float32) * chip[..., None]
    metal = np.maximum(metal, .85 * chip)
    height -= .8 * chip
    scratch = cloud(h, w, (h / 5, 9), seed + 5, 2)
    scratch = step(scratch, 1.75, 2.1) * on * .5
    a = a * (1 - scratch * .35)[..., None] + 190 * .35 * scratch[..., None]
    gloss = np.clip(gloss * 1.25 + on * (.07 * broad + .05 * fine - .14 * grime - .08 * stain + .15 * chip), .05, .9)
    height += .10 * fine * on
    out = np.dstack([metal, m[..., 1], m[..., 2], gloss]) * 255
    return rgb(a), rgb(out), relief(height, 1.0)


def main(job):
    source, target, name, seed = job
    part = [sheet(os.path.join(source, f"Undertow.StoreArt.{name}_{k}.png")) for k in ("albedo", "mask")]
    c, m, r = improve(*part, seed)
    half = lambda i: i.resize((i.width // 2, i.height // 2), Image.BOX)
    size = write(os.path.join(target, name + ".bin"), [], [texture("colour", c, COLOUR), texture("mask", half(m), MASK), texture("relief", half(r) if r.height > 512 else r, RELIEF)])
    return name, size


if __name__ == "__main__":
    source, target, wanted = sys.argv[1], sys.argv[2], sys.argv[3:]
    names = sorted(os.path.basename(f).split(".")[2] for f in glob.glob(os.path.join(source, "Undertow.StoreMesh.*.json")))
    os.makedirs(target, exist_ok=True)
    with Pool() as pool:
        done = pool.map(main, [(source, target, n, 100 + 10 * i) for i, n in enumerate(names) if not wanted or n in wanted], 1)
    print(len(done), "files,", sum(s for _, s in done) // 1000000, "MB in memory")
