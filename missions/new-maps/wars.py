#!/usr/bin/env python3
"""Writes the missions for the maps that the New Maps plugin adds, one war for each.

Usage: python missions/new-maps/wars.py <map data folder> <missions folder>

The map data are the .map.json and .modes.json files of Boscali Summer's maps (src/new-maps/README.md says where they come
from). Units, bases and objectives are their author's; the names, the briefing, the money and the weather are ours. Like the
map files, the finished missions aren't in this repository.
"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, PRIMEVA

SIDES = {"red": PRIMEVA, "blue": BOSCALI}
# Money and ranks as in the flagship wars, so an aircraft costs the same effort on every map.
ECONOMY = {"playerJoinAllowance": 45.0, "playerTaxRate": 0.25, "killReward": 2.0}
SETTINGS = {"allowEventContent": False, "playerStartingRank": 1, "rankMultiplier": 0.75, "successfulSortieBonus": 0.75,
            "nuclearEscalationThreshold": 755.0, "strategicEscalationThreshold": 1462.0}
UNKNOWN = {"SolarPanels1"}  # scenery that none of the game's own missions use, so nothing shows that the game has it

WARS = {
    "Modpack Marisol War": {
        "map": "marisol", "mode": "WarBox", "aircraft": {BOSCALI: 4, PRIMEVA: 4}, "hour": 6.5,
        "text": """Two tropical islands 70 kilometres apart, and a carrier group beside each.

Take both enemy airfields to win. Each side has a main airbase, a short gravel strip nearer the front, and landing craft \
that sail for the enemy's coast by themselves. Tanks follow the roads from the strip.

Large jets need the main airbases, Marisol Main and Isla Brava. The gravel strips suit helicopters, jump jets and light \
aircraft. The war has no clock. Big bombers and transports have no hangar here.""",
    },
    "Modpack Slippery Slope": {
        "map": "hvitsund", "mode": "Slippery Slope", "aircraft": {BOSCALI: 5, PRIMEVA: 3}, "hour": 10.0,
        "text": """Boscali lands on an Antarctic coast. Primeva has fewer aircraft and less money, but it holds every airfield.

Boscali: take the airfields along the coast, then Breen, high on the ice. Breen can only be reached by air. Every airfield \
you take is yours to fly from.

Primeva: hold Breen for 45 minutes, or sink both invasion carriers.

Only Polaris Field and Breen have long runways, and the mountains reach 3,000 metres. Big bombers and transports have no hangar here.""",
    },
    "Modpack Kaizen War": {
        "map": "kaizen", "mode": "WarBox", "aircraft": {BOSCALI: 4, PRIMEVA: 4}, "hour": 17.5,
        "text": """A floating city on the equator, an elevator into space, and one airport that belongs to nobody yet.

Take Kaizen International and the enemy's float to win. Until someone holds the airport, jets fly from the carriers. \
Helicopters and jump jets can also use the two floats, Republic Float and PALA Float. Landing craft sail for the airport by themselves.

The towers stand close and the elevator is 2,400 metres high, so mind your wingtips. The war has no clock.""",
    },
}


def read(data, name):
    return json.loads((data / name).read_text(encoding="utf-8-sig"))


def fields(land, bases):
    """Puts each airbase where the map has it. Those the war doesn't use are closed."""
    known = {base["UniqueName"]: base for base in bases}
    for number, strip in enumerate(land["strips"] + land.get("bases", []), 1):
        name = f"{land['displayName']} Strip {number}"
        base = known.setdefault(name, {"UniqueName": name, "faction": "None", "Disabled": True, "Capturable": False})
        towers = [n for n, item in enumerate(land["structures"])
                  if item.get("airbase", -1) == number - 1 and item["type"] == "controlTower1" and not item.get("scenery")]
        base |= {"DisplayName": strip["name"], "Center": parts.vec(strip["x"], strip["y"], strip["z"]),
                 "SelectionPosition": parts.vec(strip["x"], strip["y"], strip["z"]),
                 "Tower": f"bs_controlTower1_{towers[0]}" if towers else ""}
    return list(known.values())


