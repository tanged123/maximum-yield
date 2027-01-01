#!/usr/bin/env python3
"""Writes the "Modpack Fleet Duel" mission.

Usage: python missions/fleet-duel/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, NAVAL_PACK, PRIMEVA, SHIPS, Story, driving, pick, vec

OUT = Path(__file__).parent / "Modpack Fleet Duel"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM2_single", "RafaleM_S_AShM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "Su33_FlankerD": ["Su33_30MM_AUTOCANNON", None, "Su33_AAM2_single", None, "Su33_AAM2_single", "Su33_AAM1_single",
                      "Su33_AAM1_single", "Su33_AAM3_single", "TailHook_Multirole1"],
    "Eroge_J36_Yulong": [None, None, None, None, "AShM1_single", "AShM1_single", "AAM2_single", "AAM2_single",
                         None, None, None, None],
}

# ---------------------------------------------------------------- the fleets: name, key, (x, z), heading
# The places are ones the game's own Carrier Duel and the older Armada Duel mission use, so the water is deep enough.

CARRIER, ENEMY_CARRIER = "BDFS Resolute", "PNS Taihang"
FLEET = [(CARRIER, "Aryx_Supercarrier1", (40942.6, -36095.0), 270),
         ("BDFS Missouri", "Missouri_BB", (26196.6, -40227.4), 271),
         ("BDFS Ticonderoga", "Ticonderoga_CG", (41045.7, -38228.6), 271),
         ("BDFS Gravely", "Gravely_DD", (40913.6, -34949.9), 269),
         ("BDFS Takanami", "Takanami_DD", (42861.7, -37289.5), 271),
         ("BDFS Constellation", "Constellation_FFG", (21848.0, -44494.7), 280),
         ("BDFS Mogami", "Mogami_FFG", (30325.0, -26970.1), 270)]
ENEMY_FLAGSHIP = "PNS Yamato"
ENEMY_FLEET = [(ENEMY_CARRIER, "Reasonix_Carrier004_Graybox", (-44692.5, -36468.9), 92),
               (ENEMY_FLAGSHIP, "YamatoAegis_BB", (-39632.9, -38577.4), 87),
               ("PNS Nanchang", "Type055_DD", (-45787.8, -40423.1), 95),
               ("PNS Kunming", "Type052D_DD", (-45816.2, -32683.2), 92),
               ("PNS Luohe", "Type054B_FFG", (-35019.6, -34318.0), 93),
               ("PNS Taizhou", "Project956EM_DD", (-35401.2, -40614.8), 94),
               ("PNS Bengbu", "Type056A_Corvette", (-31763.8, -37661.8), 94)]
# With the Cold War Naval Pack these two arrive where their fleet started, once it has lost two escorts. The cruiser
# must go down as well.
SECOND_WAVE = [("PNS Frunze", "cwnp_Orlan1144", (-45250.0, -34570.0), 92),
               ("PNS Sarych", "cwnp_Sarych956", (-45240.0, -38450.0), 92)]
SECOND_WAVE_AT = 0.3  # of the escorts lost
ESCORT_SHARE = 0.5  # of the six escorts, the battleship included, that must go down as well
RAIDER = ("Raider", "P_Ekranoplan1", (55530.9, -49693.3), 308)
RAIDER_GOAL = (43500, 2, -39000)

# ---------------------------------------------------------------- flights: name, key, (x, height, z), heading, speed

PICKET = (28000, 3000, -36500)  # getting near it starts the air battle
WINGMEN = [("Saber 2", "RafaleM_AC8", (34000, 3200, -35500), 270, 230),
           ("Saber 3", "RafaleM_AC8", (34000, 3200, -37500), 270, 230)]
PATROL = [("Flanker 1", "Su33_FlankerD", (-14000, 5000, -35000), 90, 240),
          ("Flanker 2", "Su33_FlankerD", (-14000, 5000, -38000), 90, 240)]
STRIKE = [("Yulong 1", "Eroge_J36_Yulong", (-24000, 6000, -35500), 90, 250),
          ("Yulong 2", "Eroge_J36_Yulong", (-24500, 6200, -37500), 90, 250),
          ("Flanker 3", "Su33_FlankerD", (-22000, 6500, -36500), 90, 250)]
SKILL = {"Yulong 1": 1.2, "Yulong 2": 1.2}

STRIKE_DELAY, RAIDER_DELAY = 240, 540  # seconds from the picket point

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 4, 2.0, 80  # money in millions, for weapons
# Free at the starting rank
FREE = """
SmallFighter1 SuperBuccaneerS1A_Local RafaleM_AC8 F15EX_MTD Multirole1 A55BEvictor_Local PB22Trident EW1
F35A_Vector2080 F35C_LightningII B1B_Lancer
""".split()
LATER = "Aryx_F22E_StrikeRaptor".split()  # free from rank 5
SUPERPLANES = "X02S_StrikeWyvern MY_FR88_Peregrine".split()  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE + LATER, 4) | dict.fromkeys(SUPERPLANES, 1)  # how many of each, for everyone together

DESCRIPTION = """Evening sun over the sea. Two carrier groups have found each other in the south of the Ignus Archipelago. Seven ships a side, \
and only one group goes home.

