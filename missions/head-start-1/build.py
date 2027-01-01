#!/usr/bin/env python3
"""Writes the "Modpack Head Start 1 - Ferry Escort" mission.

Usage: python missions/head-start-1/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HEARTLAND, PRIMEVA, Story, mobile, vec

OUT = Path(__file__).parent / "Modpack Head Start 1 - Ferry Escort"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "mig29_Fulcrum": ["mig29_gsh301_internal", None, "mig29_R27R_single", None, "mig29_R73_outer", "mig29_cmpod_flares",
                      "TailHook_Multirole1"],
    # Empty, because these carry people. A pilot of the game's without weapons or cargo flies to the nearest airbase of
    # its side that is long enough, and lands.
    "CargoJet1": [None] * 7,
}

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

MEETING = (-15000, 3000, 8000)  # getting near it brings the wingmen, and the transports far in the south
WINGMEN = [("Saber 2", "RafaleM_AC8", (-19000, 3200, 11000), 175, 230),
           ("Saber 3", "RafaleM_AC8", (-11000, 3200, 11000), 175, 230)]
FERRIES = [("Ferry 1", "CargoJet1", (-14000, 1600, -46000), 356, 200),
           ("Ferry 2", "CargoJet1", (-15500, 1900, -47500), 356, 200),
           ("Ferry 3", "CargoJet1", (-12500, 2200, -47500), 356, 200)]
PATROL = [("Fulcrum 1", "mig29_Fulcrum", (25000, 4500, -16000), 280, 240),
          ("Fulcrum 2", "mig29_Fulcrum", (26000, 4500, -18000), 280, 240)]
SKILL = {"Fulcrum 1": 0.7, "Fulcrum 2": 0.7}
# Around home, on ground where the game's own Escalation has the same type
HOME_GUARD = [("RadarSAM1", (-18428.7, 139.4, 31731.3), 180), ("SPAAG2", (-18988.7, 139.0, 31877.9), 206)]

PATROL_DELAY, PATROL_LIMIT = 40, 110  # seconds
# Then the transports are close to home and nobody can take the win away any more. It must pass before the first of them
# lands: 78 km at the C-75's full 264 m/s take 296 s, and the game counts a plane that has landed as gone.
HOME_FREE = 280
ACES_PAUSE = 60  # seconds between the patrol and the aces, to regroup

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 1.5, 60  # money in millions, for weapons
# Free at the starting rank
FREE = """
Fighter1 SmallFighter1 Aryx_F16M_KingViper F16XL RafaleM_AC8 F15EX_MTD Multirole1 Su35S J20_NativeMinimum ASFX_ShindenII
JAS39E_Gripen
""".split()
LATER = "Aryx_F22E_StrikeRaptor AC7_YF23_BlackWidowII Aryx_Interceptor1".split()  # free from rank 5
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

DESCRIPTION = """Head Start, part 1 of 4. Sunset over the Heartland. The south is lost, and the last three C-75s are \
bringing people out.

Take a fighter from North Boscali and fly south to the meeting point. Two Rafales join you there, and the transports \
are on their way. Cover them until they are under our own missiles. If all three are shot down, the mission is lost.

An ordinary patrol comes first. The Lamplighters may be in the area too: four veterans, all past sixty, in very \
new jets.

Bring missiles for long and short range. The F-22E, the YF-23 and the FS-41 are yours once you reach rank 5. You can \
fly again after being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    guard = [mobile(key, BOSCALI, f"Home guard {number} {key}", position, degrees)
             for number, (key, position, degrees) in enumerate(HOME_GUARD, 1)]

    # Start: the briefing. Nothing happens until you reach the meeting point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Meeting", "Meeting trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Three transports are coming from the south with four hundred people. They are the last.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Take off and fly south to the meeting point. Saber flight will join you there.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Meeting", "MEETING POINT", MEETING, 1500, [])
    story.reach("Meeting trigger", "", MEETING, 7000,
                ["End meeting", "Spawn wingmen", "Spawn ferries", "Say ferries", "Cover the ferries"], hidden=True)
    story.stop("End meeting", "Meeting")

    # The transports. Primeva's goal also shows its pilots where to go.
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    ferries = story.fly("Spawn ferries", BOSCALI, FERRIES)
    story.say("Say ferries", "Ferry One, Two and Three are over the coast, heading north. Go and meet them.")
    story.start("Cover the ferries", "Join", "Shoot the ferries", "Patrol delay", "Home free")
    story.join("Join", "TRANSPORT", ferries, [])
    story.lose("Shoot the ferries", "Shoot down the transports", ferries, 1.0, ["Say lost", "Primeva wins"])
    story.say("Say lost", "All three transports are gone. Come home, everyone.")
    story.end("Primeva wins", 15)
    story.wait("Home free", HOME_FREE, ["End escort", "Say home free", "Check end"])
    story.stop("End escort", "Join", "Shoot the ferries")
    story.say("Say home free", "The transports are under our own missiles now. They're safe.")

    # The ordinary patrol.
    story.wait("Patrol delay", PATROL_DELAY, ["Spawn patrol", "Say patrol", "Fight patrol"])
    patrol = story.fly("Spawn patrol", PRIMEVA, PATROL)
    story.say("Say patrol", "Two MiG-29s from the east, going for the transports. Get between them.")
    story.start("Fight patrol", "Patrol", "Patrol limit")
    after_patrol = ["End patrol", "Start pause"]
    story.kill("Patrol", "MIG-29", patrol, after_patrol)
    story.wait("Patrol limit", PATROL_LIMIT, after_patrol)
    story.stop("End patrol", "Patrol", "Patrol limit")
    story.start("Start pause", "Pause")
    story.wait("Pause", ACES_PAUSE, ["Say aces", "Call aces"])

    # The Lamplighters.
    story.say("Say aces", "Four aircraft, low. That's the Lamplighters, and they're coming for you.")
    # Pryce comes first in the list, so that his line is spoken before the end of the fight.
    story.start("Call aces", "Ace down: Lamp 1", "Ace down: Lamp 2", "Ace down: Lamp 3", "Ace down: Lamp 4",
                "Aces: Lamplighters")
    for number in range(1, 5):
        story.ace_down(f"Lamp {number}", [])  # for the radio only
    story.aces("Lamplighters", ["Say aces gone", "Check end"])
    story.say("Say aces gone", "The Lamplighters are gone.")

    # Both must be done. This starts with the first and completes with the second.
    story.start("Check end", "All home")
    story.after("All home", ["Home free", "Aces: Lamplighters"], ["Last words"])
    story.start("Last words", "Question")
    story.wait("Question", 15, ["Say won", "Boscali wins"])
    story.say("Say won", "The Lamplighters were only after you, and somebody recorded the fight. Come home.")
    story.end("Boscali wins", 29)

    view = {"Position": vec(-18550, 170, 32192.7), "Rotation": parts.heading(170)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at. Home is
    # Boscali's only one, so that is where the transports land.
    bases = {"North Boscali Airbase": (BOSCALI, None), "Sandrift Airbase": (PRIMEVA, None),
             "Agrapol Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain1", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(HEARTLAND, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 17.6, "weatherIntensity": 0.3, "cloudAltitude": 3200.0, "windSpeed": 3.0,
                     "windHeading": 200.0},
        aircraft=story.aircraft, vehicles=guard, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
