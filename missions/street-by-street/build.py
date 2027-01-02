#!/usr/bin/env python3
"""Writes the "Modpack Street by Street" mission.

Usage: python missions/street-by-street/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import math
import sys
from pathlib import Path

sys.path[:0] = [str(Path(__file__).resolve().parent.parent), str(Path(__file__).resolve().parent)]
import parts
import streets
from parts import BOSCALI, KAIZEN, KAIZEN_FIELDS, LAND, NEUTRAL, PRIMEVA, Story, mobile, override, vec

OUT = Path(__file__).parent / "Modpack Street by Street"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "AH16N_LittleOwl": ["AGM1_quad", "AGM1_quad", "LB_GAU19_L", "LB_GAU19_R", "RocketPod1_single", "RocketPod1_single", None],
    "RafaleM_AC8": ["autocannon_27mm_internal", "RafaleM_S_AGM_heavy_single", "RafaleM_S_AAM1_single", "RafaleM_S_AAM2_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "SAH24_WildVepr": ["SAH24_Gun30", None, "RocketPod1_triple", "RocketPod1_triple", "ATGM1_quad", "ATGM1_quad",
                       "IRMS1_double", "IRMS1_double", "IRMS1_single", "IRMS1_single"],
    "CAS1": ["gun_ammo_35mm_720", None, None, None, "AGM_heavyx2", "AGM1_triple", "AAM3_double", "AAM3_double"],
    "mig29_Fulcrum": ["mig29_gsh301_internal", None, "mig29_R27R_single", None, "mig29_R73_outer", "mig29_cmpod_flares",
                      "TailHook_Multirole1"],
}

# ---------------------------------------------------------------- the city, from west to east
# name -> who holds it at the start, (x, z), how far it reaches. The middles are junctions, so vehicles can drive there. No two touch.

DISTRICTS = {
    "Westgate": (BOSCALI, (-4059, 0), 450),
    "Meridian": (BOSCALI, (-2779, 0), 450),
    "Glassworks": (BOSCALI, (-1323, 571), 400),
    "Orchard Row": (BOSCALI, (-1305, -547), 400),
    "North Dock": (NEUTRAL, (1, 351), 300),
    "South Dock": (NEUTRAL, (1, -349), 300),
    "Exchange": (PRIMEVA, (1323, 571), 400),
    "Stadium": (PRIMEVA, (1305, -547), 400),
    "Lanterns": (PRIMEVA, (2779, 0), 450),
    "Eastgate": (PRIMEVA, (4059, 0), 450),
}
HOME = {BOSCALI: "Westgate", PRIMEVA: "Eastgate"}  # who loses it has lost
DOCKS = ["North Dock", "South Dock"]
DEFENCE = 200  # a district falls after this many seconds divided by the strength of whoever is in it

# ---------------------------------------------------------------- the forces
# A wave is the same for both sides: a third comes in on the northern streets, a third in the middle, a third in the south.

KINDS = {  # kind -> what it is on each side. Each side's own arsenal.
    "heavy tank": {BOSCALI: "TankPack_M1A2", PRIMEVA: "TankPack_T90M"},
    "tank": {BOSCALI: "MBT", PRIMEVA: "MBT1"},
    "fighting vehicle": {BOSCALI: "AFV8_IFV", PRIMEVA: "Linebreaker_IFV"},
    "carrier": {BOSCALI: "AFV8_APC", PRIMEVA: "Linebreaker_APC"},
    "gun": {BOSCALI: "SPAAG2", PRIMEVA: "cwsp_Shilka"},
    "missiles": {BOSCALI: "AFV8_SAM", PRIMEVA: "Linebreaker_SAM"},
}
STRENGTH = {"carrier": 3, "fighting vehicle": 2}  # towards taking a district. Everything else counts as 1.
COLUMN = ["heavy tank", "fighting vehicle", "tank", "fighting vehicle", "carrier"]  # from the front to the rear
LAST = {"north": "gun", "middle": "heavy tank", "south": "missiles"}  # the column's sixth vehicle
GARRISON = ["tank", "fighting vehicle", "gun"]  # they stay in their district
WAVES = 7
BESIDE = 6  # metres from the middle of the avenue for a garrison, so that the columns get past
APART = 18  # metres between two vehicles

SPENT = 0.6  # of a wave. Then the next one sets out.
LATE = 480  # seconds after which it sets out anyway
ON_THE_WAY = 45  # seconds from the order until it appears

# ---------------------------------------------------------------- flights: seconds from the start, side, title, flights
# A flight: name, key, (x, height, z), heading, speed.

OWLS = [("Owl 1", "AH16N_LittleOwl", (-9000, 250, 900), 90, 45), ("Owl 2", "AH16N_LittleOwl", (-9200, 270, 750), 90, 45)]
OWLS_2 = [("Owl 3", "AH16N_LittleOwl", (-9000, 250, -900), 90, 45), ("Owl 4", "AH16N_LittleOwl", (-9200, 270, -750), 90, 45)]
SABERS = [("Saber 2", "RafaleM_AC8", (-30000, 2500, 2000), 90, 230), ("Saber 3", "RafaleM_AC8", (-30500, 2600, 1000), 90, 230)]
VEPRS = [("Wild Vepr 1", "SAH24_WildVepr", (10500, 250, -900), 270, 60), ("Wild Vepr 2", "SAH24_WildVepr", (10700, 270, -750), 270, 60)]
VEPRS_2 = [("Wild Vepr 3", "SAH24_WildVepr", (10500, 250, 900), 270, 60), ("Wild Vepr 4", "SAH24_WildVepr", (10700, 270, 750), 270, 60)]
BRAWLERS = [("Brawler 1", "CAS1", (34000, 1200, -3000), 270, 180), ("Brawler 2", "CAS1", (34500, 1300, -3600), 270, 180)]
FULCRUMS = [("Fulcrum 1", "mig29_Fulcrum", (42000, 4500, 8000), 262, 240), ("Fulcrum 2", "mig29_Fulcrum", (42000, 4700, 6500), 262, 240)]
FULCRUMS_2 = [("Fulcrum 3", "mig29_Fulcrum", (42000, 4500, -8000), 278, 240), ("Fulcrum 4", "mig29_Fulcrum", (42000, 4700, -6500), 278, 240)]

FLIGHTS = [
    (150, BOSCALI, "Owls", OWLS, "Owl One: two Little Owls, coming in over Westgate. Where do you need us?"),
    (330, PRIMEVA, "Veprs", VEPRS, "Anvil One: two helicopters south of Eastgate, low. Wild Veprs."),
    (600, PRIMEVA, "Fulcrums", FULCRUMS, "City Command: two MiG-29s, east, forty kilometres, for anyone up there."),
    (840, BOSCALI, "Sabers", SABERS, "Saber Two: with you from the west. Two Rafales, bombs and missiles."),
    (1080, PRIMEVA, "Brawlers", BRAWLERS, "City Command: two Brawlers from the east. Columns, watch the sky."),
    (1380, BOSCALI, "Owls again", OWLS_2, "Owl Three: second pair, coming in over Westgate, south side."),
    (1560, PRIMEVA, "Veprs again", VEPRS_2, "Anvil Two: more Wild Veprs, north side of Eastgate this time."),
    (1920, PRIMEVA, "Fulcrums again", FULCRUMS_2, "City Command: two more MiG-29s, south-east."),
]

LAST_PUSH = 2700  # seconds from the start. From then on, whoever holds both docks wins.
TOO_LATE = 900  # seconds from then on. If nobody does, Primeva keeps the city.

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 1.5, 80  # money in millions, for weapons
FREE = """
AttackHelo1 AH16N_LittleOwl OH58D_Kiowa AH31_Kukri BS_RH68Sparrowhawk COIN Aryx_PropAttacker1 CAS1 A10E_Thunderbolt KY_A-6
Aryx_LightFighter1 Fighter1 RafaleM_AC8 F15E_StrikeEagle F35A_Vector2080 EW1
""".split()
LATER = "EA36_AC8 Aryx_F22E_StrikeRaptor".split()  # free from rank 5
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

DESCRIPTION = """Noon over Kaizen, under a grey sky. The last people left the city weeks ago. Primeva holds the eastern half, Boscali \
the western half, and two armoured columns are about to meet at the foot of the elevator.

