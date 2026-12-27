#!/usr/bin/env python3
"""Builds docs/pack-guide.html, the interactive page about everything in the pack, and
src/modpack-balance/GuideFacts.cs, what the guide says about each aircraft, ship, vehicle and weapon, for the encyclopedia in the game.

    python3 tools/pack-guide/build.py            write both
    python3 tools/pack-guide/build.py --check    fail if one of them is out of date (CI)
    python3 tools/pack-guide/build.py --public DIR    write DIR/index.html, the copy for the public website

What we changed is read from the plugins' own source, so the page cannot disagree with them:
    src/modpack-balance/BalanceTable.cs   prices, ranks, radar signatures, armour: before and after
    src/modpack-balance/Arsenal.cs        tier and weapon nations of each aircraft, where weapons come from
    src/modpack-balance/HomeNations.cs    the nation each aircraft belongs to
    src/ship-damage/README.md             hits to sink per ship class
    src/airfield-limits                   which aircraft fly from ships, and the airbases that became too small for some
    missions/README.md                    what each mission starts you with
Everything else comes from two files here:
    pack-data.json   stats as the mods ship them, and what each station offered in the game (read_units.py updates both)
    notes.json       since: the newest published version, and the mods that came after it. Empty the list when a version is published.
                     aircraft_without_stats are installed but not in pack-data.json yet: only the game shows their mod.
                     Also mods (name, author, page, file names), the source of weapons whose file does not say, hangar groups, reasons for changes,
                     what each mission is about, and the money a player has had by each rank; edit by hand
"""
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
PAGE = ROOT / "docs" / "pack-guide.html"
BALANCE = ROOT / "src" / "modpack-balance"
FACTS = BALANCE / "GuideFacts.cs"
AI_USE = {"common": "Often", "rare": "Rarely, about one squadron at a time", "ace": "Only by named aces",
          "carried": "Only when a C-75 drops it", "never": "Never, it has no autopilot"}

NATIONS = {"NATO": "Western", "US": "American", "France": "French", "Europe": "European", "Israel": "Israeli",
           "Japan": "Japanese", "Russia": "Russian", "China": "Chinese", "Iran": "Iranian"}
SHIP_CLASSES = ["Patrol boat", "Corvette", "Frigate", "Destroyer", "Cruiser", "Battleship", "Carrier"]
VEHICLES = {"SAM R": "Radar SAM", "SAM IR": "Infrared SAM", "AAA": "Air defence gun", "SPAAG": "Air defence gun", "AA": "Air defence gun",
            "LADS": "Laser defence", "RDR": "Radar", "CMD": "Fire control", "TBM": "Ballistic missiles", "MLRS": "Artillery",
            "ARTY": "Artillery", "MBT": "Tank", "FRCV": "Fighting vehicle", "IFV": "Fighting vehicle", "APC": "Troop carrier", "AT": "Anti-tank",
            "MRAP": "Light vehicle", "LCV25": "Light vehicle", "CRV": "Light vehicle", "UGV": "Ground drone", "CEV": "Engineer",
            "FUEL": "Supply", "AMMO": "Supply", "TRK": "Supply"}


def read(path):
    return path.read_text(encoding="utf-8")


def block(source, start):
    """The text of one C# initialiser, from its name to its closing brace."""
    begin = source.index(start)
    return source[begin:source.index("\n        };", begin)] if "\n        };" in source[begin:] else source[begin:]


def quoted(text):
    return re.findall(r'"([^"]+)"', text)


def changes(source, table):
    """{key: (name, new value, author's value)} of one table in BalanceTable.cs."""
    row = r'new Change\("([^"]+)", "([^"]+)", ([\d.]+)f?, ([\d.]+)f?'
    found = {k: (n, float(new), float(old)) for k, n, new, old in re.findall(row, block(source, "Change[] " + table))}
    if not found:
        sys.exit(f"No rows found in {table} of BalanceTable.cs. Has its layout changed?")
    return found


