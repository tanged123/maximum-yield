#!/usr/bin/env python3
"""Check that a pack is whole: pack.json, manifest.json, lists/ and docs/MODS.md agree, and every mission can be installed.

Run it in the folder of the pack, before every commit there."""
import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path.cwd()  # the folder of the pack, which holds pack.json
TOOLS = Path(__file__).resolve().parent
PUBLIC_MISSIONS = TOOLS.parent / "missions"
LARGEST_PICTURE = 200_000
# Test and personal switches that must be off for everyone who installs the pack
SWITCHES_OFF = {
    "tanged123.smoothframes.cfg": ["Measure Next Flight", "Picture Test"],
    "local.betterflares.cfg": ["Debug log"],
    "tanged123.liverypack.cfg": ["Subscribe to the picked liveries", "Check every livery"],
}
FIELDS = {"id", "name", "version", "source", "license", "sharing", "why", "paths"}


def check_missions():
    """Missions come from the public repo, their pictures and the wars made from the game's own from the pack."""
    errors, folders = [], {}
    for meta in [*PUBLIC_MISSIONS.glob("*/*/meta.json"), *(ROOT / "missions").glob("*/meta.json")]:
        name = meta.parent.name
        if name in folders:
            errors.append(f"mission {name} is in the public repo too")
        folders[name] = meta.parent
        if json.loads(meta.read_text("utf-8")) != {"FileName": name}:
            errors.append(f"mission {name}: meta.json must name the mission file")
        if not (meta.parent / f"{name}.json").is_file():
            errors.append(f"mission {name}: {name}.json is missing")
        picture = ROOT / "missions" / name / "preview.jpg"
        if not picture.is_file() or picture.read_bytes()[:2] != b"\xff\xd8":
            errors.append(f"mission {name}: missions/{name}/preview.jpg is missing or not a JPEG")
        elif picture.stat().st_size >= LARGEST_PICTURE:
            errors.append(f"mission {name}: preview.jpg must stay below {LARGEST_PICTURE // 1000} kB")
    for picture in (ROOT / "missions").glob("*/preview.jpg"):
        if picture.parent.name not in folders:
            errors.append(f"missions/{picture.parent.name} is the picture of no mission")
    return errors


def check_switches():
    """A switch that isn't in the file has its default, which is off."""
    errors = []
    for name, switches in SWITCHES_OFF.items():
        path = ROOT / "overlay" / "BepInEx" / "config" / name
        lines = path.read_text("utf-8-sig").splitlines() if path.is_file() else []
        settings = dict(map(str.strip, line.split("=", 1)) for line in lines if "=" in line and not line.lstrip().startswith("#"))
        errors += [f"{name}: {switch} must be false" for switch in switches if settings.get(switch, "false").lower() != "false"]
    return errors


def main():
    errors = check_missions() + check_switches()
    pack = json.loads((ROOT / "pack.json").read_text("utf-8"))
    manifest = json.loads((ROOT / "manifest.json").read_text("utf-8"))
    ids = [component["id"] for component in pack["components"]]
    if ids != list(manifest["components"]):
        errors.append("manifest.json and pack.json list different components: run record.py")
    if sorted(ids) != sorted(path.stem for path in (ROOT / "lists").glob("*.sha256")):
        errors.append("lists/ and pack.json name different components: run record.py")
    for key in ("name", "version", "repo", "release", "public", "game"):
        if pack[key] != manifest[key]:
            errors.append(f"manifest.json has another {key} than pack.json")

    if len(pack["name"]) > 24:
        errors.append("pack.json: the main menu has room for a name of 24 characters")
    if not re.fullmatch(r"[0-9a-f]{40}", pack["public"]["commit"]):
        errors.append("pack.json: public.commit must be the full name of a commit of the public repo")
    notes = (ROOT / "docs" / "release-notes.md").read_text("utf-8")
    if not re.fullmatch(r"\d+\.\d+\.\d+", pack["version"]):
        errors.append("pack.json: version must look like 1.0.0")
    if f"version {pack['version']}" not in notes.splitlines()[0]:
        errors.append("docs/release-notes.md is for another version than pack.json")

    seen = {}
    for component in pack["components"]:
        name = component["id"]
        if FIELDS - set(component):
            errors.append(f"{name}: missing {sorted(FIELDS - set(component))}")
        if component.get("sharing") not in ("ok", "ask", "no"):
            errors.append(f"{name}: sharing must be ok, ask or no")
        path = ROOT / "lists" / f"{name}.sha256"
        if not path.is_file() or name not in manifest["components"]:
            continue
        content = path.read_bytes()
        entry = manifest["components"][name]
        if bool(entry.get("public")) != bool(component.get("public")):
            errors.append(f"{name}: manifest.json and pack.json disagree on public: run record.py")
        if entry["archive"] != f"{name}-{hashlib.sha256(content).hexdigest()[:12]}.zip":
            errors.append(f"{name}: the archive name does not match lists/{name}.sha256")
        lines = content.decode("utf-8").splitlines()
        if len(lines) != entry["files"]:
            errors.append(f"{name}: {len(lines)} files listed, manifest.json says {entry['files']}")
        for line in lines:
            match = re.fullmatch(r"[0-9a-f]{64} \*(\S.*)", line)
            if not match or ".." in match[1].split("/") or match[1].startswith("/"):
                errors.append(f"{name}: bad line {line!r}")
            elif match[1] in seen:
                errors.append(f"{match[1]} is in both {seen[match[1]]} and {name}")
            else:
                seen[match[1]] = name

    if subprocess.run([sys.executable, str(TOOLS / "make_docs.py"), "--check"]).returncode:
        errors.append("docs/MODS.md is out of date: run make_docs.py")
    print("\n".join(errors) or f"{len(ids)} components agree")
    return bool(errors)


if __name__ == "__main__":
    sys.exit(main())
