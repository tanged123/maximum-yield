#!/usr/bin/env python3
"""Writes the "Modpack Head Start 4 - Night Hunt" mission.

Usage: python missions/head-start-4/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HEARTLAND, PRIMEVA, Story, vec

OUT = Path(__file__).parent / "Modpack Head Start 4 - Night Hunt"

# ---------------------------------------------------------------- the hunt. Nobody else flies: both squadrons are aces.

CLEARING = (-6000, 3500, 12000)  # getting near it starts the head start
HEAD_START = 120  # seconds until Archer comes
HELP_DELAY = 270  # seconds of the hunt until the Lamplighters come, or sooner:
HELP_LEFT = 3  # as soon as no more than so many of Archer's five are left
LIVES = 3

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 2.5, 100  # money in millions, for weapons
# Free at the starting rank
FREE = """
F15EX_MTD Multirole1 Su35S Su57_Felon J20_NativeMinimum ASFX_ShindenII Aryx_F22E_StrikeRaptor AC7_YF23_BlackWidowII
Aryx_Interceptor1
""".split()
SUPERPLANES = "ADF01_FALKEN".split()  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE, 4) | dict.fromkeys(SUPERPLANES, 1)  # how many of each, for everyone together

DESCRIPTION = """Head Start, part 4 of 4. A moonlit night over the Heartland. Archer has the recordings of \
your last fights and is coming for you.

Take off from North Boscali and fly to the clearing. Your wingmen are far away and you are alone. From there you have \
two minutes before Archer arrives. Use them to gain height or to get into the valleys.

Then five of them come: Rowan Hale in the FR-88 Peregrine, with four FR-80 Huntsman. Bring Hale down, or last until \
Archer breaks off the hunt.

If you are shot down three times, the mission is lost. Going home for \
missiles is allowed. Shooting them down brings rank, and there is one ADF-01 at rank 7."""


def build():
    story = Story({})

    # Start: the briefing. Nothing happens until you reach the clearing.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Clearing", "Clearing trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Archer has your file and knows this base. We want you in the air before they get here.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Fly to the clearing, south-east of the base. The Sabers are three hundred kilometres away.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Clearing", "CLEARING", CLEARING, 1500, [])
    story.reach("Clearing trigger", "", CLEARING, 7000, ["End clearing", "Say head start", "Start head start"],
                hidden=True)
    story.stop("End clearing", "Clearing")
    story.say("Say head start", "Five contacts, two minutes out. It's Archer. Get some height.")

    # The head start, and three lives from now on.
    story.start("Start head start", "Head start", "Lives")
    story.wait("Head start", HEAD_START, ["Say aces", "Call aces"])
    story.say("Say aces", "Here they come! One Peregrine and four Huntsmen. That's Archer.")
    # Hale's own end comes before the end of the hunt in this list, so that the ending fits when both come at once.
    story.start("Call aces", "Ace down: Archer 1", "Ace down: Archer 2", "Ace down: Archer 3", "Ace down: Archer 4",
                "Ace down: Archer 5", "Aces left: Archer 5", "Aces: Archer")
    for number in range(2, 6):
        story.ace_down(f"Archer {number}", [])  # for the radio only

    # Help comes some time after they have really arrived, which "at most five left" tells.
    story.aces_left("Archer", 5, ["Start help"])
    story.start("Start help", "Help delay", f"Aces left: Archer {HELP_LEFT}")
    story.wait("Help delay", HELP_DELAY, ["End help", "Call help"])
    story.aces_left("Archer", HELP_LEFT, ["End help", "Call help"])
    story.stop("End help", "Help delay", f"Aces left: Archer {HELP_LEFT}")
    story.start("Call help", "Allied aces: Lamplighters")
    story.allied_aces("Lamplighters", ["Say help"])
    story.say("Say help", "Four contacts from the north. It's the Lamplighters, and they're with us!")

    # Three lives. The end of the mission belongs to Primeva, so Primeva wins.
    story.crashes("Lives", "", LIVES, ["End hunt", "Say lost", "Last life"])
    story.stop("End hunt", "Head start", "Aces: Archer", "Ace down: Archer 1", "Aces left: Archer 5", "Help delay",
               f"Aces left: Archer {HELP_LEFT}", "Allied aces: Lamplighters", "Broke off", "Hale is down")
    story.say("Say lost", "That was our last jet. Archer has won tonight.")
    story.start("Last life", "Last moment")
    story.wait("Last moment", 1, ["Primeva wins"], side=PRIMEVA)
    story.end("Primeva wins", 16)

    # Two endings: Hale was shot down, or Archer broke off. The second waits, so that the first can still stop it.
    story.ace_down("Archer 1", ["Say Hale", "Not broken off", "Count Hale"])
    story.say("Say Hale", "The Peregrine is down! Rowan Hale is down!")
    story.stop("Not broken off", "Broke off")
    story.start("Count Hale", "Hale is down")
    story.after("Hale is down", ["Ace down: Archer 1", "Aces: Archer"], ["Say won", "Boscali wins"])
    story.say("Say won", "Archer is gone, and Rowan Hale was shot down. Come home.")
    story.aces("Archer", ["End lives", "Start breaking off"])
    story.stop("End lives", "Lives", "Help delay", f"Aces left: Archer {HELP_LEFT}", "Allied aces: Lamplighters")
    story.start("Start breaking off", "Broke off")
    story.wait("Broke off", 6, ["Say broke off", "Boscali wins"])
    story.say("Say broke off", "They're turning away. Archer has broken off. Come home.")
    story.end("Boscali wins", 28)

    view = {"Position": vec(-18550, 170, 32192.7), "Rotation": parts.heading(140)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"North Boscali Airbase": (BOSCALI, None), "Agrapol Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain1", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(HEARTLAND, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 23.0, "weatherIntensity": 0.15, "cloudAltitude": 3500.0, "windSpeed": 2.0,
                     "windHeading": 320.0, "moonPhase": 14.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
