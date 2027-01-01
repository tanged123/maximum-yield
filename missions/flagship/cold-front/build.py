#!/usr/bin/env python3
"""Writes the "Modpack Cold Front" mission.

Usage: python missions/flagship/cold-front/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import flagship
from flagship import parts
from parts import BOSCALI, PRIMEVA

STOCK = "Cold Front"  # the game's own mission, in DATA/stock
OUT = flagship.DATA / "Modpack Cold Front"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
LOADOUTS = {
    # Free-fall bombs, so that the bombers have to come all the way and can be caught.
    "B1B_Lancer": ["B1B_PAB250_Rotary10", "B1B_PAB250_Rotary10", None, "B1B_PAB250_Rotary10"],
    "Eroge_J36_Yulong": [None, None, None, None, "bomb_250_triple", "bomb_250_triple", "bomb_250_triple",
                         "bomb_250_triple", "AAM2_single", "AAM2_single", None, None],
    "F15EX_MTD": ["gun_20mm_internal_500", "AAM2_single", None, None, "F15EX_AAM1_single", None, "F15EX_AAM3_single",
                  None],
    "Su57_Felon": ["Su57_GSh301_Internal", "Su57_MB_AAM2", "Su57_MB_AAM1", "Su57_SB_AAM3", None, None],
    "XFA27_Scarface": ["gun_20mm_internal_500", "XFA27_MSTM_x2", "XFA27_MSTM_x2", "XFA27_Nac_AAM2_double", None],
    "XFA33B_Fenrir": ["Fenrir_30mm_Rotary", "XFA33B_S_AAM3", "XFA33B_S_AAM3", "XFA33B_M_AAM2", "XFA33B_M_AAM2"],
}

# ---------------------------------------------------------------- how the war grows
# When a phase begins: a side's score, the earliest and the latest time in minutes after the phase before it.
# Then: aircraft the game keeps in the air for each side, both sides' income, and money for every pilot (in millions).
# NOWT's battle size setting raises the number of aircraft, as in the game's own missions. The original starts with 6
# aircraft and an income of 3.2, and brings reinforcements itself at the scores 755, 1000 and 1462.
OPENING_AIRCRAFT = 3
ARMIES = ("Armies", 120, 5, 12), (4, 4, 10)
BOMBERS = ("Bombers", 300, 5, 12), (5, 5, 20)
GUNS = ("Great guns", 550, 5, 14), (5, 6, 40)
GIANTS = ("Giants", 900, 5, 15), (6, 7, 80)
ORBIT = ("Orbit", 1250, 5, 15), (6, 9, 120)

# What the factories change to: factory, product, seconds for each. The Equalizer mod and both sides' depots use it.
# The original picks one of several places for each side's aircraft factories, so every place is listed.
ARMY_FACTORIES = [
    ("factory_tall_2", "Aryx_ADLT_01", 900), ("factory_tall_1", "cwsp_Adats", 900), ("factory_large_2", "jp_afv8_dual30", 900),
    ("factory_tall_2_1", "jp_aerosentry_57_2", 900), ("factory_large_33", "Aryx_FRCV_Artillery", 1100),
    ("factory_large_N10-5V", "Aryx_ADLT_01", 900), ("factory_tall_9", "cwsp_Buk", 900),
    ("factory_large_7", "cwsp_Strela10", 900), ("factory_large_N10-2V", "cwsp_Shilka", 900),
    ("factory_large_10", "Aryx_FRCV_Artillery", 1100),
]
JET_FACTORIES = [
    *[(factory, "F15EX_MTD", 700) for factory in ("factory_large_C6-A9", "factory_large_1_B13-10", "factory_large_B4_A5")],
    *[(factory, "B1B_Lancer", 1200) for factory in ("factory_large_C6-A4", "factory_tall_B13-6", "factory_large_B4_A10")],
    *[(factory, "Su57_Felon", 700) for factory in ("factory_Large_K14-10", "factory_tall_O2-10", "factory_large_N8-8",
                                                   "factory_tall_N13-6")],
    *[(factory, "Eroge_J36_Yulong", 1200) for factory in ("factory_tall_K14-4", "factory_large_O2-5",
                                                          "factory_large_N8-1", "factory_large_N13-1")],
]
SUPER_FACTORIES = [
    *[(factory, "XFA27_Scarface", 1500) for factory in ("factory_large_C6-A9", "factory_large_1_B13-10",
                                                        "factory_large_B4_A5")],
    *[(factory, "XFA33B_Fenrir", 1500) for factory in ("factory_Large_K14-10", "factory_tall_O2-10", "factory_large_N8-8",
                                                       "factory_tall_N13-6")],
]

# ---------------------------------------------------------------- the original's reinforcements, with new types

REINFORCEMENTS = {BOSCALI: ["reinforcementSpawn1", "reinforcementSpawn2"],
                  PRIMEVA: ["reinforcementSpawn3", "reinforcementSpawn4"]}
REINFORCEMENT_SWAPS = {
    BOSCALI: {"MBT": ["Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "SPAAG2": ["jp_anvil_twin57"],
              "SPAAG1": ["jp_aerosentry_57_2"], "RadarSAM1": ["cwsp_Adats"]},
    PRIMEVA: {"MBT1": ["Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "SPAAG2": ["jp_anvil_30", "cwsp_Shilka"],
              "RadarSAM1": ["cwsp_Buk"]},
}

# ---------------------------------------------------------------- what the phases add
# Every place on land was picked on the game's own terrain: level to within about 2 m, and clear of roads, buildings
# and the original's units. (x, height of the ground, z)

SAM_SITES = [
    (BOSCALI, "Midnight Patriots", (-5190, 1068.7, 21970), 180,
     ["cwsp_MPQ53", "cwsp_PAC2", "cwsp_PAC2", "cwsp_PAC2", "HLT-M", "cwsp_PAC1", "cwsp_Adats"]),
    (BOSCALI, "Karst Hawks", (-38870, 328.3, 16170), 180,
     ["cwsp_HPIR", "cwsp_PAR", "cwsp_CWAR", "cwsp_Hawk", "cwsp_Hawk", "cwsp_Hawk", "HLT-M"]),
    (BOSCALI, "Tyrzo flak", (370, 1259.9, 6090), 180, ["cwsp_Adats", "jp_aerosentry_57_2", "jp_lcv45_mmr_s3"]),
    (PRIMEVA, "Badlands S-300s", (21010, 318.6, -14390), 0,
     ["cwsp_FlapLid", "cwsp_S300P", "cwsp_S300P", "cwsp_S300P", "Truck2-M", "cwsp_TinShield", "cwsp_ClamShell"]),
    (PRIMEVA, "Red Belt S-75s", (-29830, 1356.2, -28790), 0,
     ["cwsp_Director", "cwsp_Launcher", "cwsp_Launcher", "cwsp_Launcher", "Truck2-M", "cwsp_P12", "cwsp_PRV17"]),
    (PRIMEVA, "Olis Buks", (47370, 393.7, 3610), 0, ["cwsp_BukRadar", "cwsp_Buk", "cwsp_Buk"]),
]

# Name, key, (x, altitude, z), heading, speed. The highest mountain is 2,474 m.
LANCERS = [("Hammer 1", "B1B_Lancer", (-9000, 6000, 72000), 180, 230),
           ("Hammer 2", "B1B_Lancer", (-7500, 6000, 73000), 180, 230),
           ("Shield 1", "F15EX_MTD", (-10500, 6800, 70000), 180, 240),
           ("Shield 2", "F15EX_MTD", (-6000, 6800, 70000), 180, 240)]
YULONGS = [("Yulong 1", "Eroge_J36_Yulong", (5000, 6000, -73000), 0, 230),
           ("Yulong 2", "Eroge_J36_Yulong", (6500, 6000, -74000), 0, 230),
           ("Felon 1", "Su57_Felon", (3500, 6800, -71000), 0, 240),
           ("Felon 2", "Su57_Felon", (8000, 6800, -71000), 0, 240)]

# Our plugin Stonehenge Duel (src/stonehenge-duel) sees the end of the names and makes both guns slow, announced and
# blind below 600 m. Each only shoots at the other side's players. Then the fire-control bunker, the close defence and
# the middle of the guards.
SOUTH_GUN, NORTH_GUN = "Stonehenge South (duel)", "Stonehenge North (duel)"
GUN_SITES = [
    (PRIMEVA, "South", (SOUTH_GUN, 16970, 671.6, -47430), (17110, 670.9, -48010), (17410, 670.4, -47210),
     (16670, 672.7, -47650), ["cwsp_Buk", "cwsp_Shilka", "cwsp_Osa"]),
    (BOSCALI, "North", (NORTH_GUN, 37370, 424.3, 47290), (37070, 423.7, 47830), (37750, 427.1, 47030),
     (37130, 422, 47030), ["cwsp_Adats", "jp_aerosentry_57_2", "SPAAG2"]),
]
ANTLIONS = [(BOSCALI, "Antlion North", (-14630, 141.4, 46490), 180), (PRIMEVA, "Antlion South", (-34110, 672.2, -52870), 0)]

# This map has no sea at the front, so each side gets a flying fortress. Name, key, from (x, z), to (x, z).
AERIAL_FLEET = [("BDFS Aigaion", "P1112_Aigaion", (26000, 72000), (6000, 17000)),
                ("BDFS Kottos", "P1113_Kottos", (30000, 74000), (10000, 19000))]
ENEMY_AERIAL_FLEET = [("PNS Aigaion", "P1112_Aigaion", (-8000, -72000), (-6000, -17000)),
                      ("PNS Gyges", "P1114_Gyges", (-12000, -74000), (-10000, -19000))]
SCARFACES = [("Garuda 1", "XFA27_Scarface", (10000, 6500, 50000), 190, 260),
             ("Garuda 2", "XFA27_Scarface", (11500, 6500, 50500), 190, 260)]
FENRIRS = [("Strigon 1", "XFA33B_Fenrir", (-2000, 6500, -50000), 10, 260),
           ("Strigon 2", "XFA33B_Fenrir", (-500, 6500, -50500), 10, 260)]
SKILL = {"Garuda 1": 1.3, "Garuda 2": 1.3, "Strigon 1": 1.3, "Strigon 2": 1.3}

# The last offensive starts where the original's reinforcements do. Old type -> new types, in turn.
OFFENSIVE = {
    BOSCALI: {"MBT": ["Aryx_ADLT_01", "Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "SPAAG1": ["jp_aerosentry_57_2"],
              "SPAAG2": ["jp_anvil_twin57"], "RadarSAM1": ["cwsp_Adats"], "AFV8_IFV": ["jp_afv8_dual30"]},
    PRIMEVA: {"MBT1": ["Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "SPAAG2": ["jp_anvil_30", "cwsp_Shilka"],
              "RadarSAM1": ["cwsp_Buk"], "Linebreaker_SAM": ["cwsp_Strela10"], "Linebreaker_IFV": ["Aryx_ADLT_01"]},
}

# The map has a launch complex on each side, and the pads stand on them. Star Front starts its satellite race when they
# appear. It launches from minute 25 of the mission on. The complexes' towers carry the rocket: its foot, which the
# ground's height stands for here, is some 40 m above the terrain.
PADS = [(BOSCALI, "SF_Pad_Boscali", (55660, 521.7, 62120), 190, "Laser North", (56350, 488.6, 61990), "North pad guard",
         (55070, 486.2, 61990), ["cwsp_Adats", "jp_anvil_twin57", "jp_lcv45_mmr_s3"]),
        (PRIMEVA, "SF_Pad_Primeva", (-53961.7, 678.4, -63571.3), -30, "Laser South", (-53590, 640.1, -62890),
         "South pad guard", (-54650, 641.1, -64010), ["cwsp_Buk", "cwsp_Shilka", "jp_linebreaker_sam_t"])]

BANNED = ["UFO", "ADF11F_WeaponUAV"]

DESCRIPTION = """Cold Front, with everything this modpack adds. A war for the whole of the Inverno Highlands that grows \
for more than an hour, from light aircraft to weapons in orbit. Fly for either side, alone or together.

