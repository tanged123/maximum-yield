#!/usr/bin/env python3
"""Record new or changed mod files without reading the whole game folder.

Run it in the folder of the pack. Takes a folder laid out like the game folder that holds only what changed, for example
new/BepInEx/plugins/ShipDamage/ShipDamage.dll. Updates lists/, overlay/ and manifest.json. Without --from it only brings
manifest.json up to date with pack.json, such as after raising the version or the commit of the public repo.

A mod's other files stay as they are. With --replace, the folder holds all files of that mod, and what it lacks is dropped
from the pack. A mod that is gone from pack.json is dropped too.

The files themselves are uploaded by publish.ps1, from the game folder they are installed in. Mods marked "public" in
pack.json are zipped into dist/plugins/ instead, for the public repo (see bundle.py), so all their files must be in the folder.

Usage: python <this folder>/record.py [--from FOLDER] [--replace id ...]
"""
import argparse
import json
import sys
from pathlib import Path

import bundle
import capture

ROOT = capture.ROOT


def find_owner(pack, path):
    """The component that path belongs to: the one with the longest matching folder."""
    best = None
    for component in pack["components"]:
        if capture.matches(path, component.get("exclude", [])):
            continue
        for prefix in component["paths"]:
            inside = path == prefix or path.startswith(prefix.rstrip("/") + "/")
            if inside and (best is None or len(prefix) > best[0]):
                best = (len(prefix), component["id"])
    return best and best[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--from", dest="folder", type=Path, help="the folder with the changed files")
    parser.add_argument("--replace", nargs="*", default=[], help="mods whose files are all in the folder")
    args = parser.parse_args()
    pack = capture.read_pack()
    manifest = json.loads((ROOT / "manifest.json").read_text("utf-8"))
    ignored = [p for patterns in pack["ignore"].values() for p in patterns]

    folder = args.folder and args.folder.resolve()
    if folder and not folder.is_dir():
        sys.exit(f"{folder} is not a folder")
    public = {c["id"] for c in pack["components"] if c.get("public")}

    settings, changed = [], {i: [] for i in args.replace}
    for path in sorted(p.relative_to(folder).as_posix() for p in folder.rglob("*") if p.is_file()) if folder else []:
        if capture.matches_glob(path, ignored):
            print(f"ignored: {path}")
        elif capture.matches_glob(path, pack["overlay"]["paths"]):
            settings.append(path)
        else:
            owner = find_owner(pack, path)
            if not owner:
                sys.exit(f"{path} belongs to no mod in pack.json. Add its folder to a component first.")
            changed.setdefault(owner, []).append(path)
    unknown = set(args.replace) - {c["id"] for c in pack["components"]}
    if unknown:
        sys.exit(f"No such component: {', '.join(sorted(unknown))}")
    prepared = capture.read_settings(folder, settings)

    summaries = dict(manifest["components"])
    for component_id, paths in changed.items():
        old = capture.read_list(component_id)
        new = {path: capture.sha256(folder / path) for path in paths}
        files = new if component_id in args.replace else {**old, **new}
        if not files:
            sys.exit(f"{component_id}: no files in {folder}")
        if component_id in public:
            absent = sorted(path for path in files if path not in new)
            if absent:
                sys.exit(f"{component_id} is public, so all its files must be in the folder. Missing: {', '.join(absent[:3])}")
            print(f"to upload to the public repo: {bundle.write(component_id, folder, files, ROOT / 'dist' / 'plugins')}")
        capture.write_hashes(component_id, files)
        # The size is only shown to people. Sizes of files that aren't here are unknown, so it stays as it was.
        size = sum((folder / p).stat().st_size for p in new) if files == new else summaries[component_id]["bytes"]
        summaries[component_id] = capture.summarise(component_id, len(files), size)
        print(f"{component_id}: {len(new)} files read, {len(files)} in the list")
    for path, content in prepared.items():
        capture.write_setting(path, content)
        print(f"settings: {path}")

    ids = [c["id"] for c in pack["components"]]
    missing = [i for i in ids if i not in summaries]
    if missing:
        sys.exit(f"New in pack.json, but not in the folder: {', '.join(missing)}")
    for path in (ROOT / "lists").glob("*.sha256"):
        if path.stem not in ids:
            path.unlink()
    capture.write_manifest(pack, {i: summaries[i] for i in ids})


if __name__ == "__main__":
    main()
