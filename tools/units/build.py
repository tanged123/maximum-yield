#!/usr/bin/env python3
"""Writes what each plugin needs from the records in units/ into a C# file of its own, UnitTables.cs.

    python3 tools/units/build.py            write them
    python3 tools/units/build.py --check    fail if a record is wrong or a file is out of date (CI)

A plugin's file changes only when something in it does, so a changed file means that this plugin needs a new version.
Equalizer has a repository of its own. Its file is written if that is checked out beside this one, and --check needs it there.
"""
import json
import re
import sys

import units

SRC = units.ROOT / "src"
EQUALIZER = units.ROOT.parent / "equalizer-mod"


def quote(value):
    return json.dumps(value, ensure_ascii=False)


def number(value):
    return f"{value!r}f"


def table(summary, declaration, rows):
    """One C# field with its rows, and what it is for."""
    body = "".join(f"            {row},\n" for row in rows)
    return f"        /// <summary>{summary}</summary>\n        internal static readonly {declaration}\n        {{\n{body}        }};\n"


IGNORE_CASE = "(StringComparer.OrdinalIgnoreCase)"


def dictionary(summary, name, value_type, pairs, comparer=""):
    kind = f"Dictionary<string, {value_type}>"
    return table(summary, f"{kind} {name} = new {kind}{comparer}", [f"[{quote(key)}] = {value}" for key, value in pairs])


def keys(summary, name, chosen, comparer=""):
    return table(summary, f"HashSet<string> {name} = new HashSet<string>{comparer}", map(quote, chosen))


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


def flag(value):
    return "true" if value else "false"


def source(namespace, sections, name="UnitTables", home=""):
    """The whole C# file. The namespace is the plugin's name without spaces. home says where the records are, for another repository."""
    plugin = re.sub("(?<=[a-z])(?=[A-Z])", " ", namespace)
    system = "using System;\n" if any(IGNORE_CASE in section for section in sections) else ""
    return (f"// Written by tools/units/build.py from the records in units/{home}. Do not edit: change the record and run it again.\n"
            f"{system}using System.Collections.Generic;\n\nnamespace {namespace}\n{{\n"
            f"    /// <summary>What {plugin} knows about single units. units/README.md says what each field of a record means.</summary>\n"
            f"    internal static class {name}\n    {{\n" + "\n".join(sections) + "    }\n}\n")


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
        dictionary("The heading in the hangar that each aircraft stands under.", "Group", "string",
                   [(key, quote(group)) for key, group in having("group")]),
        dictionary("The family that a version of an aircraft, ship or vehicle belongs to, what the version is called in it (empty if its name says it), "
                   "and its place there. The family goes by the first.", "Family", "(string Name, string Version, int Place)",
                   [(key, f"({quote(family)}, {quote(kind[key].get('version', ''))}, {place})") for kind in (planes, ships, vehicles)
                    for family, members in units.families(kind).items() for place, key in enumerate(members)]),
        dictionary("The only modded weapons that a real jet carries, besides those in its own standard loadouts. The list replaces the limits "
                   "by nation and price.", "Chosen", "string", [(key, quote(", ".join(value))) for key, value in having("carries")]),
        dictionary("Weapons that a later version added to those lists. A settings file that still has the list without them gets the new one, once.",
                   "ChosenAdded", "string", [(key, quote(", ".join(value))) for key, value in having("carries_added")]),
        dictionary("Exceptions to \"the game's own weapons always stay\".", "Unfit", "HashSet<string>",
                   [(key, names(value)) for key, value in having("never_carries")]),
        dictionary("The only tanks, pods, guns and other equipment of an aircraft whose mod lets its pylons take every mount in the game.",
                   "Gear", "HashSet<string>", [(key, names(value)) for key, value in having("gear")]),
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
        dictionary("The speed in km/h that an aircraft reaches, if that is more than the top speed its mod lists.", "Fastest", "float",
                   [(key, number(value)) for key, value in having("fastest")]),
        dictionary("The speed in km/h that the hangar and the encyclopedia show, where the one its mod lists is wrong.", "TopSpeed", "float",
                   [(key, number(value)) for key, value in having("top_speed")]),
        dictionary("The speeds in km/h near which an aircraft's engines fade out, at sea level and from 11 km up. See <see cref=\"global::ModpackBalance.SpeedLimits\"/>.",
                   "EngineLimit", "UnityEngine.Vector2",
                   [(key, f"new UnityEngine.Vector2({number(value['sea'])}, {number(value['high'])})") for key, value in having("engine_limit")]),
        dictionary("The average armour of an aircraft's parts against piercing and blast hits, where its mod gave it far more. "
                   "See <see cref=\"global::ModpackBalance.PlaneArmour\"/>.", "PlaneArmour", "UnityEngine.Vector2",
                   [(key, "new UnityEngine.Vector2({}, {})".format(*value.split("/"))) for key, value in having("armour")]),
        dictionary("How far an aircraft's radar sees, in metres, where its mod let it see further than its neighbours. "
                   "See <see cref=\"global::ModpackBalance.RadarRange\"/>.", "RadarRange", "float",
                   [(key, number(value * 1000)) for key, value in having("radar_range")]),
        keys("Aircraft that still carry the Workshop tag of the aircraft they were made from, so that its skins are offered on them too. "
             "Their tag becomes their name.", "BorrowedTags", flagged("borrowed_skins")),
        dictionary("Further names that player-made skins for an aircraft go by.", "SkinNames", "string[]",
                   [(key, "new[] { " + ", ".join(map(quote, value)) + " }") for key, value in having("skin_names")]),
    ]
    return source("ModpackBalance", sections)


