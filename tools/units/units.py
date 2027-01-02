"""Reads the records in units/ and says what is wrong with them. Everything that wants a fact about a unit starts here:

    import units
    records = units.load()    # {"aircraft": {key: record}, "ships": ..., "vehicles": ...}, or exits with a list of the problems

units/README.md explains the fields for people who add a unit.
"""
import json
import re
import sys
import tomllib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
FOLDER = ROOT / "units"
GUIDE = ROOT / "tools" / "pack-guide"
SYMBOLS = set((ROOT / "src" / "vanilla-markers" / "symbols" / "symbols.txt").read_text(encoding="utf-8").split())
HANGARS = ("Revetment", "Shelter", "Medium", "Large", "BunkerSmall", "BunkerMedium")

NATIONS = {"US", "Europe", "Russia", "China", "Japan", "South Korea",  # real ones
           "Boscali", "Primeva",  # the game's
           "Belka", "Osea", "Erusea", "Estovakia", "Leasath", "Usea",  # Ace Combat's
           "Pacific Federation",  # Project Wingman's
           "none"}
WEAPON_NATIONS = {"NATO", "US", "France", "Europe", "Israel", "Japan", "Russia", "China", "Iran", "Any"}
TIERS = {"Fodder", "Workhorse", "Advanced", "Elite", "Bomber", "Ace"}
GROUPS = {"Fighters", "Superplanes", "Attack and trainers", "Bombers", "Drones", "Superheavies", "Helicopters", "Support"}
SHIP_CLASSES = {"Patrol boat", "Corvette", "Frigate", "Destroyer", "Cruiser", "Battleship", "Carrier", "Airborne carrier", "Submarine", "Support"}
VEHICLE_CLASSES = {"Radar SAM", "Infrared SAM", "Air defence gun", "Laser defence", "Interceptor drones",
                   "Tank", "Fighting vehicle", "Anti-tank", "Troop carrier", "Light vehicle", "Reconnaissance", "Ground drone", "Engineer", "Supply",
                   "Artillery", "Ballistic missiles", "Cruise missiles", "Anti-ship missiles", "Attack drones",
                   "Gun emplacement", "Railgun, anti-air", "Railgun, anti-surface", "Railgun fire control",
                   "Radar", "Fire control", "Jammer", "Other"}
AI = {"common", "rare", "ace", "carried", "never"}
SHIP_AI = {"common", "rare", "earned", "placed", "never"}
VEHICLE_AI = {"common", "rare", "early", "never"}
AI_JOBS = {"prop", "light", "fighter", "attack", "bomber", "attack helicopter", "utility helicopter", "transport", "support", "drone",
           "submarine hunter"}
SIDES = {"Boscali", "Primeva"}
ARSENALS = SIDES | {"both"}
BIG_SPAN = 35  # metres, from here on a plane pours out angel flares

# Whose arsenal an aircraft is in when a mission's "Faction arsenals" switch is on, unless its record says otherwise.
ARSENAL_OF = {"Boscali": "Boscali", "US": "Boscali", "Europe": "Boscali", "Japan": "Boscali", "South Korea": "Boscali", "Osea": "Boscali", "Usea": "Boscali",
              "Primeva": "Primeva", "Russia": "Primeva", "China": "Primeva", "Belka": "Primeva", "Erusea": "Primeva", "Estovakia": "Primeva",
              "Leasath": "Primeva", "Pacific Federation": "both", "none": "both"}


# A field's rule takes its value and returns what is wrong with it, or None.

def text(value):
    return None if isinstance(value, str) and value.strip() == value != "" else "must be a text without spaces around it"


def shown_name(value):
    """Modpack Balance's settings file uses it as the name of a setting, which can't hold these characters."""
    return text(value) or ("must not contain any of = \\ \" ' [ ]" if re.search(r"[=\\\"'\[\]]", value) else None)


def flag(value):
    return None if value is True else "can only be true: leave it out otherwise"


def no(value):
    return None if value is False else "can only be false: leave it out otherwise"


def yes_or_no(value):
    return None if isinstance(value, bool) else "must be true or false"


def metres(value):
    return None if not isinstance(value, bool) and isinstance(value, (int, float)) and value >= 0 else "must be a length in metres"


def bundles(value):
    """They leave in pairs."""
    return None if not isinstance(value, bool) and isinstance(value, int) and value > 0 and value % 2 == 0 else "must be an even number of bundles"


def speed(value):
    return None if not isinstance(value, bool) and isinstance(value, (int, float)) and value > 0 else "must be a speed in km/h"


def height(value):
    return None if not isinstance(value, bool) and isinstance(value, (int, float)) else "must be a height in metres"


def ace_tier(value):
    return None if not isinstance(value, bool) and value in (0, 1, 2, 3) else "must be 1, 2 or 3, or 0 for no aces in it"


