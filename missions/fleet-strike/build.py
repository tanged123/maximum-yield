#!/usr/bin/env python3
"""Writes the "Modpack Fleet Strike" mission.

Usage: python missions/fleet-strike/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, NAVAL_PACK, PRIMEVA, SHIPS, Story, mobile, pick, vec

OUT = Path(__file__).parent / "Modpack Fleet Strike"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM2_single", "RafaleM_S_AShM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", None],
    # Four missiles each: enough to hurt the battleship, not enough to sink it without you.
    "B1B_Lancer": ["B1B_AShM300_x4", None, None, None],
    "Su33_FlankerD": ["Su33_30MM_AUTOCANNON", None, "Su33_AAM2_single", None, "Su33_AAM2_single", "Su33_AAM1_single",
                      "Su33_AAM1_single", "Su33_AAM3_single", None],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
}

# ---------------------------------------------------------------- the anchorages: centre (x, z), then name, key, offset
# The test range has fleets at these places, so the water is deep enough. Each group appears when its turn comes.

SCREEN = (36000, -45000), [
    ("Liren", "Liren_CG", (0, 0)), ("Frigate 1", "Type053H_FFG", (0, 800)),
    ("Corvette 1", "Type056A_Corvette", (0, -800)),
    ("Missile boat 1", "Type022E_PB", (800, 400)), ("Missile boat 2", "Type022E_PB", (800, -400))]
CONVOY = (30000, -18000), [
    ("Supply ship 1", "Aryx_SupplyShip1", (1000, 450)), ("Supply ship 2", "Aryx_SupplyShip1", (1000, -450)),
    ("Destroyer 1", "Type052D_DD", (0, 0)),
    ("Destroyer 2", pick(NAVAL_PACK, "cwnp_Sarych956", "Project956E_DD"), (0, 900)),
    ("Frigate 2", "Type054A_FFG", (0, -900))]
FLAGSHIP = "Super Alsace"
HEART = (5000, -28000), [
    (FLAGSHIP, "SuperAlsace_BB", (0, 0)), ("Battlecruiser", "Battlecruiser2000_CG", (0, 900)),
    ("Destroyer 3", "Type052C_DD", (0, -900)), *pick(NAVAL_PACK,
          [("Cruiser", "cwnp_Atlant1164", (1000, 450))], [("Frigate 3", "AdmiralGorshkov_FFG", (1000, 450))])]
MOST = 0.8  # of the first two groups that must go down before the next one

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

ENTRY = (62000, 3000, -39000)  # getting near it starts the clock
WINGMEN = [("Saber 2", "RafaleM_AC8", (67000, 3200, -37000), 255, 230),
           ("Saber 3", "RafaleM_AC8", (67000, 3200, -39000), 255, 230)]
FLANKERS = [("Flanker 1", "Su33_FlankerD", (6000, 5000, -15000), 95, 240),
            ("Flanker 2", "Su33_FlankerD", (6000, 5000, -18000), 95, 240)]
BOMBERS = [("Lancer 1", "B1B_Lancer", (60000, 4000, -27000), 268, 230),
           ("Lancer 2", "B1B_Lancer", (61000, 4200, -29000), 268, 230)]
FELONS = [("Felon 1", "Su57_Felon", (-22000, 6000, -27000), 90, 250),
          ("Felon 2", "Su57_Felon", (-22000, 6000, -30000), 90, 250)]

TIME_LIMIT, WARNING = 2700, 2100  # seconds from the entry point

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 1.5, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
SuperBuccaneerS1A_Local RafaleM_AC8 F15EX_MTD Multirole1 P5_Mako A55BEvictor_Local PB22Trident EW1
F35A_Vector2080 B1B_Lancer JAS39E_Gripen
""".split()
LATER = "FastBomber1 JP_B75".split()  # free from rank 5, the B-75 from rank 6
SUPERPLANES = "ADFX02_Morgan".split()  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE + LATER, 4) | dict.fromkeys(SUPERPLANES, 1)  # how many of each, for everyone together

