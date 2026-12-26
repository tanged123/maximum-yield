#!/usr/bin/env python3
"""Check that each flagship war matches its script, that its names resolve, and that its phases come in order."""
import itertools
import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FLAGSHIPS = ROOT / "missions" / "flagship"
sys.path[:0] = [str(ROOT / "tests"), str(FLAGSHIPS)]
from check_mission import LARGEST_RING, check_pictures, load  # noqa: E402
from flagship import DATA, FLYING_SHIPS, HEIGHTS, SIDES, UNITS  # noqa: E402
import parts  # noqa: E402

# Measured: up to about 1,700 units at once keep 50 frames a second or more. Nothing above that has been tried.
MOST_UNITS = 1700
PAD = "SF_LaunchPad"  # Star Front launches from minute 25 on, so a pad has to appear later than that
PAD_MINUTE = 25
MAP_UNIT = "<MAP_UNIT>"  # how the game names something that belongs to the map, such as a dam
STEP = 5  # seconds in the simulation


def names_of(mission, *lists):
    return [item["UniqueName"] for key in lists for item in mission[key]]


def spawned_by(outcome):
    return outcome.get("UnitsToSpawn", [])


def check_names(mission):
    """Every name is used once, and every reference finds its unit, objective, outcome or airbase."""
    errors, known = [], {"unit": names_of(mission, *UNITS), "objective": names_of(mission, "objectives"),
                         "outcome": names_of(mission, "outcomes"), "airbase": names_of(mission, "airbases")}
    for kind, names in known.items():
        errors += [f"{kind} {name} is used twice" for name in sorted({n for n in names if names.count(n) > 1})]
    known = {kind: set(names) for kind, names in known.items()}
    # An airbase that comes with a building of the map isn't in the mission's own list, but the game's own missions
    # only name listed ones as targets.
    uses = {"unit": ("UnitsToSpawn", "UnitsToModify", "targetUnits"), "objective": ("objectivesToStart", "targetObjectives"),
            "outcome": ("Outcomes",), "airbase": ("targetAirbases",)}
    for item in mission["objectives"] + mission["outcomes"]:
        for kind, keys in uses.items():
            errors += [f"{item['UniqueName']}: no {kind} {name}" for key in keys for name in item.get(key, [])
                       if name not in known[kind] and not name.startswith(MAP_UNIT)]
    return errors


def check_types(mission, stock):
    """Every type is one the game's own mission uses, or one that parts.py or flagship.py knows."""
    known = {unit["type"] for kind in UNITS for unit in stock[kind]} | set(parts.SHIPS) | set(HEIGHTS) | set(FLYING_SHIPS)
    known |= set(parts.VANILLA_AIRCRAFT + parts.MODDED_AIRCRAFT + parts.OTHER_AIRCRAFT)
    used = {unit["type"] for kind in UNITS for unit in mission[kind]}
    made, made_in_stock = ({item["productionType"].get("Value") for item in war["outcomes"] if "productionType" in item}
                           for war in (mission, stock))
    known |= made_in_stock
    return [f"unknown type {key}" for key in sorted((used | made) - known)]


def check_places(mission, stock):
    """What the war adds doesn't appear inside something else, and lies on the map."""
    old = set(names_of(stock, *UNITS))
    spots = [(unit["UniqueName"], kind, unit["globalPosition"]) for kind in ("vehicles", "ships", "buildings")
             for unit in mission[kind]]
    errors = []
    for (name, kind, a), (other, other_kind, b) in itertools.combinations(spots, 2):
        if name in old and other in old or " offensive " in name + other:  # an offensive starts where a convoy left
            continue
        needed = 700 if "ships" in (kind, other_kind) else 25
        if math.dist((a["x"], a["y"], a["z"]), (b["x"], b["y"], b["z"])) < needed:
            errors.append(f"{name} appears less than {needed} m from {other}")
    return errors


def play(mission, score, choose=0):
    """Runs the war with nobody destroying anything. score(side, minute) is a side's score. choose picks among random
    outcomes. Returns the minute at which each outcome ran, and the most units alive if none are lost."""
    objectives = {item["UniqueName"]: item for item in mission["objectives"]}
    outcomes = {item["UniqueName"]: item for item in mission["outcomes"]}
    later = {name for item in mission["outcomes"] for name in spawned_by(item)}
    alive = {name for name in names_of(mission, *UNITS) if name not in later}
    running, ran, seen, problems = {"Mission Start": 0}, {}, {"Mission Start"}, []

    def pick(item, things):
        settings = item.get("executionSettings", {})
        if settings.get("executionMode") != "FixedCount":
            return things
        return [things[(choose + turn) % len(things)] for turn in range(settings["minCount"])]

    for now in range(0, 3 * 3600, STEP):
        for name, started in list(running.items()):
            item, side = objectives[name], objectives[name]["Faction"]
            done = item["Type"] == "None" or item["Type"] == "WaitSeconds" and now - started >= item["seconds"] or \
                item["Type"] == "FactionScore" and score(side, now / 60) > item["score"]
            if not done:
                continue
            del running[name]
            for outcome in (outcomes[key] for key in pick(item, item["Outcomes"])):
                ran.setdefault(outcome["UniqueName"], now / 60)
                for unit in spawned_by(outcome):
                    if unit in alive:
                        problems.append(f"{unit} appears twice")
                    alive.add(unit)
                if outcome["Type"] == "StartObjective":
                    for target in pick(outcome, outcome["objectivesToStart"]):
                        if target not in seen:
                            seen.add(target)
                            running[target] = now
    return ran, len(alive), problems


