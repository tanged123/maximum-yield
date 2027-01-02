#!/usr/bin/env python3
"""Check that each generated mission matches its script, that its names resolve, and that it can be played to an end."""
import importlib.util
import itertools
import json
import math
import sys
from pathlib import Path

MISSIONS = Path(__file__).resolve().parent.parent / "missions"
LARGEST_RING = 1500
SQUADRONS = {squadron["squadron"]: [pilot["callsign"] for pilot in squadron["members"]] for squadron in (
    json.loads(path.read_text("utf-8")) for path in MISSIONS.parent.glob("src/ace-tiers/squadrons/*/squadron.json"))}
sys.path.insert(0, str(MISSIONS))
import parts  # noqa: E402


def load(script):
    spec = importlib.util.spec_from_file_location(script.parent.name.replace("-", "_"), script)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


SCENERY = {"HarborCrane"}  # what has been tried as a building and isn't one


def check_any(module, mission):
    """What holds for every mission."""
    errors = []
    if mission != module.build():
        errors.append("the mission differs from its script: run its build.py")
    if json.loads((module.OUT / "meta.json").read_text("utf-8")) != {"FileName": module.OUT.name}:
        errors.append("meta.json must name the mission file")

    errors += [f"{item['UniqueName']}: emplacements are buildings; among the vehicles they stop the spawn"
               for item in mission["vehicles"] if item["type"].startswith("Emplacement")]
    errors += [f"{item['UniqueName']}: {item['type']} is scenery; among the buildings it stops the spawn"
               for item in mission["buildings"] if item["type"] in SCENERY]

    def names(*lists):
        found = [item["UniqueName"] for key in lists for item in mission[key]]
        errors.extend(f"{name} is used twice" for name in sorted({n for n in found if found.count(n) > 1}))
        return set(found)

    known = {"unit": names("aircraft", "ships", "vehicles", "buildings"), "objective": names("objectives"),
             "outcome": names("outcomes"), "airbase": names("airbases")}

    def resolve(owner, kind, used):
        errors.extend(f"{owner}: no {kind} {name}" for name in used if name not in known[kind])

    for item in mission["outcomes"]:
        resolve(item["UniqueName"], "unit", item.get("UnitsToSpawn", []) + item.get("UnitsToModify", [])
                + item.get("UnitsToReveal", []))
        resolve(item["UniqueName"], "objective", item.get("objectivesToStart", []))
    for item in mission["objectives"]:
        resolve(item["UniqueName"], "outcome", item["Outcomes"])
        resolve(item["UniqueName"], "unit", item.get("targetUnits", []))
        resolve(item["UniqueName"], "objective", item.get("targetObjectives", []))
        resolve(item["UniqueName"], "unit", [target["TargetUnit"] for target in item.get("targets", [])])
        resolve(item["UniqueName"], "airbase", item.get("targetAirbases", []))
        ranges = [point["Range"] for point in item.get("waypoints", [])]
        if ranges and not item["Hidden"] and max(ranges) > LARGEST_RING:
            errors.append(f"{item['UniqueName']}: a marker this wide draws a huge ring on the HUD")
    errors += check_asks(mission)
    scripted = module.OUT.name != "Modpack Ignus War"  # there the game itself launches both sides' aircraft
    if scripted and any(faction["AIAircraftLimit"] for faction in mission["factions"]):
        errors.append("AIAircraftLimit must be 0 on both sides, or aircraft take off that the script doesn't know of")
    alone = module.OUT.name.startswith("Modpack Test Range")  # NOWT's range menu is for one player
    if mission["missionSettings"]["playerMode"] != ("Singleplayer" if alone else "SingleAndMultiplayer"):
        errors.append("playerMode is wrong: the game offers co-op missions in multiplayer only with this set")
    return errors, {name for item in mission["outcomes"] for name in item.get("UnitsToSpawn", [])}, known["unit"]


def check_asks(mission):
    """The names by which a mission calls ace squadrons must be ones that the plugin Ace Tiers knows."""
    errors = []
    for item in mission["objectives"]:
        name = item["UniqueName"]
        if not name.startswith(ACE_ASKS):
            continue
        kind, who = name.split(": ", 1)
        squadron = who.rsplit(" ", 1)[0] if kind == "Aces left" else who
        known = {pilot for crew in SQUADRONS.values() for pilot in crew} if kind == "Ace down" else SQUADRONS
        if squadron not in known:
            errors.append(f"{name}: Ace Tiers has nobody of that name")
        if item["Type"] != "WaitSeconds" or not item["Hidden"] or item["Faction"] != "Boscali":
            errors.append(f"{name}: must be a hidden wait of the player's side")
        if kind == "Aces left" and int(who.rsplit(" ", 1)[1]) > len(SQUADRONS.get(squadron, ())):
            errors.append(f"{name}: there aren't that many")
    return errors


def check_range(mission, spawned, units):
    errors, always = [], units - spawned
    if always != {name for name in units if name.startswith("TR_home_")}:
        errors.append(f"only the home carriers may be there from the start, not {sorted(always)}")
    side = next(faction for faction in mission["factions"] if not faction["preventJoin"])
    flyable = {key for key, unit in parts.UNITS["aircraft"].items() if "kind" not in unit}
    stocked = {entry["UnitType"] for entry in side["supplies"] if entry["Count"] > 0}
    if stocked != flyable:
        errors.append(f"every aircraft with a record belongs in stock, and nothing else: {sorted(stocked ^ flyable)}")
    return errors


ACE_ASKS = ("Aces: ", "Allied aces: ", "Ace down: ", "Aces left: ")  # objectives that the plugin Ace Tiers completes


