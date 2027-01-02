#!/usr/bin/env python3
"""Writes the "Modpack Test Range Kaizen" mission.

Usage: python missions/test-range-kaizen/build.py

This file has the places on Kaizen. What stands there is in missions/ranges.py, for every range. Edit either, run this, commit
the result. README.md explains the layout.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import ranges

OUT = Path(__file__).parent / "Modpack Test Range Kaizen"

AIRPORT, REPUBLIC_FLOAT, PALA_FLOAT, TOWER = parts.KAIZEN

# The round field in the west, the only open ground of this size: flat, 1,660 m to its edge, 4 m above the sea.
FIELD_X, FIELD_GROUND, FIELD_Z = -12700, 4.0, 9300
FIELD_RANGE = 9000  # from the airport the field stays empty: it is nearly 11 km from the near end of the runway


def field(east, north):
    """A place on the field, in metres from its middle."""
    return (FIELD_X + east, FIELD_GROUND, FIELD_Z + north), FIELD_RANGE


LAYOUT = ranges.Layout(
    terrain="bs.kaizen",
    airbases=parts.KAIZEN,
    home_bases={AIRPORT: "Test Range Home", REPUBLIC_FLOAT: "Republic Float", TOWER: "Kaizen Tower"},
    view={"Position": parts.vec(-2500, 420, 13200), "Rotation": parts.heading(160)},
    home_carriers=[("Aryx_Supercarrier1", 10000, 18500), ("Reasonix_Carrier004_Graybox", 10000, 24500)],
    fleets={
        "us": (-6000, 27000), "bb1": (8000, 31000), "bb2": (-24000, -20000), "cn1": (-20000, 22000), "cn2": (-31000, 8000),
        "jp": (-32000, 25000), "ru": (26000, 29000), "aryx": (34000, 2000), "2082": (24000, -20000), "decks": (24000, 14000),
    },
    ranges={  # on the field, more than 600 m from each other
        "land": field(366, 266), "sovsam": field(-1235, -233), "westsam": field(-459, -1148), "guns": field(755, -1022),
        "armour": field(-727, 689),
        "live": ((14640, 13.0, -1000), 12000),  # the deck of PALA Float
    },
    submarines=(-15000, 0, 16000),  # 16 km from the home base
    # Only what reaches less far than the airport, 18 km away. Radar missiles that reach farther are on the other range.
    targets={"live": [((0, 0), [("Linebreaker_SAM", 0, 0), ("HLT-R", 50, 60), ("SPAAG2", -60, 0), ("AFV8_SAM", 60, -40),
                                ("SPAAG1", 0, -80)])]},
)

DESCRIPTION = """The test range again, on Kaizen, the floating city at the foot of the space elevator.

Everything is unlocked at Test Range Home, the city's airport, and on the two carriers to the north-east. Helicopters and jump \
jets can also start from Republic Float and Kaizen Tower. The airport has no large hangar, so the largest aircraft are only in \
Modpack Test Range.

To start already flying, pick Air start at the top of the airbase list.

Fly towards a marker and its targets appear. They don't shoot back, except at the marker called LIVE FIRE. \
No enemy aircraft come unless you call them.

Two submarines patrol north-west of the city. The TEST RANGE entry in the pause menu calls more, and dogfights and aces too.

The four carriers east of the airport are friendly: use them for landing practice."""


def build():
    return ranges.build(LAYOUT, DESCRIPTION)


if __name__ == "__main__":
    parts.write(OUT, build())
