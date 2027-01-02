"""What the scenarios for the Theater Command mod share: its rules, the forces, planned attacks, clocks and the mission file.

Theater Command reads its rules from the mission's tags, and what belongs to the mission from the units' names:

- "Column ..." and "Site ...": left alone by the AI commanders. They drive or stay as the mission says.
- "Convoy ...": the same, and the player can't order them either. Needs Theater Command 0.36.11.
- "GC Gas Export Terminal ...": an income building.
- "GC Naval Dock ...": a naval dock.
"""
import parts
from parts import BOSCALI, LAND, NEUTRAL, PRIMEVA, SHIPS, Story, building, driving, mobile, vec

INCOME, INCOME_KEY = "GC Gas Export Terminal", "storageTank"
DEPOT = "VehicleDepot1"
DOCK = "GC Naval Dock"
BEATEN = 0.8  # the share of an attack that has to be lost before the radio calls it beaten
TAG = {"Color": {"r": 0.8, "g": 0.688, "b": 0.52, "a": 1.0}, "SortOrder": 9}


def rules(home, enemy_home, *more):
    """Whoever loses its home loses the war, unless "GC Objectives Win" is among the others."""
    return ["Theater Command", f"GC Home {home}", f"GC Home {enemy_home}",
            "GC AI Commanders 1",  # one for the enemy, none beside the player
            "GC Enemy Difficulty 0", "GC AI Head Start 100%", "GC Builders 2", *more]