def structures(land, sides):
    """The map's own radars, depots and scenery. What belongs to an airfield is built by the plugin."""
    buildings, scenery = [], []
    planned = [bool(strip.get("taxi")) for strip in land["strips"]] + [True] * len(land.get("bases", []))
    for number, item in enumerate(land["structures"]):
        airbase, loose = item.get("airbase", -1), item.get("scenery", False)
        if item["type"] in UNKNOWN:
            continue
        if airbase >= 0 and not (loose and airbase < len(planned) and planned[airbase]):
            continue
        owner = sides.get(item.get("side"), "" if loose else "Neutral")
        unit = parts.unit(item["type"], owner, f"bs_{item['type']}_{number}", (item["x"], item["y"], item["z"]), item["yaw"])
        if loose:
            scenery.append(unit | {"indestructible": False})
        else:
            buildings.append(unit | {"capturable": False, "Airbase": "",
                                     "factoryOptions": {"productionType": "", "productionTime": 900.0}})
    return buildings, scenery


def build(data, name):
    war = WARS[name]
    land = read(data, war["map"] + ".map.json")
    mode = next(item for item in read(data, war["map"] + ".modes.json") if item["name"] == war["mode"])
    given, weather = mode["mission"], land["mission"]
    sides = {colour: {"Primeva": PRIMEVA, "Boscali": BOSCALI}[side] for colour, side in mode["sides"].items()}
    factions = [side | ECONOMY | {"AIAircraftLimit": war["aircraft"][side["factionName"]]} for side in given["factions"]]
    buildings, scenery = structures(land, sides)
    view = next(side["cameraStartPosition"]["Value"] for side in factions if side["factionName"] == BOSCALI)
    return parts.mission(
        land["prefabName"], war["text"], view, factions, fields(land, given["airbases"]),
        {"timeOfDay": war["hour"], "timeFactor": 1.0, "weatherIntensity": min(weather["conditions"], 1.0),
         "cloudAltitude": float(weather["cloudBaseM"]), "windSpeed": round(3.0 * weather["windScale"], 2)},
        SETTINGS, vehicles=given["vehicles"], ships=given["ships"], buildings=buildings, scenery=scenery,
        objectives=given["objectives"], outcomes=given["outcomes"])


def problems(mission):
    """Names that don't resolve, units the pack doesn't know, and units that overlap."""
    units = [unit for key in ("vehicles", "ships", "buildings", "scenery") for unit in mission[key]]
    names = [unit["UniqueName"] for unit in units]
    found = [f"{name} is used twice" for name in sorted({name for name in names if names.count(name) > 1})]
    known = {"targetUnits": set(names), "targetAirbases": {base["UniqueName"] for base in mission["airbases"] if not base["Disabled"]},
             "Outcomes": {item["UniqueName"] for item in mission["outcomes"]},
             "objectivesToStart": {item["UniqueName"] for item in mission["objectives"]}}
    for item in mission["objectives"] + mission["outcomes"]:
        found += [f"{item['UniqueName']}: no {name}" for key, pool in known.items() for name in item.get(key, []) if name not in pool]
    movers = mission["vehicles"] + mission["ships"]
    for n, one in enumerate(movers):
        for other in movers[n + 1:]:
            gap = math.dist(*[[unit["globalPosition"][axis] for axis in "xyz"] for unit in (one, other)])
            if gap < 8:
                found.append(f"{one['UniqueName']} stands in {other['UniqueName']}")
    return found


def main(data, out):
    failed = False
    for name in WARS:
        mission = build(data, name)
        wrong = problems(mission)
        failed |= bool(wrong)
        parts.write(out / name, mission)
        count = sum(len(mission[key]) for key in ("vehicles", "ships", "buildings", "scenery"))
        print(f"{name}: " + ("; ".join(wrong) or f"fine, {count} units, {len(mission['airbases'])} airbases"))
    return failed


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    sys.exit(main(Path(sys.argv[1]), Path(sys.argv[2])))
