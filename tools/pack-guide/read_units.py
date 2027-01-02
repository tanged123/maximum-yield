#!/usr/bin/env python3
"""Puts the numbers that Modpack Balance lists from the running game into pack-data.json.

    python3 tools/pack-guide/read_units.py <BepInEx/ModpackBalance-units.tsv> [<BepInEx/ModpackBalance-loadouts.txt> <plugin version>
        [<BepInEx/ModpackBalance-ready.tsv>]]
    python3 tools/pack-guide/build.py

The second file lists the weapons that each station offered. With it, the stations of every aircraft are read again and
weapons that are new there are added. The last file holds the ready-made loadouts.

A price, rank, radar signature or armour that a record in units/ or BalanceTable.cs changes is left alone, because the game
shows our value and pack-data.json holds the author's. Units that are new here are added, and then need a record in units/.

A unit with "expected" in pack-data.json was entered by hand from its mod before the game had listed it, and the page says so.
Its first report replaces those numbers and stations and takes the mark away.
"""
import json
import re
import sys
from pathlib import Path

import build
import units

DATA = Path(__file__).resolve().parent / "pack-data.json"
SECTIONS = {"aircraft": "aircraft", "weapon": "weapons", "ship": "ships", "vehicle": "vehicles"}
# The numbers that a record can change: {(kind, the report's name for it): the record's}
CHANGED = {("aircraft", "price"): "price", ("aircraft", "rank"): "rank", ("aircraft", "rcs"): "radar_size",
           ("ship", "price"): "price", ("ship", "armour"): "armour", ("vehicle", "price"): "price"}
TEXT = {"armour", "code", "roles", "yield"}
# The E-9's dish is a radar that hangs on a pylon, so the game's own number for the aircraft is only its nose radar.
# The Atlas's radar finds nothing, it only gives the ship away.
# R-27ER is the Multi-Missile copy there, which we hide.
# The game lists one of several drop tanks of that name, and which one changes from start to start.
KEEP = {("E9_Blackout", "radar"), ("baanish_arsenal_188", "radar"), ("R-27ER", "price"), ("R-27ER", "mass"), ("R-27ER", "range"),
        ("1000L Drop Tank", "range")}

# A list the Bastion keeps for its own armament organizer. It repeats the weapons of its real stations.
NOT_STATIONS = {"SHGT_ArmamentCatalog"}

# Some mods add racks to these two later in a session, so a report often lacks weapons that they do have.
KEEP_STATIONS = {"JP_KRB67_A", "PALA_KR44_Revenant"}

# The loadout report shortens some names, and the guide lists a weapon once.
SAME = {"J35 arresting hook": "Tail Hook", "AAM-98i": "AAM-98i CinderSpear", "AGM-27": "AGM-27 Pyre", "AGM-76": "AGM-76 Atlatl", "AGR-37": "AGR-37 Jester", "GPO-2P": "GPO-2P Auger",
        "IRM-S5": "IRM-S5 Gladius", "MRM-S4": "MRM-S4 Broadsword", "SAAM-18": "SAAM-18 Karambit",
        "AAM-29": "AAM-29 Scythe", "AAM-36": "AAM-36 Scimitar", "AGR-18": "AGR-18 Lynchpin", "AGR-24": "AGR-24 Kingpin",
        "AGM-111": "AGM-111 Nemesis", "AIR-2": "AIR-2 Genie (1.5kt)", "HSM-750": "HSM-750 Starfall", "ASHM-300": "AShM-300", "DARKFIRE": "Darkfire", "STARFIRE": "Starfire",
        "Tusko-B": "Tusko-B (HE)",
        # Two packs' copies of one missile, with the same price (StandIns in Arsenal.cs)
        "AIM-9M Sidewinder": "AIM-9M", "AIM-9X Sidewinder": "AIM-9X", "AIM-2000 IRIS-T": "IRIS-T",
        # Drones as wingmen
        "FQ-102 (A2A)": "FQ-102 Hydra (A2A)", "FQ-102 (A2G)": "FQ-102 Hydra (A2G)"}
