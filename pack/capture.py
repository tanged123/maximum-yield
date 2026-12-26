#!/usr/bin/env python3
"""Record what is installed in a game folder, as described by pack.json.

Run it in the folder of the pack. Reads the game folder and never changes it. Writes, inside the pack:
  lists/<component>.sha256   every file of a component with its SHA-256
  overlay/                   the settings files, copied as text
  manifest.json              what install.ps1 and publish.ps1 work from

Stops if the game folder holds a file that pack.json does not account for, so
a mod cannot be left out of the pack by accident.

Usage: python <this folder>/capture.py --game "C:/.../Nuclear Option" [--only id ...]
Our own plugins that changed are zipped into dist/plugins/, for the public repo (see bundle.py).
Needs Python 3.8 or later and nothing else.
"""
import argparse
import fnmatch
import hashlib
import json
import os
import re
import shutil
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import bundle

ROOT = Path.cwd()  # the folder of the pack, which holds pack.json
GAME_DIR_TOKEN = b"{{GAME_DIR}}"
# Settings that hold the game's own folder, in the spelling Windows uses.
GAME_DIR_PATTERN = re.compile(rb"[A-Za-z]:\\[^\r\n]*?\\Nuclear Option(?=\\|\r|\n|$)")
# Things that must never reach a repo, even a private one.
PRIVATE = re.compile(
    rb"[A-Za-z]:\\Users\\|\b7656119\d{10}\b|gh[pousr]_[A-Za-z0-9]{20}"
    rb"|(?i:password|api[_ ]?key|secret|auth[_ ]?token)[ \t]*[=:][ \t]*\S"
)


def files_under(game, prefix):
    """Every file at or below prefix, as paths relative to the game folder."""
    start = game / prefix
    if start.is_file():
        return [prefix]
    found = []
    for folder, _, names in os.walk(start):
        relative = Path(folder).relative_to(game).as_posix()
        found += [f"{relative}/{name}" for name in names]
    return sorted(found)


def matches(path, prefixes):
    """True if path is one of prefixes, or lies below one that ends in '/'."""
    return any(path == p or (p.endswith("/") and path.startswith(p)) for p in prefixes)


