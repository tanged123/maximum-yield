#!/usr/bin/env python3
"""Writes the "Modpack Head Start 2 - Eight for Breakfast" mission.

Usage: python missions/head-start-2/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, PRIMEVA, SHIPS, Story, driving, vec

OUT = Path(__file__).parent / "Modpack Head Start 2 - Eight for Breakfast"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "Eroge_J36_Yulong": [None, None, None, None, "AShM1_single", "AShM1_single", "AAM2_single", "AAM2_single",
                         None, None, None, None],
}

# ---------------------------------------------------------------- the carrier group: name, key, (x, z), heading
# The places are ones the game's own Carrier Duel and Fleet Duel use, so the water is deep enough, also ahead of them.

CARRIER = "BDFS Resolute"
FLEET = [(CARRIER, "Aryx_Supercarrier1", (40942.6, -36095.0), 270),
         ("BDFS Ticonderoga", "Ticonderoga_CG", (41045.7, -38228.6), 271),
         ("BDFS Gravely", "Gravely_DD", (40913.6, -34949.9), 269),
         ("BDFS Takanami", "Takanami_DD", (42861.7, -37289.5), 271),
         ("BDFS Mogami", "Mogami_FFG", (30325.0, -26970.1), 270)]
SAILS = 15000  # metres to the west that every ship makes for

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

PATROL = (24000, 3500, -36500)  # getting near it brings your side, and starts the morning
WINGMEN = [("Saber 2", "RafaleM_AC8", (30000, 3700, -35500), 270, 230),
           ("Saber 3", "RafaleM_AC8", (30000, 3700, -37500), 270, 230)]
DAGGERS = [("Dagger 1", "RafaleM_AC8", (35000, 4500, -31000), 270, 230),
           ("Dagger 2", "RafaleM_AC8", (35500, 4500, -32500), 270, 230),
           ("Dagger 3", "RafaleM_AC8", (35500, 4500, -40500), 270, 230),
           ("Dagger 4", "RafaleM_AC8", (35000, 4500, -42000), 270, 230)]
# While everybody looks at the aces, others go for the carrier.
STRIKE_1 = [("Gull 1", "Eroge_J36_Yulong", (-30000, 6000, -30000), 95, 250),
            ("Gull 2", "Eroge_J36_Yulong", (-30500, 6200, -32000), 95, 250)]
STRIKE_2 = [("Gull 3", "Eroge_J36_Yulong", (12000, 1200, -88000), 30, 250),
            ("Gull 4", "Eroge_J36_Yulong", (10000, 1400, -89000), 30, 250)]

QUIET = 40  # seconds from the patrol point until Harbour Watch turns up
VOICE_DELAY = 100  # from then on, until somebody notices the voice
STRIKE_1_DELAY, STRIKE_2_DELAY, STRIKE_LIMIT = 150, 420, 900

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 1.5, 80  # money in millions, for weapons
# Free at the starting rank. The last line flies from Ashwood only.
FREE = """
SmallFighter1 RafaleM_AC8 Su33_FlankerD Multirole1 ASFX_ShindenII Aryx_F22E_StrikeRaptor Aryx_Interceptor1
F15EX_MTD Su35S Su57_Felon J20_NativeMinimum AC7_YF23_BlackWidowII
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """Head Start, part 2 of 4. Morning over the Ignus Archipelago. The supercarrier Resolute is sailing \
west, and somebody is singing on an open channel.

Fly from Resolute, or from Ashwood Air Base behind it. Land-based jets such as the YF-23 and the F-15EX are at Ashwood \
only. Two Rafales meet you at the patrol point, and four more cover the carrier.

Harbour Watch is eight aces from one ship: a CFA-44, three F-22E and four Su-33M. Beat them or drive them off, and \
stop the J-36s that use the noise to go for Resolute. If Resolute sinks, the mission is lost.

Eight are too many for one pilot. Fight near your own ships and let their missiles help. You can fly again after being \
shot down."""


