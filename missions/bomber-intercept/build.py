#!/usr/bin/env python3
"""Writes the "Modpack Bomber Intercept" mission.

Usage: python missions/bomber-intercept/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, LAND, PRIMEVA, Story, building, mobile, vec

OUT = Path(__file__).parent / "Modpack Bomber Intercept"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "MiG31B": ["MiG31B_GSh623M_23mm", "MiG31B_Belly_AAM2_single", "MiG31B_Belly_AAM2_single", "MiG31B_S_AAM1_single",
               "MiG31B_APU60_IRM_x2", None],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    # Free-fall bombs, so that the bombers have to come all the way and can be caught.
    "B1B_Lancer": ["B1B_PAB250_Rotary10", "B1B_PAB250_Rotary10", None, "B1B_PAB250_Rotary10"],
    "CFA44_Nosferatu": ["CFA44_30MM_AUTOCANNON", "CFA44_ADMM_D", "CFA44_ADMM_D", None, "AAM2_single",
                        "AAM3_single_internal", None, None, None],
    "F15EX_MTD": ["gun_20mm_internal_500", "AAM2_single", None, None, "F15EX_AAM1_single", None, "F15EX_AAM3_single",
                  None],
}

# ---------------------------------------------------------------- the depot, on ground the test range uses as well

DEPOT = (54300, 9.8, -29300)
# key, east, north. The raid succeeds when LOST_AT of the first group is gone; the second only fills the place.
VITAL = [("factory_large", 0, 0), ("factory_large", 0, 150), ("factory_tall", 120, 0), ("ammoDump", -150, 0),
         ("storageTank", 120, 100), ("storageTank", 150, 100), ("storageTank", 120, 130), ("storageTank", 150, 130)]
OTHER = [("ammunitionBunker", -150, 120), ("shelter1", -150, -120), ("pillbox", 0, -150), ("gabionBunker1", 60, -150),
         ("radarStation1", 250, 0), ("guardTower1", 250, 120)]
GUNS = [("SPAAG2", -520, -660), ("SPAAG1", -600, -600)]
LOST_AT = 0.75

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

PATROL = (40000, 3000, -28000)  # where you meet your wingmen; getting near it starts the raid
WINGMEN = [("Lance 2", "F15EX_MTD", (46000, 3200, -27000), 270, 230),
           ("Lance 3", "F15EX_MTD", (46000, 3200, -29000), 270, 230)]
SWEEP = [("Foxhound 1", "MiG31B", (-6000, 7000, -26000), 90, 250),
         ("Foxhound 2", "MiG31B", (-6000, 7000, -30000), 90, 250)]
BOMBERS = [("Lancer 1", "B1B_Lancer", (-22000, 5000, -28000), 90, 220),
           ("Lancer 2", "B1B_Lancer", (-22800, 5200, -30000), 90, 220)]
ESCORT = [("Felon 1", "Su57_Felon", (-18000, 6000, -26500), 90, 240),
          ("Felon 2", "Su57_Felon", (-18000, 6000, -31500), 90, 240)]
LOW_BOMBERS = [("Lancer 3", "B1B_Lancer", (20000, 450, -70000), 40, 220),
               ("Lancer 4", "B1B_Lancer", (18500, 500, -69000), 40, 220)]
BOSS = [("Nosferatu", "CFA44_Nosferatu", (-12000, 7000, -26000), 90, 250),
        ("Felon 3", "Su57_Felon", (-12500, 6500, -24500), 90, 240),
        ("Felon 4", "Su57_Felon", (-12500, 6500, -27500), 90, 240)]
SKILL = {"Nosferatu": 1.5}

# Seconds after which the mission moves on, even if somebody ran for home instead of fighting to the end.
SWEEP_LIMIT, RAID_LIMIT, BOSS_LIMIT = 300, 600, 600
LOW_RAID_DELAY = 60

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 1.5, 40  # money in millions, for weapons
# Free at the starting rank
FREE = """
Fighter1 SmallFighter1 Aryx_F16M_KingViper F16XL RafaleM_AC8 F15EX_MTD Multirole1 ASFX_ShindenII
Mirage4000 JAS39E_Gripen
""".split()
LATER = "Aryx_F22E_StrikeRaptor Aryx_Interceptor1".split()  # free from rank 5
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

DESCRIPTION = """Sunset over the Ignus Archipelago. Primeva is sending its bombers to burn the fuel depot on Ashwood \
island, and you are the interceptor.

Take a fighter from Ashwood Air Base and fly west to the patrol point. Two F-15EX join you there, and the raid \
begins once you arrive.

Stop the B-1Bs before they reach the depot. If most of it burns, the mission is lost. Expect MiG-31s first, Su-57s \
with the bombers, and something worse at the end.