def vanilla_markers(records):
    drawn = {}
    for file in ("vehicles", "ships"):
        for key, record in records[file].items():
            drawn.setdefault(record["symbol"], []).append(key)
    return source("VanillaMarkers", [
        dictionary("The units that get each map symbol, with a space between them.", "BySymbol", "string",
                   [(symbol, quote(" ".join(users))) for symbol, users in drawn.items()]),
        keys("Units whose mod left them another unit's map picture. Theirs is drawn from their model.", "MapFromModel",
             [key for file in ("aircraft", "ships") for key, record in records[file].items() if "map_from_model" in record])])


def airfield_limits(records):
    planes = records["aircraft"]
    return source("AirfieldLimits", [
        keys("The game's own aircraft. Their places are the benchmark and stay as they are.", "Vanilla",
             [key for key, record in planes.items() if record["mod"] == "game"]),
        keys("Aircraft of an ordinary span that still don't fit a medium hangar. They fly from the large one, and "
             "<see cref=\"Guests\"/> adds them to it.", "LargeHangarOnly", [key for key, record in planes.items() if "large_hangar_only" in record]),
        keys("Aircraft that fly from helipads although their pilots aren't helicopter pilots. <see cref=\"Guests\"/> adds them "
             "there.", "HelipadOnly", [key for key, record in planes.items() if "helipad_only" in record]),
        keys("Aircraft that belong on ships although no tail hook can be selected for them.", "CarrierBased",
             [key for key, record in planes.items() if "hook_misleads" in record and record["from_ships"]]),
        keys("Aircraft whose mod gives them a tail hook, but whose real model never flew from a ship.", "LandBased",
             [key for key, record in planes.items() if "hook_misleads" in record and not record["from_ships"]])])


def airfield_check(records):
    """What the check of Airfield Limits tries its rules on: the aircraft whose measures are in the records."""
    def frames(game):
        return [f"new Plane({quote(key)}, {quote(record['name'])}, {number(record['span'])}, {number(record['takeoff'])}, {number(record.get('length', 0))}, "
                + " | ".join(f"Hangars.{hangar}" for hangar in record["hangars"]) + ")"
                for key, record in records["aircraft"].items() if "hangars" in record and (record["mod"] == "game") == game]

    return source("AirfieldLimits", [
        table("The game's own aircraft, with the hangars it puts them in.", "Plane[] Game =", frames(True)),
        table("Modded ones, with the hangars their mods put them in.", "Plane[] Modded =", frames(False)),
        table("Aircraft that a mod offers on some ship, and whether they fly from ships.",
              "(string Key, float Takeoff, bool Vertical, bool Hook, bool FromShips)[] Offered =",
              [f"({quote(key)}, {number(record['takeoff'])}, {flag('lands_vertically' in record)}, {flag(record['tail_hook'])}, {flag(record['from_ships'])})"
               for key, record in records["aircraft"].items() if "tail_hook" in record])], "MeasuredAircraft")


def angel_flares(records):
    return source("AngelFlares", [
        keys("The big transports and bombers that pour out a salvo of angel flares.", "BigPlanes",
             [key for key, record in records["aircraft"].items() if "angel_flares" in record])])


def chaff(records):
    return source("Chaff", [
        dictionary("The older jets that get chaff, and how many bundles each carries.", "Bundles", "int",
                   [(key, record["chaff"]) for key, record in records["aircraft"].items() if "chaff" in record])])


# Work that doesn't end with the last missile.
WORK_WITHOUT_MISSILES = {"Gunship", "Jamming", "AWACS", "Missile defence"}
# Drones that the hangar's list leaves out, so their records have no group. Drone Orders brings its drones home itself.
UNLISTED_DRONES = {"JP_FQ20_A", "ADF11F_WeaponUAV"}


