#!/usr/bin/env python3
"""Writes the "Modpack Airlift" mission.

Usage: python missions/airlift/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HEARTLAND, NEUTRAL, PRIMEVA, Story, building, driving, mobile, override, vec

OUT = Path(__file__).parent / "Modpack Airlift"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "F15EX_MTD": ["gun_20mm_internal_500", "AAM2_single", None, None, "F15EX_AAM1_single", None, "F15EX_AAM3_single",
                  None],
    "trainer": ["gunpod_25mm_trainer", "AAM1_single", None, None, None],
    "JF17_Thunder": ["jf17_23mm_autocannon", None, "AAM1_single", "AAM3_single", "AAM3_single"],
    "CAS1": ["gun_ammo_35mm_720", None, None, None, "AGM_heavyx2", "AGM1_triple", "AAM3_double", "AAM3_double"],
}

# ---------------------------------------------------------------- the airfields
# Cargo can only be loaded where a vehicle depot belongs to the airbase. All units stand where the game's own Escalation
# or Dustbowl has the same type, so the ground is level.

HOME, SOUTH, DUSTBOWL = "North Boscali Airbase", "South Boscali General Aviation", "Dustbowl Highway Strip"
DEPOTS = [((-17792.6, 141.9, 32318.1), 18.8), ((-17779.2, 141.8, 32472.9), 198.8)]  # at home
# Friendly vehicles that wait for help. They don't count for who holds the airfield, so only a delivery does.
WAITING = {SOUTH: [("LCV45", (-10455, 137.8, -6510), 123.7), ("HLT-M", (-10210, 137.2, -6519), 136.5)],
           DUSTBOWL: [("LCV45", (13375, 147.4, -7771), 67), ("HLT-FT", (13447, 146.2, -7954), 67)]}
# Divided by the strength of what you deliver, this gives the seconds until the field is yours. An APC counts 12, most
# other armour 2 to 9, trucks 2, trailers and containers nothing.
CAPTURE_DEFENSE = 150

# ---------------------------------------------------------------- the attack on Dustbowl
# Each vehicle counts 1, so the column takes the strip only when hardly anything of the delivery is left.

COLUMN = [("MBT1", (23971.4, 131.0, -7864.5), 29.4), ("MBT1", (23962.1, 131.1, -7880.9), 29.4),
          ("MBT1", (23953.1, 130.6, -7897.0), 29.4), ("Truck2-CRAM", (23993.7, 129.5, -7974.7), 26.7),
          ("Truck2-L", (24003.2, 129.5, -7979.4), 27.1)]
COLUMN_GOAL = (13430, 146.8, -7739)
COLUMN_SHARE = 0.8  # of the column that must go for the win
HOLD_LIMIT = 1200  # seconds after which the relief force arrives, also if the column never came through

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

DEPARTURE = (-16500, 1500, 20000)  # on the way south; coming near it brings the escort
ESCORT = [("Shield 1", "F15EX_MTD", (-20000, 3500, 24000), 165, 230),
          ("Shield 2", "F15EX_MTD", (-13500, 3500, 24000), 165, 230)]
HALFWAY = (-13500, 1500, 7000)  # brings the first fighters
PATROL = [("Compass 1", "trainer", (9000, 3000, -14000), 300, 220),
          ("Compass 2", "trainer", (9500, 3000, -15500), 300, 220)]
FIGHTERS = [("Thunder 1", "JF17_Thunder", (14000, 5000, -33000), 350, 240),
            ("Thunder 2", "JF17_Thunder", (16000, 5000, -33000), 350, 240)]
FIGHTERS_DELAY = 150  # seconds after South Boscali is supplied
RAID = [("Brawler 1", "CAS1", (33000, 1500, -30000), 320, 180), ("Brawler 2", "CAS1", (34500, 1500, -30500), 320, 180),
        ("Thunder 3", "JF17_Thunder", (32000, 5000, -33000), 320, 230),
        ("Thunder 4", "JF17_Thunder", (34000, 5000, -33000), 320, 230)]
RAID_DELAY = 300  # seconds after the column has set off

TIME_LIMIT, WARNING = 3000, 2400  # seconds for both deliveries

# ---------------------------------------------------------------- what you can fly

# Rank 6 makes the Courier free. The list is short, so nothing else comes with it.
START_RANK, RANK_SPEED, MONEY = 6, 1.0, 100  # money in millions, for cargo and weapons
FREE = """
jp_superheavy_ground_test CargoJet1 Aryx_CargoPlane1 QuadVTOL1 Behemoth_BigVepr A10E_Thunderbolt CAS1 Fighter1 F15EX_MTD
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """A wet morning over the Heartland. Primeva has cut the roads through the Heartland, and two of our airstrips are out of everything. \
Nothing gets there except by air.

Take a JFD-28 Courier, or another cargo plane, from North Boscali. Choose Custom Cargo in the hangar and load vehicles \
marked ^: only those have a parachute. An AFV6 APC secures a strip fast, the AFV6 AT and AA keep it. Drop them inside \
South Boscali first, then Dustbowl. Anything else, such as a tank, has to be landed: stop, be level and unload over \
the ramp.

One plane can carry both deliveries. Two F-15EX fly with you. Primeva sends light fighters first and better ones later.

Once Dustbowl is supplied, an armoured column comes for it. Hold the strip with what you brought, fly in more, or \
switch to an A-10E. You have fifty minutes for both deliveries, and you can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)
    vehicles = []
    buildings = [building("VehicleDepot1", BOSCALI, f"Cargo depot {number}", position, degrees) | {"Airbase": HOME}
                 for number, (position, degrees) in enumerate(DEPOTS, 1)]
    for field, units in WAITING.items():
        for number, (key, position, degrees) in enumerate(units, 1):
            vehicles.append(mobile(key, BOSCALI, f"{field.split()[0]} unit {number}", position, degrees)
                            | {"CaptureStrength": override(0.0)})
    column = [f"Column {number} {key}" for number, (key, *_) in enumerate(COLUMN, 1)]
    vehicles += [driving(key, PRIMEVA, name, position, degrees, to=COLUMN_GOAL) | {"CaptureStrength": override(1.0)}
                 for name, (key, position, degrees) in zip(column, COLUMN)]

    # Start: load up and go. The clock belongs to Primeva, so when it runs out, Primeva wins.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Brief 3", "Departure", "Halfway", "Supply South", "Hunt South",
                "Warning", "Too late")
    story.wait("Brief 1", 5, ["Say brief 1"])
    story.say("Say brief 1", "Load vehicles at North Boscali. The Courier takes two hundred tonnes.")
    story.wait("Brief 2", 17, ["Say brief 2"])
    story.say("Say brief 2", "Bring an AFV6 APC for each strip, and AFV6 AT and AA to hold them. They all have parachutes.")
    story.wait("Brief 3", 29, ["Say brief 3"])
    story.say("Say brief 3", "South Boscali first, forty kilometres south. Drop inside the airfield.")
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "Ten minutes left. The strips can't hold on much longer.")
    story.wait("Too late", TIME_LIMIT, ["Say too late", "Primeva wins"], side=PRIMEVA)
    story.say("Say too late", "The strips have surrendered. We were too slow.")
    story.end("Primeva wins", 9)

    story.reach("Departure", "", DEPARTURE, 9000, ["Spawn escort", "Say escort"], hidden=True)
    story.fly("Spawn escort", BOSCALI, ESCORT)
    story.say("Say escort", "Shield flight: two F-15EX with you. Keep going, we look after the rest.")
    story.reach("Halfway", "", HALFWAY, 9000, ["Spawn patrol", "Say patrol"], hidden=True)
    story.fly("Spawn patrol", PRIMEVA, PATROL)
    story.say("Say patrol", "Two light fighters from the south-east. Shield is on them.")

    # The deliveries. The fields belong to nobody until a delivered vehicle stands there. Without outcomes, the hidden
    # objectives of Primeva only show its pilots where to go.
    story.take("Supply South", SOUTH, ["End South", "Say South", "Open Dustbowl"], title="SOUTH BOSCALI")
    story.take("Hunt South", SOUTH, [], side=PRIMEVA)
    story.stop("End South", "Hunt South", "Departure", "Halfway")
    story.say("Say South", "South Boscali: we have it, thank you! Dustbowl is next, twenty-three kilometres east.")
    story.start("Open Dustbowl", "Supply Dustbowl", "Hunt Dustbowl", "Fighters delay")
    story.take("Hunt Dustbowl", DUSTBOWL, [], side=PRIMEVA)
    story.wait("Fighters delay", FIGHTERS_DELAY, ["Spawn fighters", "Say fighters"])
    story.fly("Spawn fighters", PRIMEVA, FIGHTERS)
    story.say("Say fighters", "Two JF-17s from the south. Stay low until Shield has them.")

    # The attack.
    story.take("Supply Dustbowl", DUSTBOWL, ["End deliveries", "Say Dustbowl", "Spawn column", "Defend Dustbowl"],
               title="DUSTBOWL")
    story.stop("End deliveries", "Warning", "Too late", "Hunt Dustbowl")
    story.say("Say Dustbowl", "Dustbowl is supplied! Tanks are coming up the road from the east. Hold the strip!")
    story.appear("Spawn column", column)
    story.start("Defend Dustbowl", "Column", "Hold", "Take Dustbowl", "Raid delay")
    story.wait("Raid delay", RAID_DELAY, ["Spawn raid", "Say raid"])
    story.fly("Spawn raid", PRIMEVA, RAID)
    story.say("Say raid", "Two A-19s and two JF-17s from the south-east, going for the strip.")
    story.take("Take Dustbowl", DUSTBOWL, ["Say lost", "Primeva wins"], side=PRIMEVA)
    story.say("Say lost", "Dustbowl has fallen.")
    after_attack = ["End attack", "Say won", "Boscali wins"]
    story.kill("Column", "COLUMN", column, after_attack, share=COLUMN_SHARE)
    story.wait("Hold", HOLD_LIMIT, after_attack)
    story.stop("End attack", "Column", "Hold", "Take Dustbowl", "Raid delay")
    story.say("Say won", "Dustbowl holds, and the relief force has the road. That was a fine piece of flying.")
    story.end("Boscali wins", 14)

    view = {"Position": vec(-18550, 170, 32192.7), "Rotation": parts.heading(160)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {HOME: (BOSCALI, None), "Maris Airport": (BOSCALI, None), SOUTH: (NEUTRAL, None),
             DUSTBOWL: (NEUTRAL, None), "Sandrift Airbase": (PRIMEVA, None), "Agrapol Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain1", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(HEARTLAND, bases, capturable={SOUTH, DUSTBOWL}, capture_defense=CAPTURE_DEFENSE),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 8.0, "weatherIntensity": 0.68, "cloudAltitude": 1700.0, "windSpeed": 5.0,
                     "windHeading": 200.0},
        aircraft=story.aircraft, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
