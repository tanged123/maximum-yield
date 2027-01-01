#!/usr/bin/env python3
"""Writes the "Modpack Fjord Run" mission.

Usage: python missions/fjord-run/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HVITSUND, LAND, PRIMEVA, SHIPS, Story, building, mobile, vec

OUT = Path(__file__).parent / "Modpack Fjord Run"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "EA36_AC8": ["EA36_30MM_AUTOCANNON", "EA36_SB_IRM_S2", "EA36_VO_AAM29", None, "EA36_VH_ARAD116", None, None, None,
                 None, "EA36_Wingtip_EWAura"],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    "mig29_Fulcrum": ["mig29_gsh301_internal", None, "mig29_R27R_single", None, "mig29_R73_outer", "mig29_cmpod_flares",
                      "TailHook_Multirole1"],
}

# ---------------------------------------------------------------- the sea: name, key, (x, z), heading

CARRIER = "BDFS Resolute"
FLEET = [(CARRIER, "Aryx_Supercarrier1", (37500, -33000), 0),
         ("BDFS Takanami", "Takanami_DD", (36300, -31800), 0),
         ("BDFS Mogami", "Mogami_FFG", (38900, -32200), 0)]
# In the fjord, where the water is wide enough: after the bend and near the head.
PICKETS = [("Picket corvette", "Type056A_Corvette", (22900, 4200), 180),
           ("Picket boat 1", "Type022E_PB", (29700, 16000), 180),
           ("Picket boat 2", "Type022E_PB", (30000, 14500), 180)]

# ---------------------------------------------------------------- the plateau: key, (x, height of the ground, z), heading
# The map's data give the heights. All of this stands on ground that is nearly level.

# These look over the plateau, but not down into the fjord: none of them sees an aircraft below 300 metres on the way in,
# and every one of them sees one at 1,500 metres. Each stands two to three kilometres behind the edge.
MISSILES = {
    "South site": [("cwsp_Buk", (33050, 335.4, -10750), 90)],
    "Middle site": [("cwsp_S300P", (28350, 1178.8, 5900), 180), ("cwsp_FlapLid", (28450, 1174.1, 6150), 180),
                    ("cwsp_TinShield", (28250, 1174.6, 6150), 180)],
    "North site": [("cwsp_Buk", (24050, 1512.1, 20650), 120)],
}
# What the plateau's own airfield has around it. Only short-range weapons, so there is time for one good pass.
GUARDS = [("cwsp_Osa", (16700, 1525.0, 21044), 150), ("cwsp_Strela10", (15585, 1522.3, 21336), 240),
          ("cwsp_Strela10", (16953, 1521.8, 22126), 60), ("cwsp_Shilka", (16486, 1520.8, 22075), 330),
          ("cwsp_Shilka", (16225, 1522.0, 20828), 150)]
TARGETS = [("Missile store 1", "ammoDump", (15687, 1522.6, 21499), 60),
           ("Missile store 2", "ammoDump", (15817, 1521.8, 21574), 60),
           ("Missile store 3", "ammoDump", (15947, 1521.3, 21649), 60),
           ("Fuel tank 1", "storageTank", (16302, 1520.5, 21854), 60),
           ("Fuel tank 2", "storageTank", (16389, 1520.6, 21904), 60),
           ("Storvidda radar", "radarStation1", (16678, 1521.4, 22082), 60)]
ENOUGH = 0.8  # of the targets. One may be left standing.

# ---------------------------------------------------------------- the way in: (x, height, z)

MOUTH, BEND, HEAD = (37000, 300, -17000), (23200, 300, 2000), (29900, 300, 15200)
HOME = (37000, 1000, -26000)

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

# Two jammers go for the southern site while you are on the plateau, so that the way home is open for the others.
DAGGERS = [("Dagger 1", "EA36_AC8", (39000, 300, -30000), 340, 230), ("Dagger 2", "EA36_AC8", (40000, 300, -30500), 340, 230)]
WINGMEN = [("Saber 2", "RafaleM_AC8", (37000, 900, -29000), 345, 230),
           ("Saber 3", "RafaleM_AC8", (38000, 900, -29500), 345, 230)]
HUNTERS = [("Felon 1", "Su57_Felon", (1000, 3500, -6000), 75, 250), ("Felon 2", "Su57_Felon", (1000, 3500, -8000), 75, 250),
           ("Fulcrum 1", "mig29_Fulcrum", (-1000, 2800, -5000), 75, 240),
           ("Fulcrum 2", "mig29_Fulcrum", (-1000, 2800, -9000), 75, 240)]

TIME_LIMIT, WARNING = 2100, 1500  # seconds from the mouth of the fjord

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 1.5, 80  # money in millions, for weapons
# Free at the starting rank. All of them fly from a carrier; there is no other base.
FREE = """
SuperBuccaneerS1A_Local Aryx_LightFighter1 RafaleM_AC8 Su33_FlankerD JP_FS20_CTOL SmallFighter1 Multirole1 ASFX_ShindenII
EW1 EA36_AC8 Aryx_F22E_StrikeRaptor Aryx_Interceptor1 F35C_LightningII
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """A grey morning at Hvitsund, on the coast of the Antarctic. Up on the ice at Storvidda, Primeva is unpacking anti-ship \
missiles. In thirty-five minutes they're ready, and the carrier Resolute is in their range.

Three missile sites watch the plateau. They can't see down into the fjord. So take off from Resolute, enter the fjord and \
stay below 300 metres. It's forty-five kilometres long, with a sharp bend in the middle and patrol boats on the water.

At its head, climb. Storvidda lies eight kilometres to the west, 1,500 metres up. Destroy five of the six targets around the \
runway: three missile stores, two fuel tanks and the radar.

Then get home over the open sea. Fighters will come after you, and Saber flight will meet you. Small, nimble jets have the \
easiest time between the walls. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)
    ships = [mobile(key, side, name, (x, SHIPS[key], z), degrees)
             for side, fleet in ((BOSCALI, FLEET), (PRIMEVA, PICKETS)) for name, key, (x, z), degrees in fleet]

    def on_ground(kind, key, position):
        x, ground, z = position
        return x, round(ground + LAND[kind][key], 1), z

    vehicles = [mobile(key, PRIMEVA, f"{site} {number}", on_ground("vehicles", key, position), degrees)
                for site, units in (MISSILES | {"Storvidda guard": GUARDS}).items()
                for number, (key, position, degrees) in enumerate(units, 1)]
    buildings = [building(key, PRIMEVA, name, on_ground("buildings", key, position), degrees)
                 for name, key, position, degrees in TARGETS]

    # Start: the briefing. The clock starts at the mouth of the fjord. The targets count from the start, so that somebody
    # who finds another way to them doesn't fly for nothing.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Brief 3", "Mouth", "Mouth trigger", "Storvidda", "Sink Resolute")
    story.lose("Sink Resolute", "Sink the carrier", [CARRIER], 1.0, ["Say sunk", "Primeva wins"])
    story.say("Say sunk", "Mogami: Resolute is going down! All aircraft, break off.")
    story.end("Primeva wins", 14)
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Resolute: Primeva has anti-ship missiles at Storvidda, up on the ice, and we're inside their range.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Resolute: three missile sites watch the plateau. They can't see into the fjord below 300 metres.")
    story.wait("Brief 3", 34, ["Say brief 3"])
    story.say("Say brief 3", "Resolute: the fjord entrance is due north of the ship. You're going in alone.")

    # The way in. A hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    def leg(name, title, position, size, done):
        story.reach(name, title, position, 1000, [])
        story.reach(f"{name} trigger", "", position, size, [f"End {name}", *done], hidden=True)
        story.stop(f"End {name}", name)

    leg("Mouth", "FJORD", MOUTH, 4000, ["Say mouth", "Start clock", "Start bend"])
    story.say("Say mouth", "Resolute: you're at the entrance. We think you have thirty-five minutes. Stay low.")
    story.start("Start clock", "Warning", "Missiles ready")
    story.start("Start bend", "Bend", "Bend trigger")
    leg("Bend", "BEND", BEND, 2500, ["Say bend", "Start head"])
    story.say("Say bend", "Saber 2: that's the bend. Hard right. There's a corvette on the other side.")
    story.start("Start head", "Head", "Head trigger")
    leg("Head", "CLIMB HERE", HEAD, 2500, ["Say head"])
    story.say("Say head", "Resolute: that's the end of the fjord. Climb! Storvidda is eight kilometres west of you.")

    # The clock belongs to Primeva, so when it runs out, Primeva wins.
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "Resolute: the first launcher is up. Call it ten minutes.")
    story.wait("Missiles ready", TIME_LIMIT, ["Say launch", "Primeva wins"], side=PRIMEVA)
    story.say("Say launch", "Resolute: missiles! Launch at Storvidda! All hands, brace!")

    # Storvidda.
    story.kill("Storvidda", "STORVIDDA", [name for name, *_ in TARGETS],
               ["End way in", "Say struck", "Spawn Daggers", "Spawn Sabers", "Start home"], share=ENOUGH)
    story.stop("End way in", "Mouth", "Mouth trigger", "Bend", "Bend trigger", "Head", "Head trigger", "Warning",
               "Missiles ready")
    story.say("Say struck", "Resolute: good hits, Storvidda is burning! Head back to the sea. Saber flight is coming out to meet you.")
    story.fly("Spawn Daggers", BOSCALI, DAGGERS)
    story.fly("Spawn Sabers", BOSCALI, WINGMEN)
    story.start("Start home", "Hunters delay", "Home", "Home trigger")
    story.wait("Hunters delay", 20, ["Spawn hunters", "Say hunters", "Fight hunters"])
    hunters = story.fly("Spawn hunters", PRIMEVA, HUNTERS)
    story.say("Say hunters", "Saber 2: four fighters from Midtisen, two of them Su-57s. They're heading to cut you off.")
    story.start("Fight hunters", "Hunters")
    story.kill("Hunters", "FIGHTERS", hunters, ["Say hunters down"])
    story.say("Say hunters down", "Saber 3: that's all four down. You're clear behind.")

    # Home is the open sea. You needn't land, and needn't have shot anybody down.
    story.reach("Home", "OPEN SEA", HOME, 1500, [])
    story.reach("Home trigger", "", HOME, 6000, ["End all", "Say won", "Boscali wins"], hidden=True)
    story.stop("End all", "Home", "Hunters delay", "Hunters", "Sink Resolute")
    story.say("Say won", "Resolute: we have you in sight. Deck's clear, come on in. Good work.")
    story.end("Boscali wins", 22)

    view = {"Position": vec(38000, 120, -33600), "Rotation": parts.heading(330)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Hvitsund Strip 8": (PRIMEVA, "Storvidda"), "Hvitsund Strip 6": (PRIMEVA, "Midtisen")}
    return parts.mission(
        "bs.hvitsund", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(HVITSUND, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 9.5, "weatherIntensity": 0.6, "cloudAltitude": 2200.0, "windSpeed": 4.0,
                     "windHeading": 200.0},
        aircraft=story.aircraft, ships=ships, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
