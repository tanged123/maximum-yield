#!/usr/bin/env python3
"""Check built plugins before they go on the release "plugins": python3 tests/check_builds.py <folder with the zips>

Each zip must be one that pack/record.py made, of a plugin that pack/plugins.txt lists, and hold no names, paths or passwords.
"""
import hashlib
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "pack"), str(ROOT / "tests")]
from bundle import name_of  # noqa: E402
from check_public import FORBIDDEN  # noqa: E402

PLACES = ("BepInEx/plugins/", "BepInEx/patchers/")
LARGEST = 50_000_000


def allowed():
    lines = (ROOT / "pack" / "plugins.txt").read_text("utf-8").splitlines()
    return {line for line in lines if line and not line.startswith("#")}


def check(path):
    match = re.fullmatch(r"([a-z0-9-]+)-[0-9a-f]{12}\.zip", path.name)
    if not match or match[1] not in allowed():
        return ["is not a plugin that pack/plugins.txt lists"]
    errors, files = [], {}
    if path.stat().st_size > LARGEST:
        errors.append("is larger than a plugin should be")
    with zipfile.ZipFile(path) as archive:
        for name in archive.namelist():
            content = archive.read(name)
            files[name] = hashlib.sha256(content).hexdigest()
            if not name.startswith(PLACES) or ".." in name.split("/"):
                errors.append(f"holds a file outside the plugin folders: {name}")
            # A DLL has its names in one byte a letter and its texts in two.
            for text in (content.decode("latin-1"), content[::2].decode("latin-1"), content[1::2].decode("latin-1")):
                errors += [f"{name} holds {what}: {found[0]!r}" for what, pattern in FORBIDDEN.items()
                           for found in re.finditer(pattern, text, re.I)]
    if name_of(match[1], files) != path.name:
        errors.append("has another name than its contents ask for")
    return errors


def main():
    zips = sorted(Path(sys.argv[1]).iterdir())
    errors = [f"{path.name}: {error}" for path in zips for error in check(path)]
    if not zips:
        errors.append("There is nothing to check")
    print("\n".join(errors) or f"{len(zips)} builds are fine")
    return bool(errors)


if __name__ == "__main__":
    sys.exit(main())
