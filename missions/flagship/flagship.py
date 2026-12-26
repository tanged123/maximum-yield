"""What the flagship wars share: they take one of the game's own large missions and let it escalate in phases.

A phase begins once either side's score is high enough, or after a while without that, but never right after the phase
before it. The game's own objectives stay as they are, so a war is won the way its original is won.
"""
import json
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import parts
from parts import BOSCALI, LAND, PRIMEVA, SHIPS, override

# Holds stock/ with the game's own missions, and the finished wars. Both are the game's work, so git ignores the folder.
DATA = Path(os.environ.get("FLAGSHIP_DATA") or HERE / "data").resolve()

SIDES = (BOSCALI, PRIMEVA)
UNITS = ("aircraft", "vehicles", "ships", "buildings", "scenery", "containers")

# Heights of units that parts.py doesn't list. The Aerial Fleet flies, so its number is a real altitude.
HEIGHTS = LAND["vehicles"] | LAND["buildings"] | {
    "HLT-M": 0.9, "Truck2-M": 1.3, "HLT-MART": 0.9, "Truck2-MLRS": 1.3, "SPAAG2": 1.3, "6x6_1_AA": 1.4,
    "JP_STRATEGIC_LASER_300M": 0.0,  # its foundation reaches below the ground
    # The pad stands where the middle of the rocket goes. On a map without a launch complex the rocket stands on the
    # ground, and its foot is 61.6 m below its middle (measured on the game's own model).
    "SF_LaunchPad": 61.6,
}
FLYING_SHIPS = {"P1112_Aigaion": 4000.0, "P1113_Kottos": 4000.0, "P1114_Gyges": 4000.0}

# Where the units of a group stand around its middle, in metres. All of it is within 90 m.
FORMATION = [(0, 0), (45, 0), (-45, 0), (0, 45), (0, -45), (45, 45), (-45, 45), (45, -45), (-45, -45), (0, 85), (85, 0),
             (-85, 0)]