def one_of(allowed):
    return lambda value: None if isinstance(value, str) and value in allowed else f"must be one of: {', '.join(sorted(allowed))}"


def texts(value):
    if not isinstance(value, list) or not value:
        return "must be a list of texts"
    if len(set(map(str, value))) != len(value):
        return "names something twice"
    return next(filter(None, map(text, value)), None)


def callsign(value):
    """People say it on the radio, and Overwatch splits its lists of names at these characters."""
    return None if isinstance(value, str) and re.fullmatch(r"[A-Z][a-z]+", value) else "must be one word with a capital letter"


def some_of(allowed):
    return lambda value: texts(value) or next(filter(None, map(one_of(allowed), value)), None)


def weapons(value):
    """Modpack Balance joins them with commas."""
    return texts(value) or ("a weapon's name can't contain a comma" if any("," in name for name in value) else None)


def jobs(value):
    return texts(value) or ("one job per text, without a semicolon" if any(";" in job for job in value) else None)


def table_of(rule):
    def check(value):
        if not isinstance(value, dict) or not value:
            return "must be a table"
        return next((f"{key} {problem}" for key, entry in value.items() if (problem := rule(entry))), None)
    return check


def engine_limit(value):
    """Where the engines give out, in km/h, at sea level and high up."""
    if not isinstance(value, dict) or set(value) != {"sea", "high"} or any(speed(number) for number in value.values()):
        return "must be { sea = ..., high = ... }, in km/h"
    return None if 1300 <= value["sea"] <= value["high"] else "must be 1300 or more, and not lower high up"


def plane_armour(value):
    return None if isinstance(value, str) and re.fullmatch(r"\d+/\d+", value) else 'must be "pierce/blast", two whole numbers'


def radar_range(value):
    """In km. The pack's own radar planes see about 150."""
    return None if isinstance(value, (int, float)) and not isinstance(value, bool) and 10 <= value <= 200 else "must be a number of km from 10 to 200"


def changed(value):
    """A number we changed: ours, the author's and, if a published version had another one, that."""
    if not isinstance(value, dict) or not {"ours", "author"} <= set(value) <= {"ours", "author", "earlier"}:
        return "must be { ours = ..., author = ... }, and may have earlier = ..."
    if any(isinstance(number, bool) or not isinstance(number, (int, float)) or number < 0 for number in value.values()):
        return "must hold numbers from 0 up"
    if value["ours"] == value["author"]:
        return "is the author's own number: leave it out"
    return "has the same number as ours and earlier" if value["ours"] == value.get("earlier") else None


def rank(value):
    return changed(value) or (None if all(isinstance(number, int) and number <= 7 for number in value.values()) else "must hold whole ranks from 0 to 7")


def rule_earlier(value):
    if not isinstance(value, dict) or set(value) != {"tier", "weapons_of"}:
        return "must be { tier = ..., weapons_of = [...] }"
    return one_of(TIERS)(value["tier"]) or some_of(WEAPON_NATIONS)(value["weapons_of"])


def armour(value):
    return None if isinstance(value, str) and re.fullmatch(r"\d+/\d+/\d+/\d+", value) else 'must be "pierce/blast/tier/toughness", four whole numbers'


# One vehicle in several versions: the lists of the menus show it as one row that opens.
VERSIONS = {"family": text, "version": text, "leads_family": flag}

AIRCRAFT = {
    **VERSIONS,
    "name": shown_name, "rename": flag, "code": text, "mod": text, "map_from_model": flag,
    "kind": one_of({"submarine", "weapon", "hidden"}),
    "group": one_of(GROUPS), "ai": one_of(AI), "ai_jobs": some_of(AI_JOBS), "callsign": callsign, "earned": flag,
    "nation": one_of(NATIONS), "nation_guessed": flag, "arsenal": one_of(ARSENALS),
    "tier": one_of(TIERS), "weapons_of": some_of(WEAPON_NATIONS), "rule_earlier": rule_earlier,
    "loadouts": jobs, "heavy": flag, "prefers_real_weapons": flag, "own_weapons": table_of(text),
    "price": changed, "rank": rank, "radar_size": changed, "top_speed": speed, "engine_limit": engine_limit, "armour": plane_armour,
    "radar_range": radar_range,
    "carries": weapons, "carries_added": weapons, "never_carries": texts, "gear": texts, "not_on_station": table_of(texts),
    "no_nuclear": flag, "ignore_author_loadouts": flag, "own_racks": text,
    "borrowed_skins": flag, "skin_names": texts, "fastest": speed,
    "ace_tier": ace_tier, "takeoff_music": text, "no_own_music": flag,
    "from_ships": yes_or_no, "tail_hook": yes_or_no, "hook_misleads": flag, "lands_vertically": flag,
    "span": metres, "length": metres, "takeoff": metres, "hangars": some_of(HANGARS),
    "large_hangar_only": flag, "helipad_only": flag, "angel_flares": flag, "chaff": bundles,
    "why": text, "note": text, "drones": text, "in_guide": no, "in_missions": no,
}
# What a record can't do without, by its kind. None is an ordinary aircraft, which players find in the hangar.
AIRCRAFT_NEEDS = {
    None: {"name", "mod", "group", "ai", "nation", "tier", "weapons_of", "loadouts"},
    "submarine": {"name", "mod", "nation", "weapons_of"},
    "weapon": {"name", "mod"},
    "hidden": {"name", "mod"},
}


