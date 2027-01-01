#!/usr/bin/env python3
"""Writes the "Modpack Iron Curtain" mission.

Usage: python missions/iron-curtain/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, INVERNO, JPT_GROUND, PRIMEVA, SAM_PACK, Story, building, mobile, pick

OUT = Path(__file__).parent / "Modpack Iron Curtain"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "F35A_Vector2080": ["F35A_cannon25", None, None, "AAM2_single", "ARM1_internalx2", "ARM1_internalx2"],
    "EA36_AC8": ["EA36_30MM_AUTOCANNON", "EA36_SB_IRM_S2", "EA36_VO_AAM29", None, "EA36_VH_ARAD116", None, None, None,
                 None, "EA36_Wingtip_EWAura"],
    # Free-fall bombs, so that they have to fly over the plant.
    "B1B_Lancer": ["B1B_PAB250_Rotary10", "B1B_PAB250_Rotary10", None, "B1B_PAB250_Rotary10"],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    "MiG31B": ["MiG31B_GSh623M_23mm", "MiG31B_Belly_AAM2_single", "MiG31B_Belly_AAM2_single", "MiG31B_S_AAM1_single",
               "MiG31B_APU60_IRM_x2", None],
    "X02S_StrikeWyvern": ["gun_20mm_internal", None, "X02S_Darkfire_triple_internal", "X02S_Darkfire_triple_internal",
                          "X02S_SideBay_AAM3_single_internal", None, None, None, None],
}

# ---------------------------------------------------------------- the air defences
# key, (x, height, z), heading. The places are ones the game's own Cold Front uses, so the ground is level there.
# Destroying a site's radars, the first entries, opens the way past it. With the Cold War SAM Pack the sites are Soviet
# batteries, each stronger than the one before. A battery's radar and launchers stand within 700 m of each other.

SITES = {  # name on the marker: (radars, the rest, message when the radars are gone)
    "FRONT RADAR": (
        [("RadarSAM1", (-23478.0, 313.5, -6449.6), 300)],
        [("Truck2-CRAM", (-23501.0, 312.4, -6502.3), 300),
         (pick(SAM_PACK, "cwsp_Shilka", "SPAAG2"), (-24698.5, 313.0, -7887.1), 315),
         ("Linebreaker_SAM", (-24681.0, 313.0, -7868.0), 315)],
        "Front radar is off the air. The western valley is open."),
    "RED BELT RADAR": (
        [(pick(SAM_PACK, "cwsp_SNR125", "RadarSAM1"), (-29874.5, 1357.5, -28270.5), 84)],  # S-125
        [("Linebreaker_SAM", (-29495.3, 1357.1, -27527.6), 315),
         (pick(SAM_PACK, "cwsp_Neva", "SPAAG2"), (-29758.6, 1355.8, -27655.1), 345),
         (pick(SAM_PACK, "cwsp_Neva", "Truck2-CRAM"), (-29899.2, 1356.7, -27763.6), 30),
         ("UGV1_SAM", (-29164.0, 1350.9, -27167.8), 45)],
        "Red Belt is blind."),
    "BAFTAN RADAR": (
        # S-300P. Without its own search radar it sees 25 km, which leaves the assembly point out of its reach.
        [("Truck2-R", (-11155.6, 584.9, -30844.0), 0),
         (pick(SAM_PACK, "cwsp_FlapLid", "Truck2-FC"), (-11108.4, 584.8, -30845.1), 0)],
        [*((pick(SAM_PACK, "cwsp_S300P", "Truck2-RSAM"), position, 358) for position in (
            (-11226.2, 585.0, -30883.1), (-11264.7, 584.5, -30885.2), (-11302.8, 584.9, -30887.0))),
         ("Truck2-LADS", (-11254.1, 585.0, -30283.8), 45),
         ("SPAAG2", (-11301.7, 585.1, -29994.4), 345), ("Linebreaker_SAM", (-11960.4, 585.1, -29466.3), 45),
         (pick(JPT_GROUND, "jp_linebreaker_sam_t", "Linebreaker_SAM"), (-11465.6, 584.4, -30691.2), 270)],
        "Baftan's long-range battery is out. You can come up from the valleys now."),
    "ACHERNAR RADAR": (
        [(pick(SAM_PACK, "cwsp_Director", "RadarSAM1"), (-24747.0, 678.5, -52491.8), 60)],  # S-75
        [(pick(SAM_PACK, "cwsp_Launcher", "Linebreaker_SAM"), (-24635.1, 678.3, -52286.3), 330),
         (pick(SAM_PACK, "cwsp_Launcher", "SPAAG2"), (-24563.3, 680.7, -52408.1), 345),
         ("UGV1_SAM", (-24759.1, 677.7, -52292.2), 330)],
        "Achernar is down. Nothing big between you and the plant."),
}
PLANT_GUARD = [("RadarSAM1", (-25539.3, 763.3, -73553.1), 330), ("SPAAG2", (-25623.4, 714.1, -72932.5), 315),
               (pick(SAM_PACK, "cwsp_Osa", "Linebreaker_SAM"), (-26948.8, 1039.2, -73238.7), 330),
               ("Truck2-CRAM", (-23972.2, 738.3, -69504.2), 30),
               ("Aryx_ADLT_01", (-23958.3, 738.2, -69509.2), 30)]
TARGETS = [("enrichmentPlant1", (-25766.2, 737.8, -73201.9), 210),
           ("ammunitionBunker", (-23988.9, 741.9, -69557.0), 75)]

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

ASSEMBLY = (-12000, 3500, 4000)  # getting near it starts the clock and brings the wingmen
WEASELS = [("Weasel 2", "EA36_AC8", (-7000, 4000, 5500), 240, 230),
           ("Weasel 3", "F35A_Vector2080", (-7000, 4000, 7500), 240, 230)]
DOOR = ("BAFTAN RADAR", "ACHERNAR RADAR")  # with these two gone, the bombers come
BOMBERS = [("Lancer 1", "B1B_Lancer", (-13000, 5000, 14000), 188, 230),
           ("Lancer 2", "B1B_Lancer", (-14000, 5200, 15000), 188, 230)]
ALARM = (-18000, 3000, -44000)  # past the first line; coming this far scrambles the fighters
FIGHTERS = [("Felon 1", "Su57_Felon", (3000, 5500, -52000), 290, 240),
            ("Felon 2", "Su57_Felon", (3500, 5500, -54500), 290, 240)]
BOSS = [("Wyvern", "X02S_StrikeWyvern", (-50000, 6000, -66000), 100, 260),
        ("Foxhound 1", "MiG31B", (-51000, 7500, -64000), 100, 260)]
SKILL = {"Wyvern": 1.5}
HOME_LINE = (-14000, 3500, -1000)

TIME_LIMIT, WARNING = 2100, 1500  # seconds from the assembly point

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 5, 1.0, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
CAS1 VTOLTrainer1 BS_RH68Sparrowhawk F16XL RafaleM_AC8 F15EX_MTD Multirole1 EW1 EA36_AC8 F35A_Vector2080 Aryx_F22E_StrikeRaptor
A55BEvictor_Local
""".split()
AIRCRAFT = dict.fromkeys(FREE, 4)  # how many of each, for everyone together

