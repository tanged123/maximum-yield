#!/usr/bin/env python3
"""Writes what each plugin needs from the records in units/ into a C# file of its own, UnitTables.cs.

    python3 tools/units/build.py            write them
    python3 tools/units/build.py --check    fail if a record is wrong or a file is out of date (CI)

A plugin's file changes only when something in it does, so a changed file means that this plugin needs a new version.
"""
import json
import sys

import units

BALANCE = units.ROOT / "src" / "modpack-balance" / "UnitTables.cs"


def quote(value):
    return json.dumps(value, ensure_ascii=False)


def number(value):
    return f"{value!r}f"


def table(summary, declaration, rows):
    """One C# field with its rows, and what it is for."""
    body = "".join(f"            {row},\n" for row in rows)
    return f"        /// <summary>{summary}</summary>\n        internal static readonly {declaration}\n        {{\n{body}        }};\n"


def dictionary(summary, name, value_type, pairs):
    kind = f"Dictionary<string, {value_type}>"
    return table(summary, f"{kind} {name} = new {kind}", [f"[{quote(key)}] = {value}" for key, value in pairs])


def keys(summary, name, chosen):
    return table(summary, f"HashSet<string> {name} = new HashSet<string>", map(quote, chosen))


def changes(summary, name, records, field):
    def row(key, record):
        change = record[field]
        earlier = f", before: {number(change['earlier'])}" if "earlier" in change else ""
        return f"new Change({quote(key)}, {quote(record['name'])}, {number(change['ours'])}, {number(change['author'])}{earlier})"

    return table(summary, f"Change[] {name} =", [row(key, record) for key, record in records.items() if field in record])


def rule(key, record):
    row = f"new AircraftRule({quote(key)}, {quote(record['name'])}, Tier.{record['tier']}, {quote(', '.join(record['weapons_of']))}"
    if earlier := record.get("rule_earlier"):
        row += f", nationsBefore: {quote(', '.join(earlier['weapons_of']))}, tierBefore: Tier.{earlier['tier']}"
    return row + ")"


def names(values):
    return f"Arsenal.Names({', '.join(map(quote, values))})"


