#!/usr/bin/env python3
"""Writes the "Modpack The Strait" mission, a scenario for the Theater Command mod.

Usage: python missions/the-strait/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, MARISOL, PRIMEVA
from rts import DEPOT

OUT = Path(__file__).parent / "Modpack The Strait"

HOME, ENEMY_HOME, PUNTA, CAYO = (f"Marisol Islands Strip {number}" for number in range(1, 5))

RULES = rts.rules(HOME, ENEMY_HOME)
# Millions for each side, beside two Gas Export Terminals that pay 25 a minute each. A research lab costs 600.
# A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

NORTH_SETS_OFF, NORTH_CALL, NORTH_ASHORE = 5, 6, 9  # 14.6 km to the coast east of Punta Ceniza
WEST_SETS_OFF, WEST_CALL, WEST_ASHORE = 20, 22, 14  # 24 km by the sea lane to the west coast of the main island
FLEET_SAILS = 45
FLEET_NEEDS = 30  # for 26 km, at the pace of its carrier
CALLS = [20, 10, 5, 1]  # minutes left when the radio says so

# ---------------------------------------------------------------- what stands there from the start

# Key, (x, height, z), heading. The airfield at Marisol Main brings its own depot, and Punta Ceniza its own guns.
BASES = {
    BOSCALI: [("Emplacement1_23mm", (37286, 15.9, -12632), 90), ("Emplacement1_MANPADS", (37158, 15.9, -12838), 200)],
    PRIMEVA: [(DEPOT, (-38207, 9.3, 11539), 90), ("Emplacement1_23mm", (-38186, 9.3, 11657), 90),
              ("Emplacement1_23mm", (-38238, 9.3, 11361), 120), ("Emplacement1_MANPADS", (-38408, 9.3, 11605), 270)],
}
# The income buildings. (x, height of the ground, z)
TERMINALS = {BOSCALI: [(37384, 15.9, -12558), (37291, 15.9, -12482)],
             PRIMEVA: [(-38387, 9.3, 11723), (-37975, 9.3, 11467)]}

# ---------------------------------------------------------------- the sea: key, x, z

TASK_FORCE = [("AssaultCarrier1", 41800, -22600), ("Frigate1", 42800, -21400), ("Corvette1", 43269, -22250)]
ENEMY_FORCE = [("Frigate1", -39400, 17200), ("Corvette1", -40300, 15900), ("Corvette1", -40847, 16791)]
# Theater Command leaves what is named "Column " to the mission. Players see these names.
NORTH_CRAFT, NORTH_BEACH = [("LandingCraft1", 45000, 22000), ("LandingCraft1", 45400, 22600), ("LandingCraft1", 44500, 22800),
                            ("PatrolBoat1", 46000, 23000)], (40950, 0, 7950)
WEST_CRAFT, WEST_BEACH = [("LandingCraft1", 8720, -11760), ("LandingCraft1", 8300, -11900), ("LandingCraft1", 8400, -12200),
                          ("LandingCraft1", 9000, -12100), ("Corvette1", 7900, -12300)], (29500, 0, -8000)
FLEET, FLEET_GOAL = [("AssaultCarrier1", -60000, 34500), ("Destroyer1", -61000, 35200), ("Corvette1", -59400, 35300),
                     ("Corvette1", -60800, 34000)], (-41000, 0, 16500)

# ---------------------------------------------------------------- the land

# Where the landed vehicles stand on the coast road, the first one first: (x, height of the road, z), heading.
NORTH_ROAD = [
    ((39249.4, 4.3, 6289.2), 225), ((39264.9, 4.3, 6304.8), 225), ((39280.2, 4.3, 6319.5), 262),
    ((39288.7, 4.3, 6299.2), 262), ((39308.1, 4.3, 6289.9), 309), ((39328.5, 4.3, 6281.7), 292),
    ((39349.0, 4.3, 6273.5), 292), ((39369.3, 4.3, 6265.3), 292)]
WEST_ROAD = [
    ((30476.9, 13.7, -8561.0), 80), ((30456.0, 13.8, -8568.0), 80), ((30435.1, 13.8, -8575.0), 80),
    ((30414.3, 13.9, -8581.9), 80), ((30393.4, 13.9, -8588.9), 80), ((30372.5, 13.9, -8595.9), 80),
    ((30351.7, 14.0, -8602.8), 80), ((30330.8, 14.0, -8609.8), 72), ((30309.9, 14.0, -8616.7), 72),
    ((30289.0, 14.0, -8623.7), 72), ((30268.1, 14.0, -8630.6), 72)]
NORTH_TROOPS = ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 3 + ["MBT1", "SPAAG1"]
WEST_TROOPS = ["MBT1"] * 4 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Linebreaker_SAM"]
# Yours, beside the runway of Marisol Main.
GUARD = ["MBT", "MBT", "AFV8_IFV", "AFV8_IFV", "AFV8_APC", "AFV8_SAM"]
GUARD_PLACES = [((x, 15.9, z), 0) for x, z in ((37198, -12407), (37210, -12395), (37222, -12383), (37301, -12375),
                                                (37313, -12363), (37325, -12351))]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

Two islands, and seventy-five kilometres of water between them. You hold Marisol Main in the east, Primeva holds Isla Brava \
in the west. Whoever rules the strait decides where the next landing goes.

They will not wait. Expect landing craft in the first quarter of an hour, and more of them later. What you sink never comes \
ashore.

Build ships and aircraft, take Cayo Largo as a stepping stone, and capture Isla Brava. After forty-five minutes a relief fleet \
sails for the island. When it arrives, thirty minutes later, the war is lost, unless you sink it on the way.

You also lose if Marisol Main falls. Your ground units can't drive to the other island: take them there by air.

One player or co-op. You can fly yourself whenever you like."""


