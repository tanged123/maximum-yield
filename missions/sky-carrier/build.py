#!/usr/bin/env python3
"""Writes the "Modpack Sky Carrier" mission.

Usage: python missions/sky-carrier/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, LAND, PRIMEVA, Story, building, mobile, vec

OUT = Path(__file__).parent / "Modpack Sky Carrier"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "F15EX_MTD": ["gun_20mm_internal_500", "AAM2_single", None, None, "F15EX_AAM1_single", None, "F15EX_AAM3_single",
                  None],
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "mig29_Fulcrum": ["mig29_gsh301_internal", None, "mig29_R27R_single", None, "mig29_R73_outer", "mig29_cmpod_flares",
                      "TailHook_Multirole1"],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    "AC91_Palisade": [],  # Palisade Fixes gives it its own weapons and drones
}

# ---------------------------------------------------------------- the depot, on the ground that Bomber Intercept uses

DEPOT = (54300, 9.8, -29300)
# key, east, north. The carrier only fires at what Primeva has found, and it finds one group after another. That sets the
# pace: without defenders it destroys about one building a minute.
GROUPS = {
    "Tanks": [("storageTank", 120, 100), ("storageTank", 150, 100), ("storageTank", 120, 130), ("storageTank", 150, 130)],
    "Stores": [("ammoDump", -150, 0), ("ammunitionBunker", -150, 120), ("radarStation1", 250, 0)],
    "Works": [("factory_large", 0, 0), ("factory_large", 0, 150), ("factory_tall", 120, 0)],
}
FOUND = {"Tanks": 20, "Stores": 600, "Works": 1200}  # seconds after the carrier appears
GUARDS = [("RadarSAM1", -520, -660), ("SPAAG2", -600, -600), ("SPAAG1", 60, -150)]
TOO_MANY = 0.8  # of all ten buildings, so the depot can't fall before the last group is found

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

PATROL = (40000, 3000, -28000)  # where you meet your wingmen; getting near it starts the fight
WINGMEN = [("Lance 2", "F15EX_MTD", (46000, 3200, -27000), 270, 230),
           ("Lance 3", "F15EX_MTD", (46000, 3200, -29000), 270, 230)]
PICKET = [("Fulcrum 1", "mig29_Fulcrum", (-4000, 6000, -24000), 90, 250),
          ("Fulcrum 2", "mig29_Fulcrum", (-4000, 6000, -26000), 90, 250),
          ("Fulcrum 3", "mig29_Fulcrum", (-4000, 5000, -31000), 90, 250),
          ("Fulcrum 4", "mig29_Fulcrum", (-4000, 5000, -33000), 90, 250)]
SABERS = [("Saber 2", "RafaleM_AC8", (62000, 3500, -24000), 265, 240),
          ("Saber 3", "RafaleM_AC8", (62000, 3500, -26000), 265, 240)]
# It turns right, around a point 9.8 km to starboard, here (4000, -29000). So it stays 40 to 60 km from the depot, within
# reach of its AGM-99 (80 km), and 61 km or more from Ashwood Air Base, beyond its own air defence missiles (60 km).
CARRIER = [("Palisade", "AC91_Palisade", (4000, 4000, -19200), 90, 150)]
ESCORT = [("Felon 1", "Su57_Felon", (8000, 5000, -17500), 90, 240),
          ("Felon 2", "Su57_Felon", (8000, 5000, -21000), 90, 240)]

# On the test range it took about 30 friendly aircraft and eleven minutes to bring the first one down: it had launched all 48
# drones and fired 100 missiles. So help keeps coming, four aircraft at a time.
REINFORCEMENTS = [(240, "Dagger", "RafaleM_AC8"), (540, "Anvil", "F15EX_MTD"), (840, "Cobalt", "RafaleM_AC8"),
                  (1140, "Hammer", "F15EX_MTD"), (1440, "Flint", "RafaleM_AC8")]  # seconds after the carrier appears


def four(flight, key):
    return [(f"{flight} {number}", key, (62000 + 600 * (number % 2), 3500 + 150 * number, -22000 - 1500 * number), 265, 240)
            for number in range(1, 5)]


PICKET_LIMIT = 300  # seconds after which the carrier comes, even if somebody ran for home
WARNING, TIME_LIMIT = 1800, 2400  # seconds after the carrier appears
FALL = 70  # seconds from the kill to the last words. It took 40 from 1,700 metres, and you want to see it hit the sea.

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 2.0, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
F15EX_MTD RafaleM_AC8 JAS39E_Gripen Su33_FlankerD Su35S MiG31B Multirole1 ASFX_ShindenII Su57_Felon F35A_Vector2080
Aryx_F22E_StrikeRaptor Aryx_Interceptor1 AC7_YF23_BlackWidowII
""".split()
SUPERPLANES = ["ADF01_FALKEN"]  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE, 4) | dict.fromkeys(SUPERPLANES, 1)  # how many of each, for everyone together