def mod_of(source_file, mods):
    """The mod of a unit, from the file it came in or, for units read from the running game, from its key."""
    for mod, (_, _, _, prefixes) in mods.items():
        if any(source_file.startswith(p) for p in prefixes):
            return mod
    return None


def kind_of(weapon):
    """What a weapon is, from its name first and its listed effect second."""
    n = weapon["name"]
    if weapon.get("nuclear"):
        return "Nuclear"
    if re.search(r"tank|jammer|ecm|iews|radome|awacs|flare|smoke|cargo|battery|module|magazine|tail hook|ew aura|dispenser \(|ecs-|radar pod|targeting pod|refueling|ssq-|mjp-|yan-1|\[RK\]|package$|extended cabin|jet boosters|pontoons|rescue|searchlight", n, re.I) and "Pod AAM" not in n:
        return "Equipment"
    if re.search(r"q-4d|shrike \(|hydra|uav|drone|quadcopter|qs-46", n, re.I):
        return "Drone"
    if re.search(r"mjolnir", n, re.I):
        return "Anti-satellite"
    if weapon.get("gun") or re.search(r"\d ?mm|laser|tls|cannon|railgun|electromagnetic|arclight|apkws|^upk-", n, re.I):
        return "Gun or laser"
    if re.search(r"^(arad|agm-88|agm-122|kh-31p|kh-58|ld-10|yj-91|as-37|cm-102)", n, re.I):
        return "Anti-radar"
    if re.search(r"aam|aim-|mica|iris|^r-\d|^r\d|^pl-|python|derby|mmr|mrm|irm|3s-rmm|karambit|darkfire|starfire|archangel|9m39|ty-90|yasser|admm|mstm|^k-30m|sacm|meteor", n, re.I):
        return "Air to air"
    if re.search(r"^gbu|^pab|^gpo|^kab|^upab|^ls-6|^gb\d|^gsb|^gbm|^cbo|bomb|^pgm|aasm|^spice|grom|sffs|gs25|pod pab|^fab-|^kmgu", n, re.I):
        return "Bomb"
    if re.search(r"^agr|rocket|/ s-(8|13)", n, re.I):
        return "Rocket"
    effect = weapon.get("eff")
    if effect and effect[1] > max(effect[0], 0.05):
        return "Air to air"
    return "Ground or ship"


def nations_text(flags):
    names = [f.strip() for f in flags.split(",")]
    if "Any" in names:
        return ["All"]
    return [NATIONS[n] for n in names]


def home_nations():
    """{aircraft key: nation} that a source names, the same for our guesses, and the keys of aircraft without a nation."""
    source = read(BALANCE / "HomeNations.cs")
    named, guessed = (dict(re.findall(r'\["(\w+)"\] = "([\w ]+)"', block(source, "string> " + name))) for name in ("Of", "Guessed"))
    return named, guessed, set(quoted(block(source, "HashSet<string> Nobody")))


def ship_class(ship, own):
    if ship["key"] in own:
        return own[ship["key"]]
    for name in SHIP_CLASSES:
        if name.split()[0].lower() in ship["name"].lower():
            return name
    return {"FFG": "Frigate", "DD": "Destroyer", "CG": "Cruiser", "BB": "Battleship", "BBG": "Battleship"}.get(ship["key"].split("_")[-1], "Other")


def hits_table():
    rows = []
    for line in read(ROOT / "src" / "ship-damage" / "README.md").split("## Hits to sink a ship", 1)[1].split("\n## ")[0].splitlines():
        cells = [c.strip() for c in line.strip("|").split("|")]
        if line.startswith("|") and len(cells) == 4 and not cells[0].startswith(("Class", "---")):
            rows.append(cells)
    if len(rows) < 5:
        sys.exit("The hits table in src/ship-damage/README.md was not found.")
    return rows