# From mods that aren't published, so the guide doesn't list them either: the Su-30VXN's missile, which fits other aircraft too.
NOT_PUBLISHED = {"VK-24M Striga"}
# Keys of units the guide leaves out: NO Infantry's soldiers and field equipment have no records in units/ yet.
LEFT_OUT = ("LEO_",)
# Weapons whose rack has another name than the weapon in the units file.
UNIT_NAMES = {"Chin Laser 80kW": "Chin Laser Cannon", "QS-46 Vandal (AGM-48 x21)": "QS-46 (AGM-48)", "QS-46 Vandal (Anti-Armor)": "QS-46 (ARMOR)",
              "QS-46 Vandal (Bombing)": "QS-46 (BOMBS)", "QS-46 Vandal (Multirole)": "QS-46 (MULTI)", "QS-46 Vandal (Stand-off)": "QS-46 (GLIDE)",
              "LT-324": "LT-324 ASW torpedo", "LT-324G": "LT-324G glide ASW torpedo", "DCB-200": "DCB-200 depth charge",
              "DCB-500": "DCB-500 depth charge", "DCB-1500": "DCB-1500 depth charge", "DCB-C6": "DCB-C6 depth charge",
              "SB-P": "SB-P ×8", "SB-A": "SB-A ×8", "SB-Mix": "SB-Mix ×16", "SB-Hunt": "SB-Hunt ×25",
              "2A42 30 mm (460)": "2A42", "UPK-23-250": "GSh-23L"}


def tuned_units():
    """{(kind, field): keys and names of the units whose number we change}"""
    records = units.load()
    tuned = {(kind, number): {key for key, unit in records[SECTIONS[kind]].items() if field in unit} for (kind, number), field in CHANGED.items()}
    weapons = build.changes(build.read(build.BALANCE / "BalanceTable.cs"), "WeaponPrice")
    tuned["weapon", "price"] = set(weapons) | {name for name, _, _ in weapons.values()}
    return tuned


def parse(line):
    kind, key, name, *cells = line.rstrip("\r\n").split("\t")
    fields = {}
    for cell in cells:
        field, value = cell.split("=", 1)
        fields[field] = value if field in TEXT else float(value) if kind != "unreadable" else value
    return kind, key, name, fields


def merge(data, lines, tuned):
    """Updates data in place and returns the names of new units."""
    index = {kind: {u["name"] if kind == "weapon" else u["key"]: u for u in data[section]} for kind, section in SECTIONS.items()}
    hidden = {key for key, plane in units.load()["aircraft"].items() if plane.get("kind") == "hidden" or "in_guide" in plane}
    added = []
    for line in lines:
        kind, key, name, fields = parse(line)
        if key.startswith(LEFT_OUT) or kind == "aircraft" and key in hidden:
            continue
        if kind == "aircraft" and key in index["ship"]:
            kind = "ship"  # submarines are built as aircraft; the first time, add their line to pack-data.json by hand
            fields = {field: value for field, value in fields.items() if field in ("price", "armour", "radar")}
        if kind not in SECTIONS:
            print(f"Skipped {name} ({key}): {fields.get('error', kind)}")
            continue
        unit = index[kind].get(key)
        if unit is None:
            if kind == "weapon":
                continue  # racks have many names for one weapon; those in the guide come from the loadout report
            unit = {"key": key, "name": name, "src": "", **({"stations": []} if kind == "aircraft" else {})}
            data[SECTIONS[kind]].append(unit)
            index[kind][key] = unit
            added.append(f"{name} ({key})")
        if kind == "vehicle":
            unit["name"] = name
            unit.pop("expected", None)
        fields.pop("roles", None)  # for finding weapons that a mod left unrated; the guide doesn't show it
        for field, value in fields.items():
            if {key, unit.get("key")} & tuned.get((kind, field), set()):
                continue
            if (key, field) in KEEP:
                continue
            if value in (0.0, "") and field in ("hp", "speed", "g", "price", "mass"):
                continue  # not set, rather than really zero
            unit[field] = bool(value) if field in ("nuclear", "gun") else int(value) if isinstance(value, float) and value.is_integer() else value
    return added