The city has ten districts on five islands, joined by bridges. Both sides send seven waves of eighteen vehicles through the streets, \
and each goes for the nearest district it doesn't hold. A district falls to whoever has more vehicles in it, and it can be taken back.

Help your columns from the air. Open the way at the docks, hold the bridges, stop the helicopters. Take Eastgate, Primeva's last \
district, and the city is yours. If Westgate falls, it's lost.

After forty-five minutes, whoever holds both docks wins. If nobody does within another quarter of an hour, Primeva keeps the city.

Fly from Republic Field, or Republic Float with a helicopter, twelve kilometres west of the city. Every column brings guns and \
missiles against aircraft, and the towers hide you as well as them. You can fly again after being shot down."""


def base(district):
    """The airbase as which the game knows a district."""
    return f"City {district}"


def build():
    story = Story(LOADOUTS)
    network = streets.read()
    vehicles, guarded = [], []

    def place(side, name, kind, spot, degrees, hold=False):
        key = KINDS[kind][side]
        x, ground, z = spot
        vehicles.append(mobile(key, side, name, (x, round(ground + LAND["vehicles"][key], 1), z), degrees)
                        | {"holdPosition": hold, "skill": 0.6, "CaptureStrength": override(STRENGTH.get(kind, 1)),
                           "CaptureDefense": override(0)})
        return name

    def wave(side, number):
        """Places a wave on the streets of its side's outer island, the first one an island further in, and returns its names."""
        west = side == BOSCALI
        outer = (2330, 3330) if number == 1 else (3660, 4560)
        rows = {"north": (200, 700), "middle": (-170, 170), "south": (-700, -200)}
        names = []
        for row, (low, high) in rows.items():
            # Two lines behind each other, used in turn, so that a wave doesn't appear on top of a vehicle that got stuck.
            spare = len(COLUMN) + 1 if number > 1 and number % 2 else 0
            spots = streets.line_up(
                network, len(COLUMN) + 1 + spare, APART, east=west,
                where=lambda x, z: (x < 0) == west and outer[0] < abs(x) < outer[1] and low < z < high,
                first=lambda x, z: abs(x), taken=guarded)[spare:]
            names += [place(side, f"{side} wave {number} {row} {place_in_line}", kind, spot, degrees)
                      for place_in_line, (kind, (spot, degrees)) in enumerate(zip(COLUMN + [LAST[row]], spots), 1)]
        return names

    def garrison(district):
        side, (x, z), _ = DISTRICTS[district]
        spots = streets.line_up(network, len(GARRISON), 60, east=side == BOSCALI, where=lambda px, pz: math.dist((px, pz), (x, z)) < 220,
                                first=lambda px, pz: abs(px))
        for kind, (spot, degrees) in zip(GARRISON, spots):
            guarded.append(spot)
            px, ground, pz = spot
            place(side, f"{district} {kind}", kind, (px, ground, pz + BESIDE if pz == 0 else pz), degrees, hold=True)

    for district, (side, *_) in DISTRICTS.items():
        if side != NEUTRAL:
            garrison(district)

    # Each side goes for all ten districts. The game sends a vehicle to the nearest one that its side doesn't hold, also after one is lost.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "City", "City for Primeva", "Take Eastgate", "Take Westgate", "Last push",
                *(f"{side} wave 1 {end}" for side in HOME for end in ("spent", "late")),
                *(f"{title} delay" for _, _, title, *_ in FLIGHTS),
                *(f"{side} takes {district}" for side in HOME for district, (holder, *_) in DISTRICTS.items()
                  if holder != side and district not in HOME.values()))
    story.wait("Brief 1", 5, ["Say brief 1"])
    story.say("Say brief 1", "City Command: both columns are moving. First contact at the docks in about four minutes.")
    story.wait("Brief 2", 25, ["Say brief 2"])
    story.say("Say brief 2", "Anvil One: Anvil's crossing from Meridian now. We'll take North Dock first if it's empty.")
    story.take("City", [base(name) for name in DISTRICTS], [], title="TAKE THE CITY")
    story.take("City for Primeva", [base(name) for name in DISTRICTS], [], side=PRIMEVA)
    story.take("Take Eastgate", base(HOME[PRIMEVA]), ["Say won", "Boscali wins"])
    story.take("Take Westgate", base(HOME[BOSCALI]), ["Say lost", "Primeva wins"], side=PRIMEVA)
    story.say("Say won", "Anvil One: Eastgate is ours. They're leaving over the eastern bridges. Thanks for the help up there.")
    story.say("Say lost", "City Command: Westgate is gone. All columns, get out across the water. We can't hold this.")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)

    # What the radio says when a district changes hands for the first time.
    for side, district, message in (
            (BOSCALI, "North Dock", "Anvil One: we're in North Dock. It's ours."),
            (BOSCALI, "South Dock", "Anvil Two: South Dock taken. Moving on."),
            (BOSCALI, "Exchange", "Anvil One: Exchange is clear. We can see the bridge to Lanterns."),
            (BOSCALI, "Stadium", "Anvil Two: that's Stadium. Lost a few on the way in."),
            (BOSCALI, "Lanterns", "Anvil One: Lanterns is ours. One more bridge, then Eastgate."),
            (PRIMEVA, "North Dock", "City Command: Primeva has North Dock."),
            (PRIMEVA, "South Dock", "City Command: South Dock is theirs."),
            (PRIMEVA, "Glassworks", "City Command: we've lost Glassworks. They're on our side of the elevator now."),
            (PRIMEVA, "Orchard Row", "Anvil Two: pulling out of Orchard Row, too many of them."),
            (PRIMEVA, "Meridian", "City Command: Meridian is gone. There's only Westgate behind it. Anyone with bombs left, hit the bridges.")):
        story.take(f"{side} takes {district}", base(district), [f"Say {side} takes {district}"], side=side)
        story.say(f"Say {side} takes {district}", message)

    # The waves. The next one comes when enough of the last is gone, or after a while.
    for side in HOME:
        for number in range(1, WAVES + 1):
            this, following = f"{side} wave {number}", f"{side} wave {number + 1}"
            names = wave(side, number)
            if number > 1:
                story.wait(f"{this} on the way", ON_THE_WAY, [f"Spawn {this}", f"Watch {this}", *([f"Say {this}"] if side == BOSCALI else [])])
                story.appear(f"Spawn {this}", names)
                story.start(f"Watch {this}", *([f"{this} spent", f"{this} late"] if number < WAVES else []))
            if number < WAVES:
                story.spent(f"{this} spent", names, SPENT, [f"Send {following}"])
                story.wait(f"{this} late", LATE, [f"Send {following}"])
                story.start(f"Send {following}", f"{following} on the way")
    for number, message in enumerate((
            "City Command: second column is leaving Westgate.",
            "City Command: third column on its way. Keep the middle bridge open for them.",
            "City Command: column four, leaving now.",
            "City Command: number five is rolling. We have two more after this.",
            "City Command: column six, out of Westgate.",
            "City Command: that's the last column. There's nobody left to send."), 2):
        story.say(f"Say {BOSCALI} wave {number}", message)

    for delay, side, title, flights, message in FLIGHTS:
        story.wait(f"{title} delay", delay, [f"Spawn {title}", f"Say {title}"])
        story.fly(f"Spawn {title}", side, flights)
        story.say(f"Say {title}", message)

    # The end, if neither home has fallen.
    story.wait("Last push", LAST_PUSH, ["Say last push", "Start last push"])
    story.say("Say last push", "City Command: this can't go on. Take both docks and hold them, and we call it a day.")
    story.start("Start last push", "Hold the docks", "Primeva holds the docks", "Too late")
    story.take("Hold the docks", [base(name) for name in DOCKS], ["Say docks", "Boscali wins"], title="BOTH DOCKS")
    story.take("Primeva holds the docks", [base(name) for name in DOCKS], ["Say docks lost", "Primeva wins"], side=PRIMEVA)
    story.wait("Too late", TOO_LATE, ["Say docks lost", "Primeva wins"], side=PRIMEVA)
    story.say("Say docks", "City Command: both docks are ours, and they're asking to talk. All units, hold where you are.")
    story.say("Say docks lost", "City Command: we don't have the docks. All columns, back to Westgate. We're leaving.")

    view = {"Position": vec(-5600, 420, -900), "Rotation": parts.heading(80)}
    # Primeva needs bases: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Kaizen Strip 2": (BOSCALI, "Republic Float"), "Kaizen Strip 5": (BOSCALI, "Republic Field"),
             "Kaizen Strip 3": (PRIMEVA, "PALA Float"), "Kaizen Strip 6": (PRIMEVA, "PALA Field")}
    return parts.mission(
        "bs.kaizen", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(KAIZEN | KAIZEN_FIELDS, bases) + [
            parts.district(base(name), name, side, (x, streets.height(network, x, z), z), reach, DEFENCE)
            for name, (side, (x, z), reach) in DISTRICTS.items()],
        # Wrecks lie in the way, so each is gone after four minutes.
        settings=parts.story_settings(START_RANK, RANK_SPEED) | {"wrecksDecayTime": 4.0},
        environment={"timeOfDay": 12.5, "weatherIntensity": 0.55, "cloudAltitude": 2600.0, "windSpeed": 3.0, "windHeading": 90.0},
        aircraft=story.aircraft, vehicles=vehicles, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