def build():
    story = Story(LOADOUTS)
    ships = [driving(key, BOSCALI, name, (x, SHIPS[key], z), degrees, to=(x - SAILS, SHIPS[key], z))
             for name, key, (x, z), degrees in FLEET]

    # Start: the briefing. Nothing happens until you reach the patrol point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Patrol", "Patrol trigger", "Sink Resolute")
    story.lose("Sink Resolute", "Sink the carrier", [CARRIER], 1.0, ["Say lost", "Primeva wins"])
    story.say("Say lost", "Resolute is going down. All aircraft, divert to Ashwood.")
    story.end("Primeva wins", 14)
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Resolute: good morning. The Lamplighters went for you in the south, and we don't know why.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Resolute: fly west to the patrol point. Saber flight will meet you there.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Patrol", "PATROL POINT", PATROL, 1500, [])
    story.reach("Patrol trigger", "", PATROL, 7000,
                ["End patrol", "Spawn wingmen", "Say wingmen", "Start quiet"], hidden=True)
    story.stop("End patrol", "Patrol")
    story.fly("Spawn wingmen", BOSCALI, WINGMEN, DAGGERS)
    story.say("Say wingmen", "Saber 2: with you. Dagger flight is behind us, over the ship.")
    story.start("Start quiet", "Quiet")
    story.wait("Quiet", QUIET, ["Say aces", "Call aces"])

    # Harbour Watch.
    story.say("Say aces", "Resolute: eight contacts, line abreast. That is Harbour Watch, all of them. Protect the ship!")
    story.start("Call aces", "Ace down: Harbour 1", "Ace down: Harbour 3", "Ace down: Harbour 7", "Ace down: Harbour 8",
                "Aces left: Harbour Watch 4", "Aces: Harbour Watch", "Voice", "Strike 1 delay", "Strike 2 delay")
    for number in (1, 3, 7, 8):
        story.ace_down(f"Harbour {number}", [])  # for the radio only
    story.aces_left("Harbour Watch", 4, ["Say half"])
    story.say("Say half", "Resolute: that is half of them. Keep going.")
    story.aces("Harbour Watch", ["End aces", "Say aces gone", "Check end"])
    story.stop("End aces", "Voice")
    story.say("Say aces gone", "Resolute: Harbour Watch is off the scope.")
    story.wait("Voice", VOICE_DELAY, ["Say voice"])
    story.say("Say voice", "Saber 3: there is somebody else on their channel. She calls your turns before you make them.")

    # The strikes on the carrier.
    for number, delay, flights, message in (
            (1, STRIKE_1_DELAY, STRIKE_1, "Resolute: two J-36s from the west with anti-ship missiles! They are using the noise."),
            (2, STRIKE_2_DELAY, STRIKE_2, "Resolute: two more J-36s, low, from the south!")):
        strike = f"Strike {number}"
        story.wait(f"{strike} delay", delay, [f"Spawn {strike}", f"Say {strike}", f"Fight {strike}"])
        names = story.fly(f"Spawn {strike}", PRIMEVA, flights)
        story.say(f"Say {strike}", message)
        story.start(f"Fight {strike}", f"{strike} down", f"{strike} limit")
        story.kill(f"{strike} down", "J-36", names, [f"End {strike}", f"Say {strike} down", f"Count {strike}"])
        story.wait(f"{strike} limit", STRIKE_LIMIT, [f"End {strike}", f"Count {strike}"])
        story.stop(f"End {strike}", f"{strike} down", f"{strike} limit")
        story.start(f"Count {strike}", f"{strike} over", "Morning over")
        story.wait(f"{strike} over", 0, [])
    story.say("Say Strike 1 down", "Resolute: both J-36s are down. Thank you.")
    story.say("Say Strike 2 down", "Resolute: that was the second pair. The ship is safe.")

    # All must be done. This starts with the first and completes with the last.
    story.start("Check end", "Morning over")
    story.after("Morning over", ["Strike 1 over", "Strike 2 over", "Aces: Harbour Watch"], ["End battle", "Last words"])
    story.stop("End battle", "Sink Resolute")
    story.start("Last words", "Question")
    story.wait("Question", 12, ["Say won", "Boscali wins"])
    story.say("Say won", "Resolute: they came for you, not for my ship. Somebody wants to know how you fly. Come home.")
    story.end("Boscali wins", 28)

    view = {"Position": vec(41400, 120, -36500), "Rotation": parts.heading(300)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 7.3, "weatherIntensity": 0.2, "cloudAltitude": 3000.0, "windSpeed": 3.0,
                     "windHeading": 270.0},
        aircraft=story.aircraft, ships=ships, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