def weapon_and_quantity(rack):
    """"R-77-1 (Internal) x3" is three R-77-1, and "AN/SSQ-53F (x4)" is four sonobuoys."""
    rack = rack.removesuffix(" [internal]")  # how the J-35's mod names a rack in its bays
    if rack == "4AGM (AGM-48 x4)":
        return "AGM-48", 4
    if pod := re.match(r"SWP-42 \((\d+) x (.+)\)$", rack):  # the Opala's closed pod
        return SAME.get(pod[2], pod[2]), int(pod[1])
    name = re.sub(r"^LEGACY: | \(Internal\)|APU-60 ", "", rack)
    count = None if " + " in name else re.match(r"(.+?) ?(?:[x×](\d+)|\(x(\d+)\))(?: \((?:[Rr]otary|HSAB)\))?$", name)
    name, quantity = (count[1], int(count[2] or count[3])) if count else (name, 1)
    if name == "20mm Rotary Cannon" and quantity > 1:  # the Adder's; every other gun has its rounds in brackets
        name, quantity = f"{name} ({quantity} rounds)", 1
    return SAME.get(name.strip(), name.strip()), quantity


def stations(report):
    """{aircraft key: {station: (options offered, {weapon: quantities that stay})}} from the loadout report."""
    aircraft, offered = {}, None
    for line in report.splitlines():
        if line.startswith("=== Shown in the hangar: "):
            items = {}  # repeats a station that is listed elsewhere
        elif plane := re.match(r"=== .* \((\S+)\)(?:, changed later)?$", line):
            offered = aircraft.setdefault(plane[1], {})
        elif station := re.match(r"(\S.*): \d+ of (\d+)$", line):
            items = {}
            if int(station[2]) and station[1] not in NOT_STATIONS:
                offered[station[1]] = (int(station[2]), items)
        elif line.startswith("  stays: "):
            for rack, _ in re.findall(r"(.+?) \[([^\]]*)\](?:, |$)", line[len("  stays: "):]):
                name, quantity = weapon_and_quantity(rack)
                if name in NOT_PUBLISHED or name.startswith("Davy Crockett"):  # NO Infantry's, on the Ka-50 by mistake
                    continue
                items.setdefault(name, set()).add(quantity)
    return aircraft


def merge_stations(data, report):
    """Replaces the stations in data and returns the names of new weapons."""
    known = {w["name"] for w in data["weapons"]}
    planes = {plane["key"] for plane in data["aircraft"]}
    seen = {key: offered for key, offered in stations(report).items() if key in planes}  # not submarines or hidden variants
    for plane in data["aircraft"]:
        if plane["key"] in seen and plane["key"] not in KEEP_STATIONS:
            by_hand = plane.pop("expected", False)
            missing = [name for name, _, _ in plane["stations"] if name not in seen[plane["key"]] and not by_hand]
            if missing:
                print(f"{plane['name']} kept as it was: the report lacks its {', '.join(missing)}. Take its stations out of {DATA.name} if they are gone.")
                continue
            plane["stations"] = [[name, count, [[w, sorted(q)] for w, q in items.items()]] for name, (count, items) in seen[plane["key"]].items()]
    listed = {w for plane in seen.values() for _, items in plane.values() for w in items}
    new = sorted(listed - known)
    data["weapons"] += [{"name": name} for name in new]
    # Weapons entered by hand with their aircraft: the report may call them something else.
    carried = {weapon for plane in data["aircraft"] for _, _, items in plane["stations"] for weapon, _ in items}
    data["weapons"] = [weapon for weapon in data["weapons"] if weapon["name"] in carried or not weapon.get("expected")]
    for weapon in data["weapons"]:
        if weapon["name"] in listed and weapon.pop("expected", False):
            new.append(weapon["name"])
    return new


# As in LoadoutPlanner.cs: the stations that are inside the aircraft.
BAY = re.compile(r"\b(bay|bays|internal|magazine|heater)\b", re.I)


