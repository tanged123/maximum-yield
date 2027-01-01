#!/usr/bin/env python3
"""Writes the "Modpack Ignus War" mission.

Usage: python missions/ignus-war/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
from parts import BOSCALI, IGNUS, JPT_GROUND, PRIMEVA, SAM_PACK, SHIPS, Story, building, mobile, override, pick, vec

OUT = Path(__file__).parent / "Modpack Ignus War"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    "Eroge_J36_Yulong": [None, None, None, None, "AShM1_single", "AShM1_single", "AAM2_single", "AAM2_single",
                         None, None, None, None],
}

# ---------------------------------------------------------------- the fleets: name, key, (x, z), heading
# All ships and ground units stand where the game's own Terminal Control has some, so the water is deep enough and the
# ground is level.

CARRIER, ENEMY_CARRIER = "BDFS Resolute", "PNS Taihang"
FLEET = [(CARRIER, "Aryx_Supercarrier1", (50828, 37408), 256),
         ("BDFS Ticonderoga", "Ticonderoga_CG", (49428, 37065), 257),
         ("BDFS Gravely", "Gravely_DD", (51694, 38025), 258),
         ("BDFS Constellation", "Constellation_FFG", (51961, 37312), 253)]
ENEMY_FLEET = [(ENEMY_CARRIER, "Reasonix_Carrier004_Graybox", (-63686, 35711), 110),
               ("PNS Nanchang", "Type055_DD", (-62792, 35391), 109),
               ("PNS Kunming", "Type052D_DD", (-63833, 34954), 112),
               ("PNS Luohe", "Type054B_FFG", (-64753, 36529), 112)]
PICKETS = [("Hogshead corvette", "Type056A_Corvette", (-16225, 30970), 142),
           ("Bifurca corvette", "Type056A_Corvette", (-38505, 14509), 38),
           ("Bifurca missile boat", "Type022E_PB", (-37826, 6946), 75)]

# ---------------------------------------------------------------- the islands
# Each has a garrison, and a landing force that goes ashore once most of the garrison is gone. Units are
# key, (x, height of the unit's origin, z), heading.

ISLANDS = {
    "Hogshead": {
        "airbase": "Island9 Airstrip", "title": "Hogshead Airbase",
        "garrison": [("RadarSAM1", (-13042, 11.5, 31105), 26), ("Linebreaker_SAM", (-13629, 11.2, 30069), 149),
                     ("SPAAG2", (-13894, 11.3, 30639), 100), ("Aryx_ADLT_01", (-13300, 11.8, 31415), 210)],
        "landing": [("MBT", (-13453, 12.4, 30824), 276), ("AFV8_IFV", (-13446, 12.3, 30760), 60),
                    ("AFV8_SAM", (-13474, 12.6, 30860), 79)],
    },
    "Feldspar": {
        "airbase": "City Airport", "title": "Feldspar International Airport",
        "garrison": [(pick(SAM_PACK, "cwsp_Osa", "Linebreaker_SAM"), (3570, 10.0, 4633), 60),
                     ("RadarSAM1", (1841, 10.8, 3588), 106),
                     ("Aryx_ADLT_01", (3453, 9.9, 4439), 60)],
        "emplacements": [("Emplacement1_23mm", (1277.1, 7.8, 4691.7), 38), ("Emplacement1_23mm", (3614, 8.9, 3455.9), 152),
                         ("Emplacement1_23mm", (818.4, 6.8, 4679.7), 291),
                         ("Emplacement1_MANPADS", (2698.7, 6.4, 4976.6), 7),
                         ("Emplacement1_MANPADS", (651.1, 8.0, 3941.3), 294)],
        "landing": [("MBT", (978, 9.5, 4339), 60), ("AFV8_IFV", (925, 9.4, 4429), 60),
                    ("Aryx_CRVL_1_Recon", (1015, 9.0, 4284), 60), (pick(JPT_GROUND, "jp_afv8_madgms", "AFV8_SAM"), (1088, 9.9, 4158), 60)],
    },
    "Bifurca": {
        "airbase": "Island7 Airstrip", "title": "Bifurca Airport",
        "garrison": [(pick(SAM_PACK, "cwsp_Buk", "RadarSAM1"), (-38203, 14.9, 11262), 85),
                     ("SPAAG2", (-38055, 14.1, 11084), 83),
                     (pick(JPT_GROUND, "jp_linebreaker_sam_t", "Linebreaker_SAM"), (-38285, 17.3, 11377), 135)],
        "landing": [("MBT", (-38010, 14.0, 11291), 172), ("AFV8_IFV", (-38157, 14.3, 11290), 265),
                    (pick(JPT_GROUND, "jp_afv8_madgms", "AFV8_SAM"), (-37384, 13.4, 11433), 315)],
    },
}
GARRISON_SHARE = 0.7  # of a garrison that must go before the landing
LANDING_STRENGTH = 10  # of each landed vehicle. An airbase falls within seconds, whatever its own defence.
HOME_GUARD = [("AFV8_SAM", (41894.5, 11.5, -948.6), 0), ("SPAAG1", (41553.3, 10.6, -1047), 277)]  # at Opal Airport

# ---------------------------------------------------------------- factories: (x, height, z), heading

FACTORIES = {
    BOSCALI: [((69203.2, 20.5, 26810.9), 64.7), ((69430, 20.7, 26853.9), 335), ((68988.4, 20.5, 26886.7), 65.7)],
    PRIMEVA: [((-75621.5, 17.2, 33534.9), 225), ((-75444.9, 16.7, 33358), 225), ((-76567, 22.3, 33855.5), 44.8)],
}

# ---------------------------------------------------------------- the air war
# The game launches these by itself, a different mix each time. Equalizer swaps most of them for modded aircraft that do
# the same job. No transports or utility helicopters, whose troops would take airbases behind the script's back.

# The stock at the start. The game launches any type it has from the first minute on, so nothing heavy belongs here.
SQUADRONS = {BOSCALI: {"Fighter1": 8, "SmallFighter1": 4, "CAS1": 6, "AttackHelo1": 2},
             PRIMEVA: {"COIN": 4, "trainer": 5, "CAS1": 5, "Fighter1": 6, "AttackHelo1": 2}}
# The war grows in steps, for both sides alike: aircraft in the air at once on each side (NOWT's battle size setting can
# raise it), what the three factories build, and the seconds they need for one. Heavier types only come from factories.
STEPS = [(3, ["Fighter1", "CAS1", "SmallFighter1"], 300),
         (5, ["Multirole1", "CAS1", "SmallFighter1"], 240),
         (6, ["Multirole1", "FastBomber1", "EW1"], 240)]
FIRST_STEP_LIMIT = 900  # seconds after which the second step begins, even if no island has fallen
PLAYER_STOCK = 6  # of every aircraft below. The game's own pilots leave this many alone.

RAID = [("Yulong 1", "Eroge_J36_Yulong", (20000, 6000, 45000), 104, 250),
        ("Yulong 2", "Eroge_J36_Yulong", (20000, 6200, 47000), 104, 250)]
RAID_DELAY = 60  # seconds after the second island has fallen

# ---------------------------------------------------------------- what you can fly

START_RANK, RANK_SPEED, MONEY = 3, 1.5, 60  # money in millions, for weapons
# Free at the starting rank
FREE = """
Fighter1 SmallFighter1 CAS1 AttackHelo1 UtilityHelo1 QuadVTOL1 SuperBuccaneerS1A_Local Aryx_F16M_KingViper F16XL
RafaleM_AC8 P5_Mako BS_RH68Sparrowhawk JAS39E_Gripen
""".split()
# Free from rank 4 or 5
LATER = """
Multirole1 F15EX_MTD EW1 PB22Trident A55BEvictor_Local ASFX_ShindenII Aryx_CargoPlane1 F35A_Vector2080
Aryx_F22E_StrikeRaptor Aryx_Interceptor1 B1B_Lancer FastBomber1 EA36_AC8
""".split()
SUPERPLANES = "X02S_StrikeWyvern ADFX02_Morgan ADA01B_Adler BS_Nightjar".split()  # free from rank 7
AIRCRAFT = dict.fromkeys(FREE + LATER, PLAYER_STOCK) | dict.fromkeys(SUPERPLANES, 1)

DESCRIPTION = """Two carrier groups, three islands between them, and nobody is going home early.

