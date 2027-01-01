#!/usr/bin/env python3
"""Writes the "Modpack Head Start 3 - Listening Posts" mission.

Usage: python missions/head-start-3/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, INVERNO, PRIMEVA, Story, building, mobile, vec

OUT = Path(__file__).parent / "Modpack Head Start 3 - Listening Posts"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", "RafaleM_S_AGM_heavy_single", "RafaleM_S_AAM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "MiG31B": ["MiG31B_GSh623M_23mm", "MiG31B_Belly_AAM2_single", "MiG31B_Belly_AAM2_single", "MiG31B_S_AAM1_single",
               "MiG31B_APU60_IRM_x2", None],
}

# ---------------------------------------------------------------- the listening stations
# key, (x, height, z), heading. The places are ones the game's own Cold Front uses, so the ground is level there. The
# batteries of a station get their targets from it: without the station they have nothing left to fire at, which the
# mission shows by taking away their ammunition.

RADAR = "radarStation1"
STATIONS = {  # name on the marker: (the station, its batteries, message when the station is gone)
    "NORTH STATION": (
        (RADAR, (29573.1, 1358.8, 21004.5), 180),
        [("SPAAG1", (29558.4, 1350.2, 20969.3), 180), ("RadarSAM1", (29521.3, 1350.4, 20975.3), 180),
         ("RadarSAM1", (21231.2, 433.0, 18389.1), 210)],
        "North station is down. Its batteries have lost guidance."),
    "EAST STATION": (
        (RADAR, (45773.4, 2015.9, -9891.5), 0),
        [("Linebreaker_SAM", (45794.0, 2008.0, -9897.3), 0), ("RadarSAM1", (49511.1, 388.6, 2710.6), 70)],
        "East station is gone. The batteries in the valley are blind."),
    "SOUTH STATION": (
        (RADAR, (31209.0, 1353.7, -35057.5), 113),
        [("RadarSAM1", (31142.6, 1344.8, -35030.5), 15), ("Truck2-CRAM", (31154.5, 1344.6, -35034.3), 15),
         ("RadarSAM1", (33457.5, 600.4, -33072.5), 330), ("Linebreaker_SAM", (33360.4, 600.2, -32918.0), 315)],
        "South station is down. Its batteries have lost guidance."),
}
ENOUGH = 0.6  # of the three, so two: then Switchboard comes

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

ENTRY = (46000, 4500, 44000)  # getting near it starts the clock and brings the wingmen
WINGMEN = [("Saber 2", "RafaleM_AC8", (50000, 4700, 50000), 215, 230),
           ("Saber 3", "RafaleM_AC8", (52000, 4700, 48000), 215, 230)]
INTERCEPTORS = [("Foxhound 1", "MiG31B", (12000, 7000, -30000), 30, 250),
                ("Foxhound 2", "MiG31B", (14000, 7000, -32000), 30, 250)]  # after the first station
SKILL = {"Foxhound 1": 0.8, "Foxhound 2": 0.8}

TIME_LIMIT, WARNING = 2400, 1800  # seconds from the entry point

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 1.5, 90  # money in millions, for weapons
# Free at the starting rank
FREE = """
F16XL RafaleM_AC8 F15EX_MTD Multirole1 Su57_Felon J20_NativeMinimum A55BEvictor_Local F35A_Vector2080 EA36_AC8
Aryx_F22E_StrikeRaptor AC7_YF23_BlackWidowII Aryx_Interceptor1
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """Head Start, part 3 of 4. A thunderstorm at night over the Inverno Highlands. An enemy \
intelligence unit has been recording how you fly, from three listening stations in these mountains.

Take off from Lahar and meet two Rafales at the entry point. Then find three listening stations, on the peaks at the \
north, the east and the south, and destroy them. Each one also guides the missile batteries around it, so the sky gets \
safer as you go. You choose the order.

They pack up and leave with their recordings forty minutes after you cross the entry point. When two stations are \
gone, Switchboard comes up to defend the last one: an EA-36 and three FS-41.

Bring something for the ground and missiles for the air. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    vehicles, buildings = [], []

    # Start: the briefing. Nothing is on a clock until you reach the entry point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Entry", "Entry trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "We traced the woman on Harbour Watch's radio to three listening stations in these mountains.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Cross the entry point, then take the stations in any order. Each one guides the missiles around it.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Entry", "ENTRY POINT", ENTRY, 1500, [])
    story.reach("Entry trigger", "", ENTRY, 6000,
                ["End entry", "Spawn wingmen", "Say go", "Open the stations", "Start clock"], hidden=True)
    story.stop("End entry", "Entry")
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    story.say("Say go", "Saber 2: with you. They can hear us from here on. Forty minutes until they pack up.")

    # The stations.
    story.start("Open the stations", *STATIONS, "First station", "Two stations", "All stations")
    for name, (station, batteries, message) in STATIONS.items():
        buildings.append(building(station[0], PRIMEVA, f"{name} listening post", *station[1:]))
        guns = [f"{name} battery {number} {key}" for number, (key, *_) in enumerate(batteries, 1)]
        vehicles += [mobile(key, PRIMEVA, gun, position, degrees) for gun, (key, position, degrees) in zip(guns, batteries)]
        story.kill(name, name, [buildings[-1]["UniqueName"]], [f"Say {name}", f"Blind {name}"])
        story.say(f"Say {name}", message)
        story.disarm(f"Blind {name}", guns)
    story.after("First station", STATIONS, ["Spawn interceptors", "Say interceptors"], share=1 / len(STATIONS))
    story.fly("Spawn interceptors", PRIMEVA, INTERCEPTORS)
    story.say("Say interceptors", "They noticed. Two MiG-31s are coming up from the south-west.")
    story.after("Two stations", STATIONS, ["Say aces", "Call aces"], share=ENOUGH)

    # Switchboard.
    story.say("Say aces", "One jammer and three fighters, coming straight at you. That's Switchboard.")
    story.start("Call aces", "Ace down: Switchboard", "Ace down: Line One", "Ace down: Line Two", "Ace down: Line Three",
                "Aces: Switchboard")
    for callsign in ("Switchboard", "Line One", "Line Two", "Line Three"):
        story.ace_down(callsign, [])  # for the radio only
    story.aces("Switchboard", ["Say aces gone", "Check end"])
    story.say("Say aces gone", "Switchboard is off the air.")

    # The clock belongs to Primeva, so when it runs out, Primeva wins.
    story.start("Start clock", "Warning", "Packed up")
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "Trucks at the stations. They are packing. You have ten minutes.")
    story.wait("Packed up", TIME_LIMIT, ["End stations", "Say packed", "Primeva wins"], side=PRIMEVA)
    story.stop("End stations", *STATIONS, "Two stations", "All stations", "Line closed")
    story.say("Say packed", "They're gone, and so are the recordings. We were too slow.")
    story.end("Primeva wins", 15)

    # Both must be done. This starts with the first and completes with the second.
    story.after("All stations", STATIONS, ["Stop clock", "Say stations", "Check end"])
    story.stop("Stop clock", "Warning", "Packed up")
    story.say("Say stations", "That was the last station. Finish Switchboard and go home.")
    story.start("Check end", "Line closed")
    story.after("Line closed", ["All stations", "Aces: Switchboard"], ["Last words"])
    story.start("Last words", "Open line")
    story.wait("Open line", 14, ["Say won", "Boscali wins"])
    story.say("Say won", "They sent the recordings before you hit the first station. Archer has them. Go home, fast.")
    story.end("Boscali wins", 32)

    view = {"Position": vec(58800, 620, 64500), "Rotation": parts.heading(215)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Airbase11": (BOSCALI, "Lahar Air Base"), "Airport3": (PRIMEVA, "Kramenka Airport"),
             "Airport1": (PRIMEVA, "Pathara Airport")}
    return parts.mission(
        "Inland", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(INVERNO, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 1.0, "weatherIntensity": 0.8, "cloudAltitude": 2300.0, "windSpeed": 5.0,
                     "windHeading": 40.0, "moonPhase": 10.0},
        aircraft=story.aircraft, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