def winchester(records):
    def fights_on(record):
        jobs = {loadout.split(":")[0] for loadout in record.get("loadouts", [])}
        # A fighter may have a close support loadout too, but its gun is no reason to stay among the guns on the ground.
        return record.get("group") in ("Drones", "Helicopters") or jobs & WORK_WITHOUT_MISSILES \
            or record.get("group") == "Attack and trainers" and "Close support" in jobs

    return source("Winchester", [
        keys("Aircraft with work to do when their missiles are gone: attack planes with a gun for it, gunships, jammers and radar planes. Helicopters "
             "and drones are here too, because they have ways of their own.", "FightsOn",
             [key for key, record in records["aircraft"].items() if key in UNLISTED_DRONES or fights_on(record)])])


def aerial_fleet_fixes(records):
    return source("AerialFleetFixes", [
        keys("Aircraft that the plugin doesn't add to the Aigaion: drones, submarines, variants that the pack hides, the C-75, which the mod turns away, "
             "and the VL-49 Tarantula, which it gives a helipad of its own.", "NotFromDeck",
             [key for key, record in records["aircraft"].items() if "kind" in record or record.get("group") == "Drones" or key in ("CargoJet1", "QuadVTOL1")])])


def ace_tiers(records):
    planes = records["aircraft"]
    return source("AceTiers", [
        table("The aircraft of aces by tier, as the settings file lists them.", "string[] Jets =",
              [quote(", ".join(key for key, record in planes.items() if record.get("ace_tier") == tier)) for tier in (1, 2, 3)])])


def radio_director(records):
    return source("RadioDirector", [
        dictionary("The name of each aircraft's squadron on the radio. Close variants share one.", "Callsign", "string",
                   [(key, quote(record["callsign"])) for key, record in records["aircraft"].items() if "callsign" in record]),
        keys("The squadrons of drones, which have nobody aboard to speak.", "Uncrewed",
             [record["callsign"] for record in records["aircraft"].values() if record.get("group") == "Drones" and "callsign" in record]),
        keys("Everything that has nobody aboard, in the air and on the ground.", "Drones",
             [key for key, record in records["aircraft"].items() if record.get("group") == "Drones" or record.get("kind") == "weapon"]
             + [key for key, record in records["vehicles"].items() if record.get("class") == "Ground drone"])])


def takeoff_music(records):
    def tracks(silent):
        return [(key, quote(record["takeoff_music"])) for key, record in records["aircraft"].items()
                if "takeoff_music" in record and ("no_own_music" in record) == silent]

    return source("TakeoffMusic", [
        dictionary("Aircraft whose own track is a joke or a pop song, and the game's aircraft whose track they get. "
                   "Every other aircraft keeps its track.", "Defaults", "string", tracks(False)),
        dictionary("Aircraft whose mod brings no music at all, and the game's aircraft whose track they get.", "Silent", "string", tracks(True))])


