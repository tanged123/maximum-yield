#!/usr/bin/env python3
"""Writes the "Modpack Counterweight" mission, a scenario for the Theater Command mod.

Usage: python missions/counterweight/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, KAIZEN, PRIMEVA

OUT = Path(__file__).parent / "Modpack Counterweight"

AIRPORT, HOME, ENEMY_HOME, TOWER = (f"Kaizen Strip {number}" for number in range(1, 5))

# The floats have no room for income buildings, so each side gets the income of two Gas Export Terminals from the start.
RULES = rts.rules(HOME, ENEMY_HOME, "GC Base Income 50")
# Millions for each side. A research lab costs 600. A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

HOLD = 30  # in total, not in one piece
CALLS = [20, 10, 5, 1]  # minutes left when the radio says so, for either side
FIRST_CALL, FIRST_ASHORE = 1, 8  # their first landing sails at once: 11.7 km by the sea lane
SECOND_SETS_OFF, SECOND_CALL, SECOND_ASHORE = 32, 33, 8
OWN_ASHORE = 6  # yours. Its craft start nearer.

# ---------------------------------------------------------------- the sea: key, x, z. The fleets are equal.

FLEET = [("FleetCarrier1", 19000, 3000), ("Destroyer1", 20400, 1600), ("Corvette1", 21500, 4200), ("Corvette1", 19000, 1000)]
# Theater Command leaves what is named "Column " to the mission. Players see these names.
CRAFT = [("LandingCraft1", 10333, 16537), ("LandingCraft1", 10700, 16900), ("LandingCraft1", 10900, 16300)]
MORE_CRAFT = [*CRAFT, ("LandingCraft1", 10100, 17200)]
OWN_CRAFT, OWN_BEACH = [("LandingCraft1", -8500, 13600), ("LandingCraft1", -8350, 13350)], (-2850, 0, 9100)
BEACH = (2850, 0, 9100)

# ---------------------------------------------------------------- the airport

# Where the landed vehicles stand: at both ends of the airport island, 9 m above the sea.
def quay(side, count):
    """side: -1 is the west end, 1 the east end."""
    return [((side * (1900 - 25 * (number // 4)), 9.0, 10250 + 25 * (number % 4)), 90 if side < 0 else 270) for number in range(count)]


OWN_TROOPS = ["AFV8_IFV"] * 3 + ["AFV8_APC"] * 3 + ["AFV8_SAM", "HLT-M"]
FIRST_TROOPS = ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 3 + ["SPAAG1", "Truck2-M"]
SECOND_TROOPS = ["MBT1"] * 5 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Linebreaker_SAM"]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

Kaizen, the floating city at the foot of the space elevator. Its airport is the only runway for a thousand kilometres, and \
both sides want it.

You sail from Republic Float in the west, Primeva from PALA Float in the east. The fleets are equal, and both have troops on \
the way to the airport.

Whoever holds the airport for thirty minutes wins. The minutes count in total: what you have, nobody takes away, and the same \
goes for them. The counter runs only while the airport is yours.

You also win by taking PALA Float, and you lose if Republic Float falls. There is hardly any room to build on the floats, so \
this is a war of ships, helicopters and jump jets, until you have the runway.

One player or co-op. You can fly yourself whenever you like."""


def west(entries):
    """The same places for the other side of the city."""
    return [(key, -x, z) for key, x, z in entries]