def play(mission, kills, seconds=7200, finds=lambda name, age: True, delivers=(), falls=(),
         aces=None, crashed=None, hears=lambda name, now: None):
    """Runs the mission's objectives by the game's rules, a second at a time. kills(name, age) says whether a unit has
    been destroyed and finds(name, age) whether the player's side has found it, age being the seconds since it
    appeared; the player reaches every waypoint after two minutes. delivers lists cargo drops: the airbase and the second at which
    it falls to the player's side, if nobody holds it. falls lists airbases taken by force: airbase, second, side.
    aces gives, for objectives that ask the plugin Ace Tiers for something, the seconds after which it completes them; the
    others wait for their own time, as without the plugin. crashed is the second at which the player has lost one aircraft
    too many. hears is told every message that is shown, with its second.
    Returns the side that wins, or None, and the most aircraft that were in the air together."""
    objectives = {item["UniqueName"]: item for item in mission["objectives"]}
    outcomes = {item["UniqueName"]: item for item in mission["outcomes"]}
    later = {name for item in outcomes.values() for name in item.get("UnitsToSpawn", [])}
    fliers = {item["UniqueName"] for item in mission["aircraft"]}
    born = {item["UniqueName"]: 0 for key in ("aircraft", "ships", "vehicles", "buildings") for item in mission[key]
            if item["UniqueName"] not in later}
    bases = {item["UniqueName"]: item for item in mission["airbases"]}
    # Nobody moves here, so who can take an airbase is clear from the start: those who stand in its range.
    takers = {name: [item for item in mission["vehicles"] if item["CaptureStrength"]["Value"] > 0
                     and math.dist([item["globalPosition"][axis] for axis in "xz"],
                                   [base["Center"][axis] for axis in "xz"]) < base["CaptureRange"]]
              for name, base in bases.items()}
    holder = {name: base["faction"] for name, base in bases.items()}
    status, started, winner, most = dict.fromkeys(objectives, "waiting"), {}, [], 0

    def dead(name, now):
        return name in born and kills(name, now - born[name])

    def capture(now):
        """An airbase goes to the only side with capturing vehicles in its range, once they have been there a minute."""
        for name, base in bases.items():
            there = {item["faction"] for item in takers[name] if item["UniqueName"] in born
                     and now - born[item["UniqueName"]] > 60 and not dead(item["UniqueName"], now)}
            if base["Capturable"] and not base["Disabled"] and len(there) == 1:
                holder[name] = there.pop()
            if (name, now) in delivers and base["Capturable"] and holder[name] == parts.NEUTRAL:
                holder[name] = "Boscali"
        for name, when, side in falls:
            if when == now:
                holder[name] = side

    def finish(name, now):
        if status[name] == "complete":
            return
        status[name] = "complete"
        for outcome in (outcomes[key] for key in objectives[name]["Outcomes"]):
            if outcome["Type"] == "StartObjective":
                for target in outcome["objectivesToStart"]:
                    if status[target] == "waiting":  # the game starts an objective once only
                        status[target], started[target] = "running", now
            elif outcome["Type"] == "StopOrCompleteObjective":
                for target in outcome["objectivesToStart"]:
                    status[target] = "complete"  # stopped, so its own outcomes don't happen
            elif outcome["Type"] == "SpawnUnit":
                for unit in outcome["UnitsToSpawn"]:
                    born.setdefault(unit, now)
            elif outcome["Type"] == "ShowMessage":
                hears(outcome["UniqueName"], now)
            elif outcome["Type"] == "EndGame":
                winner.append(objectives[name]["Faction"])

    def done(item, now):
        kind, age = item["Type"], now - started[item["UniqueName"]]
        if kind == "WaitSeconds":
            return age > (aces or {}).get(item["UniqueName"], item["seconds"])
        if kind in ("ReachWaypoints", "ReachUnits"):
            return age >= 120
        if kind == "CrashAircraft":
            return crashed is not None and now >= crashed
        if kind == "None":
            return True
        if kind == "CaptureAirbase":
            return all(holder[name] == item["Faction"] for name in item["targetAirbases"])
        parts = ([dead(name, now) for name in item["targetUnits"]] if kind == "DestroyUnits"
                 else [name in born and finds(name, now - born[name]) for name in item["targetUnits"]]
                 if kind == "SpotUnit" else [status[name] == "complete" for name in item["targetObjectives"]])
        needed = {"CompleteAny": 1, "CompleteAll": len(parts),
                  "CompleteSome": max(1, math.ceil(len(parts) * item["completeSomePercent"]))}[item["completeOrder"]]
        return sum(parts) >= needed

    status["Mission Start"], started["Mission Start"] = "running", 0
    for now in range(seconds):
        capture(now)
        ready = [name for name, state in status.items() if state == "running" and done(objectives[name], now)]
        for name in ready:
            finish(name, now)
        most = max(most, sum(1 for name in fliers & set(born) if not dead(name, now)))
        if winner:
            break
    return (winner[0] if winner else None), most


def check_outcomes(mission, cases, most_aircraft):
    """cases: description -> (kills for play(), the side that must win, cargo drops for play() if any)."""
    errors = []
    for case, (kills, expected, *delivers) in cases.items():
        winner, most = play(mission, kills, delivers=delivers)
        if winner != expected:
            errors.append(f"when {case}, {winner} wins instead of {expected}")
        if most > most_aircraft:
            errors.append(f"when {case}, {most} aircraft are up at once, more than {most_aircraft}")
    return errors


