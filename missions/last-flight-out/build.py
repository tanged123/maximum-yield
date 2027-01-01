#!/usr/bin/env python3
"""Writes the "Modpack Last Flight Out" mission.

Usage: python missions/last-flight-out/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, KAIZEN, LAND, PRIMEVA, SHIPS, Story, building, mobile, vec

OUT = Path(__file__).parent / "Modpack Last Flight Out"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "CargoJet1": [None] * 7,
    "mig29_Fulcrum": ["mig29_gsh301_internal", None, "mig29_R27R_single", None, "mig29_R73_outer", "mig29_cmpod_flares",
                      "TailHook_Multirole1"],
    "B1B_Lancer": ["B1B_PAB250_Rotary10", "B1B_PAB250_Rotary10", None, "B1B_PAB250_Rotary10"],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    "JP_FS42": ["JP_FS42_BAY_AAM-62", "JP_FS42_BAY_AAM-62", None, "JP_FS42_BAY_AAM-42", None, None, None],  # bays only, hard to see
    "CAS1": ["gun_ammo_35mm_720", None, None, None, "AGM_heavyx2", "AGM1_triple", "AAM3_double", "AAM3_double"],
}

# ---------------------------------------------------------------- the airport: key, (x, z), heading
# Its island is level, 9 metres high, and empty south of the terminal.

GROUND = 9.0
AIRPORT = [("Fuel tank 1", "storageTank", (-1500, 9400), 0), ("Fuel tank 2", "storageTank", (-1380, 9400), 0),
           ("Fuel tank 3", "storageTank", (-1260, 9400), 0), ("Fuel tank 4", "storageTank", (-1140, 9400), 0),
           ("Airport radar", "radarStation1", (1500, 9500), 0), ("Airport power station", "factory_large", (700, 9350), 0)]
TOO_MANY = 0.6  # of these. When so many are gone, the airport can't send anybody home any more.
GUARDS = [("RadarSAM1", (-2100, 9700), 180), ("RadarSAM1", (2050, 9700), 90), ("Linebreaker_SAM", (100, 9250), 180)]
SHIPS_WEST = [("BDFS Mogami", "Mogami_FFG", (-9000, 18000), 90), ("BDFS Takanami", "Takanami_DD", (-10500, 19500), 90)]

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

PATROL = (2500, 1500, 3000)  # beside the elevator. Getting near it starts the evening.
WINGMEN = [("Saber 2", "RafaleM_AC8", (-7000, 2200, 5000), 90, 230), ("Saber 3", "RafaleM_AC8", (-7000, 2200, 3500), 90, 230)]
FERRIES = [("Ferry 1", "CargoJet1", (-62000, 1800, 10600), 90, 200), ("Ferry 2", "CargoJet1", (-64500, 2100, 11200), 90, 200),
           ("Ferry 3", "CargoJet1", (-67000, 2400, 10000), 90, 200)]
FULCRUMS = [("Fulcrum 1", "mig29_Fulcrum", (-34000, 4500, 48000), 185, 250), ("Fulcrum 2", "mig29_Fulcrum", (-32000, 4500, 48000), 185, 250)]
RAID_1 = [("Lancer 1", "B1B_Lancer", (64000, 4000, 13000), 268, 240), ("Lancer 2", "B1B_Lancer", (66000, 4300, 11000), 268, 240),
          ("Felon 1", "Su57_Felon", (58000, 5500, 15000), 266, 250), ("Opala 1", "JP_FS42", (58000, 5500, 9000), 270, 250)]
RAID_2 = [("Brawler 1", "CAS1", (4000, 250, -46000), 355, 200), ("Brawler 2", "CAS1", (6000, 250, -46500), 355, 200),
          ("Brawler 3", "CAS1", (2000, 250, -46500), 0, 200)]

ESCORTS = ("Felon 1", "Opala 1")  # a raid counts as beaten without them

FULCRUMS_DELAY, RAID_1_DELAY, RAID_2_DELAY, RAID_LIMIT = 15, 100, 360, 600  # seconds from the patrol point
# Seconds in which the transports are at risk. The game counts an aircraft that has landed as gone, so this has to end before
# the first of them can be on the ground.
HOME_FREE = 220
LANDING = 200  # seconds from then on until all three are down and boarding
PAUSE = 25  # seconds from the end of the raids until the last guests

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 1.5, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
SmallFighter1 RafaleM_AC8 Su33_FlankerD F15EX_MTD Su35S PALA_KR44_Revenant Multirole1 ASFX_ShindenII Su57_Felon MiG31B
Aryx_F22E_StrikeRaptor Aryx_Interceptor1 AC7_YF23_BlackWidowII J20_NativeMinimum Su47_Berkut JP_FS42
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """Kaizen, a floating city on the equator with an elevator into space. Tomorrow Primeva takes it. Tonight the \
last people leave, and Kaizen International is their only way out. A storm is on its way.

