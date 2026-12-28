#!/usr/bin/env python3
"""Writes the "Infantry Trial" mission, which measures what squads cost. It is no part of the pack.

Usage: python src/infantry-compat/trial/build.py

README.md, one folder up, says how to use it. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[2] / "missions"))
import parts
from parts import BOSCALI, PRIMEVA, Story, mobile, vec

OUT = HERE / "Infantry Trial"

STRIP = "Island14 Airstrip"
FIELD = (53720, 10.09, -30740)  # level ground, where the test range has its armour park
ROWS, COLUMNS, SPACING = 5, 10, 36  # metres between squads
SOUTH, NORTH = -150, 200  # metres from the middle of the field to the middle of each side's squads

# The eight kinds we would start with, one after the other.
TEAMS = [f"LEO_INF_{key}" for key in ("STANDARD_SQUAD", "AT_SQUAD", "MANPADS", "MG_TEAM", "GROUND_MORTAR", "RECON",
                                      "PARATROOPER", "ENGINEER")]

# Smooth Frames writes a line per minute, so each phase holds at least two whole ones.
PHASE = 180
FIRST, ALL, ENEMIES = 20, ROWS * COLUMNS, 20

DESCRIPTION = f"""Measures what infantry costs. Not a mission to win: watch the squads from the camera or from the air.

Every {PHASE // 60} minutes something changes: no squads at first, then {FIRST}, then {ALL}, then {ALL - FIRST} of them march \
to the airstrip, and at last {ENEMIES} enemy squads appear in front of the others."""


def squads(side, count, middle, degrees):
    """The squads of one side: names and positions, in rows about the middle."""
    x, ground, z = FIELD
    for number in range(count):
        row, column = divmod(number, COLUMNS)
        place = (x + (column - (COLUMNS - 1) / 2) * SPACING, ground, z + middle + (row - (ROWS - 1) / 2) * SPACING)
        yield TEAMS[number % len(TEAMS)], side, f"{side} squad {number + 1}", place, degrees


def build():
    story = Story({})
    own = [mobile(*squad) for squad in squads(BOSCALI, ALL, SOUTH, 0)]
    enemies = [mobile(*squad) for squad in squads(PRIMEVA, ENEMIES, NORTH, 180)]
    strip = parts.IGNUS[STRIP][0]
    for squad in own[FIRST:]:
        squad |= {"holdPosition": False, "waypoints": [{"position": vec(*strip), "objective": "March"}]}
    names = [squad["UniqueName"] for squad in own]

    story.begin(["Begin"])
    story.start("Begin", "Empty")
    story.wait("Empty", PHASE, ["Bring the first", "Say first", "Start standing"])
    story.appear("Bring the first", names[:FIRST])
    story.say("Say first", f"{FIRST} squads.")
    story.start("Start standing", "Standing")
    story.wait("Standing", PHASE, ["Bring the rest", "Say rest", "Start all"])
    story.appear("Bring the rest", names[FIRST:])
    story.say("Say rest", f"{ALL} squads.")
    story.start("Start all", "All standing")
    story.wait("All standing", PHASE, ["Say march", "Start march"])
    story.say("Say march", f"{ALL - FIRST} squads march.")
    story.start("Start march", "March")
    story.wait("March", PHASE, ["Bring the enemy", "Say enemy", "Start fight"])
    story.appear("Bring the enemy", [squad["UniqueName"] for squad in enemies])
    story.say("Say enemy", f"{ENEMIES} enemy squads.")
    story.start("Start fight", "Fight")
    story.wait("Fight", PHASE, ["Say done"])
    story.say("Say done", "That was all. You can quit.")

    x, ground, z = FIELD
    view = {"Position": vec(x, ground + 60, z - 420), "Rotation": parts.heading(0)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.faction(BOSCALI, view, supplies={"UtilityHelo1": 9, "AttackHelo1": 9}),
                  parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(parts.IGNUS, {STRIP: (BOSCALI, STRIP)}),
        environment={"timeOfDay": 10.0}, settings={"playerMode": "Singleplayer"},
        vehicles=own + enemies, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