def promises():
    """What names of ready-made loadouts promise: {job: weapons}, and {(aircraft, job): more weapons that count for it}."""
    planner = build.read(build.BALANCE / "LoadoutPlanner.cs")
    kinds = {kind: set(f"{real}|{own}".split("|")) for kind, real, own in re.findall(r'\["(\w+)"\] = \(Names\("([^"]*)"\), Names\("([^"]*)"\)\)', planner)}
    table = planner.split("Dictionary<string, string> Promised")[1].split("};")[0]
    promised = {job: names.split("|") for job, names in re.findall(r'\["([^"]+)"\] = "([^"]+)"', table)}
    more = {}
    # A slash parts two names, but not in "BLU-27/B Napalm". LoadoutPlanner.cs reads them the same way.
    for key, plane in units.load()["aircraft"].items():
        for kind, names in plane.get("own_weapons", {}).items():
            for job in promised:
                if kind in promised[job]:
                    more.setdefault((key, job), set()).update(name.strip() for name in re.split(r"/(?!B\b)", names))
        for entry in plane.get("loadouts", []):
            job, _, names = entry.partition(":")
            more.setdefault((key, job.strip()), set()).update(name.strip() for name in re.split(r"\||/(?!B\b)", names) if name.strip() and "@" not in name)
    return {job: set().union(*(kinds[kind] for kind in names)) for job, names in promised.items()}, more


def broken_promises(lines, report, units):
    """Loadouts such as "Cruise missiles" whose other missiles and bombs both outweigh and outnumber what the name says."""
    promised, more = promises()
    # Only missiles and bombs have ratings. A fifth of leeway, because the plugin weighs the racks too.
    mass = {name: fields.get("mass", 0) for kind, _, name, fields in map(parse, units) if kind == "weapon" and "roles" in fields}
    ready = {"aircraft": [{"key": key} for key in {line.split("\t")[1] for line in lines}]}
    merge_ready(ready, lines, report)
    faults = []
    for plane in ready["aircraft"]:
        for job, _, carried in plane.get("ready", []):
            if job not in promised:
                continue
            right = promised[job] | more.get((plane["key"], job), set())
            # The game shows a nuclear weapon's yield, and the records may name it without.
            fits = lambda name: name in right or re.sub(r" \([\d.]+[kM]t\)$", "", name) in right
            meant = {name: count for name, count in carried if fits(name)}
            other = {name: count for name, count in carried if not fits(name) and name in mass}
            if meant and not weigh(meant, mass):
                continue  # the mod doesn't say what its weapon weighs
            if sum(other.values()) > sum(meant.values()) and 0.8 * weigh(other, mass) > weigh(meant, mass):
                faults.append(f"{plane['key']}, {job}: mostly " + ", ".join(f"{name} x{count}" for name, count in other.items()))
    return sorted(faults)


def weigh(carried, mass):
    return sum(count * mass.get(name, 0) for name, count in carried.items())


def ready_faults(lines, report, guns):
    """Ready-made loadouts that the hangar can't fit, and Stealth ones that hang something outside."""
    racks = {key: weapon_and_quantity(rack)[0] for rack, key in re.findall(r"(?:^  [^:]+: |, )(.+?) \[([^\]]+)\](?=, |$)", report, re.M)}
    names, faults = {}, []
    for line in report.splitlines():
        if line.startswith("=== Shown in the hangar: "):
            current = []  # repeats stations that are listed elsewhere
        elif plane := re.match(r"=== .* \((\S+)\)(?:, changed later)?$", line):
            later = plane[1] in names  # lists only the stations that changed
            current = [] if later else names.setdefault(plane[1], [])
        elif (station := re.match(r"(\S.*): \d+ of \d+$", line)) and station[1] not in NOT_STATIONS:
            current.append(station[1])
    for line in lines:
        kind, key, *cells = line.split("\t")
        if kind != "loadout" or key not in names:
            continue
        job, _, _, *mounts = cells
        if len(mounts) > len(names[key]):
            faults.append(f"{key}, {job}: {len(mounts)} entries for {len(names[key])} stations")
        elif job == "Stealth":
            faults += [f"{key}, Stealth: {racks.get(mount, mount)} on {station}" for station, mount in zip(names[key], mounts)
                       if mount and not BAY.search(station) and racks.get(mount, mount) not in guns | {"Tail Hook"}]
    return faults