class Scenario(Story):
    """A story with its forces. A place is ((x, height of the ground, z), heading)."""

    def __init__(self):
        super().__init__({})
        self.vehicles, self.buildings, self.ships = [], [], []

    # Forces

    def bases(self, table):
        """side -> [(key, (x, height of the building's origin, z), heading)]."""
        for side, entries in table.items():
            for number, (key, place, degrees) in enumerate(entries, 1):
                self.buildings.append(building(key, side, f"{side} {key} {number}", place, degrees))

    def terminals(self, table):
        """side -> [(x, height of the ground, z)]. Each terminal pays 25 million a minute."""
        places = [(side, place) for side, entries in table.items() for place in entries]
        for number, (side, (x, ground, z)) in enumerate(places, 1):
            self.buildings.append(building(INCOME_KEY, side, f"{INCOME} {number}", (x, ground + LAND["buildings"][INCOME_KEY], z), 0))

    def guards(self, name, side, keys, places):
        """Vehicles that stand still until somebody orders them. Returns their names."""
        return self._vehicles(name, keys, places, lambda key, *unit: mobile(key, side, *unit))

    def column(self, name, side, keys, places, goal):
        """Vehicles that set off for a place as soon as they appear, by road where there is one. Returns their names."""
        return self._vehicles(name, keys, places, lambda key, *unit: driving(key, side, *unit, to=goal))

    def _vehicles(self, name, keys, places, make):
        names = [f"{name} {number}" for number in range(1, len(keys) + 1)]
        for unit, key, ((x, ground, z), degrees) in zip(names, keys, places, strict=True):
            self.vehicles.append(make(key, unit, (x, ground + LAND["vehicles"][key], z), degrees))
        return names

    def fleet(self, name, side, entries, degrees, goal=None):
        """Ships: (key, x, z). With a goal they sail there, on a sea lane if that is nearer than the straight way."""
        names = [f"{name} {number}" for number in range(1, len(entries) + 1)]
        for unit, (key, x, z) in zip(names, entries):
            place = (key, side, unit, (x, SHIPS[key], z), degrees)
            self.ships.append(driving(*place, to=goal) if goal else mobile(*place))
        return names

    # What happens

    def attack(self, name, units, sets_off, call, text, beaten, also=()):
        """A planned attack: it appears after so many minutes, the radio warns of it at another, and says when it is beaten.
        also: more objectives that run from its start and end with it. Returns the objectives to start at the beginning."""
        self.wait(f"{name} sets off", 60 * sets_off, [f"Spawn {name}", f"Watch {name}"])
        self.appear(f"Spawn {name}", units)
        self.start(f"Watch {name}", f"{name} beaten", *also)
        self.wait(f"{name} call", 60 * call, [f"Say {name}"])
        self.say(f"Say {name}", text)
        self.kill(f"{name} beaten", "", units, [f"End {name}", f"Say {name} beaten"], share=BEATEN, hidden=True)
        self.stop(f"End {name}", f"{name} call", *also)
        self.say(f"Say {name} beaten", beaten)
        return [f"{name} sets off", f"{name} call"]

    def landing(self, name, craft, troops, sets_off, call, ashore, texts):
        """A planned attack by sea: landing craft that appear after so many minutes and sail at once, and the troops that go
        ashore so many minutes after that, unless enough of the craft have been sunk. The craft carry nothing themselves.
        texts: "call" warns of it, then "sunk", or "ashore" and in the end "beaten". Returns the objectives to start at the
        beginning."""
        self.wait(f"{name} sets off", 60 * sets_off, [f"Spawn {name}", f"Watch {name}"])
        self.appear(f"Spawn {name}", craft)
        self.start(f"Watch {name}", f"{name} sunk", f"{name} ashore")
        self.wait(f"{name} call", 60 * call, [f"Say {name}"])
        self.say(f"Say {name}", texts["call"])
        self.kill(f"{name} sunk", "", craft, [f"Drop {name}", f"Say {name} sunk"], share=BEATEN, hidden=True)
        self.stop(f"Drop {name}", f"{name} ashore", f"{name} call")
        self.say(f"Say {name} sunk", texts["sunk"])
        self.wait(f"{name} ashore", 60 * ashore, [f"Land {name}", f"Landed {name}", f"Say {name} ashore", f"Fight {name}"])
        self.appear(f"Land {name}", troops)
        self.stop(f"Landed {name}", f"{name} sunk")
        self.say(f"Say {name} ashore", texts["ashore"])
        self.start(f"Fight {name}", f"{name} beaten")
        self.kill(f"{name} beaten", "", troops, [f"Say {name} beaten"], share=BEATEN, hidden=True)
        self.say(f"Say {name} beaten", texts["beaten"])
        return [f"{name} sets off", f"{name} call"]

    def brief(self, *lines):
        """The first words: (seconds from the start, text). Returns the objectives to start at the beginning."""
        for number, (seconds, text) in enumerate(lines, 1):
            self.wait(f"Brief {number}", seconds, [f"Say brief {number}"])
            self.say(f"Say brief {number}", text)
        return [f"Brief {number}" for number in range(1, len(lines) + 1)]

    def clock(self, title, minutes, calls, text):
        """A clock that the player sees: one goal after the other, each with the minutes that are left. title and text have
        a {} for "20 minutes". Start the first one, "Within <minutes>". Returns all of them, to stop them with."""
        def left_over(left):
            return f"{left} minute{'s' * (left > 1)}"

        for now, left in zip([minutes, *calls], [*calls, None]):
            done = [f"Say {left}", f"Next {left}"] if left else []
            self.wait(f"Within {now}", 60 * (now - (left or 0)), done)
            self.objectives[-1] |= {"Hidden": False, "DisplayName": title.format(left_over(now)).upper()}
            if left:
                self.say(f"Say {left}", text.format(left_over(left)))
                self.start(f"Next {left}", f"Within {left}")
        return [f"Within {now}" for now in (minutes, *calls)]

    # The mission file

    def mission(self, terrain, table, tags, description, funds, held, views, environment, open_bases=None, capturable=None,
                enemy_joins=False, **changes):
        """table: the map's airbases. held: base -> side, for those that aren't neutral. views: the camera's start for each
        side, (x, height, z) and heading. open_bases and capturable: all bases of the table, unless given. enemy_joins: whether people can play Primeva. changes: to both sides'
        entries in the mission file."""
        view, enemy_view = ({"Position": vec(*place), "Rotation": parts.heading(degrees)} for place, degrees in views)
        # Money, wages and stock as on Theater Command's own maps. It opens the aircraft by research, so nothing is in stock.
        side = {"startingBalance": float(funds), "playerJoinAllowance": 20.0, "playerTaxRate": 0.2, "regularIncome": 3.0,
                "preventDonation": False, "ignoreCargoSupply": False, "reserveVehicles": 2,
                "restrictions": {"aircraft": ["UFO"], "weapons": ["AIR-2_Genie_single"]}} | changes
        sides = {name: (held.get(name, NEUTRAL), parts.BASE_NAMES.get(name, name)) for name in open_bases or table}
        return parts.mission(
            terrain, description, view,
            factions=[parts.faction(BOSCALI, view, **side), parts.faction(PRIMEVA, enemy_view, preventJoin=not enemy_joins, **side)],
            airbases=parts.airbases(table, sides, capturable=set(table) if capturable is None else set(capturable)),
            settings={"Tags": [{"Tag": rule} | TAG for rule in tags], "allowEventContent": False, "playerStartingRank": 0,
                      "nuclearEscalationThreshold": 500.0, "strategicEscalationThreshold": 1200.0},
            environment=environment, vehicles=self.vehicles, ships=self.ships, buildings=self.buildings,
            objectives=self.objectives, outcomes=self.outcomes)
