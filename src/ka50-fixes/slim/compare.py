"""Checks a slimmed Ka-50 mod against the original: compare.py ORIGINAL_BUNDLES SLIM_BUNDLES. slim.sh runs it."""
import io
import pathlib
import struct
import sys

import texture2ddecoder
import UnityPy
from PIL import Image, ImageChops, ImageStat

from bundles import COCKPIT, GLASS, content, texts

DECODERS = {b"DXT1": (128, 8, texture2ddecoder.decode_bc1), b"DXT5": (128, 16, texture2ddecoder.decode_bc3),
            b"DX10": (148, 16, texture2ddecoder.decode_bc7)}


def picture(file, side=None):
    """The largest copy in a .dds that is no longer than side."""
    height, width = struct.unpack_from("<2I", file, 12)
    start, block, decode = DECODERS[file[84:88]]
    while side and max(width, height) > side:
        start += (width + 3) // 4 * ((height + 3) // 4) * block
        width, height = width // 2, height // 2
    size = (width + 3) // 4 * ((height + 3) // 4) * block
    return Image.frombytes("RGBA", (width, height), decode(file[start:start + size], width, height), "raw", "BGRA").convert("RGB")


def difference(a, b):
    """The mean difference between two pictures, in steps of 255."""
    return max(ImageStat.Stat(ImageChops.difference(a, b)).mean)


def load(folder):
    files, listed = {}, {}
    for path in sorted(folder.glob("*.nobp")):
        environment = UnityPy.load(str(path))
        files[path.name] = {name: content(asset) for name, asset in texts(environment).items()}
        listing = next(o for o in environment.objects if o.type.name == "AssetBundle").read_typetree()
        ids = {o.path_id: o.read().m_Name for o in environment.objects if o.type.name == "TextAsset"}
        listed[path.name] = {p: ids[entry["asset"]["m_PathID"]] for p, entry in listing["m_Container"]}
    return files, listed


def main(original, slim):
    (before, listed_before), (after, listed_after) = load(original), load(slim)
    problems = []
    if before.keys() != after.keys():
        problems.append("other bundles")
    pictures = 0
    for bundle in before:
        old, new = before[bundle], after[bundle]
        renamed = {GLASS + ".jpg": GLASS + ".dds"}
        if {renamed.get(n, n) for n in old} != set(new):
            problems.append(f"{bundle} holds other files")
        if {p.replace(GLASS + ".jpg", GLASS + ".dds"): renamed.get(n, n) for p, n in listed_before[bundle].items()} != listed_after[bundle]:
            problems.append(f"{bundle} lists its files wrongly")
        for name, file in new.items():
            if name == GLASS + ".dds":
                source = Image.open(io.BytesIO(old[GLASS + ".png"]))
                far = difference(source, picture(file))
                print(f"{name}: mean difference {far:.2f} of 255")
                # DXT1 keeps colours in steps of 8, so a smooth picture is off by 2 or 3.
                if far > 4:
                    problems.append("the glass looks different")
            elif name.endswith(".dds"):
                pictures += 1
                small = picture(file)
                # texture2ddecoder reads a DXT5 block as DXT1 when its colours are in the unusual order, which one picture has once.
                if difference(small, picture(old[name], max(small.size))) > 0.001:
                    problems.append(f"{name} has other colours")
            elif file != old[name] and not (file == b"" and (name == GLASS + ".png" or name.startswith(COCKPIT) and name.endswith(".jpg"))):
                problems.append(f"{name} was changed")
    total = [sum(len(file) for bundle in side.values() for file in bundle.values()) / 1e6 for side in (before, after)]
    print(f"{pictures} pictures match the original's own smaller copies; unpacked {total[0]:.0f} MB before, {total[1]:.0f} MB after")
    for problem in problems:
        print("PROBLEM: " + problem)
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main(*map(pathlib.Path, sys.argv[1:])))