def build():
    story = rts.Scenario()
    story.fleet("Task force", BOSCALI, west(FLEET), 90)
    story.fleet("Eastern fleet", PRIMEVA, FLEET, 270)
    # The player can order these about, on the way too. Only the counting depends on them.
    own = story.fleet("Marine craft", BOSCALI, OWN_CRAFT, 130, OWN_BEACH)
    marines = story.guards("Marines", BOSCALI, OWN_TROOPS, quay(-1, len(OWN_TROOPS)))
    first = story.fleet("Column First craft", PRIMEVA, CRAFT, 220, BEACH)
    first_troops = story.column("Column First", PRIMEVA, FIRST_TROOPS, quay(1, len(FIRST_TROOPS)), KAIZEN[AIRPORT][0])
    second = story.fleet("Column Second craft", PRIMEVA, MORE_CRAFT, 220, BEACH)
    second_troops = story.column("Column Second", PRIMEVA, SECOND_TROOPS, quay(1, len(SECOND_TROOPS)), KAIZEN[AIRPORT][0])

    story.begin(["Begin"])
    briefs = story.brief(
        (6, "Command: the airport decides this war. Hold it for thirty minutes in all, and it's over."),
        (45, "Command: your marines will be on the quay in about five minutes. Cover them."),
        (180, "Command: a carrier can't take an airport. Build something that can stand on it."))

    # Part 1: the landings.
    story.wait("Marines ashore", 60 * OWN_ASHORE, ["Land marines", "Drop own craft", "Say marines"])
    story.appear("Land marines", marines)
    story.stop("Drop own craft", "Marines lost")
    story.say("Say marines", "Command: the marines are ashore at the west end. Send them to the terminal!")
    story.kill("Marines lost", "", own, ["Drop marines", "Say marines lost"], hidden=True)
    story.stop("Drop marines", "Marines ashore")
    story.say("Say marines lost", "Command: we've lost the landing craft, and the marines with them. We need another way in.")
    landings = story.landing("First", first, first_troops, 0, FIRST_CALL, FIRST_ASHORE, {
        "call": "Command: their landing craft are on the way too. If you can reach them, sink them.",
        "sunk": "Command: their landing craft are gone. The airport is ours to take.",
        "ashore": "Command: enemy troops are ashore at the east end of the airport.",
        "beaten": "Command: their first landing is beaten."})
    landings += story.landing("Second", second, second_troops, SECOND_SETS_OFF, SECOND_CALL, SECOND_ASHORE, {
        "call": "Command: four more landing craft from the east, and these carry tanks. Seven minutes.",
        "sunk": "Command: the tanks went down with their landing craft. Good work.",
        "ashore": "Command: tanks at the east end of the airport! Hold the terminal!",
        "beaten": "Command: their tanks are burning. They have nothing left to throw at the airport."})

    # Part 2: the counting. One step for each minute and side: it waits until the side holds the airport, then counts a minute.
    for side, name, title, text in (
            (BOSCALI, "Ours", "HOLD THE AIRPORT: {} TO GO", "Airport tower: Boscali needs {} more."),
            (PRIMEVA, "Theirs", "", "Airport tower: Primeva needs {} more.")):
        for left in range(HOLD, 0, -1):
            minutes = f"{left} minute{'s' * (left > 1)}"
            story.take(f"{name} {left}", AIRPORT, [f"Count {name} {left}"], side=side, title=title.format(minutes.upper()))
            story.start(f"Count {name} {left}", f"Minute {name} {left}")
            done = [f"Next {name} {left - 1}"]
            if left == HOLD:
                done.append(f"Say {name} first")
            if left - 1 in CALLS:
                done.append(f"Say {name} {left - 1}")
                story.say(done[-1], text.format(f"{left - 1} minute{'s' * (left > 2)}"))
            if left > 1:
                story.start(f"Next {name} {left - 1}", f"{name} {left - 1}")
            else:
                done = [f"End for {name}", f"Say {name} won", f"{side} wins"]
            story.wait(f"Minute {name} {left}", 60, done, side=side)
            if title:
                story.objectives[-1] |= {"Hidden": False, "DisplayName": title.format(minutes.upper())}
    story.say("Say Ours first", "Command: the airport is ours, and the minutes count. Don't let them back in.")
    story.say("Say Theirs first", "Command: they hold the airport, and the minutes count for them. Throw them out!")

    # The ends.
    every = {name: [f"{kind}{name} {left}" for left in range(HOLD, 0, -1) for kind in ("", "Minute ")] for name in ("Ours", "Theirs")}
    story.stop("End for Ours", *every["Theirs"], "Pala", "Republic")
    story.stop("End for Theirs", *every["Ours"], "Pala", "Republic")
    story.stop("End counting", *every["Ours"], *every["Theirs"])
    story.say("Say Ours won", "Command: thirty minutes! The city has recognised us, and their fleet is turning away. Well done.")
    story.say("Say Theirs won", "Command: that was their thirtieth minute. The city is theirs. All ships, turn west.")
    story.take("Pala", ENEMY_HOME, ["End counting", "Say Pala", "Boscali wins"], title="OR TAKE PALA FLOAT")
    story.say("Say Pala", "Command: PALA Float is ours! They have nowhere left to land.")
    story.take("Republic", HOME, ["End counting", "Say Republic", "Primeva wins"], side=PRIMEVA)
    story.say("Say Republic", "Command: Republic Float has fallen. All ships, turn west.")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)
    story.start("Begin", *briefs, "Marines ashore", "Marines lost", *landings, f"Ours {HOLD}", f"Theirs {HOLD}", "Pala", "Republic")

    (x, _, z), (enemy_x, _, enemy_z) = KAIZEN[HOME][0], KAIZEN[ENEMY_HOME][0]
    return story.mission(
        "bs.kaizen", KAIZEN, RULES, DESCRIPTION, FUNDS, held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA},
        views=[((x, 1000, z), 50), ((enemy_x, 1000, enemy_z), 310)],
        # The tower's top is for looking at: nobody can drive there.
        capturable=[AIRPORT, HOME, ENEMY_HOME],
        environment={"timeOfDay": 16.0, "timeFactor": 1.0, "weatherIntensity": 0.15, "cloudAltitude": 2400.0,
                     "windSpeed": 4.0, "windHeading": 270.0})


if __name__ == "__main__":
    parts.write(OUT, build())