def ship_rules():
    """{key: whether a modded aircraft flies from ships}, from the lists that Airfield Limits is checked with."""
    source = read(ROOT / "src" / "airfield-limits" / "check" / "rules" / "Check.cs")
    found = {}
    for name, allowed in (("stay", True), ("leave", False)):
        keys = re.findall(r'\("(\w+)", \d+', re.search(name + r" =\s*\{(.*?)\};", source, re.S)[1])
        if not keys:
            sys.exit(f"No aircraft found in the list {name} of src/airfield-limits/check/rules/Check.cs.")
        found.update({key: allowed for key in keys})
    return found


def table_rows(path, first_cell):
    """The rows of the Markdown table whose header starts with first_cell, without links."""
    lines = iter(read(path).splitlines())
    if not any(line.startswith(f"| {first_cell} |") for line in lines):
        sys.exit(f"{path.relative_to(ROOT)} has no table that starts with {first_cell}.")
    next(lines)  # the line of dashes
    rows = []
    for line in lines:
        if not line.startswith("|"):
            break
        rows.append([re.sub(r"\[(.*?)\]\(.*?\)", r"\1", cell.strip()) for cell in line.strip("|").split("|")])
    return rows


def closed_airbases(aircraft, to_come):
    """{key: airbases that an aircraft no longer flies from}, from the README of Airfield Limits. Aircraft that the
    game's report doesn't have yet (aircraft_to_come in notes.json) are skipped."""
    text = read(ROOT / "src" / "airfield-limits" / "README.md")
    table = [r for r in re.findall(r"^\| (.+?) \| \d+ m \| \d+ m \| (.+?) \|$", text, re.M)]
    if not table:
        sys.exit("The table of airbases in src/airfield-limits/README.md was not found.")
    closed = {}
    for name, bases in table:
        keys = [a["key"] for a in aircraft if name.split()[0] in a["name"].split()]
        if not keys and name in to_come.values():
            continue
        if len(keys) != 1:
            sys.exit(f"{name} in src/airfield-limits/README.md matches {len(keys)} aircraft of the guide.")
        closed[keys[0]] = bases
    return closed


def missions(about):
    rows = table_rows(ROOT / "missions" / "README.md", "Mission")
    unknown = {row[0] for row in rows} ^ (set(about) - {"Test Range"})
    if unknown:
        sys.exit(f"missions/README.md and \"missions\" in notes.json differ: {', '.join(sorted(unknown))}")
    return [["Test Range", about["Test Range"], "", "", "Everything", ""]] + [[row[0], about[row[0]], *row[1:]] for row in rows]