class War(parts.Story):
    """One of the game's own missions, and what is added to it."""

    def __init__(self, stock, loadouts, skill=None):
        super().__init__(loadouts, skill)
        self.mission = json.loads((DATA / "stock" / f"{stock}.json").read_text("utf-8"))
        self.added = {kind: [] for kind in UNITS}
        self.last = None  # the phase that has to begin before the next one can

    def unit(self, name):
        return next(unit for kind in UNITS for unit in self.mission[kind] if unit["UniqueName"] == name)

    # Changing what the original has

    def swap(self, name, key):
        """Gives one of the original's vehicles or ships another type. It keeps its name, place and orders."""
        unit = self.unit(name)
        old, unit["type"] = unit["type"], key
        if key in SHIPS:
            unit["globalPosition"]["y"] = SHIPS[key]
        else:
            unit["globalPosition"]["y"] += HEIGHTS[key] - HEIGHTS[old]

    def swap_group(self, spawn, changes):
        """Does that for everything one of the original's outcomes makes appear: old type -> new types, in turn."""
        turns = {old: iter(new) for old, new in changes.items()}
        for name in self.convoy(spawn):
            key = next(turns.get(self.unit(name)["type"], iter(())), None)
            if key:
                self.swap(name, key)

    def take_off(self, name, key, number):
        """Replaces an aircraft parked on a carrier with one in the air above it. The new carriers' decks are elsewhere."""
        old = self.unit(name)
        place = old["globalPosition"]
        new = parts.aircraft(key, old["faction"], name, (place["x"] + 400 * number, 1200 + 200 * number, place["z"]),
                             0, 200, self.loadouts[key])
        new["rotation"] = old["rotation"]
        self.mission["aircraft"][self.mission["aircraft"].index(old)] = new

    # Adding to it

    def group(self, side, name, middle, keys, degrees=0, kind="vehicles", make=parts.mobile):
        """Units standing together on level ground: middle is (x, height of the ground, z). Returns their names."""
        x, ground, z = middle
        names = []
        for number, (key, (east, north)) in enumerate(zip(keys, FORMATION, strict=False), 1):
            names.append(f"{name} {number}")
            self.added[kind].append(make(key, side, names[-1], (x + east, ground + HEIGHTS[key], z + north), degrees))
        if len(names) < len(keys):
            raise ValueError(f"{name}: a group has room for {len(FORMATION)} units")
        return names

    def building(self, side, name, key, x, ground, z, degrees=0):
        self.added["buildings"].append(parts.building(key, side, name, (x, ground + HEIGHTS[key], z), degrees))
        return name

    def fleet(self, side, ships, degrees):
        """Ships under way: (name, key, from (x, z), to (x, z)). Returns their names."""
        for name, key, (x, z), (to_x, to_z) in ships:
            height = FLYING_SHIPS.get(key) or SHIPS[key]
            ship = parts.driving(key, side, name, (x, height, z), degrees, to=(to_x, FLYING_SHIPS.get(key, 0), to_z))
            self.added["ships"].append(ship | {"holdPosition": True})  # as the original's own fleets do it
        return [ship[0] for ship in ships]

    def convoy(self, spawn):
        """The names of what one of the original's outcomes makes appear."""
        return next(item for item in self.mission["outcomes"] if item["UniqueName"] == spawn)["UnitsToSpawn"]

    def follow(self, convoy, name, changes):
        """A second convoy on the roads that these units of the original take, with other vehicles. Returns their names."""
        turns, names = {old: iter(new) for old, new in changes.items()}, []
        for unit in map(self.unit, convoy):
            key = next(turns.get(unit["type"], iter(())), None)
            if key is None:
                continue
            names.append(f"{name} {len(names) + 1}")
            place = unit["globalPosition"]
            height = place["y"] + HEIGHTS[key] - HEIGHTS[unit["type"]]
            self.added["vehicles"].append(unit | {"type": key, "UniqueName": names[-1],
                                                  "globalPosition": place | {"y": height}})
        return names

    # The phases

    def tell(self, name, text):
        """Returns an outcome that shows this message."""
        self.say(f"Say {name}", text)
        return f"Say {name}"

    def bring(self, name, units, seconds):
        """Returns an outcome that makes the units appear this many seconds later."""
        self.appear(f"Spawn {name}", units)
        return self.later(name, seconds, [f"Spawn {name}"])

    def retools(self, name, factories):
        """Changes what factories make: (factory, product, seconds for each). Returns the outcomes that do it."""
        for number, (factory, product, seconds) in enumerate(factories, 1):
            self.retool(f"{name} {number}", factory, product, seconds)
        return [f"{name} {number}" for number in range(1, len(factories) + 1)]

    def phase(self, name, score, earliest, latest, done):
        """Begins when a side has this score, but at least "earliest" and at most "latest" minutes after the last phase."""
        begin, watch = f"{name} begins", [f"{name} {side} score" for side in SIDES] + [f"{name} at the latest"]
        self.start(f"Begin {name}", begin)
        self.start(f"Watch for {name}", *watch)
        for side, objective in zip(SIDES, watch):
            self.objectives.append(parts.objective("FactionScore", objective, side=side, outcomes=[f"Begin {name}"],
                                                   score=float(score)))
        self.wait(watch[-1], 60 * (latest - earliest), [f"Begin {name}"])
        self.wait(f"{name} at the earliest", 60 * earliest, [f"Watch for {name}"])
        self.start(f"Prepare {name}", f"{name} at the earliest")
        if self.last:
            self.last["Outcomes"].append(f"Prepare {name}")
        else:
            start = next(item for item in self.mission["objectives"] if item["UniqueName"] == "Mission Start")
            start["Outcomes"].append(f"Prepare {name}")
        # It only ever starts once, whatever triggers it.
        self.wait(begin, 0, list(done))
        self.last = self.objectives[-1]

    def later(self, name, seconds, done):
        """Returns an outcome that brings these outcomes some seconds later, to spread out what appears."""
        self.wait(name, seconds, done)
        self.start(f"Start {name}", name)
        return f"Start {name}"

    def economy(self, name, aircraft, income, funds):
        """Both sides: aircraft of its own the game keeps in the air, income, and money for every pilot, in millions."""
        self.outcomes.append(parts.outcome("ModifyFaction", f"{name} forces", bothFactions=True,
                                           aiAircraftLimit=override(float(aircraft)), regularIncome=override(float(income))))
        self.pay(f"{name} funds", funds, both=True)
        return [f"{name} forces", f"{name} funds"]

    def pay(self, name, funds, both=False):
        """Money in millions for every pilot of the side whose objective brings it, or of both."""
        self.outcomes.append(parts.outcome("GiveScore", name, bothFactions=both, playerFundsType="Add",
                                           playerFunds=float(funds)))

    def weather(self, name, intensity, clouds, wind, seconds=180):
        self.outcomes.append(parts.outcome(
            "ModifyEnvironment", name, weather=override(float(intensity)), cloudAltitude=override(float(clouds)),
            windSpeed=override(float(wind)), changeDelay=override(float(seconds))))
        return name

    def bounty(self, side, title, targets, text, funds):
        """A goal on the side's HUD that pays when all targets are destroyed. Returns the outcome that sets it."""
        name = f"{side} {title}"
        self.say(f"Say {name}", text)
        self.pay(f"Pay {name}", funds)
        self.kill(name, title, targets, [f"Say {name}", f"Pay {name}"])
        self.objectives[-1]["Faction"] = side
        self.start(f"Set {name}", name)
        return f"Set {name}"

    def finished(self, description, settings, environment, banned):
        """The whole mission file."""
        mission = self.mission
        mission["missionSettings"] |= {"description": description.replace("\n", "\v")} | settings
        mission["environment"] |= environment
        for side in mission["factions"]:
            side["restrictions"] = {"aircraft": list(banned), "weapons": []}
        for kind in UNITS:
            mission[kind] += self.added[kind]
        mission["aircraft"] += self.aircraft
        mission["objectives"] += self.objectives
        mission["outcomes"] += self.outcomes
        return mission