DESCRIPTION = """A cold, grey morning over the Inverno Highlands. Primeva is enriching warhead material in the mountains \
south of the border, behind four radar sites, and it will be moved out in thirty-five minutes.

Take a jet from Karst Air Base, or something small from Tyrzo or Murani, and meet an EA-36 jammer and an F-35A at \
the assembly point. Then choose: slip through the valleys and hit the plant yourself, or blind Baftan and \
Achernar and call in two B-1Bs.

The enrichment plant and the warhead store beside it must go. Then get back over the border. Something fast will come \
looking for you on the way out.

Bring anti-radiation missiles, and something heavy for the plant. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    units = {"vehicles": [], "buildings": []}

    def place(owner, entries, make=mobile, into="vehicles"):
        names = []
        for key, position, degrees in entries:
            names.append(f"{owner} {len(units[into]) + 1} {key}")
            units[into].append(make(key, PRIMEVA, names[-1], position, degrees))
        return names

    # Start: the briefing. Nothing is on a clock until you reach the assembly point.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Assembly", "Assembly trigger")
    story.wait("Brief 1", 4, ["Say brief 1"])
    story.say("Say brief 1", "The plant is seventy-five kilometres south, behind four radar sites.")
    story.wait("Brief 2", 14, ["Say brief 2", *pick(SAM_PACK, ["More briefing"], [])])
    story.say("Say brief 2", "Weasel flight will meet you at the assembly point, south-west of Tyrzo.")
    if parts.has(SAM_PACK):
        story.start("More briefing", "Brief 3")
        story.wait("Brief 3", 14, ["Say brief 3"])
        story.say("Say brief 3", "Old missiles, S-125 at Red Belt and S-75 at Achernar. Both are blind below a hundred "
                                 "metres. The S-300 at Baftan is not.")
    story.reach("Assembly", "ASSEMBLY POINT", ASSEMBLY, 1500, [])
    story.reach("Assembly trigger", "", ASSEMBLY, 5000,
                ["End assembly", "Spawn weasels", "Say go", "Open the hunt", "Start clock"], hidden=True)
    story.stop("End assembly", "Assembly")
    story.fly("Spawn weasels", BOSCALI, WEASELS)
    story.say("Say go", "Weasel flight is with you, jammer up. They go for the radars. Good hunting.")

    # The hunt: every site is optional, the plant and the store are not.
    story.start("Open the hunt", *SITES, "PLANT", "Alarm", "Door open")
    for name, (radars, others, message) in SITES.items():
        place(name, others)
        story.kill(name, name, place(name, radars), [f"Say {name}"])
        story.say(f"Say {name}", message)
    # The other sites stop being goals: AI pilots fly to the nearest one, and the bombers are meant for the plant.
    story.after("Door open", DOOR, ["Leave the rest", "Spawn bombers", "Say bombers"])
    story.stop("Leave the rest", *SITES)
    story.fly("Spawn bombers", BOSCALI, BOMBERS)
    story.say("Say bombers", "The door is open. Two B-1Bs are heading for the plant. Keep the fighters off them.")
    place("Plant guard", PLANT_GUARD)
    after_plant = ["End hunt", "Say plant", "Start pause"]
    story.kill("PLANT", "PLANT", place("Target", TARGETS, building, "buildings"), after_plant)
    story.reach("Alarm", "", ALARM, 13000, ["Spawn fighters", "Say fighters"], hidden=True)
    story.fly("Spawn fighters", PRIMEVA, FIGHTERS)
    story.say("Say fighters", "They know you are here. Two Su-57s are coming from Kramenka, in the east.")

    # The clock belongs to Primeva, so when it runs out, Primeva wins.
    story.start("Start clock", "Warning", "Moved out")
    story.wait("Warning", WARNING, ["Say warning"])
    story.say("Say warning", "Trucks are loading at the plant. You have ten minutes.")
    story.wait("Moved out", TIME_LIMIT, ["Say moved", "Primeva wins"], side=PRIMEVA)
    story.say("Say moved", "The convoy has left the plant. We are too late.")
    story.end("Primeva wins", 10)

    # The way home.
    story.stop("End hunt", *SITES, "Door open", "Alarm", "Warning", "Moved out")
    story.say("Say plant", "Plant and store destroyed! Turn north and get out of there.")
    story.start("Start pause", "Pause")
    story.wait("Pause", 10, ["Spawn boss", "Say boss", "Go home"])
    story.fly("Spawn boss", PRIMEVA, BOSS)
    story.say("Say boss", "Fast contact from the west. It's an X-02S Strike Wyvern. Fight it or outrun it.")
    story.start("Go home", "Border", "Border trigger", "Wyvern down")
    story.kill("Wyvern down", "STRIKE WYVERN", [BOSS[0][0]], ["Say wyvern"])
    story.say("Say wyvern", "Wyvern is down! Come home.")
    story.reach("Border", "BORDER", HOME_LINE, 1500, [])
    story.reach("Border trigger", "", HOME_LINE, 9000, ["End border", "Say won", "Boscali wins"], hidden=True)
    story.stop("End border", "Border", "Wyvern down")
    story.say("Say won", "You are back over our side. Outstanding work.")
    story.end("Boscali wins", 18)

    view = {"Position": parts.vec(-4300, 1500, 8200), "Rotation": parts.heading(140)}
    # Primeva needs a base: without one, the game makes its pilots eject when they have nothing left to shoot at.
    bases = {"Airbase8": (BOSCALI, "Tyrzo Air Base"), "Airbase2": (BOSCALI, "Karst Air Base"),
             "Airbase6": (BOSCALI, "Murani Air Base"), "Airport3": (PRIMEVA, "Kramenka Airport"),
             "Airbase10": (PRIMEVA, "Turowicz Spaceport")}
    return parts.mission(
        "Inland", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(INVERNO, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 7.5, "weatherIntensity": 0.6, "cloudAltitude": 2400.0, "windSpeed": 4.0,
                     "windHeading": 100.0},
        aircraft=story.aircraft, objectives=story.objectives, outcomes=story.outcomes, **units)


if __name__ == "__main__":
    parts.write(OUT, build())