DESCRIPTION = """Just before sunrise. Primeva's invasion fleet lies at three anchorages west of Ashwood, waiting for the tide. In \
forty-five minutes it sails, and nothing on the island can stop it then.

So sink it now. Take a strike jet from Ashwood Air Base and meet two Rafale Ms at the entry point.

First the screen in the south: a cruiser and its small ships. Then the convoy in the north, with the supply ships. \
Last the heart of the fleet, the battleship Super Alsace. Two B-1Bs with anti-ship missiles will help you with her.

Bring as many anti-ship missiles as your aircraft can lift, and go back for more: the base is close. Ships \
bring rank and money: the AB-4 bomber at rank 5, the B-75 Mercator at rank 6, and one ADFX-02 Morgan at rank 7. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)
    ships = []

    def anchor(group):
        (x, z), entries = group
        for name, key, (east, north) in entries:
            ships.append(mobile(key, PRIMEVA, name, (x + east, SHIPS[key], z + north), 90))
        return [entry[0] for entry in entries]

    screen, convoy, heart = anchor(SCREEN), anchor(CONVOY), anchor(HEART)

    # Start: the briefing. Nothing is on a clock until you reach the entry point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Entry", "Entry trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Their whole invasion fleet is at anchor. We will never get a better chance.")
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Load anti-ship missiles and meet Saber flight at the entry point, south-west of here.")
    story.reach("Entry", "ENTRY POINT", ENTRY, 1500, [])
    story.reach("Entry trigger", "", ENTRY, 6000,
                ["End entry", "Spawn wingmen", "Spawn screen", "Say screen", "Fight screen"], hidden=True)
    story.stop("End entry", "Entry")

    # The clock belongs to Primeva, so when it runs out, Primeva wins.
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "They are raising anchor. Ten minutes, then they are gone.")
    story.wait("Fleet sails", TIME_LIMIT, ["Say sailed", "Primeva wins"], side=PRIMEVA)
    story.say("Say sailed", "The fleet has sailed. We can't hold the island against that.")
    story.end("Primeva wins", 11)

    # The screen.
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    story.appear("Spawn screen", screen)
    story.say("Say screen", "Saber 2: with you. The screen is ahead, five ships. Sink them quickly.")
    story.start("Fight screen", "Screen", "Warning", "Fleet sails")
    story.kill("Screen", "SCREEN", screen, ["Spawn convoy", "Spawn flankers", "Say convoy", "Fight convoy"], share=MOST)

    # The convoy.
    story.appear("Spawn convoy", convoy)
    story.fly("Spawn flankers", PRIMEVA, FLANKERS)
    story.say("Say convoy", "The screen is broken. Now the convoy, north-west of you. Two Su-33s are covering it.")
    story.start("Fight convoy", "Convoy")
    story.kill("Convoy", "CONVOY", convoy, ["Spawn heart", "Spawn bombers", "Spawn felons", "Say heart", "Fight heart"],
               share=MOST)

    # The heart of the fleet. Only the battleship has to go.
    story.appear("Spawn heart", heart)
    story.fly("Spawn bombers", BOSCALI, BOMBERS)
    story.fly("Spawn felons", PRIMEVA, FELONS)
    story.say("Say heart", "Convoy sunk! Now their flagship, Super Alsace. Two B-1Bs are with you, two Su-57s against.")
    story.start("Fight heart", "Flagship")
    story.kill("Flagship", "SUPER ALSACE", [FLAGSHIP], ["End clock", "Say won", "Boscali wins"])
    story.stop("End clock", "Warning", "Fleet sails")
    story.say("Say won", "Super Alsace is going down! There is no invasion fleet any more. Outstanding.")
    story.end("Boscali wins", 17)

    view = {"Position": vec(76800, 420, -31800), "Rotation": parts.heading(-60)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 5.7, "weatherIntensity": 0.3, "cloudAltitude": 2600.0, "windSpeed": 2.0,
                     "windHeading": 180.0},
        aircraft=story.aircraft, ships=ships, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