SHIP = {**VERSIONS, "name": shown_name, "rename": flag, "mod": text, "class": one_of(SHIP_CLASSES), "symbol": one_of(SYMBOLS), "map_from_model": flag,
        "ai": one_of(SHIP_AI), "side": one_of(SIDES), "arsenal": one_of(ARSENALS), "hunts_submarines": flag,
        "price": changed, "armour": armour, "height": height, "why": text, "note": text}
VEHICLE = {**VERSIONS, "name": shown_name, "rename": flag, "mod": text, "class": one_of(VEHICLE_CLASSES), "symbol": one_of(SYMBOLS),
           "ai": one_of(VEHICLE_AI), "stands_in_for": texts, "side": one_of(SIDES), "arsenal": one_of(ARSENALS), "counterpart": text,
           "needs_enemy_ships": flag,
           "price": changed, "height": height, "building": flag, "why": text, "note": text}
NEEDS = {None: {"name", "mod", "class", "symbol"}}

# The files in units/: what a record may hold, and what it needs.
FILES = {"aircraft": (AIRCRAFT, AIRCRAFT_NEEDS), "ships": (SHIP, NEEDS), "vehicles": (VEHICLE, NEEDS)}


def arsenal(record, vehicles):
    """The side whose arsenal a unit is in, "both", or None if its record doesn't settle it."""
    if chosen := record.get("arsenal") or record.get("side") or ARSENAL_OF.get(record.get("nation")):
        return chosen
    replaced = record.get("stands_in_for")
    if not isinstance(replaced, list) or not replaced:
        return None
    owners = {vehicles.get(str(key), {}).get("arsenal", "both") for key in replaced}
    return owners.pop() if len(owners) == 1 else "both"


def problems_with_the_arsenal(file, record, known):
    """What is wrong with the side a ship or vehicle is kept to."""
    if "side" in record and "arsenal" in record:
        yield "arsenal repeats side: leave one out"
    if file == "ships" and record.get("ai") != "placed" and arsenal(record, {}) is None:
        yield "arsenal is missing, which every ship without a side needs"
    if file != "vehicles":
        return
    kept_to_a_side = record.get("mod") == "game" and record.get("arsenal") in SIDES
    if kept_to_a_side != ("counterpart" in record):
        yield "counterpart goes with the game's own vehicles of one side, and only with those"
    elif kept_to_a_side:
        other = known.get(str(record["counterpart"]), {})
        if other.get("mod") != "game" or other.get("arsenal") == record["arsenal"]:
            yield "counterpart must be a vehicle of the game that the other side has"


def families(units_of_a_kind):
    """{family: [key, ...]}, each with the unit first that the family goes by, the others as in the file."""
    members = {}
    for key, record in units_of_a_kind.items():
        if "family" in record:
            members.setdefault(str(record["family"]), []).append(key)
    return {family: sorted(keys, key=lambda key: "leads_family" not in units_of_a_kind[key]) for family, keys in members.items()}


def problems_with_the_families(units_of_a_kind):
    """What is wrong with the families of one file."""
    for family, keys in families(units_of_a_kind).items():
        if len(keys) < 2:
            yield f"{keys[0]} is alone in the family {family}: leave it out"
        leads = [key for key in keys if "leads_family" in units_of_a_kind[key]]
        if len(leads) > 1:
            yield f"{' and '.join(leads)} both lead the family {family}"


