#!/usr/bin/env python3
"""Check the squadron files in squadrons/.

Usage: check/squadrons.py [ModpackBalance-loadouts.txt]

With the list that Modpack Balance writes into the game's BepInEx folder, it also checks that every aircraft is
installed and that every weapon in a hand-written loadout fits its station and is on offer there.
"""
import json
import re
import sys
from pathlib import Path

FOLDER = Path(__file__).resolve().parent.parent / "squadrons"
# With the mod's own lines switched off, a pilot without these is silent at the moments that happen in every fight.
EVERY_PILOT = {"evade", "snap", "splash", "wingmanDown"}
HELD_BACK = ("nuclear", "duplicate", "outdated", "too strong", "not chosen", "not for", "only for", "spare")


def read_arsenal(path):
    """{aircraft name: {station: {weapon, ...}}}"""
    arsenal, stations, weapons = {}, None, None
    for line in Path(path).read_text("utf-8").splitlines():
        if heading := re.fullmatch(r"=== (.+) \((\S+)\)", line):
            stations, weapons = arsenal.setdefault(heading[1], {}), None
        elif line.startswith("=== "):
            stations = None
        elif stations is None or not line.strip():
            continue
        elif not line.startswith(" "):
            weapons = stations[line.rpartition(": ")[0]] = set()
        elif weapons is not None and not line.strip().startswith(HELD_BACK):  # None: the summary above the first station
            weapons.update(re.findall(r"(?:: |, )((?:(?!, |: ).)+?) \[[^\]]+\]", line))
    return arsenal


def check(folder, squadron, arsenal):
    members = squadron["members"]
    names = [member["callsign"] for member in members]
    if not folder.name.endswith("-modded"):
        yield "the folder's name has to end in -modded"
    if squadron.get("tier") != 3:
        yield "its tier has to be 3: tiers 1 and 2 belong to the generated squadrons"
    if len(set(names)) != len(names):
        yield "two pilots share a callsign"
    if sum(member.get("lead", False) for member in members) != 1:
        yield "it needs exactly one leader"
    pictures = [picture.strip() for picture in squadron.get("emblem", "").split(",")]
    if not any((folder / picture).is_file() for picture in pictures):
        yield "none of its emblem pictures is there"
    if set(squadron.get("music", {})) != {"intro", "loop", "outro"}:
        yield "it needs music for the intro, the fight and the end"
    if squadron.get("radio", {}).get("fallback") is False:
        for member in members:
            # A lone ace has nobody to lose, and the second of a pair only the leader.
            loses_wingmen = len(members) > (1 if member.get("lead") else 2)
            needed = EVERY_PILOT if loses_wingmen else EVERY_PILOT - {"wingmanDown"}
            if missing := needed - set(member.get("lines", {})) - set(squadron["lines"]):
                yield f"{member['callsign']} has nothing to say for {', '.join(sorted(missing))}"
    text = json.dumps(squadron)
    for word in re.findall(r'"(?:speaker|flying|lost|subject)": "([^"]+)"', text):
        if word[0].isupper() and word not in names and not word.endswith((" Control", " Command")):
            yield f"the radio script names {word}, who is not in the squadron"
    if arsenal is None:
        return
    for member in members:
        jets = member.get("aircraft") or squadron["aircraft"]
        for jet in jets:
            if jet not in arsenal:
                yield f"{member['callsign']}: no aircraft is called {jet}"
        loadouts = [package["loadout"] for package in member.get("packages", [])]
        loadouts.append(member.get("loadout") or squadron.get("loadout") or {})
        for station, weapon in ((s, w) for loadout in loadouts for s, w in loadout.get("stations", {}).items()):
            fits = arsenal.get(jets[0], {}).get(station)
            if fits is None:
                yield f"{member['callsign']}: the {jets[0]} has no station {station}"
            elif weapon != "empty" and weapon not in fits:
                yield f"{member['callsign']}: {station} doesn't offer {weapon}"


def check_intro(folder, squadron):
    """What the game can't tell until the squadron comes. The rest of the file is read by check/game."""
    if not (folder / "intro.json").is_file():
        return
    intro = json.loads((folder / "intro.json").read_text("utf-8"))
    pilots = {member["callsign"]: member for member in squadron["members"]}
    for part in intro["shots"] + intro.get("radio", []):
        if part.get("pilot", squadron["members"][0]["callsign"]) not in pilots:
            yield f"its intro shows {part['pilot']}, who is not in the squadron"
    for line in intro.get("radio", []):
        # Only lines from the script have a recording.
        spoken = json.dumps([pilots.get(line["pilot"], {}).get("lines", {}), squadron["lines"]], ensure_ascii=False)
        if json.dumps(line["text"], ensure_ascii=False) not in spoken:
            yield f"in its intro {line['pilot']} says something that is not in the radio script: {line['text']}"


def main():
    arsenal = read_arsenal(sys.argv[1]) if len(sys.argv) > 1 else None
    files = sorted(FOLDER.glob("*/squadron.json"))
    squadrons = {file.parent: json.loads(file.read_text("utf-8")) for file in files}
    errors = [f"{folder.name}: {error}" for folder, squadron in squadrons.items() for error in (*check(folder, squadron, arsenal), *check_intro(folder, squadron))]
    titles = [squadron["squadron"] for squadron in squadrons.values()]
    if len(set(titles)) != len(titles):
        errors.append("two squadrons share a name")
    print("\n".join(errors) or f"{len(files)} squadrons are fine")
    return bool(errors) or not files


if __name__ == "__main__":
    sys.exit(main())