def equalizer(records):
    planes, ships, vehicles = records["aircraft"], records["ships"], records["vehicles"]
    uses = {"common": "Common", "rare": "Rare"}  # it launches no others

    def aircraft(record):
        jobs = " | ".join("AiJob." + job.title().replace(" ", "").replace("Helicopter", "Helo") for job in record.get("ai_jobs", ["none"]))
        return f"(AiUse.{uses.get(record.get('ai'), 'AceOnly')}, {jobs})"

    def having(units_of_a_kind, field, *values):
        return [key for key, record in units_of_a_kind.items() if field in record and (not values or record[field] in values)]

    def sides(units_of_a_kind):
        return [(key, quote(units_of_a_kind[key]["side"])) for key in having(units_of_a_kind, "side")]

    arsenals = [(key, quote(owner)) for records_of_a_kind in (planes, ships, vehicles) for key, record in records_of_a_kind.items()
                if (owner := units.arsenal(record, vehicles)) in units.SIDES]

    return source("EqualizerMod", [
        dictionary("How freely the AI may fly each aircraft, and the jobs it can stand in for.", "Aircraft", "(AiUse Use, AiJob Jobs)",
                   [(key, aircraft(record)) for key, record in planes.items()
                    if "ai_jobs" in record or record.get("ai") in ("carried", "never") or record.get("kind") == "submarine"], IGNORE_CASE),
        keys("Variants that the pack hides.", "HiddenAircraft", having(planes, "kind", "hidden"), IGNORE_CASE),
        keys("Superplanes that a commander may earn.", "EarnedAircraft", having(planes, "earned"), IGNORE_CASE),
        dictionary("Modded vehicles and the game's own ones that they may replace.", "StandsInFor", "string[]",
                   [(key, "new[] { " + ", ".join(map(quote, vehicles[key]["stands_in_for"])) + " }") for key in having(vehicles, "stands_in_for")],
                   IGNORE_CASE),
        dictionary("The side a vehicle belongs to, where the one it replaces is used by both.", "VehicleSide", "string", sides(vehicles), IGNORE_CASE),
        keys("Vehicles that a side needs few of.", "RareVehicles", having(vehicles, "ai", "rare"), IGNORE_CASE),
        keys("Older vehicles, for the start of a match.", "EarlyVehicles", having(vehicles, "ai", "early"), IGNORE_CASE),
        keys("Vehicles whose weapons only work against ships.", "ShipHunters", having(vehicles, "needs_enemy_ships"), IGNORE_CASE),
        dictionary("Ships of one side only.", "ShipSide", "string", sides(ships), IGNORE_CASE),
        dictionary("The side whose arsenal a unit is in, for missions that keep each side to its own. The rest are for both.", "Arsenal",
                   "string", arsenals, IGNORE_CASE),
        dictionary("What a depot sends out for a vehicle of the game that is in the other side's arsenal.", "Counterpart", "string",
                   [(key, quote(vehicles[key]["counterpart"])) for key in having(vehicles, "counterpart")], IGNORE_CASE),
        keys("Ships for now and then.", "RareShips", having(ships, "ai", "rare"), IGNORE_CASE),
        keys("Superweapons that a dock can launch.", "EarnedShips", having(ships, "ai", "earned"), IGNORE_CASE),
        keys("Superweapons that only a mission can place.", "PlacedShips", having(ships, "ai", "placed"), IGNORE_CASE),
        keys("Ships that do nothing for a fleet.", "UselessShips", having(ships, "ai", "never"), IGNORE_CASE),
        keys("Ships built to find submarines.", "SubmarineHunters", having(ships, "hunts_submarines"), IGNORE_CASE),
        keys("Every submarine. Some count as aircraft in the game, others as ships.", "Submarines",
             having(planes, "kind", "submarine") + having(ships, "class", "Submarine"), IGNORE_CASE)], home=" of tanged123/maximum-yield")


def livery_pack(records):
    return source("LiveryPack", [
        keys("The game's own aircraft. The game paints them as it means to.", "VanillaAircraft",
             [key for key, record in records["aircraft"].items() if record["mod"] == "game"])])


def main():
    checking = "--check" in sys.argv
    records = units.load()
    outputs = {
        SRC / "modpack-balance" / "UnitTables.cs": modpack_balance(records),
        SRC / "vanilla-markers" / "UnitTables.cs": vanilla_markers(records),
        SRC / "airfield-limits" / "UnitTables.cs": airfield_limits(records),
        SRC / "airfield-limits" / "check" / "rules" / "MeasuredAircraft.cs": airfield_check(records),
        SRC / "angel-flares" / "UnitTables.cs": angel_flares(records),
        SRC / "chaff" / "UnitTables.cs": chaff(records),
        SRC / "aerial-fleet-fixes" / "UnitTables.cs": aerial_fleet_fixes(records),
        SRC / "ace-tiers" / "UnitTables.cs": ace_tiers(records),
        SRC / "winchester" / "UnitTables.cs": winchester(records),
        SRC / "radio-director" / "UnitTables.cs": radio_director(records),
        SRC / "takeoff-music" / "UnitTables.cs": takeoff_music(records),
        SRC / "livery-pack" / "UnitTables.cs": livery_pack(records),
    }
    if EQUALIZER.is_dir():
        outputs[EQUALIZER / "UnitTables.cs"] = equalizer(records)
    elif checking:
        sys.exit("Equalizer's table can't be checked. Run git clone https://github.com/tanged123/equalizer-mod beside this repository.")
    else:
        print("Equalizer isn't checked out beside this repository, so its table was left alone.")
    if checking:
        old = [str(path.relative_to(units.ROOT.parent)) for path, content in outputs.items()
               if not path.exists() or path.read_text(encoding="utf-8") != content]
        if old:
            sys.exit(f"Out of date: {', '.join(old)}. Run python3 tools/units/build.py and commit what it writes. "
                     "For Equalizer, first pull its newest main.")
        print(f"{sum(map(len, records.values()))} records are complete, and the plugins' tables match them.")
        return
    for path, content in outputs.items():
        if path.exists() and path.read_text(encoding="utf-8") == content:
            continue
        path.write_text(content, encoding="utf-8", newline="\n")
        print(f"Wrote {path.relative_to(units.ROOT.parent)}")


if __name__ == "__main__":
    main()