def problems_of(record, fields, needs):
    """What is wrong with one record by itself."""
    for field in sorted(needs - set(record)):
        yield f"{field} is missing"
    for field, value in record.items():
        if field not in fields:
            yield f"{field} is not a field that units.py knows"
        elif problem := fields[field](value):
            yield f"{field} {problem}"
    for field in ("version", "leads_family"):
        if field in record and "family" not in record:
            yield f"{field} needs family"
    if "carries_added" in record and "carries" not in record:
        yield "carries_added needs carries"
    if "group" in record and record.get("ai") in ("common", "rare", "ace") and "ai_jobs" not in record:  # a ship has no group
        yield "ai_jobs is missing, which every aircraft that the AI can fly needs"
    if "ai_jobs" in record and "group" in record and "callsign" not in record and record.get("nation") != "none":
        yield "callsign is missing, which every aircraft that the AI can fly needs"
    if record.get("group") in ("Fighters", "Superplanes") and "ace_tier" not in record:
        yield "ace_tier is missing, which every fighter and superplane needs"
    if "no_own_music" in record and "takeoff_music" not in record:
        yield "no_own_music needs takeoff_music"
    if "hook_misleads" in record and "from_ships" not in record:
        yield "hook_misleads needs from_ships"
    if "group" in record and not metres(record.get("span")) and record["span"] >= BIG_SPAN and record.get("group") != "Superplanes" and "angel_flares" not in record:
        yield f"angel_flares is missing, which every plane with a span of {BIG_SPAN} m or more has"
    if "earned" in record and record.get("ai") != "ace":
        yield "earned needs ai = \"ace\": the ordinary AI gets the others anyway"
    if "code" in record and "rename" in record and not str(record["name"]).startswith(str(record["code"])):
        yield "code must be the start of the name"


def problems_with_the_ai(file, record, known):
    """What is wrong with how the computer uses a ship or vehicle. The game's own are used as the game likes."""
    modded = record.get("mod") != "game"
    if modded and "ai" not in record:
        yield "ai is missing, which every modded ship and vehicle needs"
    if not modded and "ai" in record:
        yield "ai is only for modded ones"
    if file != "vehicles":
        return
    if ("stands_in_for" in record) != (record.get("ai", "never") != "never"):
        yield "stands_in_for goes with every ai but \"never\", and only with those"
    replaced = record.get("stands_in_for")
    for key in replaced if isinstance(replaced, list) else ():
        if known.get(str(key), {}).get("mod") != "game":
            yield f"stands_in_for must name vehicles of the game, and {key} is none"


def problems(records, mods, reported):
    """Everything wrong with the records. mods are the known mods, reported is {file: {key: name}} from the game's last report."""
    found = []
    for file, units in records.items():
        fields, needs = FILES[file]
        for key, record in units.items():
            kind = record.get("kind")
            needed = needs.get(kind, set()) if isinstance(kind, (str, type(None))) else set()
            found += [f"{file}, {key}: {problem}" for problem in problems_of(record, fields, needed)]
            if "mod" in record and record["mod"] not in mods and "in_guide" not in record:
                found.append(f"{file}, {key}: mod {record['mod']} is not under \"mods\" in tools/pack-guide/notes.json")
            if file != "aircraft":
                found += [f"{file}, {key}: {problem}" for problem in problems_with_the_ai(file, record, units)]
                found += [f"{file}, {key}: {problem}" for problem in problems_with_the_arsenal(file, record, units)]
        found += [f"{file}, {problem}" for problem in problems_with_the_families(units)]
        by_name = {}
        for key, record in units.items():
            by_name.setdefault(record.get("name"), []).append(key)
        if file != "vehicles":  # the game itself has two called Radar Container
            found += [f"{file}: {' and '.join(keys)} have the same name, {name}" for name, keys in by_name.items() if name and len(keys) > 1]
    everything = [(file, key, record) for file, units in records.items() for key, record in units.items()]
    homes = {}
    for file, key, _ in everything:
        homes.setdefault(key, []).append(file)
    found += [f"{key} is in {' and '.join(files)}: a unit has one record" for key, files in homes.items() if len(files) > 1]
    known = {key: record for _, key, record in everything}
    tracks = {record.get("name") for record in known.values() if record.get("mod") == "game"}
    found += [f"{file}, {key}: takeoff_music must be the name of one of the game's aircraft"
              for file, key, record in everything if "takeoff_music" in record and record["takeoff_music"] not in tracks]
    for file, names in reported.items():
        for key, name in names.items():
            if key not in known:  # the game reports submarines as ships, but builds some as aircraft
                found.append(f"{file}, {key} ({name}): the game has it, but it has no record in units/{file}.toml")
            elif known[key].get("name") != name:
                found.append(f"{homes[key][0]}, {key}: the game shows it as {name}, the record says {known[key].get('name')}")
    return found


def load():
    """The checked records. Exits with every problem at once if there are any."""
    records = {}
    for file in FILES:
        try:
            records[file] = tomllib.loads((FOLDER / f"{file}.toml").read_text(encoding="utf-8"))
        except tomllib.TOMLDecodeError as error:
            sys.exit(f"units/{file}.toml can't be read: {error}")
    mods = json.loads((GUIDE / "notes.json").read_text(encoding="utf-8"))["mods"]
    report = json.loads((GUIDE / "pack-data.json").read_text(encoding="utf-8"))
    if found := problems(records, mods, {file: {unit["key"]: unit["name"] for unit in report[file]} for file in FILES}):
        sys.exit("The records in units/ have problems:\n  " + "\n  ".join(found))
    return records
