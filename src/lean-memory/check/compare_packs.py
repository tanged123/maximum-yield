"""Checks marked bundles against the originals: compare_packs.py original-folder marked-folder"""
import glob
import os
import sys

import UnityPy


def objects(bundle):
    return {(o.assets_file.name, o.path_id): o for o in bundle.objects}


def resources(bundle):
    found = {}
    for outer in bundle.files.values():
        for name, inner in getattr(outer, "files", {}).items():
            if type(inner).__name__ != "SerializedFile":
                inner.Position = 0
                found[name] = bytes(inner.read_bytes(inner.Length))
    return found


failed = False
for path in sorted(glob.glob(os.path.join(sys.argv[2], "*.bundle"))):
    before = UnityPy.load(os.path.join(sys.argv[1], os.path.basename(path)))
    after = UnityPy.load(path)
    old, new = objects(before), objects(after)
    good = old.keys() == new.keys() and resources(before) == resources(after)
    marked = songs = 0
    for key in old if good else ():
        if old[key].get_raw_data() == new[key].get_raw_data():
            continue
        a, b = old[key].read_typetree(), new[key].read_typetree()
        if old[key].type.name == "AudioClip":
            songs += 1
            good &= a.pop("m_LoadType") == 0 and b.pop("m_LoadType") == 1 and a["m_Length"] >= 60 and a == b
            continue
        marked += 1
        good &= not a.get("m_StreamingMipmaps", True) and b.pop("m_StreamingMipmaps")
        a.pop("m_StreamingMipmaps", None)
        good &= a == b
    print(os.path.basename(path), marked, "textures and", songs, "songs marked,", "nothing else changed" if good else "OTHER CHANGES")
    failed |= not good
sys.exit(failed)
