#!/usr/bin/env python3
"""Writes the "Modpack Test RTS Kaizen" mission, a test match for the Theater Command mod.

Usage: python missions/test-rts-kaizen/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, KAIZEN, KAIZEN_FIELDS, PRIMEVA

OUT = Path(__file__).parent / "Modpack Test RTS Kaizen"

AIRPORT, FLOAT, ENEMY_FLOAT, TOWER = KAIZEN
HOME, ENEMY_HOME = KAIZEN_FIELDS

# The rules and the money of Theater Command's own "Modpack Test RTS", so that matches can be compared.
RULES = ["Theater Command", f"GC Home {HOME}", f"GC Home {ENEMY_HOME}", "GC AI Commanders 2", "GC Enemy Difficulty 1",
         "GC AI Head Start 100%", "GC AI Income 5000", "GC Unit Cap 4", "GC Aircraft Cap 40", "GC Ship Cap 12"]
FUNDS = 50000
SIDES = {"playerJoinAllowance": 5000.0, "playerTaxRate": 0.25, "killReward": 3.0, "airSkillMultiplier": 2.0, "reserveVehicles": 0}

# ---------------------------------------------------------------- each side's forces, in metres from the middle of its runway: towards the city, north

FLEET = [("FleetCarrier1", -3100, 5400), ("Destroyer1", -4500, 4000), ("Corvette1", -5600, 6600), ("Corvette1", -3100, 3400)]
GUARDS = [("AFV8_SAM", 480, -60), ("SPAAG1", 480, 0), ("SPAAG2", 480, 60)]  # beyond the hangars, which are up to 400 m from the runway
# The field has its own vehicle depot. The dock stands at the northern shore, where the ships' channel passes. Theater Command builds its docks
# from the same depot; a harbour crane won't do: the game counts it as scenery, and one among the buildings stops everything that spawns with it.
DOCK_KEY, DOCK = rts.DEPOT, (600, 2057)

DESCRIPTION = """Test match on Kaizen: an AI commander on each side, with more money than it can spend and at the highest \
difficulty. Boscali starts on Republic Field in the west, Primeva on PALA Field in the east. Each has an airfield with land to build on, a \
float for helicopters beside it, and a carrier group. The airport between them belongs to nobody.

Spectate to watch. Or join a side and open the command view: that side is yours while the view is open, and its AI takes over \
again when you close it.

Taking the other side's airfield wins.

What each side fields, loses and researches is written to BepInEx/theater-command-matches."""


def build():
    story = rts.Scenario()
    for side, base, out, degrees in ((BOSCALI, HOME, -1, 90), (PRIMEVA, ENEMY_HOME, 1, 270)):
        x, ground, z = KAIZEN_FIELDS[base][0]
        story.fleet(f"{side} fleet", side, [(key, x - out * inwards, z + north) for key, inwards, north in FLEET], degrees)
        story.guards(f"{side} guard", side, [key for key, _, _ in GUARDS],
                     [((x - out * inwards, ground, z + north), degrees) for _, inwards, north in GUARDS])
        inwards, north = DOCK
        story.buildings.append(parts.building(DOCK_KEY, side, f"{rts.DOCK} {side}", (x - out * inwards, ground, z + north), degrees))

    story.begin(["Begin"])
    story.take("Pala", ENEMY_HOME, ["Say Pala", "Boscali wins"], title="TAKE PALA FIELD")
    story.take("Republic", HOME, ["Say Republic", "Primeva wins"], side=PRIMEVA, title="TAKE REPUBLIC FIELD")
    story.say("Say Pala", "PALA Field has fallen.")
    story.say("Say Republic", "Republic Field has fallen.")
    story.end("Boscali wins", 5)
    story.end("Primeva wins", 5)
    story.start("Begin", "Pala", "Republic")

    (x, _, z), (enemy_x, _, enemy_z) = KAIZEN_FIELDS[HOME][0], KAIZEN_FIELDS[ENEMY_HOME][0]
    return story.mission(
        "bs.kaizen", KAIZEN | KAIZEN_FIELDS, RULES, DESCRIPTION, FUNDS,
        held={HOME: BOSCALI, FLOAT: BOSCALI, ENEMY_HOME: PRIMEVA, ENEMY_FLOAT: PRIMEVA},
        views=[((x, 1000, z), 50), ((enemy_x, 1000, enemy_z), 310)],
        capturable=[AIRPORT, FLOAT, ENEMY_FLOAT, HOME, ENEMY_HOME],  # nobody can drive to the tower's top
        environment={"timeOfDay": 9.5, "timeFactor": 1.0, "weatherIntensity": 0.1, "cloudAltitude": 2400.0,
                     "windSpeed": 3.0, "windHeading": 90.0},
        enemy_joins=True, **SIDES)


if __name__ == "__main__":
    parts.write(OUT, build())
