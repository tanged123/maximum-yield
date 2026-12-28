#!/usr/bin/env python3
"""Writes the "Modpack Landfall" mission.

Usage: python missions/landfall/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, LAND, MARISOL, PRIMEVA, SHIPS, Story, building, driving, mobile, override, vec

OUT = Path(__file__).parent / "Modpack Landfall"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", "RafaleM_S_AGM_heavy_single", "RafaleM_S_AAM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "CAS1": ["gun_ammo_35mm_720", None, None, None, "AGM_heavyx2", "AGM1_triple", "AAM3_double", "AAM3_double"],
    "SAH24_WildVepr": ["SAH24_Gun30", None, "RocketPod1_triple", "RocketPod1_triple", "ATGM1_quad", "ATGM1_quad",
                       "IRMS1_double", "IRMS1_double", "IRMS1_single", "IRMS1_single"],
    "Su33_FlankerD": ["Su33_30MM_AUTOCANNON", None, "Su33_AAM2_single", None, "Su33_AAM2_single", "Su33_AAM1_single",
                      "Su33_AAM1_single", "Su33_AAM3_single", "TailHook_Multirole1"],
}

# ---------------------------------------------------------------- the sea: name, key, (x, z), heading

CARRIER = "BDFS Resolute"
FLEET = [(CARRIER, "Aryx_Supercarrier1", (-6000, -30000), 315),
         ("BDFS Takanami", "Takanami_DD", (-7500, -29000), 315),
         ("BDFS Mogami", "Mogami_FFG", (-5000, -28200), 315)]
# They appear once the coastal guns are silent: name, start, and the place off the beach where they stop.
BOATS = [("Landing craft 1", (-24000, -4600), (-28900, -4700)), ("Landing craft 2", (-24000, -5000), (-29000, -5000)),
         ("Landing craft 3", (-24000, -5400), (-28950, -5300)), ("Landing craft 4", (-24000, -5800), (-28850, -5600))]
LANDING_CRAFT_HEIGHT = 5  # as in the missions of the game
MISSILE_BOATS = [("Missile boat 1", (-26800, 3400), (-27000, -3500)), ("Missile boat 2", (-26200, 3000), (-26200, -2500))]

# ---------------------------------------------------------------- the land: key, (x, height of the ground, z), heading
# The map's data give the heights. All of this stands on level ground, away from the runways and taxiways.

GUNS = [("Coastal gun 1", (-29720, 1.9, -5820), 90), ("Coastal gun 2", (-30150, 1.0, -4350), 60)]
GARRISON = [("cwsp_Osa", (-30700, 1.8, -4600), 60), ("SPAAG2", (-29900, 1.4, -4900), 90),
            ("SPAAG2", (-29780, 1.7, -6150), 120), ("Linebreaker_IFV", (-30050, 1.9, -5900), 90)]
MARINES = [("MBT", (-29800, 1.0, -5000), 250), ("MBT", (-29720, 1.4, -5240), 250),
           ("AFV8_IFV", (-29760, 1.1, -5120), 250), ("AFV8_IFV", (-29900, 1.9, -5080), 250),
           ("AFV8_SAM", (-29860, 1.9, -5200), 250), ("AFV8_SAM", (-29820, 1.9, -5320), 250)]
LANDING_STRENGTH = 10  # of each landed vehicle. The strip falls within seconds, whatever its own defence.

TARGETS = [("Ammunition store 1", "ammoDump", (-37500, 9.3, 11900), 10), ("Ammunition store 2", "ammoDump", (-37500, 9.3, 12050), 10),
           ("Ammunition store 3", "ammoDump", (-37500, 9.3, 12200), 10), ("Fuel tank 1", "storageTank", (-37560, 9.3, 10700), 10),
           ("Fuel tank 2", "storageTank", (-37560, 9.3, 10800), 10), ("Brava radar", "radarStation1", (-37520, 9.3, 11500), 10)]
ENOUGH = 0.8  # of the targets. One may be left standing.
# They appear when the strike begins. Before that they would reach as far as Cayo Largo.
BRAVA_GUARD = [("cwsp_Buk", (-37500, 9.3, 10400), 150), ("cwsp_Osa", (-37480, 9.3, 12500), 60),
               ("cwsp_Strela10", (-39000, 14.2, 11300), 200), ("cwsp_Shilka", (-37600, 9.3, 11300), 150)]

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

MEETING = (-19000, 1500, -15000)
WINGMEN = [("Saber 2", "RafaleM_AC8", (-14000, 1700, -20000), 315, 230), ("Saber 3", "RafaleM_AC8", (-12800, 1700, -20600), 315, 230)]
GUNSHIPS = [("Wild Vepr 1", "SAH24_WildVepr", (-28500, 120, 7500), 188, 70), ("Wild Vepr 2", "SAH24_WildVepr", (-28350, 130, 7800), 188, 70)]
BRAWLERS = [("Brawler 1", "CAS1", (-41000, 900, 30000), 162, 180), ("Brawler 2", "CAS1", (-40000, 900, 30500), 162, 180)]
FLANKERS = [("Flanker 1", "Su33_FlankerD", (-60000, 5000, 20000), 110, 240), ("Flanker 2", "Su33_FlankerD", (-60000, 5000, 18000), 110, 240)]

GUNS_LIMIT, GUNS_WARNING = 1800, 1200  # seconds from the start for the coastal guns
MISSILE_BOATS_DELAY, CROSSING = 60, 420  # seconds from the go. The craft need about 50 km/h to be there in time.
GUNSHIPS_DELAY, BRAWLERS_DELAY, HOLD = 40, 180, 420  # seconds from the moment the strip is ours

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 1.5, 70  # money in millions, for weapons
# Free at the starting rank. The last line needs a long runway, so it flies from Marisol Main only.
FREE = """
Aryx_PropAttacker1 AttackHelo1 QuadVTOL1 CAS1 SuperBuccaneerS1A_Local Aryx_LightFighter1 RafaleM_AC8 Su33_FlankerD
JP_FS20_CTOL SmallFighter1 Multirole1 ASFX_ShindenII EW1
F15E_StrikeEagle F35A_Vector2080 A55BEvictor_Local PB22Trident
""".split()
LATER = "EA36_AC8 Aryx_Interceptor1".split()  # free from rank 5
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

DESCRIPTION = """The Marisol Islands. Four landing craft wait behind the horizon, and two coastal guns on Cayo Largo keep \
them there.