Fly from the supercarrier Resolute, or from Ashwood Air Base behind it. Land-based jets such as the F-15EX and the \
F-35A are at Ashwood only. Your fleet fights beside you: Missouri leads \
the van, with Ticonderoga around the carrier.

Sink the Type 004 carrier Taihang and three of its six escorts. The battleship Yamato takes a lot of killing, so it \
can wait. If Resolute goes down, the battle is lost.

Bring anti-ship missiles, and keep something for the aircraft that come for Resolute. Sinking \
ships brings rank and money: the F-22E at rank 5, and one X-02S and one FR-88 Peregrine at rank 7. You can fly again after \
being shot down."""


def build():
    story = Story(LOADOUTS, SKILL)
    ships = []

    def sail(side, fleet, to=None):
        """Without a goal a ship makes for its side's nearest objective, as in the game's own Carrier Duel."""
        for name, key, (x, z), degrees in fleet:
            ships.append(driving(key, side, name, (x, SHIPS[key], z), degrees, to=to or (0, 0, 0)))
            if not to:
                ships[-1]["waypoints"] = []

    sail(BOSCALI, FLEET)
    sail(PRIMEVA, ENEMY_FLEET)
    sail(PRIMEVA, [RAIDER], to=RAIDER_GOAL)
    escorts = [entry[0] for entry in ENEMY_FLEET[1:]]

    # Start: both fleets have their goal at once, and sail for it.
    story.begin(["Begin"])
    story.start("Begin", "Brief 1", "Brief 2", "Picket", "Picket trigger", "Sink Resolute", "Sink Taihang",
                "Sink escorts", "Yamato sinks", "Missouri sinks")
    story.lose("Sink Resolute", "Sink the carrier", [CARRIER], 1.0, ["Say lost", "Primeva wins"])
    story.say("Say lost", "Resolute is going down. All aircraft, divert to Ashwood.")
    story.end("Primeva wins", 14)
    story.wait("Brief 1", 4, ["Say brief 1", *pick(NAVAL_PACK, ["Second wave"], [])])
    story.say("Say brief 1", "Resolute: enemy carrier group, eighty kilometres west and closing. All stations ready.")
    story.wait("Brief 2", 14, ["Say brief 2"])
    story.say("Say brief 2", "Resolute: launch when ready. Saber flight will meet you at the picket point.")

    # In the air.
    story.reach("Picket", "PICKET POINT", PICKET, 1500, [])
    story.reach("Picket trigger", "", PICKET, 6000,
                ["End picket", "Spawn wingmen", "Spawn patrol", "Say patrol", "Start raids"], hidden=True)
    story.stop("End picket", "Picket")
    story.fly("Spawn wingmen", BOSCALI, WINGMEN)
    story.fly("Spawn patrol", PRIMEVA, PATROL)
    story.say("Say patrol", "Saber 2: with you. Two Su-33s ahead, that's their patrol. Clear them, then the ships.")
    story.start("Start raids", "Strike delay", "Raider delay")
    story.wait("Strike delay", STRIKE_DELAY, ["Spawn strike", "Say strike", "Hunt strike"])
    story.fly("Spawn strike", PRIMEVA, STRIKE)
    story.say("Say strike", "Resolute: two J-36s inbound with anti-ship missiles. We need fighters over here!")
    story.start("Hunt strike", "Strike down")
    story.kill("Strike down", "J-36", [entry[0] for entry in STRIKE[:2]], ["Say strike down"])
    story.say("Say strike down", "Resolute: both J-36s are down. Thank you.")
    story.wait("Raider delay", RAIDER_DELAY, ["Spawn raider", "Say raider", "Hunt raider"])
    story.appear("Spawn raider", [RAIDER[0]])
    story.say("Say raider", "Resolute: fast surface contact behind us, south-east! It's an ekranoplan. Stop it!")
    story.start("Hunt raider", "Raider down")
    story.kill("Raider down", "EKRANOPLAN", [RAIDER[0]], ["Say raider down"])
    story.say("Say raider down", "Resolute: ekranoplan destroyed. That was close.")

    # On the water.
    story.kill("Sink Taihang", "TAIHANG", [ENEMY_CARRIER], ["Say Taihang", "Check fleet"])
    story.say("Say Taihang", "Taihang is sinking! Their aircraft have nowhere to land.")
    story.kill("Sink escorts", "ESCORT", escorts, ["Say escorts", "Check fleet"], share=ESCORT_SHARE)
    story.say("Say escorts", "Half their escort is gone. The screen is open.")
    story.kill("Yamato sinks", "YAMATO", [ENEMY_FLAGSHIP], ["Say Yamato"])
    story.say("Say Yamato", "Yamato has blown up! Nobody will believe this at home.")
    story.lose("Missouri sinks", "Sink the battleship", ["BDFS Missouri"], 1.0, ["Say Missouri"])
    story.say("Say Missouri", "We have lost Missouri. Keep fighting.")
    goals = ["Sink Taihang", "Sink escorts"]
    if parts.has(NAVAL_PACK):
        sail(PRIMEVA, SECOND_WAVE)
        cruiser = SECOND_WAVE[0][0]
        goals.append("Sink the cruiser")
        story.start("Second wave", "First losses")
        story.kill("First losses", "", escorts, ["Spawn second wave", "Say second wave", "Hunt the cruiser"],
                   share=SECOND_WAVE_AT, hidden=True)
        story.appear("Spawn second wave", [entry[0] for entry in SECOND_WAVE])
        story.say("Say second wave", "Resolute: two more ships behind Taihang. One is Frunze, their nuclear cruiser, "
                                     "with twenty big missiles. She has to go too.")
        story.start("Hunt the cruiser", "Sink the cruiser")
        story.kill("Sink the cruiser", "FRUNZE", [cruiser], ["Say cruiser", "Check fleet"])
        story.say("Say cruiser", "Frunze is burning from end to end. That was their last card.")
    # All must be done. This starts with the first and completes with the last.
    story.start("Check fleet", "Fleet beaten")
    story.after("Fleet beaten", goals, ["End battle", "Say won", "Boscali wins"])
    story.stop("End battle", "Sink Resolute", "Strike delay", "Raider delay")
    story.say("Say won", "Resolute: they are turning away. The sea is ours. Come home, all of you.")
    story.end("Boscali wins", 18)

    view = {"Position": vec(41400, 120, -36500), "Rotation": parts.heading(300)}
    # Primeva needs a base: without one, its pilots eject once the carrier is gone and they have no targets.
    bases = {"SE Airbase": (BOSCALI, "Ashwood Air Base"), "SW Airbase": (PRIMEVA, None)}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, AIRCRAFT, MONEY), parts.faction(PRIMEVA, view, preventJoin=True)],
        airbases=parts.airbases(IGNUS, bases),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 17.2, "weatherIntensity": 0.45, "cloudAltitude": 2400.0, "windSpeed": 3.0,
                     "windHeading": 270.0},
        aircraft=story.aircraft, ships=ships, objectives=story.objectives, outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
