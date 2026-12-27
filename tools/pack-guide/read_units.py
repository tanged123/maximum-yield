#!/usr/bin/env python3
"""Puts the numbers that Modpack Balance lists from the running game into pack-data.json.

    python3 tools/pack-guide/read_units.py <BepInEx/ModpackBalance-units.tsv> [<BepInEx/ModpackBalance-loadouts.txt> <plugin version>
        [<BepInEx/ModpackBalance-ready.tsv>]]
    python3 tools/pack-guide/build.py

The second file lists the weapons that each station offered. With it, the stations of every aircraft are read again and
weapons that are new there are added. The last file holds the ready-made loadouts.

A price, rank, radar signature or armour that BalanceTable.cs changes is left alone, because the game shows our value
and pack-data.json holds the author's. Units that are new here are added, and need a line in notes.json.
"""
import json
import re
import sys
from pathlib import Path

import build

DATA = Path(__file__).resolve().parent / "pack-data.json"
SECTIONS = {"aircraft": "aircraft", "weapon": "weapons", "ship": "ships", "vehicle": "vehicles"}
TABLES = {("aircraft", "price"): "AircraftPrice", ("aircraft", "rank"): "AircraftRank", ("aircraft", "rcs"): "RadarCrossSection",
          ("weapon", "price"): "WeaponPrice", ("ship", "price"): "ShipPrice", ("ship", "armour"): "ShipArmour",
          ("vehicle", "price"): "GroundPrice"}
TEXT = {"armour", "code", "roles"}
# The E-9's dish is a radar that hangs on a pylon, so the game's own number for the aircraft is only its nose radar.
# R-27ER is the Multi-Missile copy there, which we hide.
# The YJ missiles, AAM-I and the Z.O.E. laser exist in several copies with different ranges, and which one the game lists
# changes from start to start. So does the AGM-154: the plain name is the 105 km one, the B-52J's own is in notes.json.
KEEP = {("E9_Blackout", "radar"), ("R-27ER", "price"), ("R-27ER", "mass"), ("R-27ER", "range"),
        ("1000L Drop Tank", "range"), ("YJ-17", "range"), ("YJ-20A TNBM", "range"), ("AAM-I", "range"),
        ("Z.O.E. Tactical Laser System", "range"), ("AGM-154 JSOW", "price"), ("AGM-154 JSOW", "range")}

# Variants that the pack hides, so the guide leaves them out.
HIDDEN = {"JP_FS20_A", "JP_FS20_AHS", "JP_FS20_CHS", "JP_FS20_T", "JP_FS20_NA", "JP_FS20_EX", "JP_FQ20_A", "JP_KR67_NGAD", "JP_KRB67_B",
          "JP_KR67_U", "JP_KR67_Z", "JP_KR67_EKT", "JP_C75V", "JP_C75S", "JP_KC75T"}
# The Mk.1's author asks not to spread it in public, so the guide has no page for it.
HIDDEN.add("PWMK1")
# A list the Bastion keeps for its own armament organizer. It repeats the weapons of its real stations.
NOT_STATIONS = {"SHGT_ArmamentCatalog"}

# The loadout report shortens some names, and the guide lists a weapon once.
SAME = {"AAM-29": "AAM-29 Scythe", "AAM-36": "AAM-36 Scimitar", "AGR-18": "AGR-18 Lynchpin", "AGR-24": "AGR-24 Kingpin",
        "AIR-2": "AIR-2 Genie", "ASHM-300": "AShM-300", "DARKFIRE": "Darkfire", "STARFIRE": "Starfire",
        "GPO-N 1.5kt": "GPO-N (1.5kt)", "GPO-N 250kt": "GPO-N (250kt)", "Tusko-B": "Tusko-B (HE)",
        "DCB-N15 ×1 (15 kt)": "DCB-N15 (15kt)", "DCB-N15 ×2 (15 kt)": "DCB-N15 (15kt)", "DCB-N15 ×4 (15 kt)": "DCB-N15 (15kt)"}
# Weapons whose rack has another name than the weapon in the units file.
UNIT_NAMES = {"Chin Laser 80kW": "Chin Laser Cannon", "QS-46 Vandal (AGM-48 x21)": "QS-46 (AGM-48)", "QS-46 Vandal (Anti-Armor)": "QS-46 (ARMOR)",
              "QS-46 Vandal (Bombing)": "QS-46 (BOMBS)", "QS-46 Vandal (Multirole)": "QS-46 (MULTI)", "QS-46 Vandal (Stand-off)": "QS-46 (GLIDE)",
              "LT-324": "LT-324 ASW torpedo", "LT-324G": "LT-324G glide ASW torpedo", "DCB-200": "DCB-200 depth charge",
              "DCB-500": "DCB-500 depth charge", "DCB-1500": "DCB-1500 depth charge", "DCB-C6": "DCB-C6 depth charge",
              "DCB-N15 (15kt)": "DCB-N15 nuclear depth bomb", "SB-P": "SB-P ×8", "SB-A": "SB-A ×8", "SB-Mix": "SB-Mix ×16", "SB-Hunt": "SB-Hunt ×25",
              "2A42 30 mm (460)": "2A42", "UPK-23-250": "GSh-23L"}


