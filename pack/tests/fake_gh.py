#!/usr/bin/env python3
"""Stand-in for the GitHub command line tool, for the tests.

Knows only the calls that pack/ makes. Keeps its
releases in a folder: usage is fake_gh.py <folder> <gh arguments>.
"""
import atexit
import json
import shutil
import sys
import time
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

root, args = Path(sys.argv[1]), sys.argv[2:]
state_file = root / "releases.json"
# Uploads run at the same time, and each one changes the same file.
lock = root / "lock"
while True:
    try:
        lock.mkdir()
        break
    except (FileExistsError, PermissionError):
        time.sleep(0.01)
atexit.register(lock.rmdir)
# The repo is named in the web address of a call or in its options.
repo = next(("/".join(a.split("/")[1:3]).split("?")[0] for a in args if a.startswith("repos/")), None)
if "--repo" in args:
    repo = args[args.index("--repo") + 1]
releases = json.loads(state_file.read_text("utf-8")) if state_file.is_file() else []


def option(name):
    return args[args.index(name) + 1] if name in args else None


def find(tag):
    found = [r for r in releases if r["tag_name"] == tag and r["repo"] == repo]
    return found[0] if found else sys.exit(f"release not found: {tag}")


def page(items, query):
    size, number = int(query["per_page"][0]), int(query["page"][0])
    print(json.dumps(items[size * (number - 1): size * number], indent=1))


with open(root / "calls.txt", "a", encoding="utf-8") as log:
    log.write(" ".join(args[:3]) + "\n")

if args[:2] == ["auth", "status"]:
    pass
elif args[0] == "api":
    url = urlsplit(next(a for a in args[1:] if a.startswith("repos/")))
    parts, query = url.path.split("/")[3:], parse_qs(url.query)
    if not parts:
        print("true")
    elif parts == ["contents", "manifest.json"]:
        print((root / "manifest.json").read_text("utf-8"))
    elif parts == ["releases"]:
        page([{k: r[k] for k in ("id", "tag_name")} for r in releases if r["repo"] == repo], query)
    elif parts[:2] == ["releases", "tags"]:
        print(find(parts[2])["id"])  # the only call for this asks for the id alone
    elif parts[0] == "releases" and parts[2:] == ["assets"]:
        page(next(r for r in releases if str(r["id"]) == parts[1])["assets"], query)
    else:
        sys.exit(f"unknown call: {args}")
elif args[:2] == ["release", "create"]:
    if any(r["tag_name"] == args[2] and r["repo"] == repo for r in releases):
        sys.exit(f"release exists: {args[2]}")
    notes = Path(option("--notes-file")).read_text("utf-8") if "--notes-file" in args else option("--notes")
    releases.append({"id": len(releases) + 1, "repo": repo, "tag_name": args[2], "title": option("--title"), "notes": notes,
                     "prerelease": "--prerelease" in args, "assets": []})
elif args[:2] == ["release", "upload"]:
    assets, name = find(args[2])["assets"], Path(args[3]).name
    if any(a["name"] == name for a in assets) and "--clobber" not in args:
        sys.exit(f"asset exists: {name}")
    assets[:] = [a for a in assets if a["name"] != name] + [
        {"name": name, "state": "uploaded", "created_at": f"{len(assets):04}"}
    ]
    shutil.copy(args[3], root / name)
elif args[:2] == ["release", "download"]:
    if not any(a["name"] == option("--pattern") for a in find(args[2])["assets"]):
        sys.exit("no assets match")
    shutil.copy(root / option("--pattern"), option("--output"))
else:
    sys.exit(f"unknown call: {args}")
state_file.write_text(json.dumps(releases, indent=1), "utf-8")
