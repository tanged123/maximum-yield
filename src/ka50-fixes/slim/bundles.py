"""Takes the pictures out of the Ka-50 mod's asset bundles, and puts smaller ones back. slim.sh runs it.

bundles.py export BUNDLES PICTURES
bundles.py import BUNDLES PICTURES
"""
import io
import pathlib
import struct
import sys

import etcpak
import UnityPy
from PIL import Image

GLASS = "ka_50_glass_d"
# The mod reads a .jpg or .png only when there is no .dds of the same name, and always has one for the cockpit.
COCKPIT = "ka50_cpt_"


def texts(environment):
    """Every file in a bundle, by name."""
    return {o.read().m_Name: o for o in environment.objects if o.type.name == "TextAsset"}


def content(asset):
    return asset.read().m_Script.encode("utf-8", "surrogateescape")


def set_content(asset, data, name=None):
    text = asset.read()
    text.m_Name = name or text.m_Name
    text.m_Script = data.decode("utf-8", "surrogateescape")
    text.save()


def compressed_glass(png):
    """The windows as a DXT1 .dds with all its smaller copies.

    The rows stay in order: the mod turns the models' picture coordinates around for every .dds file."""
    image = Image.open(io.BytesIO(png))
    if image.mode != "RGB":
        raise SystemExit(f"the glass is {image.mode} now: DXT1 would lose its transparency")
    image = image.convert("RGBA")
    width, height = image.size
    levels, body = 0, b""
    while True:
        # DXT1 works in blocks of 4 x 4 pixels.
        w, h = max(1, width >> levels), max(1, height >> levels)
        level = image.resize((w, h), Image.Resampling.BOX).resize((max(4, w), max(4, h)), Image.Resampling.NEAREST)
        body += etcpak.compress_bc1(level.tobytes(), *level.size)
        levels += 1
        if w == h == 1:
            break
    header = struct.pack("<4s7I44x", b"DDS ", 124, 0xA1007, height, width, width * height // 2, 0, levels)
    header += struct.pack("<2I4s5I5I", 32, 4, b"DXT1", 0, 0, 0, 0, 0, 0x401008, 0, 0, 0, 0)
    assert len(header) == 128
    return header + body


def export(bundles, pictures):
    for path in sorted(bundles.glob("*.nobp")):
        for name, asset in texts(UnityPy.load(str(path))).items():
            if name.endswith(".dds"):
                (pictures / name).write_bytes(content(asset))


def bring_in(bundles, pictures):
    for path in sorted(bundles.glob("*.nobp")):
        environment = UnityPy.load(str(path))
        assets = texts(environment)
        for name, asset in assets.items():
            if name.endswith(".dds"):
                set_content(asset, (pictures / name).read_bytes())
            elif name.endswith(".jpg") and name.startswith(COCKPIT) and name[:-4] + ".dds" in assets:
                set_content(asset, b"")
        if GLASS + ".png" in assets:
            use_glass(environment, assets)
        path.write_bytes(environment.file.save(packer="lzma"))


def use_glass(environment, assets):
    """The mod carries its glass twice and only reads the .png. The .jpg makes room for the .dds, under the .dds file's name."""
    spare = assets[GLASS + ".jpg"]
    set_content(spare, compressed_glass(content(assets[GLASS + ".png"])), GLASS + ".dds")
    set_content(assets[GLASS + ".png"], b"")
    listing = next(o for o in environment.objects if o.type.name == "AssetBundle")
    tree = listing.read_typetree()
    renamed = [(p.replace(GLASS + ".jpg", GLASS + ".dds"), entry) for p, entry in tree["m_Container"]]
    if sum(new[0] != old[0] for new, old in zip(renamed, tree["m_Container"])) != 1:
        raise SystemExit("the glass is listed differently in this version of the mod")
    tree["m_Container"] = renamed
    listing.save_typetree(tree)


if __name__ == "__main__":
    action, bundles, pictures = sys.argv[1], pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3])
    {"export": export, "import": bring_in}[action](bundles, pictures)