First: silence both guns within thirty minutes, and as much of the garrison as you can. Two Rafales meet you on the way.

Then the landing craft go in. Keep the missile boats off them: if three of the four sink, the landing has failed. The \
marines take the gravel strip in the middle of the island, and you can land there for weapons and fuel.

Hold it for seven minutes against gunships and attack jets. Then strike Isla Brava, eighteen kilometres to the north-west: \
five of the six targets beside its runway, under fresh air defences and two Su-33s.

Fly from the carrier Resolute. The F-15E, F-35A, A-55B and PB-22 need a long runway and are at Marisol Main, far to the \
east. Helicopters, jump jets and light aircraft can use Cayo Largo. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS)

    def on_ground(kind, key, position):
        x, ground, z = position
        return x, round(ground + LAND[kind][key], 1), z

    def station(side, prefix, units, strength=0):
        """Places vehicles and returns their names. Without strength they don't count for who holds an airbase."""
        names = [f"{prefix} {number}" for number in range(1, len(units) + 1)]
        vehicles.extend(mobile(key, side, name, on_ground("vehicles", key, position), degrees)
                        | {"CaptureStrength": override(strength)} for name, (key, position, degrees) in zip(names, units))
        return names

    def sailing(key, side, height, boats, degrees):
        """Ships that set off as soon as they appear, and stay where they arrive."""
        ships.extend(driving(key, side, name, (x, height, z), degrees, to=(to_x, height, to_z)) | {"holdPosition": True}
                     for name, (x, z), (to_x, to_z) in boats)
        return [name for name, *_ in boats]

    ships = [mobile(key, BOSCALI, name, (x, SHIPS[key], z), degrees) for name, key, (x, z), degrees in FLEET]
    vehicles, buildings = [], []
    boats = sailing("LandingCraft1", BOSCALI, LANDING_CRAFT_HEIGHT, BOATS, 270)
    missile_boats = sailing("Type022E_PB", PRIMEVA, SHIPS["Type022E_PB"], MISSILE_BOATS, 175)
    station(PRIMEVA, "Cayo garrison", GARRISON)
    marines = station(BOSCALI, "Marines", MARINES, LANDING_STRENGTH)
    brava_guard = station(PRIMEVA, "Brava guard", BRAVA_GUARD)
    gun = "Emplacement_203mmCoastalGun"
    buildings += [building(gun, PRIMEVA, name, on_ground("buildings", gun, position), degrees) | {"CaptureStrength": override(0)}
                  for name, position, degrees in GUNS]
    buildings += [building(key, PRIMEVA, name, on_ground("buildings", key, position), degrees)
                  for name, key, position, degrees in TARGETS]

    # Start: the guns.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Brief 3", "Meeting", "Meeting trigger", "Guns", "Guns warning", "Guns limit",
                "Sink Resolute")
    story.lose("Sink Resolute", "Sink the carrier", [CARRIER], 1.0, ["Say sunk", "Primeva wins"])
    story.say("Say sunk", "Varga: Resolute is lost. Turn the boats around. We go home, those of us who can.")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Varga: four landing craft, sixty marines, and two guns on Cayo Largo that can sink them all.")
    story.wait("Brief 2", 18, ["Say brief 2"])
    story.say("Say brief 2", "Varga: silence the guns within thirty minutes. Then I send the boats.")
    story.wait("Brief 3", 32, ["Say brief 3"])
    story.say("Say brief 3", "Varga: Saber flight will meet you north-west of the ship.")
    story.reach("Meeting", "MEETING POINT", MEETING, 1500, [])
    story.reach("Meeting trigger", "", MEETING, 6000, ["End meeting", "Spawn Sabers", "Say Sabers"], hidden=True)
    story.stop("End meeting", "Meeting", "Meeting trigger")
    story.fly("Spawn Sabers", BOSCALI, WINGMEN)
    story.say("Say Sabers", "Saber 2: with you. The island's the flat green thing with the guns on it.")
    story.wait("Guns warning", GUNS_WARNING, ["Say guns warning"])
    story.say("Say guns warning", "Varga: ten minutes. The tide will not wait, and neither will their aircraft.")
    # The limits belong to Primeva, so when one runs out, Primeva wins.
    story.wait("Guns limit", GUNS_LIMIT, ["Say too late", "Primeva wins"], side=PRIMEVA)
    story.say("Say too late", "Varga: the tide is gone and the guns still fire. I am turning the boats around.")
    story.end("Primeva wins", 16)

    # The crossing.
    story.kill("Guns", "COASTAL GUNS", [name for name, *_ in GUNS],
               ["End guns", "Spawn boats", "Say boats", "Start crossing"])
    story.stop("End guns", "Meeting", "Guns warning", "Guns limit")
    story.appear("Spawn boats", boats)
    story.say("Say boats", "Varga: both guns are silent! All boats, go. Seven minutes to the beach. Keep them alive.")
    story.start("Start crossing", "Missile boats delay", "Crossing", "Sink the boats")
    story.lose("Sink the boats", "Sink the landing craft", boats, 0.75, ["Say boats lost", "Primeva wins"])
    story.say("Say boats lost", "Varga: three boats are gone. Bring back the last one. It's over.")
    story.wait("Missile boats delay", MISSILE_BOATS_DELAY, ["Spawn missile boats", "Say missile boats", "Fight missile boats"])
    story.appear("Spawn missile boats", missile_boats)
    story.say("Say missile boats", "Saber 3: two missile boats, coming south from Isla Brava. They're after the landing craft!")
    story.start("Fight missile boats", "Missile boats")
    story.kill("Missile boats", "MISSILE BOATS", missile_boats, ["Say missile boats down"])
    story.say("Say missile boats down", "Varga: both missile boats are gone. My coxswains send their regards.")

    # The landing. The marines appear on the beach when the craft should have arrived.
    story.wait("Crossing", CROSSING, ["End crossing", "Land marines", "Say ashore", "Start landing"])
    story.stop("End crossing", "Sink the boats")
    story.appear("Land marines", marines)
    story.say("Say ashore", "Marines: we're ashore! Moving on the strip.")
    story.start("Start landing", "Take the strip", "Wipe out the marines")
    story.lose("Wipe out the marines", "Destroy the marines", marines, 0.8, ["Say marines lost", "Primeva wins"])
    story.say("Say marines lost", "Varga: the beach is silent. We have lost them. Come home, pilot.")
    story.take("Take the strip", "Marisol Islands Strip 4", ["Say taken", "Start hold"], title="CAYO LARGO")
    story.say("Say taken", "Marines: Cayo Largo is ours. The strip's open, if you need fuel or missiles.")

    # The counterattack.
    story.start("Start hold", "Gunships delay", "Brawlers delay", "Hold")
    for name, title, delay, flights, message in (
            ("Gunships", "GUNSHIPS", GUNSHIPS_DELAY, GUNSHIPS, "Marines: helicopters from the north! Two Wild Veprs, low over the water!"),
            ("Brawlers", "ATTACK JETS", BRAWLERS_DELAY, BRAWLERS, "Saber 2: two Brawlers behind the helicopters, with missiles for the tanks.")):
        story.wait(f"{name} delay", delay, [f"Spawn {name}", f"Say {name}", f"Fight {name}"])
        names = story.fly(f"Spawn {name}", PRIMEVA, flights)
        story.say(f"Say {name}", message)
        story.start(f"Fight {name}", name)
        story.kill(name, title, names, [])
    story.wait("Hold", HOLD, ["End hold", "Say held", "Spawn guard", "Start strike"])
    story.stop("End hold", "Wipe out the marines")
    story.say("Say held", "Marines: they're falling back. We're staying. Go and give them a reason not to return.")

    # The strike on Isla Brava.
    story.appear("Spawn guard", brava_guard)
    story.start("Start strike", "Brief strike", "Isla Brava")
    story.wait("Brief strike", 14, ["Say strike", "Spawn Flankers"])
    story.say("Say strike", "Varga: now Isla Brava. Its stores, its fuel, its radar. They have brought up a Buk, so stay low.")
    story.fly("Spawn Flankers", PRIMEVA, FLANKERS)
    story.kill("Isla Brava", "ISLA BRAVA", [name for name, *_ in TARGETS], ["End all", "Say won", "Boscali wins"], share=ENOUGH)
    story.stop("End all", "Sink Resolute", "Brief strike")
    story.say("Say won", "Varga: Isla Brava is burning from end to end. That was their last airfield here. Come home, my friend.")
    story.end("Boscali wins", 24)

    view = {"Position": vec(-5600, 120, -30600), "Rotation": parts.heading(300)}
    bases = {"Marisol Islands Strip 1": (BOSCALI, "Marisol Main"), "Marisol Islands Strip 2": (PRIMEVA, "Isla Brava"),
             "Marisol Islands Strip 4": (PRIMEVA, "Cayo Largo")}
    return parts.mission(
        "bs.marisol", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(MARISOL, bases, capturable={"Marisol Islands Strip 4"}),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 6.8, "weatherIntensity": 0.2, "cloudAltitude": 2200.0, "windSpeed": 3.0,
                     "windHeading": 90.0},
        aircraft=story.aircraft, ships=ships, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
