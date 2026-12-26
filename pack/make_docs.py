#!/usr/bin/env python3
"""Write docs/MODS.md of the pack from its pack.json. With --check, only report if it is stale. Run it in the folder of the pack."""
import json
import sys
from pathlib import Path

ROOT = Path.cwd()  # the folder of the pack, which holds pack.json
TARGET = ROOT / "docs" / "MODS.md"
GROUPS = {
    "no": "Must come out before sharing",
    "ask": "Ask the author first, or have people download it themselves",
    "ok": "Fine to share, with the licence or credit kept",
}


def render(pack):
    components = pack["components"]
    unknown = [c["name"] for c in components if not c["source"]]
    lines = [
        "# Mods in the pack",
        "",
        "Written by `make_docs.py` from `pack.json`. Edit that file instead.",
        "",
        "The groups say what may happen if the pack is ever shared beyond its private repo.",
        "A mod without a published licence is copyrighted by its author, so it needs a yes from them.",
    ]
    for key, title in GROUPS.items():
        group = [c for c in components if c["sharing"] == key]
        lines += ["", f"## {title} ({len(group)})", "", "| Mod | Version | What it is for | Licence |", "| --- | --- | --- | --- |"]
        for c in group:
            name = f"[{c['name']}]({c['source']})" if c["source"] else c["name"]
            why = c["why"] + (f" {c['note']}" if "note" in c else "")
            lines.append(f"| {name} | {c['version']} | {why} | {c['license']} |")
    if unknown:
        lines += ["", "## Download page not recorded", "", "Add the `source` in `pack.json` when it is known.", ""]
        lines += [f"- {name}" for name in unknown]
    return "\n".join(lines) + "\n"


def main():
    text = render(json.loads((ROOT / "pack.json").read_text("utf-8")))
    if "--check" in sys.argv[1:]:
        return TARGET.read_text("utf-8") != text
    TARGET.write_text(text, "utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
