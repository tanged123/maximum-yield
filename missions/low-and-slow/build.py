#!/usr/bin/env python3
"""Writes the "Modpack Low and Slow" mission.

Usage: python missions/low-and-slow/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, HEARTLAND, JPT_GROUND, PRIMEVA, SAM_PACK, Story, building, driving, mobile, pick, vec

OUT = Path(__file__).parent / "Modpack Low and Slow"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "AH16N_LittleOwl": ["AGM1_quad", "AGM1_quad", "LB_GAU19_L", "LB_GAU19_R", "RocketPod1_single", "RocketPod1_single",
                        None],
    "OH58D_Kiowa": ["Gunpod12.7mm", "AGM1_double_compact", "IRMS1_single", "IRMS1_single", "Kiowa_MMS"],
    "SAH24_WildVepr": ["SAH24_Gun30", None, "RocketPod1_triple", "RocketPod1_triple", "ATGM1_quad", "ATGM1_quad",
                       "IRMS1_double", "IRMS1_double", "IRMS1_single", "IRMS1_single"],
}

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 1, 1.5, 25  # money in millions, for weapons
# Free at the starting rank
FREE = """AttackHelo1 UtilityHelo1 AH16N_LittleOwl OH58D_Kiowa Aryx_LightHelicopter1 SAH10A_Adder VTOLTrainer1 COIN
Aryx_PropAttacker1 CI-41""".split()
FREE += [key for key in ("AH31_Kukri", "A10E_Thunderbolt") if key in parts.MODDED_AIRCRAFT]  # once they are installed
LATER = "SAH24_WildVepr BS_RH68Sparrowhawk QuadVTOL1 CAS1".split()  # free from rank 2, the VL-49 from rank 3
AIRCRAFT = dict.fromkeys(FREE + LATER, 4)  # how many of each, for everyone together

# ---------------------------------------------------------------- the ground: key, (x, height, z), heading
# The places are ones the game's own Escalation, Convoy Attack and Infiltration use, so the ground is level there.

HELIPORT = "Maris Heliport"
PAD = [("Helipad", (6631.1, 15.3, 9643.8), 354), ("VehicleDepot1", (6742.7, 15.1, 9760.0), 180),
       ("VehicleDepot1", (6676.4, 15.3, 9755.7), 180), ("ammoDump", (6542.9, 14.4, 9626.3), 180)]
GARRISON = [(pick(JPT_GROUND, "jp_afv8_dual30", "AFV8_IFV"), (8048.9, 12.5, 9857.9), 84),
            ("AFV8_APC", (6983.5, 13.0, 9765.5), 267),
            ("HLT-FT", (6556.3, 15.4, 9636.5), 196), ("HLT-M", (6557.5, 15.5, 9622.9), 206)]
LOST_AT = 0.75  # the heliport is overrun when this share of the garrison is gone

COLUMN_GOAL = (7356, 14, 9752)
COLUMN = [("MBT1", (13004.1, 140.0, -135.7), 352), ("Linebreaker_IFV", (13003.4, 140.3, -210.2), 351),
          ("MBT1", (13005.8, 138.8, -280.8), 353), ("Linebreaker_APC", (13016.5, 139.5, -369.0), 353),
          (pick(SAM_PACK, "cwsp_Strela10", "Linebreaker_SAM"), (13030.4, 141.1, -460.5), 352),
          (pick(JPT_GROUND, "jp_lcv25_aa23", "LCV45"), (13041.7, 142.1, -535.4), 351),
          ("Aryx_CRVL_1_Recon", (13066.7, 144.6, -605.0), 349)]

STRIP_TARGETS = [("VehicleDepot1", (13470.2, 144.3, -8109.4), 23), ("VehicleDepot1", (13106.8, 144.7, -7095.8), 249),
                 ("ammoDump", (13591.4, 145.3, -7789.5), 70)]
STRIP_GUARD = [(pick(SAM_PACK, "cwsp_Shilka", "SPAAG1"), (13430.5, 146.8, -7739.5), 18),
               ("Truck2-MRAP", (13460.2, 147.7, -7853.6), 20),
               ("Truck2-M", (13552.2, 146.4, -7767.2), 337), ("Truck2-FT", (13543.6, 146.0, -7746.2), 337),
               ("Linebreaker_IFV", (13755.7, 145.2, -8083.0), 313), ("Linebreaker_APC", (13797.1, 146.4, -8120.0), 313)]
STRIP_GUNS = [("Emplacement1_23mm", (13098.9, 143.4, -6936.5), 7),  # buildings to the game, like every emplacement
              ("Emplacement1_MANPADS", (13247.3, 144.9, -7439.0), 11)]
RIDGE_RADAR = [("RadarSAM1", (10379.8, 105.8, -18313.5), 1)]  # why you fly low

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

HOLD = (8600, 300, 8300)  # getting near it brings the column
OWLS = [("Owl 2", "AH16N_LittleOwl", (8900, 400, 7900), 160, 45),  # just ahead of it, towards the column
        ("Owl 3", "AH16N_LittleOwl", (9150, 410, 8100), 160, 45)]
HUNTERS = [("Kiowa 1", "OH58D_Kiowa", (12900, 420, -3200), 340, 50),
           ("Kiowa 2", "OH58D_Kiowa", (13100, 430, -3400), 340, 50)]
VEPR = [("Vepr", "SAH24_WildVepr", (16500, 450, -10500), 310, 60)]
SKILL = {"Vepr": 1.3}

HUNTERS_LIMIT, VEPR_LIMIT = 420, 600  # seconds after which the mission moves on, even if somebody ran for home
VEPR_DELAY = 45

DESCRIPTION = """First light over the Heartland. A Primeva column is driving down the valley to take Maris Heliport, \
and the only thing in its way is you.

