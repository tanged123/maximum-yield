#!/usr/bin/env python3
"""Writes the "Modpack Countdown" mission, a scenario for the Theater Command mod.

Usage: python missions/countdown/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HEARTLAND, LAND, NEUTRAL, PRIMEVA, SAM_PACK, Story, building, driving, mobile, pick, vec

OUT = Path(__file__).parent / "Modpack Countdown"

HOME, ENEMY_HOME, STRIP = "Agrapol Airbase", "Maris Airport", "K92 Highway Strip"
DUSTBOWL, SOUTH_BOSCALI = "Dustbowl Highway Strip", "South Boscali General Aviation"

# ---------------------------------------------------------------- the rules, as Theater Command reads them from tags

RULES = [
    "Theater Command",
    f"GC Home {HOME}", f"GC Home {ENEMY_HOME}",  # whoever loses this base loses the war
    "GC AI Commanders 1",  # one for the enemy, none beside the player
    "GC Enemy Difficulty 0", "GC AI Head Start 100%", "GC Builders 2",
]
# Millions for each side, beside two Gas Export Terminals that pay 25 a minute each. A research lab costs 600.
# A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

CENTRE_SETS_OFF, CENTRE_CALL = 2, 13  # it needs about 21 minutes to Dustbowl
WEST_SETS_OFF, WEST_CALL = 14, 25  # about 22 minutes to South Boscali
WEST_GOES_ON = 27  # minutes after it set off. Then its second half needs about 24 more to Agrapol
ROCKET_AT_THE_LATEST = 50
LAUNCH = 30  # after the rocket was found
CALLS = [20, 10, 5, 1]  # minutes left when the radio says so

# ---------------------------------------------------------------- what stands there from the start

# Key, (x, height, z), heading. These places are Theater Command's own for a match on this map, heights included.
BASES = {
    BOSCALI: [("VehicleDepot1", (-112.4, 129.7, -27646.2), 232), ("VehicleDepot1", (-2358.1, 131.6, -25587.4), 320),
              ("Emplacement1_23mm", (-523.0, 321.9, -24635.1), 19), ("Emplacement1_23mm", (-270.3, 170.0, -28523.2), 115),
              ("Emplacement1_MANPADS", (-1139.8, 169.5, -27969.1), 203)],
    PRIMEVA: [("VehicleDepot1", (12024.1, 135.9, 20154.6), 297), ("VehicleDepot1", (11853.9, 133.0, 18802.6), 208),
              ("Emplacement1_23mm", (13802.9, 140.9, 18527.5), 122), ("Emplacement1_23mm", (12189.1, 135.2, 18877.8), 241),
              ("Emplacement1_MANPADS", (12963.8, 137.9, 21144.3), 341),
              ("VehicleDepot1", (19153.1, 133.6, 12765.6), 121), ("Emplacement1_23mm", (18190.2, 133.5, 11996.0), 198),
              ("Emplacement1_MANPADS", (19117.7, 136.8, 11839.3), 188)],
}
# Theater Command knows an income building by its name. (x, height of the ground, z)
INCOME, INCOME_KEY = "GC Gas Export Terminal", "storageTank"
TERMINALS = {BOSCALI: [(-1166, 139.3, -27225), (-1166, 138.8, -27336)],
             PRIMEVA: [(13464, 140.4, 19159), (13774, 141.4, 19770)]}
# The enemy's commander may use these as it likes. (x, height of the ground, z)
GARRISON = [("SPAAG1", (18871, 132.1, 12510), 192), ("Linebreaker_SAM", (18568, 144.2, 12489), 155),
            ("Linebreaker_IFV", (18393, 133.3, 11807), 176), ("Linebreaker_IFV", (18150, 135.3, 12033), 170)]

# ---------------------------------------------------------------- columns

# Where each one stands on the road, the first vehicle first: (x, height of the road, z), heading. 22 m between them.
VANGUARD_ROAD = [
    ((10923.9, 130.1, -17704.4), 1), ((10923.7, 130.6, -17726.4), 0), ((10924.9, 131.0, -17748.3), 0),
    ((10928.7, 131.5, -17770.0), 352), ((10934.9, 132.0, -17790.9), 342), ((10943.8, 132.6, -17811.1), 342),
    ((10953.5, 133.2, -17830.8), 334), ((10963.8, 133.8, -17850.2), 334), ((10974.0, 134.5, -17869.7), 334),
    ((10984.1, 135.1, -17889.2), 332), ((10994.3, 135.7, -17908.7), 332)]
DUSTBOWL_ROAD = [
    ((17201.4, 97.3, 3778.9), 246), ((17221.1, 97.1, 3788.7), 243), ((17240.2, 96.9, 3799.6), 243),
    ((17259.2, 96.6, 3810.7), 236), ((17276.1, 96.4, 3824.8), 236), ((17291.7, 96.2, 3840.1), 225),
    ((17305.9, 96.0, 3856.9), 225), ((17319.3, 96.0, 3874.3), 218), ((17332.2, 96.1, 3892.2), 218)]
CENTRE_ROAD = [
    ((18602.2, 19.9, 9226.8), 216), ((18615.5, 20.0, 9244.3), 216), ((18628.5, 20.2, 9262.0), 216),
    ((18640.8, 20.7, 9280.3), 216), ((18652.6, 21.5, 9298.8), 212), ((18663.6, 22.6, 9317.8), 212),
    ((18672.9, 24.0, 9337.6), 206), ((18680.8, 25.8, 9358.1), 199), ((18687.0, 28.0, 9379.1), 199),
    ((18691.5, 30.4, 9400.4), 193), ((18695.0, 33.1, 9422.0), 193), ((18694.9, 36.0, 9443.8), 184),
    ((18693.2, 39.1, 9465.4), 175)]
WEST_ROAD = [
    ((-22667.4, 18.7, 6882.3), 170), ((-22671.3, 18.7, 6904.0), 170), ((-22675.0, 18.7, 6925.7), 170),
    ((-22678.8, 18.8, 6947.3), 170), ((-22682.5, 18.8, 6969.0), 170), ((-22686.3, 18.9, 6990.7), 171),
    ((-22689.7, 18.9, 7012.4), 171), ((-22693.1, 18.9, 7034.2), 171), ((-22695.2, 18.9, 7056.0), 175),
    ((-22695.4, 18.8, 7078.0), 175), ((-22695.2, 18.7, 7100.0), 183), ((-22692.1, 18.7, 7121.8), 183),
    ((-22688.8, 18.7, 7143.5), 191), ((-22683.1, 18.7, 7164.7), 191)]

VANGUARD = ["LCV45"] + ["MBT"] * 3 + ["AFV8_IFV"] * 3 + ["AFV8_APC"] * 2 + ["SPAAG1", "HLT-M"]
# Theater Command leaves vehicles named "Column " or "Site " to the mission. Players see these names.
COLUMNS = {
    "Column Dustbowl": (["MBT1"] * 2 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Truck2-M"],
                        DUSTBOWL_ROAD, DUSTBOWL),
    "Column Centre": (["MBT1"] * 5 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Linebreaker_SAM", "Truck2-M"],
                      CENTRE_ROAD, DUSTBOWL),
    "Column West": (["MBT1"] * 2 + ["Linebreaker_IFV"] * 2 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Linebreaker_SAM"]
                    + ["MBT1"] * 3 + ["Linebreaker_IFV", "Linebreaker_APC", "SPAAG1"], WEST_ROAD, SOUTH_BOSCALI),
}
BEATEN = 0.8  # the share of a column that has to be lost before the radio calls it beaten
WEST_STAYS = 8  # so many of the western column keep South Boscali, the rest go on

# ---------------------------------------------------------------- the rocket, in the far north-east

ROCKET, ROCKET_KEY = "Rocket", "SF_PadRocket"  # Star Front's rocket without its pad, which would start a satellite race
ROCKET_PLACE = (27965, 20, 37125)
ROCKET_HEIGHT = 61.6  # its middle above its foot
SITE_PLACE = (27185, 20, 36405)  # level ground for 300 m around
SITE = [(key, east, north) for key, (east, north) in zip(
    pick(SAM_PACK, ["cwsp_FlapLid", "cwsp_S300P", "cwsp_S300P", "cwsp_TinShield"],
         ["RadarSAM1", "RadarSAM1", "RadarSAM1", "Linebreaker_SAM"])
    + ["Truck2-M", "Linebreaker_SAM", "SPAAG2", "SPAAG2", "MBT1", "MBT1"],
    [(0, 0), (60, 0), (-60, 0), (0, 60), (0, -60), (600, 500), (680, 580), (900, 900), (120, -120), (-120, -120)])]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

Primeva is building something in the far north-east, and nobody has seen it yet. You hold Agrapol in the south. Your \
vanguard waits on the road to Dustbowl, and an enemy column is racing it there. You have the money for a research lab or \
for more tanks, not for both.

Take Dustbowl, hold what you have taken, and push north to K92. Once K92 falls, or after fifty minutes at the latest, we \
will know what they are building. Then you have thirty minutes to destroy it. That is hardly enough for tanks from K92, \
so have aircraft or missiles ready.

You also win by taking Maris Airport, their main base. You lose if Agrapol falls, or if the clock runs out.

One player or co-op. You can fly yourself whenever you like."""