1. OPENING: light aircraft over the snow.
2. ARMIES: Patriot, Hawk, S-300 and S-75 batteries go up in the hills. New vehicles leave the factories.
3. BOMBERS: B-1B Lancers against J-36s, each with an escort. Stop them before they reach your bases.
4. GREAT GUNS: both sides wake a Stonehenge. Above 600 metres it can hit you from seventy-five kilometres away.
5. GIANTS: two flying fortresses meet over the mountains, with the best pilots of both sides.
6. ORBIT: rockets go up. A radar satellite sees everything, and a strike satellite can wipe out an airbase.

Each phase begins once a side has fought well enough, or a while after the last one.

You win as in the game's own Cold Front: capture the enemy's main airport, or enough airfields, or destroy nearly all of \
their aircraft factories, ballistic missile launchers and the enrichment plant. Each one destroyed lowers the number of \
airfields you need. Rank, money and your side's score \
unlock better aircraft and, late in the war, nuclear weapons."""


def build():
    war = flagship.War(STOCK, LOADOUTS, SKILL)
    for faction in war.mission["factions"]:
        faction["AIAircraftLimit"] = OPENING_AIRCRAFT

    # The last offensive copies the original's reinforcements, so it has to be made before they change their types.
    offensives = [(f"{side} offensive {part}", war.follow(war.convoy(spawn), f"{side} offensive {part}", OFFENSIVE[side]))
                  for side, spawns in REINFORCEMENTS.items() for part, spawn in enumerate(spawns, 1)]
    for side, spawns in REINFORCEMENTS.items():
        for spawn in spawns:
            war.swap_group(spawn, REINFORCEMENT_SWAPS[side])

    # Armies
    trigger, forces = ARMIES
    done = [war.tell("armies", "Both sides are mobilising. Expect heavy air defences in the hills and new vehicles at the "
                               "front."),
            *war.economy("Armies", *forces), *war.retools("Army factory", ARMY_FACTORIES)]
    for number, (side, name, middle, degrees, keys) in enumerate(SAM_SITES):
        done.append(war.bring(name, war.group(side, name, middle, keys, degrees), 5 + 8 * number))
    war.phase(*trigger, done)

    # Bombers
    trigger, forces = BOMBERS
    war.fly("Spawn bombers", BOSCALI, LANCERS)
    war.fly("Spawn enemy bombers", PRIMEVA, YULONGS)
    war.phase(*trigger, [
        war.tell("bombers", "Heavy bombers on radar: B-1Bs from the north, J-36s from the south, all with escorts. "
                            "Intercept!"),
        *war.economy("Bombers", *forces), *war.retools("Jet factory", JET_FACTORIES),
        war.later("Boscali bombers", 5, ["Spawn bombers"]), war.later("Primeva bombers", 15, ["Spawn enemy bombers"])])

    # Great guns: a minute's warning, then both wake up.
    trigger, forces = GUNS
    done = [war.tell("guns", "Something enormous is moving in the hills, in the north-east and in the south. "
                             "All pilots: be ready to dive."),
            *war.economy("Great guns", *forces), war.weather("Blizzard", 0.7, 2600, 9)]
    for number, (side, place, (gun, x, ground, z), bunker, defence, middle, guards) in enumerate(GUN_SITES):
        site = [war.building(side, gun, "Gunmaggedon_R230N_Stonehenge", x, ground, z),
                war.building(side, f"Fire control {place}", "Gunmaggedon_Stonehenge_JammingFacility", *bunker),
                war.building(side, f"Close defence {place}", "Gunmaggedon_R110", *defence),
                *war.group(side, f"Guard {place}", middle, guards)]
        done.append(war.bring(f"Stonehenge {place}", site, 60 + 10 * number))
    done.append(war.later("Awake", 75, [
        war.tell("awake", "Stonehenge is awake, one on each side! Stay in the valleys, or close to your own airbases."),
        war.bounty(BOSCALI, "STONEHENGE", [SOUTH_GUN], "Primeva's Stonehenge is burning! The sky is ours again.", 60),
        war.bounty(PRIMEVA, "STONEHENGE", [NORTH_GUN], "Boscali's Stonehenge is burning! The sky is ours again.", 60)]))
    for number, (side, name, middle, degrees) in enumerate(ANTLIONS):
        done.append(war.bring(name, war.group(side, name, middle, ["Gen_Antlion"], degrees), 90 + 10 * number))
    war.phase(*trigger, done)

    # Giants
    trigger, forces = GIANTS
    war.fly("Spawn Garuda", BOSCALI, SCARFACES)
    war.fly("Spawn Strigon", PRIMEVA, FENRIRS)
    done = [war.tell("giants", "Large contacts! Flying fortresses are coming in from the north and from the south."),
            *war.economy("Giants", *forces), *war.retools("Super factory", SUPER_FACTORIES),
            war.weather("Clearing", 0.25, 3000, 4),
            war.bring("Boscali aerial fleet", war.fleet(BOSCALI, AERIAL_FLEET, 200), 5),
            war.bring("Primeva aerial fleet", war.fleet(PRIMEVA, ENEMY_AERIAL_FLEET, 0), 20),
            war.later("Giants marked", 40, [
                war.bounty(side, "AIGAION", [target], "The Aigaion is going down! Did you see that?", 100)
                for side, target in ((BOSCALI, "PNS Aigaion"), (PRIMEVA, "BDFS Aigaion"))]),
            war.later("Aces", 90, ["Spawn Garuda", "Spawn Strigon", war.tell(
                "aces", "Garuda flight is up for Boscali, Strigon flight for Primeva. The best of both sides.")])]
    for number, (name, units) in enumerate(offensives):
        done.append(war.bring(name, units, 120 + 20 * number))
    war.phase(*trigger, done)

    # Orbit
    trigger, forces = ORBIT
    done = [war.tell("orbit", "Both sides are rolling rockets out to their pads. If one reaches orbit, there is nowhere "
                              "left to hide. Shoot it down on the pad or while it climbs."),
            *war.economy("Orbit", *forces), war.weather("Night front", 0.4, 2800, 6)]
    for number, (side, pad, (x, ground, z), degrees, laser, spot, guard, middle, keys) in enumerate(PADS):
        site = [war.building(side, laser, "JP_STRATEGIC_LASER_300M", *spot), *war.group(side, guard, middle, keys)]
        done += [war.bring(f"{guard} site", site, 5 + 10 * number),
                 war.bring(pad, [war.building(side, pad, "SF_LaunchPad", x, ground, z, degrees)], 40 + 5 * number)]
    done.append(war.later("Lasers", 70, [war.tell(
        "lasers", "Each pad has a laser tower. It burns large aircraft from a hundred kilometres away, the flying "
                  "fortresses too. Fighters are too small for it.")]))
    war.phase(*trigger, done)

    # From eight in the morning. The clock runs ten times as fast, so the rockets go up in the evening.
    return war.finished(DESCRIPTION, {"allowEventContent": False}, {"timeOfDay": 6.2, "timeFactor": 1.0}, BANNED)


if __name__ == "__main__":
    parts.write(OUT, build())