def collect():
    data = json.loads(read(HERE / "pack-data.json"))
    notes = json.loads(read(HERE / "notes.json"))
    table, arsenal = read(BALANCE / "BalanceTable.cs"), read(BALANCE / "Arsenal.cs")
    version = re.search(r"<Version>([\d.]+)</Version>", read(BALANCE / "ModpackBalance.csproj"))[1]
    mods, why = notes["mods"], notes["why"]

    tuned = {name: changes(table, name) for name in ("RadarCrossSection", "AircraftPrice", "AircraftRank", "WeaponPrice", "ShipPrice", "GroundPrice")}
    armour = {k: a for k, _, a in re.findall(r'new ShipChange\("([^"]+)", "([^"]+)", "([^"]+)"', table)}
    rules = {k: (tier, nations_text(n)) for k, tier, n in
             re.findall(r'new AircraftRule\("([^"]+)", "[^"]+", Tier\.(\w+), "([^"]+)"', arsenal)}
    homes, guesses, nobody = home_nations()
    unlisted = [k for k in rules if (k in homes) + (k in guesses) + (k in nobody) != 1]
    if unlisted:
        sys.exit(f"Give {', '.join(unlisted)} one line in src/modpack-balance/HomeNations.cs: under Of, Guessed or Nobody.")
    vanilla = set(quoted(block(arsenal, "HashSet<string> Vanilla")))
    outdated = set(quoted(block(arsenal, "HashSet<string> Outdated")))
    high_end = set(quoted(block(arsenal, "HashSet<string> HighEnd").splitlines()[0]))
    ace_only = set(quoted(block(arsenal, "HashSet<string> AceOnly")))
    made_for = dict(re.findall(r'\["([^"]+)"\] = "([^"]*)"', block(arsenal, "MadeFor")))
    origin = {}
    for nation, names in re.findall(r"\[Nation\.(\w+)\] = new\[\]\s*\{(.*?)\}", block(arsenal, "Origin"), re.S):
        origin.update({name: NATIONS[nation] for name in quoted(names)})
    copies = {}
    for copy, kept in re.findall(r'\["([^"]+)"\] = "([^"]+)"', block(arsenal, "string> SameAs")):
        copies.setdefault(kept, []).append(copy)
    chosen = set(re.findall(r'\["(\w+)"\] = "', block(arsenal, "string> Chosen")))

    used, warnings = set(), []

    def tune(kind, key, shipped):
        """The value in the pack, and [before, after] if we changed it."""
        if key not in tuned[kind]:
            return shipped, None
        used.add((kind, key))
        _, new, old = tuned[kind][key]
        return new, [old, new]

    on_ships = {**ship_rules(), **{key: True for key in notes["on_ships"]}}
    closed = closed_airbases(data["aircraft"], notes["aircraft_to_come"])
    for a in data["aircraft"]:
        if a["key"] in notes["aircraft_to_come"]:
            sys.exit(f"{a['key']} is in the game's report now: take it out of aircraft_to_come in notes.json.")
    wanted = set(re.findall(r'\["(\w+)"\] = "', block(read(BALANCE / "ReadyJobs.cs"), "string> Wanted")))
    unplanned = [a["name"] for a in data["aircraft"] if a["key"] not in wanted and any(items for _, _, items in a["stations"])]
    if unplanned:
        sys.exit(f"No ready-made loadouts for {', '.join(unplanned)}: add a line to Wanted in src/modpack-balance/ReadyJobs.cs.")
    # A real weapon that one aircraft's mod brings in a version of its own, with another reach and price. The game's report
    # lists each name once, so notes.json has the numbers of both.
    versions = notes["own_versions"]
    aircraft, carriers = [], {}
    for a in data["aircraft"]:
        key = a["key"]
        group, mod, ai = notes["aircraft"].get(key, ["Other", None, "common"])
        if mod is None:
            warnings.append(f"{a['name']} ({key}) has no line under \"aircraft\" in notes.json")
        price, price_change = tune("AircraftPrice", key, a.get("price"))
        rank, rank_change = tune("AircraftRank", key, a.get("rank"))
        rcs, rcs_change = tune("RadarCrossSection", key, a.get("rcs"))
        tier, nations = rules.get(key, ("Unsorted", ["All"]))
        changed = {n: c for n, c in (("price", price_change), ("rank", rank_change), ("rcs", rcs_change)) if c}
        stations = []
        for name, offered, items in a["stations"]:
            items = [[versions.get(weapon, {}).get(key, {}).get("name", weapon), *rest] for weapon, *rest in items]
            stations.append([name, offered, items])
            for weapon, _ in items:
                carriers.setdefault(weapon, {}).setdefault(key, []).append(name)
        ready = [[*job[:2], [[versions.get(weapon, {}).get(key, {}).get("name", weapon), *rest] for weapon, *rest in job[2]], *job[3:]] for job in a.get("ready") or []] or None
        aircraft.append({"key": key, "name": a["name"], "group": group, "mod": mod, "ai": ai, "tier": tier, "nations": nations, "home": homes.get(key, guesses.get(key)),
                         "home_guessed": key in guesses or None,
                         "price": price, "rank": rank, "rcs": rcs, "speed": a.get("speed"), "g": a.get("g"), "radar": a.get("radar"),
                         "hp": a.get("hp"), "armour": a.get("armour"), "flares": a.get("flares"), "changed": changed,
                         "why": why.get(key), "drones": notes["drones"].get(key), "note": notes["aircraft_note"].get(key), "chosen": key in chosen, "ready": ready, "stations": stations,
                         "ships": None if key in notes["ships_unknown"] else on_ships.get(key, False), "closed": closed.get(key),
                         "lost": on_ships.get(key) is False or None})

    by_key = {a["key"]: a for a in aircraft}
    # The price table names two weapons a little differently from the hangar, so match by key or by name.
    owned = [version for each in versions.values() for owner, version in each.items() if owner != "shared"]
    claimed = {version.get("key") for version in owned}
    by_name = {name: key for key, (name, _, _) in tuned["WeaponPrice"].items() if key not in claimed}
    listed = []
    for w in data["weapons"]:
        each = versions.get(w["name"], {})
        listed.append({**w, **each.get("shared", {})})
        listed += [{**w, **version} for owner, version in each.items() if owner != "shared"]
    weapons = []
    for w in listed:
        name, on = w["name"], carriers.get(w["name"], {})
        plain = re.sub(r" JDAM \(\d+lb\)$| \((B-52J|Su-35S)\)$", "", name)  # as BaseName in Loadouts.cs
        plain = plain.split(" / ")[-1]  # "B-8V20A / S-8KOM" is a pod of S-8KOM
        key = w.get("key") if w.get("key") in tuned["WeaponPrice"] else by_name.get(name)
        price, price_change = tune("WeaponPrice", key, w.get("price"))
        mod = notes["weapon_mods"].get(name) or ("game" if name in vanilla else mod_of(w["src"], mods) if w.get("src") else None)
        if mod is None and plain in origin:
            mod = "eroge-weapons"
        if mod is None and on:
            owners = {by_key[k]["mod"] for k in on}
            mod = owners.pop() if len(owners) == 1 else "macmillan" if name in made_for else None
        if price is not None and price < 0.01 and kind_of(w) == "Gun or laser":
            price = None  # the price of one round
        reach = w.get("range")
        if "[RK]" in name or reach is not None and reach < 0.1:
            reach = None  # vehicles and a rescue hoist
        rule = None
        if name in ace_only:
            rule = "Aces only"
        elif name in high_end:
            rule = "Mostly for Elite and Ace aircraft"
        elif name in made_for:
            rule = "Superplanes" + (f" and the {by_key[made_for[name]]['name']}" if made_for[name] in by_key else "") + " only"
        elif name in outdated:
            rule = "Outdated: mostly for the weakest aircraft"
        elif mod != "game" and w.get("nuclear"):
            rule = "Bombers and superplanes only"
        elif mod != "game" and (price or 0) >= 5:
            rule = "Super weapon: bombers and superplanes only"
        weapons.append({"name": name, "kind": kind_of(w), "mod": mod, "price": price, "range": reach, "mass": w.get("mass"),
                        "nation": origin.get(plain), "rule": rule, "changed": {"price": price_change} if price_change else {},
                        "why": why.get(key), "copies": copies.get(name), "on": on})

    ships = []
    for s in data["ships"]:
        key = s["key"]
        price, price_change = tune("ShipPrice", key, s.get("price"))
        change = {"price": price_change} if price_change else {}
        hull = s.get("armour")
        if key in armour:
            new = "/".join(armour[key].split("/")[:2])
            change["armour"], hull = [hull, new], new
            armour[key] = None
        mod = mod_of(s["src"] or s["key"], mods)
        ships.append({"key": key, "name": s["name"], "cls": ship_class(s, notes["ship_class"]), "mod": mod, "price": price, "armour": hull,
                      "launchers": s.get("launchers"), "missiles": s.get("missiles"), "guns": s.get("guns"), "lasers": s.get("lasers"),
                      "radar": s.get("radar"), "note": notes["ship_note"].get(key), "changed": change, "why": why.get(key)})
    vehicles = []
    for v in data["vehicles"]:
        price, price_change = tune("GroundPrice", v["key"], v.get("price"))
        vehicles.append({"key": v["key"], "name": v["name"], "cls": notes["vehicle_class"].get(v["key"]) or VEHICLES.get(v["code"], "Other"),
                         "battery": notes["battery"].get(v["key"]), "mod": mod_of(v["src"] or v["key"], mods),
                         "why": why.get(v["key"]), "price": price, "tier": v.get("tier"), "tough": v.get("tough"),
                         "changed": {"price": price_change} if price_change else {}})

    since = notes["since"]
    strangers = [mod for mod in since["mods"] if mod not in mods]
    if strangers:
        sys.exit(f"\"since\" in notes.json names unknown mods: {', '.join(strangers)}")
    absent = [name for kind, rows in tuned.items() for key, (name, _, _) in rows.items() if (kind, key) not in used]
    absent += [key for key, value in armour.items() if value]
    return {"about": {**data["about"], "version": version}, "mods": {k: v[:3] for k, v in mods.items()}, "aircraft": aircraft,
            "weapons": weapons, "ships": ships, "vehicles": vehicles, "hits": hits_table(), "missions": missions(notes["missions"]), "money": notes["money_by_rank"], "since": since, "absent": sorted(set(absent))}, warnings


