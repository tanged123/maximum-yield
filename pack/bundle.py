#!/usr/bin/env python3
"""Pack our own plugins as the zips that the installer downloads from this repo's release "plugins".

record.py calls this for every mod that pack.json marks as public. The zip goes to dist/plugins/ of the pack. Push it on a
branch named builds/<anything> of this repo, in a folder builds/: GitHub checks it (tests/check_builds.py) and adds it to the release.
"""
import hashlib
import zipfile


def name_of(component_id, files):
    """The name says what is inside: files is a dict of path to SHA-256, as in lists/<id>.sha256."""
    text = "".join(f"{files[path]} *{path}\n" for path in sorted(files))
    return f"{component_id}-{hashlib.sha256(text.encode('utf-8')).hexdigest()[:12]}.zip"


def write(component_id, folder, files, target):
    """Write the zip of a mod whose files are below folder. The same files always make the same zip."""
    target.mkdir(parents=True, exist_ok=True)
    path = target / name_of(component_id, files)
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for name in sorted(files):
            info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(info, (folder / name).read_bytes())
    return path