def check_phases(mission):
    """The phases come in order and not too soon, whether a side fights well, badly or not at all."""
    errors = []
    begins = [item["UniqueName"] for item in mission["outcomes"] if item["UniqueName"].startswith("Begin ")]
    pads = [item["UniqueName"] for item in mission["outcomes"] for unit in spawned_by(item)
            if unit in {b["UniqueName"] for b in mission["buildings"] if b["type"] == PAD}]
    cases = {"nobody scores": lambda side, minute: 0, "a side wins everything": lambda side, minute: 1e6,
             "Boscali fights well": lambda side, minute: 25 * minute if side == parts.BOSCALI else 0,
             "Primeva fights well": lambda side, minute: 25 * minute if side == parts.PRIMEVA else 0}
    for number, (case, score) in enumerate(cases.items()):
        ran, units, problems = play(mission, score, number)
        errors += [f"{case}: {problem}" for problem in problems]
        missing = [name for name in begins + pads if name not in ran]
        if missing:
            errors.append(f"{case}: never happens: {missing}")
            continue
        times = [ran[name] for name in begins]
        if times != sorted(times) or any(b - a < 5 for a, b in itertools.pairwise(times)):
            errors.append(f"{case}: phases out of order or less than five minutes apart: {times}")
        if min(ran[name] for name in pads) < PAD_MINUTE or max(times) > 75:
            errors.append(f"{case}: the last phase should come between minute {PAD_MINUTE} and 75, not {times[-1]:.0f}")
        if units > MOST_UNITS:
            errors.append(f"{case}: {units} units if none are lost, more than {MOST_UNITS}")
        print(f"  {case}: phases at minute {', '.join(f'{time:.0f}' for time in times)}; {units} units if none are lost")
    return errors


def check_rest(module, mission, stock):
    errors, settings = [], mission["missionSettings"]
    if mission != json.loads(json.dumps(module.build())):
        errors.append("the mission differs from its script: run its build.py")
    if json.loads((module.OUT / "meta.json").read_text("utf-8")) != {"FileName": module.OUT.name}:
        errors.append("meta.json must name the mission file")
    if settings["playerMode"] != "SingleAndMultiplayer" or settings["playerStartingRank"] > 1:
        errors.append("a flagship war is for one player or several, and starts at rank 0 or 1")
    if any(side["preventJoin"] or side["playerJoinAllowance"] > 100 for side in mission["factions"]):
        errors.append("both sides must be open, and nobody starts rich")
    if settings["allowEventContent"] or any("UFO" not in side["restrictions"]["aircraft"] for side in mission["factions"]):
        errors.append("the UFO belongs in the test range only")
    # What ends the original also ends this one.
    endings = [[item for item in m["objectives"] if any(o in item["Outcomes"] for o in
                [x["UniqueName"] for x in m["outcomes"] if x["Type"] == "EndGame"])] for m in (stock, mission)]
    if endings[0] != endings[1]:
        errors.append("the original's victory conditions have changed")
    if {end["Faction"] for end in endings[1]} != set(SIDES):
        errors.append("each side needs a way to win")
    for item in mission["objectives"]:
        ranges = [point["Range"] for point in item.get("waypoints", [])]
        if ranges and not item["Hidden"] and max(ranges) > LARGEST_RING and item not in stock["objectives"]:
            errors.append(f"{item['UniqueName']}: a marker this wide draws a huge ring on the HUD")
    return errors


def main():
    if not (DATA / "stock").is_dir():
        print(f"Skipped: the game's own missions aren't in {DATA / 'stock'}. See missions/flagship/README.md.")
        return False
    failed = False
    for script in sorted(FLAGSHIPS.glob("*/build.py")):
        module = load(script)
        print(f"{module.OUT.name}:")
        mission = json.loads((module.OUT / f"{module.OUT.name}.json").read_text("utf-8"))
        stock = json.loads((DATA / "stock" / f"{module.STOCK}.json").read_text("utf-8"))
        errors = check_names(mission) + check_types(mission, stock) + check_places(mission, stock)
        errors += check_rest(module, mission, stock) or []
        errors += check_phases(mission) if not errors else []
        errors += check_pictures(module.OUT, mission)
        print("\n  ".join(["  wrong", *errors]) if errors else "  fine")
        failed |= bool(errors)
    return failed


if __name__ == "__main__":
    sys.exit(main())