def quote(text):
    """A C# string literal."""
    return json.dumps(text or "", ensure_ascii=False)


def number(value):
    return "" if value is None else f"{value:g}"


def fact_row(key, fields):
    return f"            [{quote(key)}] = new[] {{ {', '.join(map(quote, fields))} }},\n"


def facts(data):
    """GuideFacts.cs. The game itself knows the numbers as they are now, so only the ones before our changes are in it."""
    notes, table = json.loads(read(HERE / "notes.json")), read(BALANCE / "BalanceTable.cs")
    planes = {a["key"]: a for a in data["aircraft"]}
    tuned = {field: changes(table, name) for field, name in (("price", "AircraftPrice"), ("rank", "AircraftRank"), ("rcs", "RadarCrossSection"))}
    for key, mod in notes["aircraft_without_stats"].items():
        if key in planes:
            sys.exit(f"{key} has stats now: take it out of aircraft_without_stats in notes.json.")
        planes[key] = {"mod": mod, "why": notes["why"].get(key),
                       "changed": {field: [rows[key][2], rows[key][1]] for field, rows in tuned.items() if key in rows}}
    rows = []
    for key, plane in sorted(planes.items()):
        name, author = data["mods"][plane["mod"]][:2] if plane["mod"] else ("", "")
        before = [number(plane["changed"].get(field, [None])[0]) for field in ("price", "rank", "rcs")]
        fields = [name, author, AI_USE.get(plane.get("ai")), plane.get("why"), plane.get("drones"), *before]
        rows.append(fact_row(key, fields))

    def origin(row):
        return data["mods"][row["mod"]][:2] if row["mod"] else ("", "")

    def price_before(row):
        return number(row["changed"].get("price", [None])[0])

    units = [fact_row(u["key"], [*origin(u), u["cls"] if u["cls"] != "Other" else "", u.get("battery") or u.get("note"), u.get("why"), price_before(u)])
             for u in sorted(data["ships"] + data["vehicles"], key=lambda u: u["key"])]
    weapons = [fact_row(w["name"], [*origin(w), w.get("why"), price_before(w)])
               for w in sorted(data["weapons"], key=lambda w: w["name"]) if w["mod"] or w["changed"]]
    return f"""// Written by tools/pack-guide/build.py from the pack guide's data. Do not edit: change notes.json and run it again.
using System.Collections.Generic;

namespace ModpackBalance
{{
    /// <summary>What the pack guide says about each aircraft, ship, vehicle and weapon. HangarInfo explains the fields.</summary>
    internal static class GuideFacts
    {{
        internal static readonly Dictionary<string, string[]> Aircraft = new Dictionary<string, string[]>
        {{
{''.join(rows)}        }};

        /// <summary>Ships and vehicles, by key.</summary>
        internal static readonly Dictionary<string, string[]> Units = new Dictionary<string, string[]>
        {{
{''.join(units)}        }};

        /// <summary>Weapons, by the name the game shows.</summary>
        internal static readonly Dictionary<string, string[]> Weapons = new Dictionary<string, string[]>
        {{
{''.join(weapons)}        }};
    }}
}}
"""


