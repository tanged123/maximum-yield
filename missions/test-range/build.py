#!/usr/bin/env python3
"""Writes the "Modpack Test Range" mission.

Usage: python missions/test-range/build.py

This file has the places on Ignus Archipelago. What stands there is in missions/ranges.py, for every range. Edit either, run
this, commit the result. README.md explains the layout and the naming rules that NOWT's range menu relies on.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import ranges

OUT = Path(__file__).parent / "Modpack Test Range"

LAYOUT = ranges.Layout(
    terrain="Terrain_naval",
    airbases=parts.IGNUS,
    home_bases={"SE Airbase": "Test Range Home", "Island14 Airstrip": "Range Airstrip"},
    view={"Position": parts.vec(76800, 420, -31800), "Rotation": parts.heading(-33)},
    home_carriers=[("Aryx_Supercarrier1", 84000, -24000), ("Reasonix_Carrier004_Graybox", 84000, -30000)],  # a short flight east
    fleets={  # all lie across the usual approach from the home base, so bombing runs meet them side on
        "us": (58000, -8000),
        "bb1": (57000, 15000),
        "bb2": (60000, -50000),
        "cn1": (30000, -18000),
        "cn2": (36000, -45000),
        "jp": (22000, 24000),
        "ru": (5000, -28000),
        "aryx": (44000, 44000),
        "2082": (80000, 3000),
        "decks": (84000, -50000),
    },
    ranges={
        "land": ((54500, 9.8, -29300), 14000),
        "live": ((71500, 9.8, 33800), 18000),
        "sovsam": ((60820, 9.9, -35280), 14000),
        "westsam": ((65300, 9.9, 24160), 14000),
        "guns": ((27060, 9.9, -2160), 14000),
        "armour": ((53720, 10.0, -30740), 14000),
    },
    submarines=(75000, 0, -42000),  # 14 km from the home base
)

DESCRIPTION = """A quiet place to try every aircraft, weapon and ship in the pack.

Everything is unlocked at Test Range Home and on the two carriers to the east. Large jets need the large hangar.

To start already flying, pick Air start at the top of the airbase list.

Fly towards a marker and its targets appear. They don't shoot back, except at the marker called LIVE FIRE. \
No enemy aircraft come unless you call them.

Two submarines patrol south of the home base. The TEST RANGE entry in the pause menu calls more, and dogfights \
and aces too.

The four carriers in the south-east are friendly: use them for landing practice."""


def build():
    return ranges.build(LAYOUT, DESCRIPTION)


if __name__ == "__main__":
    parts.write(OUT, build())
