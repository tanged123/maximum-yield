#!/usr/bin/env python3
"""Writes the "Modpack Feldspar Holds" mission, a scenario for the Theater Command mod.

Usage: python missions/feldspar-holds/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, IGNUS, PRIMEVA
from rts import DEPOT

OUT = Path(__file__).parent / "Modpack Feldspar Holds"

HOME, ENEMY_HOME, BIFURCA, HARMONY = "City Airport", "SW Airbase", "Island7 Airstrip", "NW Airbase"

RULES = rts.rules(HOME, ENEMY_HOME)
# Millions for each side, beside two Gas Export Terminals that pay 25 a minute each. A research lab costs 600.
# A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

ASHORE = 9  # every landing needs so long, for about 16 km
WEST_SETS_OFF, NORTH_SETS_OFF, BOTH_SET_OFF = 0, 13, 29  # so they land at minute 9, 22 and 38
CALL = 1  # after they set off
RELIEF_IN_SIGHT = 50
HELP = 60
CALLS = [30, 15, 5, 1]  # minutes left when the radio says so

# ---------------------------------------------------------------- what stands there from the start

# Key, (x, height, z), heading. The guns and depots stand where the game's own missions have them.
BASES = {
    BOSCALI: [(DEPOT, (3453, 8.4, 4438.7), 60), (DEPOT, (2008.2, 8.4, 3664.4), 106),
              ("Emplacement1_23mm", (3614, 8.9, 3455.9), 152), ("Emplacement1_23mm", (818.4, 6.8, 4679.7), 291),
              ("Emplacement1_MANPADS", (873.4, 6.7, 4524.6), 287), ("Emplacement1_MANPADS", (3794.1, 7.6, 4903.8), 73)],
    PRIMEVA: [(DEPOT, (-74792.2, 10.1, -29796.6), 86), (DEPOT, (-75375.9, 10.0, -29113.3), 348)],
}
# The income buildings. (x, height of the ground, z)
TERMINALS = {BOSCALI: [(2616, 8.3, 4003), (2536, 8.3, 4083)],
             PRIMEVA: [(-75477, 10.0, -30040.1), (-75281.4, 10.0, -30044.4)]}
# Yours, in the middle of the city.
GUARD = ["MBT", "MBT", "AFV8_IFV", "AFV8_IFV", "AFV8_APC", "AFV8_SAM", "AFV8_SAM", "HLT-M"]
GUARD_PLACES = [((x, 8.3, z), 270) for x, z in ((2256, 3923), (2256, 3911), (2336, 3843), (2336, 3831),
                                               (2216, 3803), (2216, 3791), (2096, 3843), (2496, 3963))]

# ---------------------------------------------------------------- the landings. Craft: key, x, z

# Theater Command leaves what is named "Column " to the mission. Players see these names.
WEST_CRAFT, WEST_BEACH = [("LandingCraft1", -14000, 14000), ("LandingCraft1", -14600, 13500)], (-2076, 0, 3351)
NORTH_CRAFT, NORTH_BEACH = [("LandingCraft1", -6000, 22000), ("LandingCraft1", -6500, 22600),
                            ("LandingCraft1", -5300, 22500)], (-4897, 0, 6448)
LAST_WEST_CRAFT = [*WEST_CRAFT, ("LandingCraft1", -13500, 14700)]
EAST_CRAFT, EAST_BEACH = [("LandingCraft1", 16000, 14000), ("LandingCraft1", 16500, 14600)], (4439, 0, 3898)
# The ships that come to help: from the north-east, into the bay.
RELIEF, RELIEF_GOAL = [("Destroyer1", 24000, 18000), ("Frigate1", 24800, 18700), ("AssaultCarrier1", 25400, 19300)], (6000, 0, 5000)

# Where the landed vehicles stand on the road, the first one first: (x, height of the road, z), heading.
WEST_ROAD = [
    ((-3055.6, 6.6, 3364.8), 131), ((-3072.8, 6.8, 3378.5), 128), ((-3090.1, 7.0, 3392.1), 128),
    ((-3107.3, 7.1, 3405.8), 128), ((-3124.6, 7.2, 3419.4), 128), ((-3141.9, 7.6, 3433.1), 128)]
NORTH_ROAD = [
    ((-4774.9, 4.8, 4763.6), 107), ((-4796.0, 4.7, 4769.9), 107), ((-4817.0, 4.5, 4776.4), 107),
    ((-4838.1, 4.4, 4782.8), 107), ((-4859.1, 4.4, 4789.2), 107), ((-4880.2, 4.5, 4795.7), 107),
    ((-4901.2, 4.6, 4802.1), 107), ((-4922.3, 4.5, 4808.5), 107), ((-4943.3, 4.2, 4814.8), 107),
    ((-4964.4, 4.2, 4821.1), 107)]
SOUTH_WEST_ROAD = [
    ((-1774.0, 9.9, 2269.6), 65), ((-1793.2, 9.9, 2259.0), 63), ((-1813.6, 9.9, 2250.9), 63),
    ((-1834.1, 9.9, 2242.9), 63), ((-1855.8, 9.9, 2244.4), 79), ((-1876.6, 9.9, 2250.7), 107),
    ((-1896.6, 9.9, 2259.9), 107), ((-1913.9, 9.9, 2273.3), 124)]
EAST_ROAD = [
    ((3813.6, 8.6, 3473.3), 240), ((3832.6, 8.6, 3484.5), 240), ((3851.6, 8.6, 3495.6), 240),
    ((3870.6, 8.6, 3506.7), 240), ((3889.6, 8.6, 3517.8), 240), ((3908.6, 8.6, 3528.9), 240)]
WEST_TROOPS = ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["MBT1"]
NORTH_TROOPS = ["MBT1"] * 3 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Truck2-M"]
SOUTH_WEST_TROOPS = ["MBT1"] * 3 + ["Linebreaker_IFV"] * 2 + ["Linebreaker_APC"] * 2 + ["SPAAG1"]
EAST_TROOPS = ["MBT1"] * 3 + ["Linebreaker_IFV"] * 2 + ["Linebreaker_APC"]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

Feldspar City is cut off. Its airport is all you have, Primeva holds Broken Atoll far in the west, and help is an hour away.

They will land three times, each time on another shore and with more vehicles than before. The radio tells you when the \
landing craft are on their way. You have about eight minutes then: what you sink never comes ashore. In between, their \
commander does what it likes, mostly by air.

Hold the city for sixty minutes and you win. You lose if the airport falls. If you are strong enough to take Broken Atoll \
yourself, the war is over at once.

One player or co-op. You can fly yourself whenever you like."""