def compact(value):
    if isinstance(value, dict):
        return {k: compact(v) for k, v in value.items() if v not in (None, {}, [])}
    if isinstance(value, list):
        return [compact(v) for v in value]
    return int(value) if isinstance(value, float) and value.is_integer() else value


def render(data):
    text = json.dumps(compact(data), ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
    return read(HERE / "template.html").replace("/*DATA*/null", text)


def public_page(data):
    """The page for the public website. Nothing about the pack's own files or its owner may be in there."""
    page = render({**data, "absent": []})
    title = "Maximum Yield, a Nuclear Option modpack"
    head = (f'<title>{title}</title>\n<meta name="description" content="Every aircraft, weapon, ship and ground unit of '
            'Maximum Yield, a Nuclear Option modpack: what they cost, what they can do and what was changed for balance.">')
    page, titles = re.subn(r'<title>.*?</title>\n<meta name="claude:search"[^>]*>', head, page)
    notice = ('<footer><p>Unofficial fan page. Nuclear Option belongs to Shockfront Studios, and each mod to its author. '
              'The mods are not hosted here.</p></footer>\n<div id="tray"')
    page, trays = re.subn('<div id="tray"', notice, page)
    page, styles = re.subn("</style>", "footer{color:var(--dim);padding:0 max(16px,calc(50vw - 640px)) 90px}\n</style>", page)
    if (titles, trays, styles) != (1, 1, 1):
        sys.exit("template.html has changed: public_page() in build.py no longer finds its title, tray or style.")
    private = re.search(r"tanged|[a-z]:\\\\|/users/|appdata|claude\.ai|claude:|password|nuclear-option-modpack|/pull/|"
                        r"[\w.+-]+@[\w-]+\.\w|data:image|<img", page, re.I)
    if private:
        sys.exit(f"Not for the public page: ...{page[max(0, private.start() - 60):private.end() + 60]}...")
    return page


def main():
    data, warnings = collect()
    page = render(data)
    for warning in warnings:
        print("Note:", warning)
    if "--public" in sys.argv:
        target = Path(sys.argv[sys.argv.index("--public") + 1]) / "index.html"
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(public_page(data), encoding="utf-8", newline="\n")
        print(f"Wrote {target}")
        return
    outputs = {PAGE: page, FACTS: facts(data)}
    if "--check" in sys.argv:
        old = [str(path.relative_to(ROOT)) for path, text in outputs.items() if not path.exists() or read(path) != text]
        if old:
            sys.exit(f"Out of date: {', '.join(old)}. Run python3 tools/pack-guide/build.py and commit what it writes.")
        print("The pack guide and GuideFacts.cs are up to date.")
        return
    for path, text in outputs.items():
        path.write_text(text, encoding="utf-8", newline="\n")
    print(f"Wrote {PAGE.relative_to(ROOT)}: {len(data['aircraft'])} aircraft, {len(data['weapons'])} weapons, "
          f"{len(data['ships'])} ships, {len(data['vehicles'])} vehicles, {len(page) // 1024} KB")


if __name__ == "__main__":
    main()
