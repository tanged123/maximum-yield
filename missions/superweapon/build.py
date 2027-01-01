#!/usr/bin/env python3
"""Writes the "Modpack Superweapon" mission.

Usage: python missions/superweapon/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, GUNMAGEDDON, IGNUS, LAND, PRIMEVA, SHIPS, Story, building, mobile, pick, vec

OUT = Path(__file__).parent / "Modpack Superweapon"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM2_single", "RafaleM_S_AShM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", None],
    "ADF01_FALKEN": ["ADF01_Cannon_20mm", "ADF01_TLS", "AAM3_single_internal", "AAM2_single", "AAM2_single",
                     None, None, None, None],
    "XFA27_Scarface": ["gun_20mm_internal_500", "XFA27_MSTM_x2", "XFA27_MSTM_x2", "XFA27_Nac_AAM2_double", None],
}

# ---------------------------------------------------------------- Ashwood island, on ground the test range uses as well

GROUND = 9.8
# These must go. With Gunmageddon the gun is Stonehenge. Our plugin Stonehenge Duel (src/stonehenge-duel) sees the end of
# its name and makes it slow, announced and blind below 600 m. It has no ammunition until you reach the entry point.
STONEHENGE = "Stonehenge (duel)"
GUNS = pick(GUNMAGEDDON, [("Gunmaggedon_R230N_Stonehenge", 54720, -28150),
                          ("Gunmaggedon_Stonehenge_JammingFacility", 54420, -29300)],
            [("Dynamo_ashore", 54720, -28150)]) + [("1509_406buildingarty", 54480, -28150)]
GUN = pick(GUNMAGEDDON, "STONEHENGE", "RAILGUN")
DEFENCES = {
    "buildings": [("R6_launcher", 54600, -28150), ("radarStation1", 54550, -29300),
                  *pick(GUNMAGEDDON, [("Gunmaggedon_R110", 54600, -29050)], [("factory_tall", 54420, -29300)]),
                  ("ammunitionBunker", 54150, -29180), ("guardTower1", 54550, -29180)],
    "vehicles": [("RadarSAM1", 53700, -29900), ("Linebreaker_SAM", 53620, -29960), ("SPAAG2", 53780, -29960),
                 ("Aryx_ADLT_01", 54980, -29900), ("Linebreaker_SAM", 54900, -28600), ("SPAAG1", 54740, -28600)],
}
# The ships that hold the strait: name, key, (x, z). The test range has a fleet here, so the water is deep enough.
STRAIT = [("Cruiser", "P_Cruiser1", (58000, -8000)), ("Destroyer", "Project956E_DD", (58000, -7100)),
          ("Frigate", "AdmiralGorshkov_FFG", (58000, -8900))]

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

ENTRY = (64500, 2500, 13000)  # getting near it starts the clock
WINGMEN = [("Saber 2", "RafaleM_AC8", (69000, 2700, 15500), 215, 230),
           ("Saber 3", "RafaleM_AC8", (71000, 2700, 14500), 215, 230)]
ACES = [("Falken", "ADF01_FALKEN", (28000, 6000, -24000), 95, 260),
        ("Scarface 1", "XFA27_Scarface", (27000, 5600, -22500), 95, 250),
        ("Scarface 2", "XFA27_Scarface", (27000, 5600, -25500), 95, 250)]
SKILL = {"Falken": 1.5, "Scarface 1": 1.2, "Scarface 2": 1.2}

TIME_LIMIT, WARNING = 1800, 1200  # seconds from the entry point
ACES_LIMIT = 600  # seconds after which the mission is won, even if somebody ran for home

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 2.0, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
RafaleM_AC8 F15EX_MTD Multirole1 A55BEvictor_Local ASFX_ShindenII EA36_AC8 F35A_Vector2080
Aryx_F22E_StrikeRaptor
""".split()
SUPERPLANES = "X02S_StrikeWyvern ADFX02_Morgan".split()  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE, 4) | dict.fromkeys(SUPERPLANES, 1)  # how many of each, for everyone together

THREAT = pick(GUNMAGEDDON, """has brought the great gun Stonehenge back to life. In thirty minutes our landing \
fleet has to go through the strait, right under it.""", """put a railgun on its north coast. It closes the \
strait, and our landing fleet has to go through in thirty minutes.""")
GOAL = pick(GUNMAGEDDON, "Stonehenge, its fire-control bunker", "the railgun")
SURVIVE = pick(GUNMAGEDDON, """

Stonehenge fires nuclear airbursts at any pilot it can see. It is blind below 600 metres. Above that you get two radio \
warnings: ten seconds before the shot it starts to aim, so dive. Five seconds before the shot its aim is fixed, so turn \
hard and leave that spot. Without its fire-control bunker it shoots half as often.""", "")