DESCRIPTION = """Sunrise over the Ignus Archipelago. Primeva has put an aircraft carrier into the sky: the AC-91 Palisade, \
268 metres from wingtip to wingtip, with 48 drones in its hangars. It is on its way to the depot on Ashwood island, and \
without the depot Ashwood Air Base can't fight on.

Take a fighter from Ashwood Air Base and fly west to the patrol point. Two F-15EX join you there. Four MiG-29s come \
first, then the carrier. It stays about fifty kilometres west of the depot and fires from there.

Shoot down the Palisade before eight of the depot's ten buildings are gone. You have forty minutes.

Two Rafale Ms come with you, and every five minutes four more fighters arrive from Cliffline. Let them keep the drones busy.

It won't fall to one pass. Go for the engine housings on both sides of the hull: its missile launchers sit in them, and \
it can't stay up once five of its eight engines are out. Its missiles reach 60 kilometres and its lasers shoot down what \
comes in slowly, so fire many missiles at once, turn away and come back with more.

Bring medium-range missiles, as many as you can carry. At rank 7 there is an ADF-01 with a laser of its own. You can fly \
again after being shot down."""


def build():
    story = Story(LOADOUTS)
    depot = {"vehicles": [], "buildings": []}

    def place(make, into, key, east, north):
        name = f"Depot {len(depot['buildings']) + len(depot['vehicles']) + 1} {key}"
        depot[into].append(make(key, BOSCALI, name, (DEPOT[0] + east, DEPOT[1] + LAND[into][key], DEPOT[2] + north), 90))
        return name

    groups = {group: [place(building, "buildings", *entry) for entry in entries] for group, entries in GROUPS.items()}
    everything = [name for names in groups.values() for name in names]
    for entry in GUARDS:
        place(mobile, "vehicles", *entry)

    # Start: the briefing. Nothing happens until you reach the patrol point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Patrol", "Patrol trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Ashwood Control: radar has one contact in the west. It's the size of a ship, and it's at four thousand metres.")
    story.wait("Brief 2", 16, ["Say brief 2"])
    story.say("Say brief 2", "Ashwood Control: Lance flight is waiting at the patrol point. Join them and head west.")
    # The hidden trigger is wide. The marker's own ring stays small, because the game draws it on the HUD.
    story.reach("Patrol", "PATROL POINT", PATROL, 1500, [])
    story.reach("Patrol trigger", "", PATROL, 7000,
                ["End patrol", "Spawn Lances", "Spawn picket", "Say picket", "Fight picket"], hidden=True)
    story.stop("End patrol", "Patrol")

    # Light fighters first.
    story.fly("Spawn Lances", BOSCALI, WINGMEN)
    picket = story.fly("Spawn picket", PRIMEVA, PICKET)
    story.say("Say picket", "Lance 2: with you. Four MiG-29s, west, coming straight at us.")
    story.start("Fight picket", "Picket", "Picket limit")
    after_picket = ["End picket", "Start pause"]
    story.kill("Picket", "MIG-29", picket, after_picket)
    story.wait("Picket limit", PICKET_LIMIT, after_picket)
    story.stop("End picket", "Picket", "Picket limit")
    story.start("Start pause", "Pause")
    story.wait("Pause", 10, ["Spawn carrier", "Spawn Sabers", "Say carrier", "Fight carrier"])

    # Then the carrier. Its drones come out by themselves when somebody gets near it.
    carrier = story.fly("Spawn carrier", PRIMEVA, CARRIER, ESCORT)[0]
    story.fly("Spawn Sabers", BOSCALI, SABERS)
    story.say("Say carrier", "Lance 3: I see it. That's one aircraft? It's launching drones.")
    story.start("Fight carrier", "Carrier", "Destroy the depot", "Half the depot", "Hint", "Warning", "Too late",
                *(f"Find {group}" for group in groups), *(f"{flight} ready" for _, flight, _ in REINFORCEMENTS))
    story.kill("Carrier", "AC-91 PALISADE", [carrier], ["End fight", "Say down", "Start fall"])
    story.wait("Hint", 45, ["Say hint"])
    story.say("Say hint", "Ashwood Control: aim for the engine housings next to the hull. The missile launchers are in there too.")

    for after, flight, key in REINFORCEMENTS:
        story.wait(f"{flight} ready", after, [f"Spawn {flight}", f"Say {flight}"])
        story.fly(f"Spawn {flight}", BOSCALI, four(flight, key))
        story.say(f"Say {flight}", f"Ashwood Control: {flight} flight is on the way, four aircraft, passing north of the depot.")

    # What Primeva has found, its carrier fires at. These belong to Primeva, or they would tell the wrong side.
    for group, message in (("Tanks", "Ashwood Control: missiles in the air, heading for the fuel tanks!"),
                           ("Stores", "Ashwood Control: now they're firing at the ammunition and the radar."),
                           ("Works", "Ashwood Control: they've found the workshops. We can't lose those as well.")):
        story.wait(f"Find {group}", FOUND[group], [f"Reveal {group}", f"Say {group}"], side=PRIMEVA)
        story.reveal(f"Reveal {group}", groups[group])
        story.say(f"Say {group}", message)
    story.lose("Half the depot", "", everything, 0.5, ["Say half"])
    story.say("Say half", "Ashwood Control: half the depot is burning. How long until that thing comes down?")
    story.lose("Destroy the depot", "Destroy the depot", everything, TOO_MANY, ["Say depot lost", "Primeva wins"])
    story.say("Say depot lost", "Ashwood Control: the depot's gone. All aircraft, divert to Cliffline.")
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "Ashwood Control: there are landing ships behind it. Ten more minutes and they're in range of us.")
    story.wait("Too late", TIME_LIMIT, ["Say too late", "Primeva wins"], side=PRIMEVA)
    story.say("Say too late", "Ashwood Control: the landing ships are here, and it's still up there. We're leaving Ashwood.")
    story.end("Primeva wins", 10)

    story.stop("End fight", "Destroy the depot", "Half the depot", "Hint", "Warning", "Too late",
               *(f"Find {group}" for group in groups), *(f"{flight} ready" for _, flight, _ in REINFORCEMENTS))
    story.say("Say down", "Lance 2: it's going down! Get out from under it!")
    story.start("Start fall", "Fall")
    story.wait("Fall", FALL, ["Say won", "Boscali wins"])
    story.say("Say won", "Ashwood Control: the contact's gone from radar, and the depot still stands. Come home, all of you.")
    story.end("Boscali wins", 14)

    view = {"Position": vec(76800, 420, -31800), "Rotation": parts.heading(-60)}
    # Cliffline is out of the carrier's reach. Primeva needs a base: without one, the game makes its pilots eject when they
    # have nothing left to shoot at.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "NE Airbase": (BOSCALI, "Cliffline Airbase"), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 6.5, "weatherIntensity": 0.5, "cloudAltitude": 2500.0, "windSpeed": 4.0,
                     "windHeading": 90.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes, **depot)


if __name__ == "__main__":
    parts.write(OUT, build())