def build():
    story = rts.Scenario()
    story.bases(BASES)
    story.terminals(TERMINALS)
    story.guards("City guard", BOSCALI, GUARD, GUARD_PLACES)
    city = IGNUS[HOME][0]
    west = story.fleet("Column West craft", PRIMEVA, WEST_CRAFT, 132, WEST_BEACH)
    west_troops = story.column("Column West", PRIMEVA, WEST_TROOPS, WEST_ROAD, city)
    north = story.fleet("Column North craft", PRIMEVA, NORTH_CRAFT, 176, NORTH_BEACH)
    north_troops = story.column("Column North", PRIMEVA, NORTH_TROOPS, NORTH_ROAD, city)
    last = (story.fleet("Column Last craft west", PRIMEVA, LAST_WEST_CRAFT, 132, WEST_BEACH)
            + story.fleet("Column Last craft east", PRIMEVA, EAST_CRAFT, 229, EAST_BEACH))
    last_troops = (story.column("Column Last west", PRIMEVA, SOUTH_WEST_TROOPS, SOUTH_WEST_ROAD, city)
                   + story.column("Column Last east", PRIMEVA, EAST_TROOPS, EAST_ROAD, city))
    relief = story.fleet("Relief", BOSCALI, RELIEF, 234, RELIEF_GOAL)

    story.begin(["Begin"])
    story.wait("Clear sky", 60 * 35, ["Clear sky comes"])
    story.weather("Clear sky comes", 10, weather=0.25)
    briefs = story.brief(
        (6, "Command: relief is an hour out, Feldspar. Hold the city until then."),
        (30, "Command: depots and guns first. Research if you can spare the money."))

    # Part 1: the three landings. In between, the enemy's own commander does what it likes.
    landings = story.landing("West", west, west_troops, WEST_SETS_OFF, WEST_SETS_OFF + CALL, ASHORE, {
        "call": "Command: two landing craft from the north-west, eight minutes from the west shore.",
        "sunk": "Command: the first landing is sunk. They will come back with more.",
        "ashore": "Command: they are ashore in the west, six vehicles. Meet them outside the city!",
        "beaten": "Command: the first landing is beaten."})
    landings += story.landing("North", north, north_troops, NORTH_SETS_OFF, NORTH_SETS_OFF + CALL, ASHORE, {
        "call": "Command: three landing craft from the north. They are heading for the north-west shore.",
        "sunk": "Command: the second landing is sunk. Nobody got ashore.",
        "ashore": "Command: tanks on the north-west shore, ten vehicles. They have thirteen kilometres to go.",
        "beaten": "Command: the second landing is beaten. The road to the north-west is clear."})
    landings += story.landing("Last", last, last_troops, BOTH_SET_OFF, BOTH_SET_OFF + CALL, ASHORE, {
        "call": "Command: this is the big one. Landing craft from the west and from the east, at the same time.",
        "sunk": "Command: both groups are sunk! They have no landing craft left.",
        "ashore": "Command: they are ashore on both sides of the city. Don't let them meet!",
        "beaten": "Command: the last landing is broken. Hold your positions, relief is close."})

    # Part 2: help is on the way.
    story.wait("Relief in sight", 60 * RELIEF_IN_SIGHT, ["Spawn relief", "Say relief"])
    story.appear("Spawn relief", relief)
    story.say("Say relief", "Command: our ships are in sight in the north-east. Ten more minutes!")
    clocks = ["Help", *story.clock("Hold the city: help arrives within {}", HELP, CALLS, "Command: {} until help arrives.")]
    story.wait("Help", 60 * HELP, ["End siege", "Say help", "Boscali wins"])
    story.say("Say help", "Command: the marines are on the pier. Feldspar has held! Well done, every one of you.")

    # The other ends.
    story.stop("End siege", "Atoll", "City")
    story.stop("End clock", *clocks)
    story.take("Atoll", ENEMY_HOME, ["End clock", "Say Atoll", "Boscali wins"], title="OR TAKE BROKEN ATOLL")
    story.say("Say Atoll", "Command: Broken Atoll is ours. The siege is over. Good work!")
    story.take("City", HOME, ["End clock", "Say City", "Primeva wins"], side=PRIMEVA)
    story.say("Say City", "Command: the airport has fallen. Get the people out of the city, any way you can.")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)
    story.start("Begin", *briefs, "Clear sky", *landings, "Relief in sight", "Help", f"Within {HELP}", "Atoll", "City")

    (x, _, z), (enemy_x, _, enemy_z) = city, IGNUS[ENEMY_HOME][0]
    return story.mission(
        "Terrain_naval", IGNUS, RULES, DESCRIPTION, FUNDS,
        held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA, BIFURCA: PRIMEVA, HARMONY: PRIMEVA},
        views=[((x, 1000, z), 290), ((enemy_x, 1000, enemy_z), 70)],
        # An hour takes the clock from the first light to the afternoon.
        environment={"timeOfDay": 5.0, "timeFactor": 1.0, "weatherIntensity": 0.7, "cloudAltitude": 1700.0,
                     "windSpeed": 5.0, "windHeading": 60.0})


if __name__ == "__main__":
    parts.write(OUT, build())