DESCRIPTION = f"""A storm over the Ignus Archipelago, and the light is going. Primeva has taken Ashwood island and {THREAT}

Take a jet from the northern air base and fly to the entry point, where two Rafale Ms join you. Three warships \
hold the strait. You can fight them, or pass them low, under the cloud.{SURVIVE}

Destroy {GOAL} and the heavy battery next to it. Then stay alive: Primeva keeps its best pilots for whoever \
manages that.

Bring heavy or long-range weapons for the guns, and missiles for the pilots. At rank 7 there is an X-02S \
and an ADFX-02 to meet them with. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    units = {"vehicles": [], "buildings": [], "ships": []}

    def place(owner, into, entries):
        names = []
        for key, x, z in entries:
            names.append(STONEHENGE if key.endswith("_Stonehenge") else f"{owner} {len(units[into]) + 1} {key}")
            make = building if into == "buildings" else mobile
            units[into].append(make(key, PRIMEVA, names[-1], (x, GROUND + LAND[into][key], z), 0))
        return names

    guns = place("Battery", "buildings", GUNS)
    for into, entries in DEFENCES.items():
        place("Ashwood", into, entries)
    for name, key, (x, z) in STRAIT:
        units["ships"].append(mobile(key, PRIMEVA, name, (x, SHIPS[key], z), 0))

    if parts.has(GUNMAGEDDON):
        story.wait("Loading", 4, ["Disarm"])
        story.disarm("Disarm", guns[:1])
        story.wait("Awake", 8, ["Say awake"])
        story.say("Say awake", "Stonehenge is awake! Stay below 600 metres and it can't see you.")
        story.wait("Armed", 20, ["Arm"])
        story.arm("Arm", guns[:1])

    # Start: the briefing. Nothing is on a clock until you reach the entry point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Entry", "Entry trigger", *pick(GUNMAGEDDON, ["Loading"], []))
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", pick(
        GUNMAGEDDON, "They have Stonehenge working again. It can swat us out of the sky from seventy-five "
                     "kilometres away.",
        "The railgun on Ashwood sank two of our ships last night. It has to go."))
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Meet Saber flight at the entry point, then south through the strait.")
    story.reach("Entry", "ENTRY POINT", ENTRY, 1500, [])
    story.reach("Entry trigger", "", ENTRY, 6000,
                ["End entry", "Spawn wingmen", "Say go", "Open the hunt"], hidden=True)
    story.stop("End entry", "Entry")
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    story.say("Say go", "Saber 2: with you. We take the ships. You go for the gun. Stay low.")
    story.start("Open the hunt", "Battery", "Strait", "Warning", "Fleet arrives",
                *pick(GUNMAGEDDON, ["Awake", "Armed"], []))

    # The hunt. The clock belongs to Primeva, so when it runs out, Primeva wins.
    after_battery = ["End hunt", "Say battery", "Start pause"]
    story.kill("Battery", GUN, guns, after_battery)
    story.kill("Strait", "WARSHIP", [ship[0] for ship in STRAIT], ["Say strait"])
    story.say("Say strait", "All three warships are gone. The strait itself is clear.")
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "The fleet is ten minutes out, and that gun is still standing.")
    story.wait("Fleet arrives", TIME_LIMIT, ["Say late", "Primeva wins"], side=PRIMEVA)
    story.say("Say late", "The fleet is turning back under fire. We were too slow.")
    story.end("Primeva wins", 10)
    story.stop("End hunt", "Strait", "Warning", "Fleet arrives")
    story.say("Say battery", pick(GUNMAGEDDON, "Stonehenge", "The railgun")
              + " is burning! Signal the fleet: the strait is open.")

    # The aces.
    story.start("Start pause", "Pause")
    story.wait("Pause", 22, ["Spawn aces", "Say aces", "Fight aces"])
    story.fly("Spawn aces", PRIMEVA, ACES)
    story.say("Say aces", "Three contacts from the west, very fast. An ADF-01 and two XFA-27s. They are here for you.")
    story.start("Fight aces", "Aces", "Aces limit")
    after_aces = ["End aces", "Say won", "Boscali wins"]
    story.kill("Aces", "ACE", [entry[0] for entry in ACES], after_aces)
    story.wait("Aces limit", ACES_LIMIT, after_aces)
    story.stop("End aces", "Aces", "Aces limit")
    story.say("Say won", "The sky is ours and the fleet is through. They will tell stories about this one.")
    story.end("Boscali wins", 16)

    view = {"Position": vec(70800, 300, 27200), "Rotation": parts.heading(200)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"NE Airbase": (BOSCALI, None), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 17.4, "weatherIntensity": 0.8, "cloudAltitude": 1300.0, "windSpeed": 9.0,
                     "windTurbulence": 0.3, "windHeading": 240.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes, **units)


if __name__ == "__main__":
    parts.write(OUT, build())