Take off and fly to the patrol point beside the elevator. Then three empty C-75s come in from the west to fetch them. Two \
MiG-29s are after the transports, B-1Bs with an escort come for the airport from the east, and something low follows from \
the south, between the towers.

If two transports are shot down, or four of the airport's six buildings are destroyed, nobody gets out.

Two mercenary aces, Even Odds, are in the area as well. Shoot them down or \
drive them off. The elevator is 2,400 metres high, so mind your wingtips. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)
    ships = [mobile(key, BOSCALI, name, (x, SHIPS[key], z), degrees) for name, key, (x, z), degrees in SHIPS_WEST]
    vehicles = [mobile(key, BOSCALI, f"Airport guard {number}", (x, GROUND + LAND["vehicles"][key], z), degrees)
                for number, (key, (x, z), degrees) in enumerate(GUARDS, 1)]
    buildings = [building(key, BOSCALI, name, (x, GROUND + LAND["buildings"][key], z), degrees)
                 for name, key, (x, z), degrees in AIRPORT]

    # Start: the briefing. Nothing happens until you reach the patrol point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Patrol", "Patrol trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Kaizen Tower: good evening. We still have six hundred people here, and three transports coming in for them.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Kaizen Tower: please hold at the patrol point near the elevator. Runway zero nine is clear.")
    # The hidden trigger is wide, but doesn't reach the runway. The marker's own ring stays small, because the HUD draws it.
    story.reach("Patrol", "PATROL POINT", PATROL, 1500, [])
    story.reach("Patrol trigger", "", PATROL, 5000,
                ["End patrol", "Spawn Sabers", "Spawn ferries", "Say ferries", "Start evening", "Storm comes"], hidden=True)
    story.weather("Storm comes", 10, weather=0.8)  # no more wind than before, because three transports have to land
    story.stop("End patrol", "Patrol")
    story.fly("Spawn Sabers", BOSCALI, WINGMEN)
    ferries = story.fly("Spawn ferries", BOSCALI, FERRIES)
    story.say("Say ferries", "Kaizen Tower: Ferry flight, radar contact, west of the field. Runway zero nine.")
    story.start("Start evening", "Join", "Shoot the ferries", "Destroy the airport", "Home free", "Fulcrums delay",
                "Raid 1 delay", "Raid 2 delay")
    story.join("Join", "TRANSPORT", ferries, [])

    # Primeva's goals also show its pilots where to go.
    story.lose("Shoot the ferries", "Shoot down the transports", ferries, 0.6, ["Say ferries lost", "Primeva wins"])
    story.say("Say ferries lost", "Kaizen Tower: that's two transports gone. There isn't room for everybody now.")
    story.lose("Destroy the airport", "Destroy the airport", [name for name, *_ in AIRPORT], TOO_MANY, ["Say airport lost", "Primeva wins"])
    story.say("Say airport lost", "Kaizen Tower: the power's out and the radar's gone. We have to close the field.")
    story.end("Primeva wins", 17)

    # The transports.
    story.wait("Home free", HOME_FREE, ["End escort", "Say home free", "Start landing"])
    story.stop("End escort", "Join", "Shoot the ferries")
    story.say("Say home free", "Ferry One: we have the runway in sight. Thanks for the escort.")
    story.start("Start landing", "Boarding", "Evening over")
    story.wait("Boarding", LANDING, ["Say boarding"])
    story.say("Say boarding", "Kaizen Tower: they're boarding now. It's going to take a while.")
    story.wait("Fulcrums delay", FULCRUMS_DELAY, ["Spawn Fulcrums", "Say Fulcrums", "Fight Fulcrums"])
    fulcrums = story.fly("Spawn Fulcrums", PRIMEVA, FULCRUMS)
    story.say("Say Fulcrums", "Saber 2: with you. Two MiG-29s from the north-west, going for the transports.")
    story.start("Fight Fulcrums", "Fulcrums")
    story.kill("Fulcrums", "MIG-29", fulcrums, [])

    # The raids on the airport. One that takes too long counts as over, so that the evening goes on.
    for number, title, delay, flights, message, down in (
            (1, "BOMBERS", RAID_1_DELAY, RAID_1, "Kaizen Tower: two large aircraft, east, high, with fighters. They're coming straight at us.",
             "Kaizen Tower: the bombers are gone. Thank you. We're still boarding."),
            (2, "ATTACK JETS", RAID_2_DELAY, RAID_2, "Saber 3: three Brawlers, south, down low. They're in between the towers!",
             "Kaizen Tower: I think that was the last of them. There's nothing else on radar.")):
        raid = f"Raid {number}"
        story.wait(f"{raid} delay", delay, [f"Spawn {raid}", f"Say {raid}", f"Fight {raid}"])
        names = story.fly(f"Spawn {raid}", PRIMEVA, flights)
        story.say(f"Say {raid}", message)
        story.start(f"Fight {raid}", f"{raid} down", f"{raid} limit")
        story.kill(f"{raid} down", title, [name for name in names if name not in ESCORTS],
                   [f"End {raid}", f"Say {raid} down", f"Count {raid}"])
        story.wait(f"{raid} limit", RAID_LIMIT, [f"End {raid}", f"Count {raid}"])
        story.stop(f"End {raid}", f"{raid} down", f"{raid} limit")
        story.start(f"Count {raid}", f"{raid} over", "Evening over")
        story.wait(f"{raid} over", 0, [])
        story.say(f"Say {raid} down", down)

    # The last guests, when everything else is done.
    story.after("Evening over", ["Raid 1 over", "Raid 2 over", "Boarding"], ["Start pause"])
    story.start("Start pause", "Pause")
    story.wait("Pause", PAUSE, ["Say aces", "Call aces"])
    story.say("Say aces", "Kaizen Tower: two more, very fast. They're calling you on the open frequency.")
    story.start("Call aces", "Ace down: Heads", "Ace down: Tails", "Aces: Even Odds")
    for callsign in ("Heads", "Tails"):
        story.ace_down(callsign, [])  # for the radio only
    story.aces("Even Odds", ["End evening", "Say aces gone", "Last words"])
    story.stop("End evening", "Destroy the airport")
    story.say("Say aces gone", "Kaizen Tower: nothing on radar. Ferry flight, cleared for takeoff.")
    story.start("Last words", "Farewell")
    story.wait("Farewell", 22, ["Say won", "Boscali wins"])
    story.say("Say won", "Ferry One: we're airborne, everybody's aboard, and the controller's up front with us. Thank you.")
    story.end("Boscali wins", 28)

    view = {"Position": vec(-900, 90, 9500), "Rotation": parts.heading(150)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Kaizen Strip 1": (BOSCALI, "Kaizen International"), "Kaizen Strip 3": (PRIMEVA, "PALA Float")}
    return parts.mission(
        "bs.kaizen", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(KAIZEN, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 17.5, "weatherIntensity": 0.3, "cloudAltitude": 3200.0,
                     "windSpeed": 2.0, "windHeading": 90.0},
        aircraft=story.aircraft, ships=ships, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