def tuned_units():
    """{(kind, field): keys and names of the units whose number we change}"""
    source = build.read(build.BALANCE / "BalanceTable.cs")
    tuned = {}
    for field, table in TABLES.items():
        if table == "ShipArmour":
            tuned[field] = set(build.re.findall(r'new ShipChange\("([^"]+)"', source))
        else:
            rows = build.changes(source, table)
            tuned[field] = set(rows) | {name for name, _, _ in rows.values()}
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
    added = []
    for line in lines:
        kind, key, name, fields = parse(line)
        if kind == "aircraft" and key in HIDDEN:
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
    if rack == "4AGM (AGM-48 x4)":
        return "AGM-48", 4
    name = re.sub(r"^LEGACY: | \(Internal\)|APU-60 ", "", rack)
    count = None if " + " in name else re.match(r"(.+?) ?(?:[x×](\d+)|\(x(\d+)\))(?: \((?:[Rr]otary|HSAB)\))?$", name)
    name, quantity = (count[1], int(count[2] or count[3])) if count else (name, 1)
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
                items.setdefault(name, set()).add(quantity)
    return aircraft


def merge_stations(data, report):
    """Replaces the stations in data and returns the names of new weapons."""
    known = {w["name"] for w in data["weapons"]}
    planes = {plane["key"] for plane in data["aircraft"]}
    seen = {key: offered for key, offered in stations(report).items() if key in planes}  # not submarines or hidden variants
    for plane in data["aircraft"]:
        if plane["key"] in seen:
            missing = [name for name, _, _ in plane["stations"] if name not in seen[plane["key"]]]
            if missing:
                print(f"{plane['name']} kept as it was: the report lacks its {', '.join(missing)}. Take its stations out of {DATA.name} if they are gone.")
                continue
            plane["stations"] = [[name, count, [[w, sorted(q)] for w, q in items.items()]] for name, (count, items) in seen[plane["key"]].items()]
    new = sorted({w for plane in seen.values() for _, items in plane.values() for w in items} - known)
    data["weapons"] += [{"name": name} for name in new]
    return new


# As in LoadoutPlanner.cs: the stations that are inside the aircraft.
BAY = re.compile(r"\b(bay|bays|internal|magazine|heater)\b", re.I)


def promises():
    """What names of ready-made loadouts promise: {job: weapons}, and {(aircraft, job): more weapons that count for it}."""
    planner, jobs = (build.read(build.BALANCE / name) for name in ("LoadoutPlanner.cs", "ReadyJobs.cs"))
    kinds = {kind: set(f"{real}|{own}".split("|")) for kind, real, own in re.findall(r'\["(\w+)"\] = \(Names\("([^"]*)"\), Names\("([^"]*)"\)\)', planner)}
    table = planner.split("Dictionary<string, string> Promised")[1].split("};")[0]
    promised = {job: names.split("|") for job, names in re.findall(r'\["([^"]+)"\] = "([^"]+)"', table)}
    more = {}
    wanted, own = jobs.split("Dictionary<string, string> Own")
    superplane = re.search(r'string Superplane = "([^"]+)"', jobs)[1]
    for key, line in re.findall(r'\["([^"]+)"\] = (.+?),?\n', own):
        for entry in line.replace("Superplane", superplane).replace('" + "', "").replace(' + "', "").replace('"', "").split(";"):
            kind, names = entry.split(":")
            for job in promised:
                if kind.strip() in promised[job]:
                    more.setdefault((key, job), set()).update(name.strip() for name in re.split(r"/(?!B\b)", names))
    for key, line in re.findall(r'\["([^"]+)"\] = "([^"]+)"', wanted):
        for entry in line.split(";"):
            job, _, names = entry.partition(":")
            # A slash parts two names, but not in "BLU-27/B Napalm". LoadoutPlanner.cs reads them the same way.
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
            meant = {name: count for name, count in carried if name in right}
            other = {name: count for name, count in carried if name not in right and name in mass}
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
    print(f"Updated {DATA.name}." + (f" New, add them to notes.json: {', '.join(added)}" if added else ""))


if __name__ == "__main__":
    main()