Take a helicopter from the heliport, or something slow from Maris Airport, and stop the column before it overruns \
the garrison. Two AH-16N Little Owls fly with you.

Then go to the Dustbowl highway strip, where the column came from, and close it for good. Stay low: a radar site \
further south sees everything above the ridges.

Bring anti-tank missiles, and something for enemy helicopters. At rank 2 you also get the Wild Vepr and the \
Brawler, and at rank 3 the Tarantula. You can fly again after being shot down."""


def heliport():
    """The base the game's own Escalation has at this place. It is not part of the map."""
    return parts.airbases({HELIPORT: ((6635.4, 17.1, 9529.7), 1000.0, (6625.8, 43.1, 9571.6))},
                          {HELIPORT: (BOSCALI, HELIPORT)})[0] | {
        "IsOverride": False, "VerticalLandingPoints": [vec(6590.6, 14.4, 9680.2)],
        "ServicePoints": [vec(6637.3, 12.3, 9716.0)]}


def build():
    story = Story(LOADOUTS, SKILL)
    units = {"vehicles": [], "buildings": []}

    def place(owner, side, entries, make=mobile, into="vehicles", **extra):
        names = []
        for key, position, degrees in entries:
            names.append(f"{owner} {len(units[into]) + 1} {key}")
            units[into].append(make(key, side, names[-1], position, degrees, **extra))
        return names

    place("Heliport", BOSCALI, PAD, building, "buildings")
    for entry in units["buildings"]:
        entry["Airbase"] = HELIPORT  # makes the pad a place to take off from
    garrison = place("Garrison", BOSCALI, GARRISON)
    column = place("Column", PRIMEVA, COLUMN, driving, to=COLUMN_GOAL)
    strip = place("Strip", PRIMEVA, STRIP_TARGETS, building, "buildings")
    guns = place("Strip guard", PRIMEVA, STRIP_GUNS, building, "buildings")
    guard = place("Strip guard", PRIMEVA, STRIP_GUARD + RIDGE_RADAR)

    # Start: the briefing. The column waits until you are in the air.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Hold", "Hold trigger", "Overrun")
    story.lose("Overrun", "Take the heliport", garrison, LOST_AT, ["Say lost", "Primeva wins"])
    story.say("Say lost", "The heliport is overrun. Everyone still flying, get out of the valley.")
    story.end("Primeva wins", 9)
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "Armour is forming up on the plateau south-east of us. They want this heliport.")
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Get airborne and meet Owl flight at the hold point, over the mouth of the valley.")
    story.reach("Hold", "HOLD POINT", HOLD, 500, [])
    story.reach("Hold trigger", "", HOLD, 1500,
                ["End hold", "Spawn owls", "Spawn column", "Say column", "Fight column"], hidden=True)
    story.stop("End hold", "Hold")

    # The column.
    story.fly("Spawn owls", BOSCALI, OWLS)
    story.appear("Spawn column", column)
    story.say("Say column", "Column is moving! Tanks in front, a missile carrier near the back. Stop them on the road.")
    story.start("Fight column", "Column")
    story.kill("Column", "COLUMN", column, ["End defence", "Say stopped", "Start pause 1"])
    story.stop("End defence", "Overrun")
    story.say("Say stopped", "Column destroyed. The heliport is safe. Rearm if you need to.")
    story.start("Start pause 1", "Pause 1")
    story.wait("Pause 1", 20, ["Spawn hunters", "Say hunters", "Fight hunters"])

    # The helicopters.
    story.fly("Spawn hunters", PRIMEVA, HUNTERS)
    story.say("Say hunters", "Two helicopters coming up from Dustbowl, looking for you. Kiowas, armed.")
    story.start("Fight hunters", "Hunters", "Hunters limit")
    after_hunters = ["End hunters", "Spawn strip", "Say strip", "Fight strip"]
    story.kill("Hunters", "KIOWA", [entry[0] for entry in HUNTERS], after_hunters)
    story.wait("Hunters limit", HUNTERS_LIMIT, after_hunters)
    story.stop("End hunters", "Hunters", "Hunters limit")

    # The strip they came from, and the gunship that guards it.
    story.appear("Spawn strip", strip + guns + guard)
    story.say("Say strip", "Now their base, Dustbowl strip. Burn both depots and the ammunition. Stay low.")
    story.start("Fight strip", "Strip")
    story.kill("Strip", "DUSTBOWL", strip, ["Start pause 2"])
    story.start("Start pause 2", "Pause 2")
    story.wait("Pause 2", VEPR_DELAY, ["Spawn vepr", "Say vepr", "Fight vepr"])
    story.fly("Spawn vepr", PRIMEVA, VEPR)
    story.say("Say vepr", "One more, a big one: SAH-24 Wild Vepr, from the south-east. Don't fly in front of it.")
    story.start("Fight vepr", "Vepr hunt", "Vepr limit")
    after_vepr = ["End vepr", "Say won", "Boscali wins"]
    story.kill("Vepr hunt", "WILD VEPR", [VEPR[0][0]], after_vepr)
    story.wait("Vepr limit", VEPR_LIMIT, after_vepr)
    story.stop("End vepr", "Vepr hunt", "Vepr limit")
    story.say("Say won", "Dustbowl is closed and the valley is ours. Come home for breakfast.")
    story.end("Boscali wins", 13)

    view = {"Position": vec(6480, 60, 9480), "Rotation": parts.heading(45)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Maris Airport": (BOSCALI, None), "Sandrift Airbase": (PRIMEVA, None), "Agrapol Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain1", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(HEARTLAND, bases) + [heliport()],
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 6.3, "weatherIntensity": 0.2, "cloudAltitude": 1800.0, "windSpeed": 2.0,
                     "windHeading": 60.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes, **units)


if __name__ == "__main__":
    parts.write(OUT, build())