Bring long-range missiles. The F-22E and the FS-41 Eclipse are yours once you reach rank 5. You can fly again after \
being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    depot = {"vehicles": [], "buildings": []}
    vital = []
    for group, make, into in ((VITAL, building, "buildings"), (OTHER, building, "buildings"),
                              (GUNS, mobile, "vehicles")):
        for key, east, north in group:
            name = f"Depot {len(depot['buildings']) + len(depot['vehicles']) + 1} {key}"
            position = (DEPOT[0] + east, DEPOT[1] + LAND[into][key], DEPOT[2] + north)
            depot[into].append(make(key, BOSCALI, name, position, 90))
            if group is VITAL:
                vital.append(name)

    # Start: the briefing, and the enemy's own objective, which also shows its pilots where to go.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Patrol", "Patrol trigger", "Burn the depot")
    story.lose("Burn the depot", "Burn the depot", vital, LOST_AT, ["Say lost", "Raid wins"])
    story.say("Say lost", "The depot is gone. All aircraft, return to base.")
    story.end("Raid wins", 10)
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Primeva bombers are fuelling on the west coast. They want our depot on this island.")
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Take off and fly west to the patrol point. Lance flight will join you there.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Patrol", "PATROL POINT", PATROL, 1500, [])
    story.reach("Patrol trigger", "", PATROL, 7000,
                ["End patrol", "Spawn wingmen", "Spawn sweep", "Say sweep", "Fight sweep"], hidden=True)
    story.stop("End patrol", "Patrol")

    # First the fighters that clear the way.
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    sweep = story.fly("Spawn sweep", PRIMEVA, SWEEP)
    story.say("Say sweep", "Two fast contacts, high, from the west. MiG-31s, clearing the way for the bombers.")
    story.start("Fight sweep", "Sweep", "Sweep limit")
    after_sweep = ["End sweep", "Start pause 1"]
    story.kill("Sweep", "MIG-31", sweep, after_sweep)
    story.wait("Sweep limit", SWEEP_LIMIT, after_sweep)
    story.stop("End sweep", "Sweep", "Sweep limit")
    story.start("Start pause 1", "Pause 1")
    story.wait("Pause 1", 8, ["Spawn raid", "Say raid", "Fight raid"])

    # Then the raid: one pair high with an escort, one pair low from the south a minute later.
    story.fly("Spawn raid", PRIMEVA, BOMBERS, ESCORT)
    story.say("Say raid", "Here they come. Two B-1Bs from the west with Su-57s around them. Go for the bombers.")
    story.start("Fight raid", "High bombers", "Low raid delay", "Raid limit")
    story.kill("High bombers", "BOMBER", [entry[0] for entry in BOMBERS], ["Check raid"])
    story.wait("Low raid delay", LOW_RAID_DELAY, ["Spawn low raid", "Say low raid", "Fight low raid"])
    low = story.fly("Spawn low raid", PRIMEVA, LOW_BOMBERS)
    story.say("Say low raid", "Two more bombers, very low, from the south-west! They are going for the depot too.")
    story.start("Fight low raid", "Low bombers")
    story.kill("Low bombers", "LOW BOMBER", low, ["Check raid"])
    # Both pairs must be gone. This starts with the first pair and completes with the second.
    story.start("Check raid", "Raid broken")
    after_raid = ["End raid", "Say broken", "Start pause 2"]
    story.after("Raid broken", ["High bombers", "Low bombers"], after_raid)
    story.wait("Raid limit", RAID_LIMIT, after_raid)
    story.stop("End raid", "High bombers", "Low bombers", "Raid broken", "Raid limit")
    story.say("Say broken", "The raid is broken. Hold your position, radar has one more group.")
    story.start("Start pause 2", "Pause 2")
    story.wait("Pause 2", 15, ["Spawn boss", "Say boss", "Fight boss"])

    # Last, the superplane.
    story.fly("Spawn boss", PRIMEVA, BOSS)
    story.say("Say boss", "That's no bomber. CFA-44 Nosferatu, two Su-57s on its wing. Shoot it down.")
    story.start("Fight boss", "Boss", "Boss limit")
    after_boss = ["End boss", "Say won", "Depot holds"]
    story.kill("Boss", "NOSFERATU", [BOSS[0][0]], after_boss)
    story.wait("Boss limit", BOSS_LIMIT, after_boss)
    story.stop("End boss", "Boss", "Boss limit", "Burn the depot")
    story.say("Say won", "The sky is clear and the depot still stands. Outstanding work.")
    story.end("Depot holds", 18)

    view = {"Position": vec(76800, 420, -31800), "Rotation": parts.heading(-60)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "SW Airbase": (PRIMEVA, None), "NW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 17.6, "weatherIntensity": 0.35, "cloudAltitude": 3500.0, "windSpeed": 3.0,
                     "windHeading": 90.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes, **depot)


if __name__ == "__main__":
    parts.write(OUT, build())