def matches_glob(path, patterns):
    return any(fnmatch.fnmatchcase(path, pattern) for pattern in patterns)


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for block in iter(lambda: stream.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def sort_files(pack, game):
    """Split the game folder's files into components, overlay and strays."""
    overlay = pack["overlay"]["paths"]
    ignored = [p for patterns in pack["ignore"].values() for p in patterns]
    owned, settings, strays, seen = {}, [], [], set()
    for component in pack["components"]:
        exclude = component.get("exclude", [])
        paths = [f for p in component["paths"] for f in files_under(game, p)]
        paths = [f for f in paths if not matches(f, exclude) and not matches_glob(f, overlay + ignored)]
        if not paths:
            sys.exit(f"{component['id']}: no files found at {component['paths']}")
        twice = seen.intersection(paths)
        if twice:
            sys.exit(f"{component['id']}: also claimed by another component: {sorted(twice)[:3]}")
        seen.update(paths)
        owned[component["id"]] = sorted(paths)
    excluded = [p for c in pack["components"] for p in c.get("exclude", [])]
    for folder in pack["scan"]:
        for path in files_under(game, folder):
            if path in seen:
                continue
            if matches_glob(path, ignored) or matches(path, excluded):
                continue
            (settings if matches_glob(path, overlay) else strays).append(path)
    return owned, settings, strays


def write_list(game, component_id, paths):
    with ThreadPoolExecutor(32) as pool:
        hashes = pool.map(lambda path: sha256(game / path), paths)
    write_hashes(component_id, dict(zip(paths, hashes)))


def read_list(component_id):
    """The recorded files of a component, as a dict of path to SHA-256."""
    path = ROOT / "lists" / f"{component_id}.sha256"
    return {line[66:]: line[:64] for line in path.read_text("utf-8").splitlines()} if path.is_file() else {}


def write_hashes(component_id, files):
    """Write the list of a component from a dict of path to SHA-256."""
    text = "".join(f"{files[path]} *{path}\n" for path in sorted(files))
    (ROOT / "lists").mkdir(exist_ok=True)
    (ROOT / "lists" / f"{component_id}.sha256").write_text(text, "utf-8", newline="\n")


def read_pack():
    if not (ROOT / "pack.json").is_file():
        sys.exit(f"{ROOT} holds no pack.json. Run this in the folder of the pack.")
    return json.loads((ROOT / "pack.json").read_text("utf-8"))


def summarise(component_id, count, size):
    """The archive is named after its contents, so a changed mod gets a new one."""
    text = (ROOT / "lists" / f"{component_id}.sha256").read_bytes()
    return {
        "archive": f"{component_id}-{hashlib.sha256(text).hexdigest()[:12]}.zip",
        "files": count,
        "bytes": size,
    }


def write_manifest(pack, components):
    """Mods marked "public" in pack.json are downloaded from the public repo's release."""
    public = {c["id"] for c in pack["components"] if c.get("public")}
    components = {i: {**{k: v for k, v in c.items() if k != "public"}, **({"public": True} if i in public else {})}
                  for i, c in components.items()}
    manifest = {
        "comment": "Written by capture.py and record.py of the public repo. Do not edit; change pack.json instead.",
        "name": pack["name"],
        "version": pack["version"],
        "repo": pack["repo"],
        "release": pack["release"],
        "public": pack["public"],
        "game": pack["game"],
        "components": components,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", "utf-8", newline="\n")


def read_settings(game, paths):
    """The settings files as they go into the repo. Stops at anything private."""
    prepared = {}
    for path in paths:
        content = GAME_DIR_PATTERN.sub(GAME_DIR_TOKEN, (game / path).read_bytes())
        private = PRIVATE.search(content)
        if private:
            line = content[: private.start()].count(b"\n") + 1
            sys.exit(f"{path}:{line}: looks private, not copied. Remove it or add the file to ignore.")
        prepared[path] = content
    return prepared


def write_setting(path, content):
    target = ROOT / "overlay" / path
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(content)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--game", required=True, type=Path, help="the Nuclear Option folder")
    parser.add_argument("--only", nargs="*", help="re-hash only these components")
    args = parser.parse_args()
    game = args.game.resolve()
    if not (game / "NuclearOption.exe").is_file():
        sys.exit(f"{game} is not the Nuclear Option folder (no NuclearOption.exe)")

    pack = read_pack()
    owned, settings, strays = sort_files(pack, game)
    if strays:
        listing = "\n  ".join(strays[:40])
        sys.exit(f"Not in pack.json ({len(strays)} files). Add them to a component or to ignore:\n  {listing}")
    unknown = set(args.only or []) - set(owned)
    if unknown:
        sys.exit(f"No such component: {', '.join(sorted(unknown))}")

    for component_id, paths in owned.items():
        if args.only is None or component_id in args.only:
            print(f"hashing {component_id} ({len(paths)} files)", flush=True)
            write_list(game, component_id, paths)
    missing = [i for i in owned if not (ROOT / "lists" / f"{i}.sha256").is_file()]
    if missing:
        print(f"still to hash: {' '.join(missing)}")
        return
    for old in (ROOT / "lists").glob("*.sha256"):
        if old.stem not in owned:
            old.unlink()

    prepared = read_settings(game, settings)
    shutil.rmtree(ROOT / "overlay", ignore_errors=True)
    for path, content in prepared.items():
        write_setting(path, content)
    summaries = {
        i: summarise(i, len(paths), sum((game / path).stat().st_size for path in paths)) for i, paths in owned.items()
    }
    before = {}
    if (ROOT / "manifest.json").is_file():
        before = json.loads((ROOT / "manifest.json").read_text("utf-8"))["components"]
    for component in pack["components"]:
        i = component["id"]
        if component.get("public") and summaries[i]["archive"] != before.get(i, {}).get("archive"):
            print(f"to upload to the public repo: {bundle.write(i, game, read_list(i), ROOT / 'dist' / 'plugins')}")
    write_manifest(pack, summaries)
    total = sum(c["bytes"] for c in summaries.values())
    print(f"{len(owned)} components, {total / 1e9:.2f} GB, {len(settings)} settings files")


if __name__ == "__main__":
    main()