Take Hogshead, Feldspar and Bifurca, and sink Primeva's carrier Taihang off Harmony Sands. The order is up to you. \
Destroy most of an island's garrison and our marines land and take the airbase, which you can then fly from.

Both sides launch aircraft all the time: a few light ones at first, more and heavier ones with every island. Bomb the \
factories at Harmony Sands and fewer of theirs come back.

If our carrier Resolute sinks, the war is lost. Land-based jets such as the F-16M can't use it, so find those at \
our airfields. You start with thirteen types of aircraft and earn better \
ones, up to four superplanes. You can fly again after being shot down."""


def build():
    story = Story(LOADOUTS, skill={"Yulong 1": 1.2, "Yulong 2": 1.2})
    ships, vehicles, buildings = [], [], []

    for side, fleet in ((BOSCALI, FLEET), (PRIMEVA, ENEMY_FLEET + PICKETS)):
        ships += [mobile(key, side, name, (x, SHIPS[key], z), degrees) for name, key, (x, z), degrees in fleet]

    def station(side, prefix, units, strength):
        """Places vehicles and returns their names. Without strength they don't count for who holds the airbase."""
        names = [f"{prefix} {number}" for number in range(1, len(units) + 1)]
        vehicles.extend(mobile(key, side, name, position, degrees) | {"CaptureStrength": override(strength)}
                        for name, (key, position, degrees) in zip(names, units))
        return names

    station(BOSCALI, "Opal guard", HOME_GUARD, 0)
    factories = {}
    _, first_types, first_time = STEPS[0]
    for side, plants in FACTORIES.items():
        factories[side] = [f"{side} factory {number}" for number in range(1, len(plants) + 1)]
        buildings += [building("factory_large", side, name, position, degrees, builds=key, every=first_time)
                      for name, (position, degrees), key in zip(factories[side], plants, first_types)]

    def step(number):
        """Writes the outcomes that take the war to this step, and returns their names."""
        limit, types, seconds = STEPS[number]
        names = [f"Step {number} launches"]
        story.launch(names[0], limit)
        for plants in factories.values():
            for factory, key in zip(plants, types):
                names.append(f"Step {number} {factory}")
                story.retool(names[-1], factory, key, seconds)
        return names

    # Start: everything may be done in any order.
    takes = [f"Take {island}" for island in ISLANDS]
    story.begin(["Begin"])
    story.wait("Rain", 60 * 25, ["Rain comes"])
    story.weather("Rain comes", 5, weather=0.7)
    story.wait("Clear sky", 60 * 45, ["Clear sky comes"])
    story.weather("Clear sky comes", 8, weather=0.25)
    story.start("Begin", "Brief 1", "Brief 2", "Rain", "Clear sky", "Sink Resolute", "Hold Opal", "Sink Taihang", "Bomb factories",
                "First island", "First island limit", *[f"{island} garrison" for island in ISLANDS], *takes)
    story.wait("Brief 1", 5, ["Say brief 1"])
    story.say("Say brief 1", "Resolute: three islands lie between us and Taihang. Hogshead and Feldspar are closest.")
    story.wait("Brief 2", 16, ["Say brief 2"])
    story.say("Say brief 2", "Resolute: clear the garrisons and the marines go ashore. Good hunting.")

    # Primeva's goals. Opal can't be captured, so this one only draws its pilots towards the middle of the map.
    story.lose("Sink Resolute", "Sink the carrier", [CARRIER], 1.0, ["Say lost", "Primeva wins"])
    story.say("Say lost", "Resolute is going down. We have lost the archipelago.")
    story.end("Primeva wins")
    story.take("Hold Opal", "Island5 Airstrip", [], side=PRIMEVA)

    # The islands.
    for island, plan in ISLANDS.items():
        garrison = station(PRIMEVA, f"{island} garrison", plan["garrison"], 0)
        for number, (key, position, degrees) in enumerate(plan.get("emplacements", ()), 1):
            garrison.append(f"{island} emplacement {number}")
            buildings.append(building(key, PRIMEVA, garrison[-1], position, degrees)
                             | {"CaptureStrength": override(0)})
        marines = station(BOSCALI, f"{island} marines", plan["landing"], LANDING_STRENGTH)
        story.kill(f"{island} garrison", island.upper(), garrison, [f"Land {island}", f"Say landing {island}"],
                   share=GARRISON_SHARE)
        story.appear(f"Land {island}", marines)
        story.say(f"Say landing {island}", f"Marines: going ashore at {island}. Keep them off us.")
        # A player who flies in troops can be faster than the marines, who then come as a guard.
        story.take(f"Take {island}", plan["airbase"], [f"End {island}", f"Land {island}", f"Say taken {island}",
                                                       f"Contest {island}", "Check war"])
        story.stop(f"End {island}", f"{island} garrison")
        story.say(f"Say taken {island}", f"Marines: {plan['title']} is ours. You can land here.")
        story.start(f"Contest {island}", f"Retake {island}")
        story.take(f"Retake {island}", plan["airbase"], [], side=PRIMEVA)

    # The war grows with the first island, or with time.
    after_first = ["End first step", *step(1), "Say first step"]
    story.after("First island", takes, after_first, share=0.3)
    story.wait("First island limit", FIRST_STEP_LIMIT, after_first)
    story.stop("End first step", "First island", "First island limit")
    story.say("Say first step", "Resolute: radar shows more of them taking off, and bigger ones. So are we.")

    # Their answer to the second.
    story.after("Two islands", takes, ["Raid is coming", *step(2)], share=0.6)
    story.start("Raid is coming", "Raid delay")
    story.wait("Raid delay", RAID_DELAY, ["Spawn raid", "Say raid", "Hunt raid"])
    story.fly("Spawn raid", PRIMEVA, RAID)
    story.say("Say raid", "Resolute: two J-36s from the west with anti-ship missiles, coming for us. Stop them!")
    story.start("Hunt raid", "Raid down")
    story.kill("Raid down", "J-36", [entry[0] for entry in RAID], ["Say raid down"])
    story.say("Say raid down", "Resolute: both J-36s are down. Thank you.")

    # Their side of the sea.
    story.kill("Bomb factories", "FACTORY", factories[PRIMEVA], ["Say factories"])
    story.say("Say factories", "Their aircraft factories are burning. What they have now is all they get.")
    story.kill("Sink Taihang", "TAIHANG", [ENEMY_CARRIER], ["Say Taihang", "Check war"])
    story.say("Say Taihang", "Taihang is sinking! Take the islands and it is over.")

    # The checks start with the first island or the carrier, whichever comes first, and wait for the rest.
    story.start("Check war", "Two islands", "War won")
    story.after("War won", [*takes, "Sink Taihang"], ["End war", "Say won", "Boscali wins"])
    story.stop("End war", "Sink Resolute", "Raid delay")
    story.say("Say won", "Resolute: that was the last of them. The archipelago is ours. Come home, all of you.")
    story.end("Boscali wins")

    view = {"Position": vec(51400, 130, 36900), "Rotation": parts.heading(300)}
    enemy_view = {"Position": vec(-63000, 130, 35000), "Rotation": parts.heading(60)}
    ours = AIRCRAFT | {key: PLAYER_STOCK + count for key, count in SQUADRONS[BOSCALI].items()}
    bases = {"NE Airbase": (BOSCALI, "Cliffline Airbase"), "Island5 Airstrip": (BOSCALI, "Opal Airport"),
             "NW Airbase": (PRIMEVA, "Harmony Sands Airstrip")}
    bases |= {plan["airbase"]: (PRIMEVA, plan["title"]) for plan in ISLANDS.values()}
    return parts.mission(
        "Terrain_naval", DESCRIPTION, view,
        factions=[parts.player_side(BOSCALI, view, ours, MONEY, reserveAirframes=PLAYER_STOCK,
                                    AIAircraftLimit=STEPS[0][0]),
                  parts.faction(PRIMEVA, enemy_view, supplies=SQUADRONS[PRIMEVA], preventJoin=True,
                                AIAircraftLimit=STEPS[0][0])],
        airbases=parts.airbases(IGNUS, bases, capturable={plan["airbase"] for plan in ISLANDS.values()}),
        settings=parts.story_settings(START_RANK, RANK_SPEED),
        environment={"timeOfDay": 6.2, "timeFactor": 1.0, "weatherIntensity": 0.3, "cloudAltitude": 2400.0, "windSpeed": 3.0,
                     "windHeading": 90.0},
        aircraft=story.aircraft, ships=ships, vehicles=vehicles, buildings=buildings, objectives=story.objectives,
        outcomes=story.outcomes)


if __name__ == "__main__":
    parts.write(OUT, build())
