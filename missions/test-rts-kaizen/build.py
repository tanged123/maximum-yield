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
from parts import BOSCALI, KAIZEN, PRIMEVA

OUT = Path(__file__).parent / "Modpack Test RTS Kaizen"

AIRPORT, HOME, ENEMY_HOME, TOWER = KAIZEN

# The rules and the money of Theater Command's own "Modpack Test RTS", so that matches can be compared.
RULES = ["Theater Command", f"GC Home {HOME}", f"GC Home {ENEMY_HOME}", "GC AI Commanders 2", "GC Enemy Difficulty 1",
         "GC AI Head Start 100%", "GC AI Income 5000", "GC Unit Cap 4", "GC Aircraft Cap 40", "GC Ship Cap 12"]
FUNDS = 50000
SIDES = {"playerJoinAllowance": 5000.0, "playerTaxRate": 0.25, "killReward": 3.0, "airSkillMultiplier": 2.0, "reserveVehicles": 0}

# ---------------------------------------------------------------- each side's forces, in metres from the middle of its float

FLEET = [("FleetCarrier1", 4400, 4000), ("Destroyer1", 5800, 2600), ("Corvette1", 6900, 5200), ("Corvette1", 4400, 2000)]  # outwards, north
GUARDS = [("AFV8_SAM", -40, 258), ("SPAAG1", 0, 258), ("SPAAG2", 40, 258)]  # the strip between the northern pads and the dock
# The strips at both ends of a float are its only room for buildings. The depot's doors are on its long side.
DEPOT = (-90, 0, -290)
DOCK_KEY, DOCK = "HarborCrane", (0, 40, 288)  # a crane's origin is 40 m above its foot

DESCRIPTION = """Test match on Kaizen: an AI commander on each side, with more money than it can spend and at the highest \
difficulty. Boscali starts on Republic Float in the west, Primeva on PALA Float in the east, each with a carrier group. The \
airport between them belongs to nobody, and it has the only runway.

Spectate to watch. Or join a side and open the command view: that side is yours while the view is open, and its AI takes over \
again when you close it.

Taking the other side's float wins.

What each side fields, loses and researches is written to BepInEx/theater-command-matches."""


def build():
    story = rts.Scenario()
    for side, base, out, degrees in ((BOSCALI, HOME, -1, 90), (PRIMEVA, ENEMY_HOME, 1, 270)):
        x, ground, z = KAIZEN[base][0]
        story.fleet(f"{side} fleet", side, [(key, x + out * outwards, z + north) for key, outwards, north in FLEET], degrees)
        story.guards(f"{side} guard", side, [key for key, _, _ in GUARDS],
                     [((x - out * inwards, ground, z + north), degrees) for _, inwards, north in GUARDS])
        for name, key, (inwards, up, north) in ((f"{side} depot", rts.DEPOT, DEPOT), (f"{rts.DOCK} {side}", DOCK_KEY, DOCK)):
            story.buildings.append(parts.building(key, side, name, (x - out * inwards, ground + up, z + north), degrees))

    story.begin(["Begin"])
    story.take("Pala", ENEMY_HOME, ["Say Pala", "Boscali wins"], title="TAKE PALA FLOAT")
    story.take("Republic", HOME, ["Say Republic", "Primeva wins"], side=PRIMEVA, title="TAKE REPUBLIC FLOAT")
    story.say("Say Pala", "PALA Float has fallen.")
    story.say("Say Republic", "Republic Float has fallen.")
    story.end("Boscali wins", 5)
    story.end("Primeva wins", 5)
    story.start("Begin", "Pala", "Republic")

    (x, _, z), (enemy_x, _, enemy_z) = KAIZEN[HOME][0], KAIZEN[ENEMY_HOME][0]
    return story.mission(
        "bs.kaizen", KAIZEN, RULES, DESCRIPTION, FUNDS, held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA},
        views=[((x, 1000, z), 50), ((enemy_x, 1000, enemy_z), 310)],
        capturable=[AIRPORT, HOME, ENEMY_HOME],  # nobody can drive to the tower's top
        environment={"timeOfDay": 9.5, "timeFactor": 1.0, "weatherIntensity": 0.1, "cloudAltitude": 2400.0,
                     "windSpeed": 3.0, "windHeading": 90.0},
        enemy_joins=True, **SIDES)


if __name__ == "__main__":
    parts.write(OUT, build())
