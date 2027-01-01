#!/usr/bin/env python3
"""Writes the "Modpack Sub Hunt" mission.

Usage: python missions/sub-hunt/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, PRIMEVA, SHIPS, Story, driving, mobile, vec

OUT = Path(__file__).parent / "Modpack Sub Hunt"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
# The submarines' standard loadouts can be nuclear, so theirs must always be written out.
LOADOUTS = {
    "LVT_Leviathan": [None, None, "LV_Akula_T0_Fizik", "LV_Akula_T1_Fizik"],
    "LVT_Borei": ["LV_Borei_V0_Kalibr_NK", None, "LV_Borei_T0_Fizik", None],  # eight anti-ship missiles
    "LVT_Belgorod": ["LV_Belgorod_T0_Fizik_3", "LV_Belgorod_T1_Kit"],
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM2_single", "RafaleM_S_AShM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", None],
    "Su33_FlankerD": ["Su33_30MM_AUTOCANNON", None, "Su33_AAM2_single", None, "Su33_AAM2_single", "Su33_AAM1_single",
                      "Su33_AAM1_single", "Su33_AAM3_single", None],
}

# ---------------------------------------------------------------- at sea, all of it open water south of Ashwood

# Three ships on their way east: name, (x, z). They sail past the submarines towards Ashwood.
CONVOY = [("Atlas", (44000, -50000)), ("Hyperion", (42800, -49200)), ("Prometheus", (42800, -50800))]
CONVOY_LEG = 27000  # how far east they go
MOST_LOST = 0.6  # the share of the convoy that must not be lost: two of three

DEEP = -57  # puts a submarine's deck about 50 m down, the depth its crew patrols at

# Name, key, (x, height, z), heading, speed. A submarine is slow, about 7 m/s, so it is found near its place.
FIRST = [("Akula", "LVT_Leviathan", (62000, DEEP, -53000), 270, 0)]
FIRST_AREA = (60000, 300, -51500)
PAIR = [("Borei", "LVT_Borei", (53000, DEEP, -61000), 0, 0), ("Second Akula", "LVT_Leviathan", (61000, DEEP, -60500), 0, 0)]
PAIR_AREA = (57000, 300, -60000)
LAST = [("Belgorod", "LVT_Belgorod", (67000, DEEP, -59000), 330, 0)]
LAST_AREA = (65500, 300, -57500)
ESCORT = ("Corvette", "Type056A_Corvette", (70000, -62000))

# ---------------------------------------------------------------- flights, as above

WINGMEN = [("Saber 2", "RafaleM_AC8", (74000, 3200, -40000), 200, 230),
           ("Saber 3", "RafaleM_AC8", (75500, 3200, -40000), 200, 230)]
FLANKERS = [("Flanker 1", "Su33_FlankerD", (62000, 5000, -92000), 10, 240),
            ("Flanker 2", "Su33_FlankerD", (64000, 5000, -92000), 10, 240)]

TIP = 420  # seconds until headquarters helps with a submarine that hasn't been found

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 3, 1.5, 60  # money in millions, for weapons
# Free at the starting rank
FREE = """
P5_Mako UtilityHelo1 AttackHelo1 QuadVTOL1 OH58D_Kiowa AH16N_LittleOwl SAH24_WildVepr SuperBuccaneerS1A_Local RafaleM_AC8
""".split()
LATER = "Aryx_CargoPlane1 PB22Trident".split()  # free from rank 4
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

DESCRIPTION = """Rain over the Ignus Archipelago. Three supply ships are on their way to Ashwood, and Primeva's submarines are waiting for them. \
Find the submarines and sink them before they sink two of your ships.

Your radar can't see a submarine that is submerged. This is how to find one:
1. Load AN/SSQ-53F sonobuoys and MK 54 torpedoes. The P-5 Mako is the plane for this. The UH-90 Ibis, the SAH-46 \
Chicane and other helicopters carry them too.
2. Fly to the search area and drop a buoy. It listens for four minutes. Drop the next one a few kilometres on.
3. A buoy that hears a submarine puts it on your map. Select it, fly close and drop a torpedo ahead of it.

Submarines give themselves away when they fire. Headquarters will help if you can't find one.