def modpack_balance(records):
    planes, ships, vehicles = records["aircraft"], records["ships"], records["vehicles"]
    everything = {**planes, **ships, **vehicles}

    def having(field):
        return [(key, record[field]) for key, record in planes.items() if field in record]

    def flagged(field):
        return [key for key, _ in having(field)]

    hangar = {key: record for key, record in planes.items() if "kind" not in record}
    sections = [
        changes("Radar cross section. See <see cref=\"BalanceTable\"/> for the yardsticks.", "RadarCrossSection", planes, "radar_size"),
        changes("Prices in millions.", "AircraftPrice", planes, "price"),
        changes("The rank a player needs.", "AircraftRank", planes, "rank"),
        changes("Prices of ships in millions.", "ShipPrice", ships, "price"),
        changes("Prices of vehicles and gun emplacements in millions.", "GroundPrice", vehicles, "price"),
        table("The hulls whose armour we change.", "ShipChange[] ShipArmour =",
              [f"new ShipChange({quote(key)}, {quote(record['name'])}, {quote(record['armour'])})" for key, record in ships.items() if "armour" in record]),
        table("The default tier and weapon nations of each aircraft in the hangar.", "AircraftRule[] Aircraft =",
              [rule(key, record) for key, record in hangar.items()]),
        dictionary("The Submarine Pack's boats, with the nation of their weapons. See <see cref=\"global::ModpackBalance.AiOnly\"/>.", "AiOnly", "Nation",
                   [(key, " | ".join(f"Nation.{nation}" for nation in record["weapons_of"])) for key, record in planes.items()
                    if record.get("kind") == "submarine"]),
        keys("The game's own aircraft. They keep every quantity of the game's own weapons.", "VanillaAircraft",
             [key for key, record in planes.items() if record["mod"] == "game" and "kind" not in record]),
        dictionary("The nation that players see next to an aircraft. One that belongs to nobody is not here.", "HomeNation", "string",
                   [(key, quote(nation)) for key, nation in having("nation") if nation != "none"]),
        dictionary("The only modded weapons that a real jet carries, besides those in its own standard loadouts. The list replaces the limits "
                   "by nation and price.", "Chosen", "string", [(key, quote(", ".join(value))) for key, value in having("carries")]),
        dictionary("Weapons that a later version added to those lists. A settings file that still has the list without them gets the new one, once.",
                   "ChosenAdded", "string", [(key, quote(", ".join(value))) for key, value in having("carries_added")]),
        dictionary("Exceptions to \"the game's own weapons always stay\".", "Unfit", "HashSet<string>",
                   [(key, names(value)) for key, value in having("never_carries")]),
        dictionary("Weapons that some stations of an aircraft may not carry, by the start of the station's name.", "Overloaded",
                   "(string Station, HashSet<string> Weapons)[]",
                   [(key, "new[] { " + ", ".join(f"({quote(station)}, {names(value)})" for station, value in stations.items()) + " }")
                    for key, stations in having("not_on_station")]),
        keys("Aircraft whose author's loadouts don't widen what they may select.", "OwnLoadoutsIgnored", flagged("ignore_author_loadouts")),
        keys("Aircraft that get no nuclear weapon at all, not even the game's own bombs or a nuclear gun shell.", "NoNuclear", flagged("no_nuclear")),
        dictionary("Aircraft whose mod has racks of its own for real weapons that a weapon pack also adds, and how the keys of those racks start. "
                   "Where a station has both, the aircraft's own rack stays: it was made for that pylon.", "OwnRacks", "string",
                   [(key, quote(value)) for key, value in having("own_racks")]),
        dictionary("The ready-made loadouts of each aircraft by job. The first is what the hangar starts with. "
                   "<see cref=\"LoadoutPlanner.All\"/> explains the text.", "Wanted", "string",
                   [(key, quote("; ".join(value))) for key, value in having("loadouts")]),
        keys("Aircraft that carry as much as fits. A fighter carries what it can still turn with.", "Heavy", flagged("heavy")),
        keys("Real aircraft without a list in <see cref=\"Chosen\"/>. They prefer real weapons too.", "AlsoReal", flagged("prefers_real_weapons")),
        dictionary("The special weapons that an aircraft's own mod brings along, by the kinds in <see cref=\"LoadoutPlanner.Kinds\"/>, the best first. "
                   "Its loadouts take these wherever a job asks for the kind, and others only where a station has none of them.", "Own", "string",
                   [(key, quote("; ".join(f"{kind}: {value}" for kind, value in kinds.items()))) for key, kinds in having("own_weapons")]),
        dictionary("The names of units whose mod calls them something else.", "Names", "string",
                   [(key, quote(record["name"])) for key, record in everything.items() if "rename" in record]),
        dictionary("Short codes of aircraft that differ from the designation in the name. The hangar and the encyclopedia show the two side by side "
                   "and leave out what the name repeats, which fails for \"E9\" next to \"E-9 Blackout\".", "Codes", "string",
                   [(key, quote(value)) for key, value in having("code")]),
        keys("Aircraft that still carry the Workshop tag of the aircraft they were made from, so that its skins are offered on them too. "
             "Their tag becomes their name.", "BorrowedTags", flagged("borrowed_skins")),
        dictionary("Further names that player-made skins for an aircraft go by.", "SkinNames", "string[]",
                   [(key, "new[] { " + ", ".join(map(quote, value)) + " }") for key, value in having("skin_names")]),
    ]
    return ("// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.\n"
            "using System.Collections.Generic;\n\nnamespace ModpackBalance\n{\n"
            "    /// <summary>What Modpack Balance knows about single units. units/README.md says what each field of a record means.</summary>\n"
            "    internal static class UnitTables\n    {\n" + "\n".join(sections) + "    }\n}\n")


def main():
    records = units.load()
    outputs = {BALANCE: modpack_balance(records)}
    if "--check" in sys.argv:
        old = [str(path.relative_to(units.ROOT)) for path, content in outputs.items()
               if not path.exists() or path.read_text(encoding="utf-8") != content]
        if old:
            sys.exit(f"Out of date: {', '.join(old)}. Run python3 tools/units/build.py and commit what it writes.")
        print(f"{sum(map(len, records.values()))} records are complete, and the plugins' tables match them.")
        return
    for path, content in outputs.items():
        path.write_text(content, encoding="utf-8", newline="\n")
        print(f"Wrote {path.relative_to(units.ROOT)}")


if __name__ == "__main__":
    main()