def build():
    story = Story({})
    vehicles, buildings = [], []

    for side, entries in BASES.items():
        for number, (key, place, degrees) in enumerate(entries, 1):
            buildings.append(building(key, side, f"{side} {key} {number}", place, degrees))
    for number, (side, (x, ground, z)) in enumerate(((s, place) for s, places in TERMINALS.items() for place in places), 1):
        buildings.append(building(INCOME_KEY, side, f"{INCOME} {number}", (x, ground + LAND["buildings"][INCOME_KEY], z), 0))
    for number, (key, (x, ground, z), degrees) in enumerate(GARRISON, 1):
        vehicles.append(mobile(key, PRIMEVA, f"K92 garrison {number}", (x, ground + LAND["vehicles"][key], z), degrees))
    for number, (key, ((x, ground, z), degrees)) in enumerate(zip(VANGUARD, VANGUARD_ROAD, strict=True), 1):
        vehicles.append(mobile(key, BOSCALI, f"Vanguard {number}", (x, ground + LAND["vehicles"][key], z), degrees))

    names = {}
    for column, (keys, road, goal) in COLUMNS.items():
        names[column] = [f"{column} {number}" for number in range(1, len(keys) + 1)]
        for name, key, ((x, ground, z), degrees) in zip(names[column], keys, road, strict=True):
            vehicles.append(driving(key, PRIMEVA, name, (x, ground + LAND["vehicles"][key], z), degrees, to=HEARTLAND[goal][0]))
    # A vehicle sets off for its second goal when the objective named there starts.
    for item in vehicles:
        if item["UniqueName"] in names["Column West"][WEST_STAYS:]:
            item["waypoints"].append({"position": vec(*HEARTLAND[HOME][0]), "objective": "West at Agrapol"})

    x, ground, z = SITE_PLACE
    site = []
    for number, (key, east, north) in enumerate(SITE, 1):
        site.append(f"Site guard {number}")
        vehicles.append(mobile(key, PRIMEVA, site[-1], (x + east, ground + LAND["vehicles"][key], z + north), 216))
    x, ground, z = ROCKET_PLACE
    buildings.append(building(ROCKET_KEY, PRIMEVA, ROCKET, (x, ground + ROCKET_HEIGHT, z), 216))

    # Part 1: the race for Dustbowl.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Dustbowl", "Dustbowl lost", "K92", "Maris", "Agrapol", "Centre sets off", "Centre call",
                "West sets off", "West call", "At the latest")
    story.wait("Brief 1", 6, ["Say brief 1"])
    story.say("Say brief 1", "Command: your vanguard is on the road to Dustbowl. An enemy column is racing you there. Move!")
    story.wait("Brief 2", 45, ["Say brief 2"])
    story.say("Say brief 2", "Command: you can afford a research lab or more tanks, not both. Choose early.")
    story.take("Dustbowl", DUSTBOWL, ["Say Dustbowl"], title="TAKE DUSTBOWL")
    story.say("Say Dustbowl", "Command: Dustbowl is ours. Dig in there. They will want it back.")
    story.take("Dustbowl lost", DUSTBOWL, ["Say Dustbowl lost"], side=PRIMEVA)
    story.say("Say Dustbowl lost", "Command: Dustbowl is in enemy hands. We need that road. Take it back!")

    # Part 2: the two attacks. In between, the enemy's own commander does what it likes.
    story.wait("Centre sets off", 60 * CENTRE_SETS_OFF, ["Spawn centre", "Watch centre"])
    story.appear("Spawn centre", names["Column Centre"])
    story.start("Watch centre", "Centre beaten")
    story.wait("Centre call", 60 * CENTRE_CALL, ["Say centre"])
    story.say("Say centre", "Command: tanks on the road south of K92, about ten minutes from Dustbowl.")
    story.kill("Centre beaten", "", names["Column Centre"], ["End centre", "Say centre beaten"], share=BEATEN, hidden=True)
    story.stop("End centre", "Centre call")
    story.say("Say centre beaten", "Command: their attack down the centre is broken. K92 has fewer tanks now.")
    story.wait("West sets off", 60 * WEST_SETS_OFF, ["Spawn west", "Watch west"])
    story.appear("Spawn west", names["Column West"])
    story.start("Watch west", "West goes on", "West beaten")
    story.kill("West beaten", "", names["Column West"], ["End west", "Say west beaten"], share=BEATEN, hidden=True)
    story.stop("End west", "West call", "West goes on")
    story.say("Say west beaten", "Command: the western force is finished. That coast is quiet again.")
    story.wait("West call", 60 * WEST_CALL, ["Say west"])
    story.say("Say west", "Command: a second force is coming down the west coast, about ten minutes from South Boscali.")
    story.wait("West goes on", 60 * WEST_GOES_ON, ["Say west goes on", "Send west"])
    story.say("Say west goes on", "Command: what is left of their western force is turning towards Agrapol.")
    story.start("Send west", "West at Agrapol")
    # It is there for the vehicles only. Nobody plays on their side, so it never completes.
    story.reach("West at Agrapol", "", HEARTLAND[HOME][0], 1, [], hidden=True)
    story.objectives[-1]["Faction"] = PRIMEVA

    # Part 3: the rocket. It begins with K92 or with the clock, and only once.
    story.take("K92", STRIP, ["Say K92", "Find the rocket"], title="TAKE K92")
    story.say("Say K92", "Command: K92 is ours! The road to the north is open.")
    story.wait("At the latest", 60 * ROCKET_AT_THE_LATEST, ["Find the rocket"])
    story.start("Find the rocket", "Rocket found")
    story.wait("Rocket found", 8, ["Spawn site", "Say rocket", "Start countdown"])
    story.appear("Spawn site", [*site, ROCKET])
    story.say("Say rocket", "Command: a rocket is standing in the far north-east. It launches in thirty minutes. Destroy it!")
    story.start("Start countdown", "Rocket down", "Launch", f"Within {LAUNCH}")
    story.kill("Rocket down", "DESTROY THE ROCKET", [ROCKET], ["End countdown", "Say won", "Boscali wins"])
    story.wait("Launch", 60 * LAUNCH, ["End hunt", "Say launch", "Primeva wins"], side=PRIMEVA)
    # The clock that the player sees: one goal after the other, each with the minutes that are left.
    for minutes, left in zip([LAUNCH, *CALLS], [*CALLS, None]):
        done = [f"Say {left}", f"Next {left}"] if left else []
        story.wait(f"Within {minutes}", 60 * (minutes - (left or 0)), done)
        story.objectives[-1] |= {"Hidden": False, "DisplayName": f"LAUNCH WITHIN {minutes} MINUTE{'S' * (minutes > 1)}"}
        if left:
            story.say(f"Say {left}", f"Launch control: {left} minute{'s' * (left > 1)}.")
            story.start(f"Next {left}", f"Within {left}")

    # The ends.
    clocks = ["Launch", *(f"Within {minutes}" for minutes in (LAUNCH, *CALLS))]
    story.stop("End countdown", *clocks)
    story.stop("End hunt", "Rocket down")
    story.say("Say won", "Command: the rocket is burning! That was the last thing they had. Well done, all of you.")
    story.say("Say launch", "Launch control: ignition. It is out of your hands now.")
    story.take("Maris", ENEMY_HOME, ["End countdown", "Say Maris", "Boscali wins"], title="OR TAKE MARIS AIRPORT")
    story.say("Say Maris", "Command: Maris is ours! Their army is laying down its arms.")
    story.take("Agrapol", HOME, ["End countdown", "Say Agrapol", "Primeva wins"], side=PRIMEVA)
    story.say("Say Agrapol", "Command: Agrapol has fallen. All units, fall back to the coast.")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 10)

    x, _, z = HEARTLAND[HOME][0]
    view = {"Position": vec(x, 1137, z), "Rotation": parts.heading(25)}
    x, _, z = HEARTLAND[ENEMY_HOME][0]
    enemy_view = {"Position": vec(x, 1137, z), "Rotation": parts.heading(200)}
    # Money, wages and stock as on Theater Command's own maps. It opens the aircraft by research, so nothing is in stock.
    side = {"startingBalance": float(FUNDS), "playerJoinAllowance": 20.0, "playerTaxRate": 0.2, "regularIncome": 3.0,
            "preventDonation": False, "ignoreCargoSupply": False, "reserveVehicles": 2,
            "restrictions": {"aircraft": ["UFO"], "weapons": ["AIR-2_Genie_single"]}}
    bases = {name: (NEUTRAL, name) for name in HEARTLAND}
    bases |= {HOME: (BOSCALI, HOME), ENEMY_HOME: (PRIMEVA, ENEMY_HOME), STRIP: (PRIMEVA, STRIP)}
    tag = {"Color": {"r": 0.8, "g": 0.688, "b": 0.52, "a": 1.0}, "SortOrder": 9}
    return parts.mission(
        "Terrain1", DESCRIPTION, view,
        factions=[parts.faction(BOSCALI, view, **side), parts.faction(PRIMEVA, enemy_view, preventJoin=True, **side)],
        airbases=parts.airbases(HEARTLAND, bases, capturable=set(HEARTLAND)),
        settings={"Tags": [{"Tag": rule} | tag for rule in RULES], "allowEventContent": False, "playerStartingRank": 0,
                  "nuclearEscalationThreshold": 500.0, "strategicEscalationThreshold": 1200.0},
        # The clock runs ten times as fast: from dawn to dusk, so that the rocket stands in the evening light.
        environment={"timeOfDay": 5.5, "timeFactor": 1.0, "weatherIntensity": 0.15, "cloudAltitude": 2400.0,
                     "windSpeed": 3.0, "windHeading": 90.0},
        vehicles=vehicles, buildings=buildings, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