The first submarine is alone. After it there are two, and one of them has anti-ship missiles. The last one is the \
Belgorod, with a corvette and two fighters. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)
    ships = [driving("Aryx_SupplyShip1", BOSCALI, name, (x, SHIPS["Aryx_SupplyShip1"], z), 90,
                     to=(x + CONVOY_LEG, 0, z)) for name, (x, z) in CONVOY]
    convoy = [name for name, _ in CONVOY]
    escort, key, (x, z) = ESCORT
    ships.append(mobile(key, PRIMEVA, escort, (x, SHIPS[key], z), 270))

    def hunt(name, boats, area, found, done):
        """Sinking these boats, in any order. Each one gets a marker once it is found, or after a while without that.
        Returns the objectives that start the hunt. What comes next doesn't depend on a boat having been found."""
        names = [boat[0] for boat in boats]
        story.reach(f"{name} area", "SEARCH AREA", area, 1500, [])
        running = [f"{name} area", f"{name} sunk"]
        for boat in names:
            show, spot, tip = f"Show {boat}", f"Find {boat}", f"{boat} tip"
            story.start(show, f"Sink {boat}")
            story.stop(f"End {tip}", tip)
            story.say(f"Say found {boat}", found.format(boat=boat))
            story.spot(spot, [boat], [f"End {tip}", f"Say found {boat}", show])
            story.wait(tip, TIP, [f"Say {tip}", show])
            story.say(f"Say {tip}", f"Headquarters: we have a position for {boat}. It's on your map.")
            # Its marker. It ends the tip too, for a boat that is sunk without having been found.
            story.kill(f"Sink {boat}", boat.upper(), [boat], [])
            story.kill(f"{boat} gone", "", [boat], [f"End {tip}"], hidden=True)
            running += [spot, tip, f"{boat} gone"]
        story.stop(f"End {name}", f"{name} area")
        story.kill(f"{name} sunk", "", names, [f"End {name}", *done], hidden=True)
        return running

    # Start: the briefing and the first submarine, which waits ahead of the convoy.
    story.begin(["Begin", "Spawn first"])
    story.fly("Spawn first", PRIMEVA, FIRST)
    story.start("Begin", "Brief 1", "Brief 2", "Convoy sinks", "Protect",
                *hunt("First", FIRST, FIRST_AREA, "Contact! That's the {boat}. Drop your torpedo ahead of it.",
                      ["Say pair", "Pair delay"]))
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Atlas: convoy to Ashwood, three ships, course east. We hear there's a submarine about.")
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Load sonobuoys and MK 54 torpedoes. Drop the first buoy in the search area.")
    story.lose("Convoy sinks", "Sink the convoy", convoy, MOST_LOST, ["Say lost", "Primeva wins"])
    story.say("Say lost", "A second ship is going down. The convoy is finished.")
    story.end("Primeva wins", 13)
    story.kill("Protect", "", convoy, ["Say hit"], share=0.1, hidden=True)
    story.say("Say hit", "We've lost a ship! One more and the convoy is finished.")

    # Two at once. One surfaces to fire missiles, which everybody sees.
    story.say("Say pair", "She's breaking up. Good hunting! Rearm while it's quiet, there will be more.")
    story.start("Pair delay", "Pair wait")
    story.wait("Pair wait", 60, ["Spawn pair", "Say pair here", "Hunt pair"])
    story.fly("Spawn pair", PRIMEVA, PAIR)
    story.say("Say pair here", "Two more submarines, south of the convoy. One of them carries anti-ship missiles.")
    story.start("Hunt pair", *hunt("Pair", PAIR, PAIR_AREA, "Contact! We have the {boat}.", ["Say last", "Last delay"]))

    # The last one, with company.
    story.say("Say last", "Both sunk! Rearm. Something big is coming up from the south.")
    story.start("Last delay", "Last wait")
    story.wait("Last wait", 60, ["Spawn last", "Spawn escort", "Spawn wingmen", "Spawn flankers", "Say last here",
                                 "Hunt last"])
    story.fly("Spawn last", PRIMEVA, LAST)
    story.appear("Spawn escort", [escort])
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    story.fly("Spawn flankers", PRIMEVA, FLANKERS)
    story.say("Say last here", "It's the Belgorod, with a corvette and two Su-33s. Saber flight will keep them busy.")
    story.start("Hunt last", *hunt("Last", LAST, LAST_AREA, "Contact! That's the {boat}. Sink it and we're home.",
                                   ["Say won", "Boscali wins"]))
    story.say("Say won", "Atlas: that was the last of them. The way to Ashwood is clear. Thank you!")
    story.end("Boscali wins", 14)

    view = {"Position": vec(43000, 250, -51500), "Rotation": parts.heading(45)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 15.0, "weatherIntensity": 0.7, "cloudAltitude": 1200.0, "windSpeed": 7.0,
                     "windHeading": 90.0},
        aircraft=story.aircraft, ships=ships, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