def build():
    story = rts.Scenario()
    story.bases(BASES)
    story.terminals(TERMINALS)
    story.guards("Home guard", BOSCALI, GUARD, GUARD_PLACES)
    story.fleet("Task force", BOSCALI, TASK_FORCE, 0)
    story.fleet("Strait patrol", PRIMEVA, ENEMY_FORCE, 135)
    north = story.fleet("Column North craft", PRIMEVA, NORTH_CRAFT, 196, NORTH_BEACH)
    north_troops = story.column("Column North", PRIMEVA, NORTH_TROOPS, NORTH_ROAD, MARISOL[PUNTA][0])
    west = story.fleet("Column West craft", PRIMEVA, WEST_CRAFT, 90, WEST_BEACH)
    west_troops = story.column("Column West", PRIMEVA, WEST_TROOPS, WEST_ROAD, MARISOL[HOME][0])
    relief = story.fleet("Column Relief", PRIMEVA, FLEET, 133, FLEET_GOAL)

    story.begin(["Begin"])
    story.wait("Rain", 60 * 15, ["Rain comes"])
    story.weather("Rain comes", 6, weather=0.7)
    story.wait("Clear sky", 60 * 33, ["Clear sky comes"])
    story.weather("Clear sky comes", 8, weather=0.25)
    briefs = story.brief(
        (6, "Command: the enemy is on Isla Brava, across the strait. Get control of the water first."),
        (45, "Command: funds are short. Decide what you want first, ships and aircraft or a research lab."),
        (150, "Command: Cayo Largo, halfway to Isla Brava, is empty. Take it."))

    # Part 1: the two landings. In between, the enemy's own commander does what it likes.
    landings = story.landing("North", north, north_troops, NORTH_SETS_OFF, NORTH_CALL, NORTH_ASHORE, {
        "call": "Command: landing craft from the north, bound for the coast at Punta Ceniza. Sink them!",
        "sunk": "Command: the northern landing is sunk.",
        "ashore": "Command: enemy vehicles are ashore east of Punta Ceniza. They will go for the airstrip.",
        "beaten": "Command: the force at Punta Ceniza is finished."})
    landings += story.landing("West", west, west_troops, WEST_SETS_OFF, WEST_CALL, WEST_ASHORE, {
        "call": "Command: a bigger landing, coming in from the west. Twelve minutes to our own coast.",
        "sunk": "Command: the second landing is sunk. None of them made it ashore.",
        "ashore": "Command: tanks on our west coast. They are on the road to Marisol Main!",
        "beaten": "Command: the west coast is clear. That was most of their armour."})
    story.take("Punta", PUNTA, ["Say Punta"], title="TAKE PUNTA CENIZA")
    story.say("Say Punta", "Command: Punta Ceniza is ours. We hold the whole island.")
    story.take("Cayo", CAYO, ["Say Cayo"], title="TAKE CAYO LARGO")
    story.say("Say Cayo", "Command: we hold Cayo Largo. Isla Brava is eighteen kilometres away.")

    # Part 2: the relief fleet.
    story.wait("Fleet sails", 60 * FLEET_SAILS, ["Spawn fleet", "Say fleet", "Start fleet"])
    story.appear("Spawn fleet", relief)
    story.say("Say fleet", "Command: a relief fleet has sailed for Isla Brava. It will be there in thirty minutes.")
    story.start("Start fleet", "Fleet sunk", "Fleet arrives", f"Within {FLEET_NEEDS}")
    story.kill("Fleet sunk", "SINK THE RELIEF FLEET", relief, ["End clock", "Say fleet sunk"])
    story.say("Say fleet sunk", "Command: their fleet is sunk. Isla Brava is cut off.")
    story.wait("Fleet arrives", 60 * FLEET_NEEDS, ["End hunt", "Say arrives", "Primeva wins"], side=PRIMEVA)
    story.say("Say arrives", "Command: their fleet has reached Isla Brava. We can't take it now. Break off.")
    clocks = ["Fleet arrives", *story.clock("Relief fleet arrives within {}", FLEET_NEEDS, CALLS,
                                            "Command: {} until their fleet arrives.")]
    story.stop("End clock", *clocks)
    story.stop("End hunt", "Fleet sunk", "Brava")

    # The ends.
    story.take("Brava", ENEMY_HOME, ["End clock", "Say Brava", "Boscali wins"], title="TAKE ISLA BRAVA")
    story.say("Say Brava", "Command: Isla Brava is ours! Good work, everyone.")
    story.take("Main", HOME, ["End clock", "Say Main", "Primeva wins"], side=PRIMEVA)
    story.say("Say Main", "Command: Marisol Main has fallen. All ships, take our people off the beaches.")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)
    story.start("Begin", *briefs, "Rain", "Clear sky", *landings, "Punta", "Cayo", "Brava", "Main", "Fleet sails")

    (x, _, z), (enemy_x, _, enemy_z) = MARISOL[HOME][0], MARISOL[ENEMY_HOME][0]
    return story.mission(
        "bs.marisol", MARISOL, RULES, DESCRIPTION, FUNDS, held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA},
        views=[((x, 1000, z), 300), ((enemy_x, 1000, enemy_z), 120)],
        environment={"timeOfDay": 6.3, "timeFactor": 1.0, "weatherIntensity": 0.2, "cloudAltitude": 2200.0,
                     "windSpeed": 4.0, "windHeading": 270.0})


if __name__ == "__main__":
    parts.write(OUT, build())
