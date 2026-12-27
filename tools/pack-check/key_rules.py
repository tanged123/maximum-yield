"""Rules for hotkeys, from the settings files of the pack. keys.toml lists the keys that are fine and where each one works."""
import tomllib
from collections import defaultdict
from itertools import combinations
from pathlib import Path

from findings import Finding

TABLE = Path(__file__).resolve().parent / "keys.toml"
RULES = {"F1", "F1-clash"}
TYPES = {"KeyCode", "KeyboardShortcut", "Key"}


def bound(text):
    """(section, setting, key) for each key that a BepInEx settings file sets. It says which settings are keys."""
    section = kind = ""
    for line in text.splitlines():
        line = line.strip()
        if line.startswith("["):
            section = line.strip("[]")
        elif line.startswith("# Setting type:"):
            kind = line.split(":", 1)[1].strip()
        elif "=" in line and not line.startswith("#"):
            setting, value = (part.strip() for part in line.split("=", 1))
            if kind in TYPES and value not in ("", "None"):
                yield section, setting, value
            kind = ""


def together(a, b, views):
    """Whether keys of two places can both be listening."""
    return a == b or "always" in (a, b) or "flight" in (a, b) and not {a, b} & set(views)


def where(mod, section, setting):
    elsewhere = mod.get("elsewhere", {})
    return elsewhere.get(setting) or elsewhere.get(section) or mod["when"]


def check(folder, installed=None):
    """`installed`: the ids of the plugins that are there. Settings files of other mods are leftovers and don't count."""
    table = tomllib.loads(TABLE.read_text("utf-8"))
    used = defaultdict(list)
    for path in sorted(Path(folder).glob("*.cfg")):
        mod = table["mods"].get(path.name)
        if mod is None and installed is not None and path.stem not in installed:
            continue
        for section, setting, key in bound(path.read_text("utf-8-sig", errors="replace")):
            entry = f"{section} / {setting} = {key}"
            if mod is None or entry not in mod["keys"]:
                yield Finding("F1", path.stem, f"{path.stem} has a key that isn't in keys.toml: {setting} = {key} [{section}]", entry)
            place = "flight" if mod is None else where(mod, section, setting)
            used[key].append((path.stem, setting, place))
    for key, users in sorted(used.items()):
        for (mod, setting, place), (other, its, there) in combinations(users, 2):
            if mod != other and together(place, there, table["views"]):
                yield Finding("F1-clash", key, f"{key} does two things: {mod} ({setting}) and {other} ({its})", f"{mod}, {other}")
        for mod, setting, place in users:
            # NOWT's keys were chosen with the game's in mind.
            if key in table["game"] and place not in table["views"] and not mod.startswith("nowt."):
                yield Finding("F1-clash", key, f"{key} is a key of the game, and {mod} uses it too ({setting})", f"game, {mod}")