def merge_ready(data, lines, report):
    """Replaces the ready-made loadouts: [job, for players only, [[weapon, how many], ...]]."""
    racks = {key: weapon_and_quantity(rack) for rack, key in re.findall(r"(?:^  [^:]+: |, )(.+?) \[([^\]]+)\](?=, |$)", report, re.M)}
    points, ready = {}, {}
    for line in lines:
        kind, key, *cells = line.split("\t")
        if kind == "points":
            points[key] = [int(n) for n in cells]
        elif kind == "loadout":
            job, players_only, _, *mounts = cells
            carried = {}
            for count, mount in zip(points[key], mounts):
                if mount and racks.get(mount, ("", 0))[0] != "Tail Hook":
                    weapon, rounds = racks.get(mount, (mount, 1))
                    carried[weapon] = carried.get(weapon, 0) + count * rounds
            ready.setdefault(key, []).append([job, players_only == "1", list(map(list, carried.items()))])
    for plane in data["aircraft"]:
        if plane["key"] in ready:
            plane["ready"] = ready[plane["key"]]
        else:
            plane.pop("ready", None)


def fill_weapons(data, names, lines):
    """Numbers for new weapons, whose rack may be named "Twin 50mm Chaingun (240 rounds)"."""
    units = {name: (key, fields) for kind, key, name, fields in map(parse, lines) if kind == "weapon"}
    for weapon in data["weapons"]:
        if weapon["name"] not in names:
            continue
        name = weapon["name"]
        plain = re.sub(r" +\(\d+( rounds)?\)$", "", name)
        unit = units.get(UNIT_NAMES.get(name)) or units.get(plain) or units.get(plain.split(" / ")[-1]) or units.get(re.sub(r"^QS-46 Vandal \((.*)\)$", lambda m: f"QS-46 ({m[1].upper()})", name))
        if unit is None:
            print(f"No numbers for {name}")
            continue
        key, fields = unit
        weapon["key"] = key
        for field in ("price", "mass", "range"):
            if fields.get(field):
                weapon[field] = fields[field]
        weapon.update({flag: bool(fields.get(flag)) for flag in ("nuclear", "gun")})


def write(data):
    """One unit per line, so that a change is easy to read in git."""
    sections = [f'"about": {json.dumps(data["about"], ensure_ascii=False)}']
    for section in SECTIONS.values():
        sections.append(f'"{section}": [\n' + ",\n".join(json.dumps(u, ensure_ascii=False) for u in data[section]) + "\n]")
    DATA.write_text("{\n" + ",\n".join(sections) + "\n}\n", encoding="utf-8", newline="\n")


def main():
    if len(sys.argv) not in (2, 4, 5):
        sys.exit(__doc__)
    data = json.loads(build.read(DATA))
    lines = Path(sys.argv[1]).read_text(encoding="utf-8").splitlines()
    added = merge(data, lines, tuned_units())
    if len(sys.argv) > 3:
        report = Path(sys.argv[2]).read_text(encoding="utf-8")
        weapons = merge_stations(data, report)
        fill_weapons(data, set(weapons), lines)
        data["about"]["loadouts_from"] = sys.argv[3]
        added += weapons
        if len(sys.argv) == 5:
            ready = Path(sys.argv[4]).read_text(encoding="utf-8").splitlines()
            guns = {weapon["name"] for weapon in data["weapons"] if weapon.get("gun")}
            if faults := ready_faults(ready, report, guns) + broken_promises(ready, report, lines):
                sys.exit("Faulty ready-made loadouts, nothing written:\n" + "\n".join(faults))
            merge_ready(data, ready, report)
    write(data)
    print(f"Updated {DATA.name}." + (f" New, add them to units/: {', '.join(added)}" if added else ""))


if __name__ == "__main__":
    main()