def check_intercept(mission, spawned, units):
    enemies = {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    depot = {item["UniqueName"] for item in mission["buildings"]}
    bombers = {name for name in enemies if name.startswith("Lancer")}
    cases = {
        "you shoot everything down": (lambda name, age: name in enemies and age > 90, "Boscali"),
        "you shoot them down at once": (lambda name, age: name in enemies, "Boscali"),
        "nobody shoots anything": (lambda name, age: False, "Boscali"),
        "you only get the bombers": (lambda name, age: name in bombers and age > 90, "Boscali"),
        "the depot burns": (lambda name, age: name in depot and age > 600, "Primeva"),
    }
    errors = check_outcomes(mission, cases, 13)
    if units - spawned != {item["UniqueName"] for key in ("buildings", "vehicles") for item in mission[key]}:
        errors.append("only the depot may be there from the start")
    return errors


def check_curtain(mission, spawned, units):
    plant = {item["UniqueName"] for item in mission["buildings"]}
    vehicles = {item["UniqueName"] for item in mission["vehicles"]}
    door = {name for name in vehicles if name.startswith(("BAFTAN", "ACHERNAR"))}
    enemies = vehicles | {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    errors = check_outcomes(mission, {
        "you destroy everything": (lambda name, age: name in enemies | plant and age > 300, "Boscali"),
        "you only destroy the plant": (lambda name, age: name in plant and age > 600, "Boscali"),
        "you open the door for the bombers": (lambda name, age: name in door and age > 300
                                              or name in plant and age > 900, "Boscali"),
        "you leave the store standing": (lambda name, age: name in enemies | plant and "Bunker" not in name, "Primeva"),
        "nobody shoots anything": (lambda name, age: False, "Primeva"),
    }, 8)
    if units - spawned != plant | vehicles:
        errors.append("only the air defences and the plant may be there from the start")
    return errors


def check_slow(mission, spawned, units):
    enemies = {item["UniqueName"] for key in ("aircraft", "vehicles", "buildings") for item in mission[key]
               if item["faction"] == "Primeva"}
    fliers = {item["UniqueName"] for item in mission["aircraft"]}
    errors = check_outcomes(mission, {
        "you destroy everything": (lambda name, age: name in enemies and age > 200, "Boscali"),
        "you destroy everything at once": (lambda name, age: name in enemies, "Boscali"),
        "their helicopters run away": (lambda name, age: name in enemies - fliers and age > 200, "Boscali"),
        "the garrison is overrun": (lambda name, age: name.startswith("Garrison") and age > 600, "Primeva"),
        "nobody shoots anything": (lambda name, age: False, None),  # the column then stands at the heliport, fighting
    }, 5)
    if not enemies <= spawned:
        errors.append("nothing of Primeva's may be there from the start")
    return errors


def check_fleet(mission, spawned, units):
    fleets = {side: [item["UniqueName"] for item in mission["ships"] if item["faction"] == side]
              for side in ("Boscali", "Primeva")}
    carrier, flagship, *escorts = fleets["Primeva"]
    wave = [name for name in ("PNS Frunze", "PNS Sarych") if name in units]  # with the Cold War Naval Pack
    escorts = [name for name in escorts if name not in wave]
    enough = {carrier, *escorts[:3], *wave[:1]}
    errors = check_outcomes(mission, {
        "you sink their fleet": (lambda name, age: name in fleets["Primeva"] and age > 600, "Boscali"),
        "you leave the battleship": (lambda name, age: name in enough and age > 900, "Boscali"),
        "you sink the escorts first": (lambda name, age: name in enough and age > (900 if name == carrier else 300),
                                       "Boscali"),
        "you only sink the carrier": (lambda name, age: name == carrier, None),  # the battle goes on
        "the cruiser gets away": (lambda name, age: name in enough - set(wave), None if wave else "Boscali"),
        "your carrier sinks": (lambda name, age: name == fleets["Boscali"][0] and age > 600, "Primeva"),
    }, 7)
    if units - spawned != {name for fleet in fleets.values() for name in fleet if name not in {"Raider", *wave}}:
        errors.append("the two fleets, and nothing else, must be there from the start")
    return errors


def check_superweapon(mission, spawned, units):
    there = {item["UniqueName"] for key in ("buildings", "vehicles", "ships") for item in mission[key]}
    battery = {name for name in there if name.startswith(("Battery", "Stonehenge"))}
    aces = {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    errors = check_outcomes(mission, {
        "you destroy everything": (lambda name, age: name in there | aces and age > 300, "Boscali"),
        "you only destroy the battery": (lambda name, age: name in battery and age > 900, "Boscali"),
        "you only sink the ships": (lambda name, age: name in there - battery, "Primeva"),
        "nobody shoots anything": (lambda name, age: False, "Primeva"),
    }, 5)
    if units - spawned != there:
        errors.append("the island and the ships, and nothing else, must be there from the start")
    for item in mission["buildings"]:
        if item["type"].endswith("_Stonehenge") and not item["UniqueName"].endswith("(duel)"):
            errors.append("Stonehenge's name must end in (duel), or our plugin lets it fire at will")
    return errors


def check_strike(mission, spawned, units):
    ships = {item["UniqueName"] for item in mission["ships"]}
    left_out = {"Liren", "Destroyer 1"}  # one of each of the first two groups may get away
    errors = check_outcomes(mission, {
        "you sink everything": (lambda name, age: name in ships and age > 300, "Boscali"),
        "you sink them at once": (lambda name, age: name in ships, "Boscali"),
        "two ships get away": (lambda name, age: name in ships - left_out and age > 600, "Boscali"),
        "you never find the flagship": (lambda name, age: name in ships and name != "Super Alsace", "Primeva"),
        "nobody shoots anything": (lambda name, age: False, "Primeva"),
    }, 8)
    if units != spawned:
        errors.append("no unit may be there from the start")
    return errors


def check_war(mission, spawned, units):
    enemies = {item["UniqueName"] for key in ("ships", "vehicles", "buildings", "aircraft") for item in mission[key]
               if item["faction"] == "Primeva"}
    marines = {name for name in units if " marines " in name}
    carrier = "PNS Taihang"
    errors = check_outcomes(mission, {
        "you destroy everything": (lambda name, age: name in enemies and age > 600, "Boscali"),
        "you sink the carrier first": (lambda name, age: name in enemies and age > (60 if name == carrier else 1800),
                                       "Boscali"),
        "you take the islands first": (lambda name, age: name in enemies and age > (3600 if name == carrier else 300),
                                       "Boscali"),
        "you leave the carrier": (lambda name, age: name in enemies - {carrier} and age > 600, None),  # it goes on
        "you leave an island": (lambda name, age: name in enemies and "Bifurca" not in name, None),
        "the marines all die": (lambda name, age: name in enemies | marines, None),
        "your carrier sinks": (lambda name, age: name == "BDFS Resolute" and age > 600, "Primeva"),
        "nobody shoots anything": (lambda name, age: False, None),
    }, 2)
    if spawned != marines | {"Yulong 1", "Yulong 2"}:
        errors.append("everything but the marines and the raid must be there from the start")
    stock = {side["factionName"]: side for side in mission["factions"]}
    # The game's own pilots take an aircraft only while there are more than reserveAirframes of it.
    spare = {item["UnitType"] for item in stock["Boscali"]["supplies"]
             if item["Count"] > stock["Boscali"]["reserveAirframes"]}
    if not spare <= set(parts.VANILLA_AIRCRAFT):
        errors.append("the game's own pilots would take aircraft that are meant for players")
    heavy = {"Multirole1", "EW1", "FastBomber1", "Darkreach", "CargoJet1"}
    if heavy & (spare | {item["UnitType"] for item in stock["Primeva"]["supplies"]}):
        errors.append("the war must start light: heavy aircraft come from the factories later")
    return errors


def check_hunt(mission, spawned, units):
    boats = {item["UniqueName"]: item for item in mission["aircraft"] if item["type"].startswith("LVT_")}
    convoy = [item["UniqueName"] for item in mission["ships"] if item["faction"] == "Boscali"]
    errors = check_outcomes(mission, {
        "you sink every submarine": (lambda name, age: name in boats and age > 600, "Boscali"),
        "you sink them at once": (lambda name, age: name in boats, "Boscali"),
        "one ship is lost": (lambda name, age: name in boats and age > 600 or name == convoy[0], "Boscali"),
        "two ships are lost": (lambda name, age: name in convoy[:2] and age > 600, "Primeva"),
        "the last submarine gets away": (lambda name, age: name in list(boats)[:-1] and age > 600, None),
        "nobody shoots anything": (lambda name, age: False, None),  # the hunt goes on
    }, 8)
    winner, _ = play(mission, lambda name, age: name in boats and age > 1200, finds=lambda name, age: False)
    if winner != "Boscali":
        errors.append("submarines that are sunk without being found must count too")
    if units - spawned != set(convoy):
        errors.append("the convoy, and nothing else, must be there from the start")
    nuclear = ("Bulava", "Sineva", "Bark", "Orion", "Ladoga", "Poseidon", "Sturgeon", "Burevestnik", "Compact")
    for name, boat in boats.items():
        weapons = [weapon.get("Key") for weapon in boat["savedLoadout"]["Selected"]]
        if boat["globalPosition"]["y"] > -40 or boat["startingSpeed"]:
            errors.append(f"{name} must start deep and at rest, or it is seen from the start")
        if len(weapons) != (2 if boat["type"] == "LVT_Belgorod" else 4) or not any(weapons):
            errors.append(f"{name} needs one weapon per station, or it takes its standard, nuclear loadout")
        errors.extend(f"{name} carries {weapon}" for weapon in weapons if weapon and any(n in weapon for n in nuclear))
    return errors


def check_airlift(mission, spawned, units):
    """Cargo has to be loadable at home, and only a delivery may take the two strips."""
    south, dustbowl = "South Boscali General Aviation", "Dustbowl Highway Strip"
    column = {item["UniqueName"] for item in mission["vehicles"] if item["faction"] == "Primeva"}
    enemies = column | {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    both = [(south, 600), (dustbowl, 1500)]
    errors = check_outcomes(mission, {
        "you deliver twice and beat the attack": (lambda name, age: name in enemies and age > 300, "Boscali", *both),
        "you deliver twice and the column gets stuck": (lambda name, age: False, "Boscali", *both),
        "you supply Dustbowl only at the last minute": (lambda name, age: name in enemies and age > 300, "Boscali",
                                                        (south, 600), (dustbowl, 2990)),
        "you only supply South Boscali": (lambda name, age: name in enemies and age > 300, "Primeva", (south, 600)),
        "you deliver nothing": (lambda name, age: False, "Primeva"),
    }, 10)
    bases = {item["UniqueName"]: item for item in mission["airbases"]}
    home = "North Boscali Airbase"
    if not any(item["type"] == "VehicleDepot1" and item["Airbase"] == home for item in mission["buildings"]):
        errors.append("cargo can only be loaded where a vehicle depot belongs to the airbase")
    if not next(side for side in mission["factions"] if side["factionName"] == "Boscali")["ignoreCargoSupply"]:
        errors.append("without a stock of vehicles there is nothing to load")
    for name in (south, dustbowl):
        if bases[name]["faction"] != parts.NEUTRAL or bases[name]["Disabled"] or not bases[name]["Capturable"]:
            errors.append(f"{name} must be open, held by nobody and capturable")
    if any(item["CaptureStrength"]["Value"] for item in mission["vehicles"] if item["faction"] == "Boscali"):
        errors.append("the vehicles that wait at the strips must not take them")
    if spawned & column != column:
        errors.append("the column may only appear after the deliveries")
    return errors


RTS = ("test-rts-kaizen", "countdown", "the-strait", "before-the-storm", "counterweight", "feldspar-holds", "the-long-haul")


def nobody(name, age):
    return False


def named(*starts):
    """For play(): everything whose name starts like this is destroyed as soon as it appears."""
    return lambda name, age: name.startswith(starts)


def check_rts(mission, spawned, units, later, cases, home_counts=True):
    """What holds for every scenario of the RTS mode. later: how the names start of what comes later. cases: what happens ->
    (the side that wins, or None, within so many minutes; kills and falls for play())."""
    errors = []
    for what, (expected, minutes, kills, *falls) in cases.items():
        winner, _ = play(mission, kills, seconds=60 * minutes, falls=falls)
        if winner != expected:
            errors.append(f"when {what}, {winner} wins within {minutes} minutes instead of {expected}")
    if spawned != {name for name in units if name.startswith(later)}:
        errors.append(f"only what is named {', '.join(later)} may come later")
    tags = [tag["Tag"] for tag in mission["missionSettings"]["Tags"]]
    held = {base["UniqueName"]: base["faction"] for base in mission["airbases"]}
    if [held.get(tag.removeprefix("GC Home ")) for tag in tags if tag.startswith("GC Home ")] != ["Boscali", "Primeva"]:
        errors.append("each side needs one home that it holds from the start")
    if "Theater Command" not in tags or ("GC Objectives Win" in tags) == home_counts:
        errors.append("the rules of Theater Command must be on, and the loss of a home base must count, or not")
    goals = {point["objective"] for key in ("vehicles", "ships") for item in mission[key] for point in item["waypoints"]}
    if not goals - {"Unit Spawn"} <= {item["UniqueName"] for item in mission["objectives"]}:
        errors.append("somebody waits for an objective that isn't there")
    # Otherwise the enemy's commander would order them about.
    errors += [f"{item['UniqueName']}: a planned attack must be named Column" for key in ("vehicles", "ships") for item in mission[key]
               if item["faction"] == "Primeva" and item["waypoints"] and not item["UniqueName"].startswith("Column ")]
    return errors


def check_countdown(mission, spawned, units):
    build = load(MISSIONS / "countdown" / "build.py")

    def down(after):
        return lambda name, age: name == build.ROCKET and age > 60 * after

    fallen = (build.STRIP, 1800, "Boscali")
    return check_rts(mission, spawned, units, ("Column Centre", "Column West", "Site ", build.ROCKET), {
        "nobody does anything": ("Primeva", 82, nobody),
        "nobody does anything yet": (None, 80, nobody),
        "the rocket is destroyed in the last minute": ("Boscali", 82, down(29)),
        "the rocket is destroyed too late": ("Primeva", 82, down(31)),
        "K92 falls early": ("Primeva", 61, nobody, fallen),
        "K92 has fallen early": (None, 60, nobody, fallen),
        "K92 falls early and the rocket is destroyed": ("Boscali", 45, down(10), fallen),
        "K92 falls after the rocket was found": ("Primeva", 82, nobody, (build.STRIP, 3600, "Boscali")),
        "Maris falls": ("Boscali", 31, nobody, (build.ENEMY_HOME, 1800, "Boscali")),
        "Agrapol falls": ("Primeva", 31, nobody, (build.HOME, 1800, "Primeva")),
        "both columns are beaten at once": ("Primeva", 82, named("Column ")),
    })


def check_strait(mission, spawned, units):
    build = load(MISSIONS / "the-strait" / "build.py")
    brava, main = (build.ENEMY_HOME, 3600, "Boscali"), (build.HOME, 3600, "Primeva")
    return check_rts(mission, spawned, units, ("Column ",), {
        "nobody does anything": ("Primeva", 76, nobody),
        "nobody does anything yet": (None, 75, nobody),
        "Isla Brava falls": ("Boscali", 61, nobody, brava),
        "Isla Brava falls before the fleet sails": ("Boscali", 21, nobody, (build.ENEMY_HOME, 1200, "Boscali")),
        "Marisol Main falls": ("Primeva", 61, nobody, main),
        "the fleet is sunk": (None, 110, named("Column Relief")),
        "the fleet is sunk and Isla Brava falls": ("Boscali", 101, named("Column Relief"), (build.ENEMY_HOME, 6000, "Boscali")),
        "one ship of the fleet gets through": ("Primeva", 76, named("Column Relief 1", "Column Relief 2", "Column Relief 3")),
        "no landing craft gets through": ("Primeva", 76, named("Column North", "Column West")),
    })


def check_storm(mission, spawned, units):
    build = load(MISSIONS / "before-the-storm" / "build.py")

    def breen(minute, side="Boscali"):
        return build.ENEMY_HOME, 60 * minute, side

    return check_rts(mission, spawned, units, ("Column ",), {
        "nobody does anything": ("Primeva", 91, nobody),
        "nobody does anything yet": (None, 90, nobody),
        "Breen falls and is held": ("Boscali", 91, nobody, breen(60)),
        "Breen is held and the storm isn't there yet": (None, 90, nobody, breen(60)),
        "Breen falls in the last minute": ("Boscali", 91, nobody, breen(89)),
        "Breen falls and is lost again": ("Primeva", 91, nobody, breen(60), breen(80, "Primeva")),
        "Breen changes hands three times": ("Boscali", 91, nobody, breen(60), breen(70, "Primeva"), breen(80)),
        "Breen and Polaris Field fall": ("Boscali", 71, nobody, breen(60), (build.POLARIS, 4200, "Boscali")),
        "Polaris Field alone falls": ("Primeva", 91, nobody, (build.POLARIS, 1200, "Boscali")),
        "Nordkapp falls": ("Primeva", 31, nobody, (build.HOME, 1800, "Primeva")),
        "both columns are beaten at once": ("Primeva", 91, named("Column ")),
    }, home_counts=False)


def check_counterweight(mission, spawned, units):
    build = load(MISSIONS / "counterweight" / "build.py")

    def airport(minute, side="Boscali"):
        return build.AIRPORT, 60 * minute, side

    return check_rts(mission, spawned, units, ("Column First ", "Column Second ", "Marines "), {
        "nobody gets there": (None, 110, nobody),
        "Boscali holds it": ("Boscali", 42, nobody, airport(10)),
        "Boscali holds it, but not for long enough": (None, 40, nobody, airport(10)),
        "Primeva holds it": ("Primeva", 42, named("Marine"), airport(10, "Primeva")),
        "each side holds it for 25 minutes": (None, 62, nobody, airport(10), airport(35, "Primeva"),
                                             airport(60, parts.NEUTRAL)),
        "Boscali comes back for the last minutes": ("Boscali", 68, nobody, airport(10), airport(35, "Primeva"),
                                                    airport(60)),
        "Primeva comes back for the last minutes": ("Primeva", 68, nobody, airport(10, "Primeva"), airport(35),
                                                    airport(60, "Primeva")),
        "PALA Field falls": ("Boscali", 21, nobody, (build.ENEMY_HOME, 1200, "Boscali")),
        "Republic Field falls": ("Primeva", 21, nobody, (build.HOME, 1200, "Primeva")),
    })


def check_test_match(mission, spawned, units):
    build = load(MISSIONS / "test-rts-kaizen" / "build.py")
    errors = check_rts(mission, spawned, units, ("nothing comes later",), {
        "nobody gets there": (None, 110, nobody),
        "PALA Float falls": ("Boscali", 21, nobody, (build.ENEMY_HOME, 1200, "Boscali")),
        "Republic Float falls": ("Primeva", 21, nobody, (build.HOME, 1200, "Primeva")),
    })
    if any(faction["preventJoin"] for faction in mission["factions"]):
        errors.append("people must be able to join either side")
    boscali, primeva = ([(item["type"], abs(item["globalPosition"]["x"]), item["globalPosition"]["z"])
                         for key in ("ships", "vehicles", "buildings") for item in mission[key] if item["faction"] == side]
                        for side in ("Boscali", "Primeva"))
    if boscali != primeva:
        errors.append("the sides must be equal, each the other's mirror image")
    return errors


def check_feldspar(mission, spawned, units):
    build = load(MISSIONS / "feldspar-holds" / "build.py")
    return check_rts(mission, spawned, units, ("Column ", "Relief "), {
        "the city holds": ("Boscali", 61, nobody),
        "the city holds so far": (None, 60, nobody),
        "every landing is sunk": ("Boscali", 61, named("Column ")),
        "the airport falls": ("Primeva", 41, nobody, (build.HOME, 2400, "Primeva")),
        "Broken Atoll falls": ("Boscali", 41, nobody, (build.ENEMY_HOME, 2400, "Boscali")),
    })


def check_haul(mission, spawned, units):
    build = load(MISSIONS / "the-long-haul" / "build.py")
    trucks = [f"Convoy {number}" for number in range(1, len(build.TRUCKS) + 1)]

    def lost(count, after=0, *also):
        return lambda name, age: name in trucks[:count] and age > 60 * after or name.startswith(also or "nothing")

    def arrives(minute):
        return build.TOWN, 60 * minute, "Boscali"

    errors = check_rts(mission, spawned, units, ("Column ",), {
        "nobody does anything": ("Primeva", 116, nobody),
        "nobody does anything yet": (None, 115, nobody),
        "the convoy leaves at the latest and arrives": ("Boscali", 86, nobody, arrives(85)),
        "the road is open at once and the convoy never arrives": ("Primeva", 76, named("Site ")),
        "the road is open at once and the convoy arrives": ("Boscali", 46, named("Site "), arrives(45)),
        "six trucks are lost": ("Boscali", 86, lost(6, 50), arrives(85)),
        "seven trucks are lost": ("Primeva", 51, lost(7, 50), arrives(85)),
        "seven trucks are lost before they leave": ("Primeva", 21, lost(7, 20)),
        "Badlands falls": ("Primeva", 21, nobody, (build.HOME, 1200, "Primeva")),
        "Kuria falls": ("Boscali", 21, nobody, (build.ENEMY_HOME, 1200, "Boscali")),
    })
    # Theater Command: what the average vehicle brings, times how many more there are, against the town's defence.
    if build.TRUCK_STRENGTH < build.TOWN_DEFENCE / 100:
        errors.append("the trucks would need minutes to open the town")
    if any(base["Capturable"] for base in mission["airbases"] if base["UniqueName"] == build.TOWN):
        errors.append("the town must be closed until the convoy leaves")
    return errors


def check_aces(mission, cases, most_aircraft):
    """cases: description -> (kills for play(), aces for play(), the side that must win, crashed for play() if any).
    The aces themselves aren't in the mission, so they aren't counted."""
    errors = []
    for case, (kills, aces, expected, *crashed) in cases.items():
        winner, most = play(mission, kills, aces=aces, crashed=crashed[0] if crashed else None)
        if winner != expected:
            errors.append(f"when {case}, {winner} wins instead of {expected}")
        if most > most_aircraft:
            errors.append(f"when {case}, {most} aircraft are up at once, more than {most_aircraft}")
    return errors


def check_smoke(mission, spawned, units):
    ferries = {item["UniqueName"] for item in mission["aircraft"] if item["UniqueName"].startswith("Ferry")}
    patrol = {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    beaten, driven_off = {"Aces: Lamplighters": 300, "Ace down: Lamp 1": 200}, {"Aces: Lamplighters": 890}
    errors = check_aces(mission, {
        "you beat everybody": (lambda name, age: name in patrol and age > 60, beaten, "Boscali"),
        "the aces are gone at once": (lambda name, age: name in patrol, {"Aces: Lamplighters": 5}, "Boscali"),
        "nobody shoots anything": (nobody, driven_off, "Boscali"),
        "the plugin is missing": (nobody, {}, "Boscali"),
        "two transports are lost": (lambda name, age: name in ferries - {"Ferry 2"} and age > 90, driven_off, "Boscali"),
        "all transports are lost": (lambda name, age: name in ferries and age > 200, driven_off, "Primeva"),
        "they have landed": (lambda name, age: name in ferries and age > 296, driven_off, "Boscali"),
    }, 7)
    home = next(item["UniqueName"] for item in mission["airbases"] if item["faction"] == "Boscali")
    return errors + check_way_home(mission, home)


FASTEST_C75 = 264  # metres a second


def check_breakfast(mission, spawned, units):
    gulls = {item["UniqueName"] for item in mission["aircraft"] if item["faction"] == "Primeva"}
    beaten, driven_off = {"Aces: Harbour Watch": 600, "Aces left: Harbour Watch 4": 300}, {"Aces: Harbour Watch": 890}
    errors = check_aces(mission, {
        "you beat everybody": (lambda name, age: name in gulls and age > 120, beaten, "Boscali"),
        "the strikes are shot down at once": (lambda name, age: name in gulls, beaten, "Boscali"),
        "the aces are gone before the strikes": (lambda name, age: name in gulls and age > 300, {"Aces: Harbour Watch": 60}, "Boscali"),
        "nobody shoots anything": (nobody, driven_off, "Boscali"),
        "the plugin is missing": (nobody, {}, "Boscali"),
        "Resolute sinks": (lambda name, age: name == "BDFS Resolute" and age > 700, driven_off, "Primeva"),
    }, 10)
    if units - spawned != {item["UniqueName"] for item in mission["ships"]}:
        errors.append("the carrier group, and nothing else, must be there from the start")
    return errors


def check_hold(mission, spawned, units):
    posts = [item["UniqueName"] for item in mission["buildings"]]
    batteries = {item["UniqueName"] for item in mission["vehicles"]}
    beaten = {"Aces: Switchboard": 300, "Ace down: Switchboard": 200}
    slow = {post: 300 + 500 * number for number, post in enumerate(posts)}
    errors = check_aces(mission, {
        "you take the stations one by one": (lambda name, age: name in slow and age > slow[name], beaten, "Boscali"),
        "you take them all at once": (lambda name, age: name in slow and age > 600, beaten, "Boscali"),
        "Switchboard outlasts the stations": (lambda name, age: name in slow and age > 600, {"Aces: Switchboard": 890}, "Boscali"),
        "the plugin is missing": (lambda name, age: name in slow and age > slow[name], {}, "Boscali"),
        "one station is left": (lambda name, age: name in posts[:2] and age > 600, beaten, "Primeva"),
        "you only destroy the batteries": (lambda name, age: name in batteries, beaten, "Primeva"),
        "nobody shoots anything": (nobody, beaten, "Primeva"),
    }, 4)
    if units - spawned != batteries | set(posts) or len(posts) != 3:
        errors.append("the three stations and their batteries, and nothing else, must be there from the start")
    return errors


def check_arrow(mission, spawned, units):
    up = {"Aces left: Archer 5": 30}
    hale, broke_off = up | {"Aces: Archer": 700, "Ace down: Archer 1": 700}, up | {"Aces: Archer": 890}
    cases = {
        "you bring them all down": (nobody, hale, "Boscali"),
        "Hale goes down first": (nobody, hale | {"Ace down: Archer 1": 100}, "Boscali"),
        "Hale counts a moment late": (nobody, hale | {"Ace down: Archer 1": 702}, "Boscali"),
        "Archer breaks off": (nobody, broke_off, "Boscali"),
        "the plugin is missing": (nobody, {}, "Boscali"),
        "you are shot down three times": (nobody, broke_off, "Primeva", 600),
        "you lose your last life in the head start": (nobody, broke_off, "Primeva", 180),
    }
    errors = check_aces(mission, cases, 0)
    said = lambda aces: {name for name, _ in spoken(mission, aces)}
    if "Say broke off" in said(hale) or "Say won" not in said(hale):
        errors.append("the ending with Hale shot down is the wrong one")
    if "Say won" in said(broke_off) or "Say broke off" not in said(broke_off):
        errors.append("the ending with Archer breaking off is the wrong one")
    for name, now in spoken(mission, broke_off | {"Allied aces: Lamplighters": 5}):
        if name == "Say help" and now > 1200:
            errors.append("help comes too late")
    if "Say help" not in said(broke_off | {"Allied aces: Lamplighters": 5}):
        errors.append("the Lamplighters never come")
    if units:
        errors.append("nobody but the two ace squadrons may fly here")
    return errors


def spoken(mission, aces):
    """The messages that play() shows, with their second."""
    heard = []
    play(mission, nobody, aces=aces, hears=lambda name, now: heard.append((name, now)))
    return heard


def check_limits(mission):
    """A story mission starts with a short list of aircraft, little money and no nuclear weapons."""
    errors, settings = [], mission["missionSettings"]
    side = next(faction for faction in mission["factions"] if not faction["preventJoin"])
    stocked, banned = {entry["UnitType"] for entry in side["supplies"]}, set(side["restrictions"]["aircraft"])
    known = set(parts.VANILLA_AIRCRAFT + parts.MODDED_AIRCRAFT + parts.OTHER_AIRCRAFT)
    if stocked & banned or stocked | banned != known:
        wrong = (stocked & banned) | (stocked | banned) ^ known
        errors.append(f"in stock or banned, not both or neither: {sorted(wrong)}")
    if "UFO" not in banned or settings["allowEventContent"]:
        errors.append("the UFO belongs in the test range only")
    if len(stocked) > 30:
        errors.append(f"{len(stocked)} types of aircraft are too many to be a choice")
    short = len(stocked) <= 9  # then a higher rank only makes one special aircraft free
    if (settings["playerStartingRank"] > (6 if short else 5) or side["playerJoinAllowance"] > 100
            or side["startingBalance"] > 1500):
        errors.append("the start leaves nothing to earn: rank up to 5 (6 with a short list), money up to 100, "
                      "side's funds up to 1500")
    if side["startingWarheads"] or min(settings["nuclearEscalationThreshold"],
                                       settings["strategicEscalationThreshold"]) < 10000:
        errors.append("nuclear weapons must stay locked")
    return errors


def check_pictures(folder, mission):
    """A small JPEG for the mission lists, and photo shots that name units of this mission."""
    picture, shots = folder / "preview.jpg", folder / "preview-shots.txt"
    errors = []  # the pictures are drawn over the game's own map, so they are only in the modpack itself
    if picture.is_file() and picture.stat().st_size >= 200_000:
        errors.append("preview.jpg must stay below 200 kB")
    names = {item["UniqueName"] for kind in ("aircraft", "ships", "vehicles", "buildings") for item in mission[kind]}
    lines = shots.read_text("utf-8").splitlines() if shots.is_file() else []
    for line in lines:
        if line and not line.startswith("#") and line.split("|")[0].strip() not in names:
            errors.append(f"preview-shots.txt names a unit that isn't there: {line}")
    return errors


def names_of(mission, *lists, side="Primeva"):
    return {item["UniqueName"] for key in lists for item in mission[key] if item["faction"] == side}


def check_fjord(mission, spawned, units):
    targets, hunters = names_of(mission, "buildings"), names_of(mission, "aircraft")
    errors = check_outcomes(mission, {
        "you destroy everything": (lambda name, age: name in targets | hunters and age > 900, "Boscali"),
        "you destroy the targets before you reach the fjord": (lambda name, age: name in targets and age > 60, "Boscali"),
        "one target is left and the fighters live": (
            lambda name, age: name in targets - {"Storvidda radar"} and age > 900, "Boscali"),
        "two targets are left": (lambda name, age: name in targets - {"Storvidda radar", "Fuel tank 1"}, "Primeva"),
        "you're too late": (lambda name, age: name in targets and age > 2400, "Primeva"),
        "nobody shoots anything": (nobody, "Primeva"),
        "Resolute sinks": (lambda name, age: name == "BDFS Resolute" and age > 200, "Primeva"),
    }, 8)
    if spawned != {item["UniqueName"] for item in mission["aircraft"]}:
        errors.append("everything on the ground and at sea must be there from the start, and no aircraft")
    return errors


def check_landfall(mission, spawned, units):
    guns = {name for name in units if name.startswith("Coastal gun")}
    targets = names_of(mission, "buildings") - guns
    marines, craft = ({name for name in units if name.startswith(kind)} for kind in ("Marines ", "Landing craft "))
    enemies = names_of(mission, "aircraft", "vehicles", "ships")

    def case(also=(), after=60, spare=(), lost=(), when=0):
        """Everything of theirs is destroyed a while after it appears, the targets much later, and some of ours too."""
        return lambda name, age: (name in guns | enemies and name not in spare and age > after
                                  or name in targets - set(spare) and age > 1800 or name in lost and age > when)

    errors = check_outcomes(mission, {
        "you destroy everything": (case(), "Boscali"),
        "the targets burn before the landing": (lambda name, age: name in guns | targets and age > 100, "Boscali"),
        "their aircraft and boats live": (case(spare=enemies), "Boscali"),
        "one target is left": (case(spare={"Brava radar"}), "Boscali"),
        "two targets are left": (case(spare={"Brava radar", "Fuel tank 1"}), None),  # you may go on trying
        "one gun is left": (case(spare={"Coastal gun 1"}), "Primeva"),
        "two boats are lost": (case(lost=sorted(craft)[:2], when=200), "Boscali"),
        "three boats are lost": (case(lost=sorted(craft)[:3], when=200), "Primeva"),
        "the marines are lost on the beach": (case(lost=marines, when=30), "Primeva"),
        "the marines are lost in the counterattack": (case(lost=sorted(marines)[:5], when=300), "Primeva"),
        "one marine vehicle is left after the counterattack": (case(lost=sorted(marines)[:5], when=600), "Boscali"),
        "nobody shoots anything": (nobody, "Primeva"),
        "Resolute sinks": (lambda name, age: name == "BDFS Resolute" and age > 200, "Primeva"),
    }, 8)
    early = {name for name in spawned if name.startswith(("Coastal", "Cayo", "BDFS")) or name in targets}
    if early or not marines | craft <= spawned:
        errors.append("the guns, the garrison and the targets must be there from the start, the landing must come later")
    return errors


def check_last_flight(mission, spawned, units):
    ferries = {name for name in units if name.startswith("Ferry")}
    airport, raiders = names_of(mission, "buildings", side="Boscali"), names_of(mission, "aircraft")
    beaten, driven_off = {"Aces: Even Odds": 300, "Ace down: Heads": 200}, {"Aces: Even Odds": 890}
    errors = check_aces(mission, {
        "you beat everybody": (lambda name, age: name in raiders and age > 90, beaten, "Boscali"),
        "the raids are shot down at once": (lambda name, age: name in raiders, {"Aces: Even Odds": 5}, "Boscali"),
        "nobody shoots anything": (nobody, driven_off, "Boscali"),
        "the plugin is missing": (nobody, {}, "Boscali"),
        "one transport is lost": (lambda name, age: name == "Ferry 1" and age > 90, driven_off, "Boscali"),
        "two transports are lost": (lambda name, age: name in ferries - {"Ferry 2"} and age > 90, driven_off, "Primeva"),
        "they have landed": (lambda name, age: name in ferries and age > 222, driven_off, "Boscali"),
        "three buildings are lost": (lambda name, age: name in sorted(airport)[:3] and age > 500, driven_off, "Boscali"),
        "four buildings are lost": (lambda name, age: name in sorted(airport)[:4] and age > 500, driven_off, "Primeva"),
        "four buildings are lost while the aces are here": (
            lambda name, age: name in sorted(airport)[:4] and age > 1500, driven_off, "Primeva"),
    }, 14)
    return errors + check_way_home(mission, "Kaizen Strip 1")


def check_streets(mission, spawned, units):
    """Nobody drives here, so falls says when a district changes hands."""
    build = load(MISSIONS / "street-by-street" / "build.py")
    home, districts = build.HOME, [name for name in build.DISTRICTS]
    half = build.LAST_PUSH + build.TOO_LATE

    def run(what, expected, kills=nobody, falls=(), seconds=half + 60, never=()):
        """never: outcomes whose message may not be heard."""
        heard = []
        winner, most = play(mission, kills, seconds=seconds, hears=lambda name, now: heard.append(name),
                            falls=[(f"City {name}", when, side) for name, when, side in falls])
        errors.extend([f"when {what}, {winner} wins instead of {expected}"] if winner != expected else [])
        errors.extend(f"when {what}, somebody says: {name}" for name in never if name in heard)
        errors.extend([f"when {what}, {most} aircraft are up at once"] if most > 16 else [])

    errors, docks = [], build.DOCKS
    run("nothing happens", "Primeva")
    run("nothing happens in the first three quarters", None, seconds=build.LAST_PUSH, never=["Say last push"])
    run("Eastgate falls", "Boscali", falls=[(home["Primeva"], 900, "Boscali")])
    run("Westgate falls", "Primeva", falls=[(home["Boscali"], 900, "Primeva")])
    run("you hold both docks at the end", "Boscali", falls=[(name, 600, "Boscali") for name in docks])
    run("they hold both docks at the end", "Primeva", falls=[(name, 600, "Primeva") for name in docks], seconds=build.LAST_PUSH + 5)
    run("each has a dock, and you take theirs late", "Boscali", falls=[
        (docks[0], 600, "Boscali"), (docks[1], 600, "Primeva"), (docks[1], half - 60, "Boscali")])
    run("the last push is over before it starts", "Boscali", falls=[(name, 600, "Boscali") for name in districts[4:]])
    vehicles = {item["UniqueName"]: item for item in mission["vehicles"]}
    run("every column is destroyed", "Primeva", kills=lambda name, age: name in vehicles and age > 200)

    # Everybody stands on a street, and nobody appears on top of somebody else.
    for wave in range(1, build.WAVES + 1):
        spots = {name: [item["globalPosition"][axis] for axis in "xyz"] for name, item in vehicles.items()
                 if f" wave {wave} " in name or " wave " not in name}
        errors.extend(f"{a} and {b} stand on each other" for a in spots for b in spots if a < b and math.dist(spots[a], spots[b]) < 12)
    for name, item in vehicles.items():
        later = " wave " in name and " wave 1 " not in name
        if (name in spawned) != later:
            errors.append(f"{name}: only the waves from the second on may come later")
    # What belongs to a side pulls its vehicles there, so nothing but districts may.
    pulls = {item["UniqueName"] for item in mission["objectives"] if item["Faction"] and item["Type"] not in ("WaitSeconds", "CaptureAirbase")}
    errors += [f"{name}: would draw vehicles away from the districts" for name in sorted(pulls)]
    for a, b in itertools.combinations(build.DISTRICTS.values(), 2):
        if math.dist(a[1], b[1]) < a[2] + b[2]:
            errors.append(f"two districts overlap, at {a[1]} and {b[1]}")
    return errors


def check_sky(mission, spawned, units):
    """The carrier fires only at buildings that were revealed to its side, so those times decide how fast the depot can fall."""
    build = load(MISSIONS / "sky-carrier" / "build.py")
    depot, enemies = names_of(mission, "buildings", side="Boscali"), names_of(mission, "aircraft")
    carrier = build.CARRIER[0][0]
    errors = check_outcomes(mission, {
        "you shoot everything down": (lambda name, age: name in enemies and age > 900, "Boscali"),
        "you shoot them down at once": (lambda name, age: name in enemies, "Boscali"),
        "you only shoot down the carrier": (lambda name, age: name == carrier and age > 2300, "Boscali"),
        "the carrier lives": (lambda name, age: name in enemies - {carrier}, "Primeva"),
        "seven buildings are lost": (lambda name, age: name in sorted(depot)[:7] and age > 600 or name == carrier and age > 1500,
                                     "Boscali"),
        "eight buildings are lost": (lambda name, age: name in sorted(depot)[:8] and age > 600 or name == carrier and age > 1500,
                                     "Primeva"),
        "nobody shoots anything": (nobody, "Primeva"),
    }, 31)  # with everybody alive to the end, and without the drones
    outcomes = {item["UniqueName"]: item for item in mission["outcomes"]}
    shown = {name: item for item in mission["objectives"] for key in item["Outcomes"] for name in outcomes[key].get("UnitsToReveal", [])}
    if set(shown) != depot or any(item["Faction"] != "Primeva" for item in shown.values()):
        errors.append("every building must be revealed, by an objective of Primeva's")
    last = max(item["seconds"] for item in shown.values())
    early = sum(1 for item in shown.values() if item["seconds"] < last)
    if early >= math.ceil(len(depot) * build.TOO_MANY):
        errors.append("the depot could fall before the last group is revealed")
    # It circles 9.8 km to starboard of where it starts.
    _, _, (x, height, z), degrees, _ = build.CARRIER[0]
    middle = (x + 9800 * math.cos(math.radians(degrees)), z - 9800 * math.sin(math.radians(degrees)))
    home = next(item["Center"] for item in mission["airbases"] if item["UniqueName"] == "SE Airbase")
    if math.dist(middle, (home["x"], home["z"])) - 9800 < 60000:
        errors.append("the carrier's missiles would reach aircraft that take off from Ashwood")
    if not 8000 < math.dist(middle, (build.DEPOT[0], build.DEPOT[2])) + 9800 < 80000 or height < 3000:
        errors.append("the carrier must be high, and always within reach of the depot")
    if units - spawned != {item["UniqueName"] for key in ("buildings", "vehicles") for item in mission[key]}:
        errors.append("only the depot may be there from the start")
    return errors


def check_way_home(mission, base):
    """The game counts an aircraft that has landed as gone, so the way must be longer than the time they are at risk."""
    errors, limit = [], next(item["seconds"] for item in mission["objectives"] if item["UniqueName"] == "Home free")
    home = next(item["Center"] for item in mission["airbases"] if item["UniqueName"] == base)
    for item in mission["aircraft"]:
        way = math.dist([item["globalPosition"][axis] for axis in "xz"], [home[axis] for axis in "xz"])
        if item["UniqueName"].startswith("Ferry") and way / FASTEST_C75 < limit + 10:
            errors.append(f"{item['UniqueName']} could land while the mission still counts losses")
    return errors


CHECKS = {"test-range": check_range, "test-range-kaizen": check_range, "test-rts-kaizen": check_test_match,
          "bomber-intercept": check_intercept, "iron-curtain": check_curtain,
          "low-and-slow": check_slow, "fleet-duel": check_fleet,
          "superweapon": check_superweapon, "fleet-strike": check_strike,
          "ignus-war": check_war, "sub-hunt": check_hunt, "airlift": check_airlift,
          "countdown": check_countdown, "the-strait": check_strait, "before-the-storm": check_storm,
          "counterweight": check_counterweight, "feldspar-holds": check_feldspar, "the-long-haul": check_haul,
          "head-start-1": check_smoke, "head-start-2": check_breakfast, "head-start-3": check_hold,
          "head-start-4": check_arrow,
          "fjord-run": check_fjord, "landfall": check_landfall, "last-flight-out": check_last_flight, "sky-carrier": check_sky,
          "street-by-street": check_streets}


def check_with_packs(script):
    """A mission must also work with the units of the packs that aren't in the game yet."""
    now = parts.PACKS_IN
    parts.PACKS_IN = list(parts.PACKS)
    try:
        module = load(script)
        mission = module.build()
        errors, spawned, units = check_any(module, mission)
        errors += CHECKS[script.parent.name](mission, spawned, units)
    finally:
        parts.PACKS_IN = now
    return [f"with all packs in: {error}" for error in errors if "run its build.py" not in error]


def main():
    failed = False
    for script in sorted(MISSIONS.glob("*/build.py")):
        module = load(script)
        mission = json.loads((module.OUT / f"{module.OUT.name}.json").read_text("utf-8"))
        errors, spawned, units = check_any(module, mission)
        errors += CHECKS[script.parent.name](mission, spawned, units)
        errors += check_pictures(module.OUT, mission)
        if script.parent.name not in ("test-range", "test-range-kaizen", *RTS):  # in the RTS mode, research decides what there is
            errors += check_limits(mission)
        if len(parts.PACKS_IN) < len(parts.PACKS):
            errors += check_with_packs(script)
        failed |= bool(errors)
        print(f"{module.OUT.name}: " + ("\n  ".join(["wrong", *errors]) if errors else
              f"fine, {len(units)} units, {len(mission['objectives'])} objectives"))
    return failed


if __name__ == "__main__":
    sys.exit(main())
