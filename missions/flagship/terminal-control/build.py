#!/usr/bin/env python3
"""Writes the "Modpack Terminal Control" mission.

Usage: python missions/flagship/terminal-control/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import flagship
from flagship import parts
from parts import BOSCALI, PRIMEVA

STOCK = "Terminal Control"  # the game's own mission, in DATA/stock
OUT = flagship.DATA / "Modpack Terminal Control"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
# The submarines' standard loadouts can be nuclear, so theirs must always be written out: torpedoes only.
LOADOUTS = {
    "ADF01_FALKEN": ["ADF01_Cannon_20mm", "ADF01_TLS", "AAM3_single_internal", "AAM2_single", "AAM2_single",
                     None, None, None, None],
    "ADFX02_Morgan": ["ADFX02_30MM_AUTOCANNON", "ADFX02_TLS", "ADFX02_PL_AAM2_single", "ADFX02_MR_AAM4_double",
                      None, None, None],
    "LVT_Columbia": [None, None, "LV_Columbia_T0_Mk48", "LV_Columbia_T1_Mk48"],
    "LVT_Leviathan": [None, None, "LV_Akula_T0_Fizik", "LV_Akula_T1_Fizik"],
}

# ---------------------------------------------------------------- how the war grows
# When a phase begins: a side's score, the earliest and the latest time in minutes after the phase before it.
# Then: aircraft the game keeps in the air for each side, both sides' income, and money for every pilot (in millions).
# NOWT's battle size setting raises the number of aircraft, as in the game's own missions. The original's income is 5.
OPENING_AIRCRAFT = 2
ARMIES = ("Armies", 100, 5, 12), (3, 5, 10)
FLEETS = ("Fleets", 250, 5, 12), (4, 6, 20)
GUNS = ("Great guns", 450, 5, 14), (4, 7, 40)
GIANTS = ("Giants", 800, 5, 15), (5, 8, 80)
ORBIT = ("Orbit", 1100, 5, 15), (5, 9, 120)

# What the factories change to: factory, product, seconds for each. The Equalizer mod and both sides' depots use it.
ARMY_FACTORIES = [
    ("bdf_landfac3", "Aryx_ADLT_01", 500), ("bdf_landfac4", "cwsp_Adats", 600), ("bdf_landfac5", "jp_afv8_dual30", 500),
    ("bdf_landfac2", "Aryx_FRCV_Artillery", 700), ("BDF_southFacGV_3", "jp_aerosentry_57_2", 700),
    ("pala_landfac5", "Aryx_ADLT_01", 500), ("pala_landfac7", "cwsp_Buk", 600), ("pala_landfac2", "cwsp_Strela10", 500),
    ("pala_landfac3", "cwsp_Osa", 700), ("PALA_southFacGV_3", "cwsp_Shilka", 700),
]
JET_FACTORIES = [("BDF_northFac4", "F16XL", 700), ("BDF_southFac7", "F35A_Vector2080", 1000),
                 ("PALA_northFac7", "MiG31B", 700), ("PALA_southFac7", "J20_NativeMinimum", 1000)]
SUPER_FACTORIES = [("BDF_southFac7", "ADF01_FALKEN", 1500), ("PALA_southFac7", "ADFX02_Morgan", 1500)]

# ---------------------------------------------------------------- what the phases add
# Every place on land was picked on the game's own terrain: level to within about 1.5 m, and clear of roads, buildings
# and the original's units. (x, height of the ground, z)

SAM_SITES = [
    (BOSCALI, "Cliffline Patriots", (67880, 10, 24500), 270,
     ["cwsp_MPQ53", "cwsp_PAC2", "cwsp_PAC2", "cwsp_PAC2", "HLT-M", "cwsp_PAC1", "cwsp_Adats"]),
    (BOSCALI, "Opal Hawks", (42800, 9.9, 1920), 270,
     ["cwsp_HPIR", "cwsp_PAR", "cwsp_CWAR", "cwsp_Hawk", "cwsp_Hawk", "cwsp_Hawk", "HLT-M"]),
    (BOSCALI, "Bridgehead flak", (15380, 9.8, 1520), 270, ["cwsp_Adats", "jp_aerosentry_57_2", "jp_lcv45_mmr_s3"]),
    (PRIMEVA, "Atoll S-300s", (-72980, 9.9, -27820), 90,
     ["cwsp_FlapLid", "cwsp_S300P", "cwsp_S300P", "cwsp_S300P", "Truck2-M", "cwsp_TinShield", "cwsp_ClamShell"]),
    (PRIMEVA, "Hogshead S-75s", (-11720, 10, 29180), 90,
     ["cwsp_Director", "cwsp_Launcher", "cwsp_Launcher", "cwsp_Launcher", "Truck2-M", "cwsp_P12", "cwsp_PRV17"]),
    (PRIMEVA, "Bifurca Buks", (-39080, 11.6, 10360), 90, ["cwsp_BukRadar", "cwsp_Buk", "cwsp_Buk"]),
]

# Name, key, from (x, z), to (x, z). They come in from the far sea beside the original's fleets, clear of where those
# appear, and stop well outside where those stop. The original's own carriers are the ones that decide the war.
CARRIER_GROUP = [("BDFS Charles de Gaulle", "R91CharlesDeGaulle_CVN", (56500, 41500), (17000, 25000)),
                 ("BDFS Akizuki", "Akizuki_DD", (55000, 42800), (15500, 26500)),
                 ("BDFS Constellation", "Constellation_FFG", (55000, 40300), (15500, 23500))]
ENEMY_CARRIER_GROUP = [("PNS Fujian", "Reasonix_Carrier004_Graybox", (-66500, -38500), (-17000, -25000)),
                       ("PNS Nanchang", "Type055_DD", (-65000, -39800), (-15500, -26500)),
                       ("PNS Kunming", "Type052D_DD", (-65000, -37300), (-15500, -23500))]
# Name, key, (x, height, z), heading, speed. Each waits near the other side's sea lane, more than 28 km from its bases.
DEEP = -57  # puts a submarine's deck about 50 m down, the depth its crew patrols at
SUBMARINE = [("BDFS Columbia", "LVT_Columbia", (-38000, DEEP, -38000), 0, 0)]
ENEMY_SUBMARINE = [("PNS Akula", "LVT_Leviathan", (30000, DEEP, 40000), 180, 0)]

# Our plugin Stonehenge Duel (src/stonehenge-duel) sees the end of the names and makes both guns slow, announced and
# blind below 600 m. Each only shoots at the other side's players. Name, then x, height of the ground, z.
WEST_GUN, EAST_GUN = "Stonehenge West (duel)", "Stonehenge East (duel)"
GUN_SITES = [
    (PRIMEVA, "West", (WEST_GUN, -23630, 9.9, -8710), (-23000, 9.5, -8490), (-23320, 10.2, -8500),
     (-23260, 9.9, -8600), ["cwsp_Buk", "cwsp_Shilka", "cwsp_Osa"]),
    (BOSCALI, "East", (EAST_GUN, 32910, 9.7, 350), (32380, 9.8, 330), (32600, 9.2, 600),
     (33440, 9.8, 330), ["cwsp_Adats", "jp_aerosentry_57_2", "SPAAG2"]),
]
ANTLIONS = [(BOSCALI, "Antlion East", (25890, 10.1, -1670), 270), (PRIMEVA, "Antlion West", (-19830, 9.9, -7390), 90)]

# In Escalation the flying fortress is Primeva's. Here it flies for Boscali, and Primeva has the battleships.
AERIAL_FLEET = [("Aigaion", "P1112_Aigaion", (62000, -47000), (3000, -13000)),
                ("Kottos", "P1113_Kottos", (59000, -50000), (-1000, -12000)),
                ("Gyges", "P1114_Gyges", (64000, -44000), (7000, -12000))]
BATTLE_FLEET = [("PNS Huaqing", "Huaqing_BB", (-67500, 33000), (-17000, 25000)),
                ("PNS Orlan", "cwnp_Orlan1144", (-69000, 31500), (-18500, 23500)),
                ("PNS Liren", "Liren_CG", (-69500, 34000), (-19000, 26500)),
                ("PNS Gorshkov", "AdmiralGorshkov_FFG", (-66000, 31500), (-16000, 23000))]
FALKENS = [("Garuda 1", "ADF01_FALKEN", (50000, 6000, 9000), 270, 260),
           ("Garuda 2", "ADF01_FALKEN", (50000, 6000, 10500), 270, 260)]
MORGANS = [("Strigon 1", "ADFX02_Morgan", (-50000, 6000, 1000), 90, 260),
           ("Strigon 2", "ADFX02_Morgan", (-50000, 6000, 2500), 90, 260)]
SKILL = {"Garuda 1": 1.3, "Garuda 2": 1.3, "Strigon 1": 1.3, "Strigon 2": 1.3}

# The last offensive takes the roads of the original's first one. Old type -> new types, in turn.
OFFENSIVE = {
    BOSCALI: {"MBT": ["Aryx_ADLT_01", "Aryx_ADLT_01", "MBT", "Aryx_FRCV_Artillery"],
              "SPAAG1": ["jp_anvil_twin57", "jp_aerosentry_57_2"], "6x6_1_AA": ["cwsp_Adats", "jp_afv8_dual30"],
              "RadarSAM1": ["jp_lcv45_mmr_s3"]},
    PRIMEVA: {"MBT1": ["Aryx_ADLT_01", "Aryx_ADLT_01", "MBT1", "Aryx_FRCV_Artillery"],
              "SPAAG2": ["jp_anvil_30", "cwsp_Shilka"], "6x6_1_AA": ["cwsp_Strela10", "cwsp_Osa"],
              "RadarSAM1": ["cwsp_Buk"]},
}

# Star Front starts its satellite race when its pads appear. It launches from minute 25 of the mission on. Each pad stands
# on an island of its own, with a cruiser off the coast. No laser towers here: over open sea they would burn the
# carriers that the war is about.
PADS = [(BOSCALI, "SF_Pad_Boscali", (72890, 10, 35730), 270, ("BDFS Ticonderoga", "Ticonderoga_CG", (72890, 37980))),
        (PRIMEVA, "SF_Pad_Primeva", (-59670, 29.9, -30790), 90, ("PNS Ustinov", "cwnp_Atlant1164", (-58170, -30790)))]

BANNED = ["UFO", "ADF11F_WeaponUAV"]

DESCRIPTION = """Terminal Control, with everything this modpack adds. Island hopping that grows for more than an hour, \
from light aircraft to weapons in orbit. Fly for either side, alone or together.

1. OPENING: light aircraft and the race for Feldspar International Airport.
2. ARMIES: Patriot, Hawk, S-300 and S-75 batteries go up on the islands. New vehicles leave the factories.
3. FLEETS: a modern carrier group and a submarine for each side.
4. GREAT GUNS: both sides wake a Stonehenge. Above 600 metres it can hit you from seventy-five kilometres away.
5. GIANTS: the flying fortress Aigaion against the battleship Huaqing, with the best pilots of both sides.
6. ORBIT: rockets go up. A radar satellite sees everything, and a strike satellite can wipe out an airbase.

Each phase begins once a side has fought well enough, or a while after the last one.

You win as in the game's own Terminal Control: hold every key airbase, or destroy the enemy's first carriers and \
factories so that fewer airbases are enough. Rank, money and your side's score unlock better aircraft and, late in the \
war, nuclear weapons."""


def build():
    war = flagship.War(STOCK, LOADOUTS, SKILL)
    for faction in war.mission["factions"]:
        faction["AIAircraftLimit"] = OPENING_AIRCRAFT
    first_convoy = [unit["UniqueName"] for unit in war.mission["vehicles"] if unit["waypoints"]]

    # Armies
    trigger, forces = ARMIES
    done = [war.tell("armies", "Both sides are mobilising. Expect heavy air defences on the islands and new vehicles "
                               "around the airport."),
            *war.economy("Armies", *forces), *war.retools("Army factory", ARMY_FACTORIES)]
    for number, (side, name, middle, degrees, keys) in enumerate(SAM_SITES):
        done.append(war.bring(name, war.group(side, name, middle, keys, degrees), 5 + 8 * number))
    war.phase(*trigger, done)

    # Fleets
    trigger, forces = FLEETS
    war.fly("Spawn submarines", BOSCALI, SUBMARINE)
    war.fly("Spawn enemy submarines", PRIMEVA, ENEMY_SUBMARINE)
    war.phase(*trigger, [
        war.tell("fleets", "New carrier groups: Charles de Gaulle from the north-east, Fujian from the south-west. "
                           "Sonar reports submarines in both sea lanes."),
        *war.economy("Fleets", *forces), *war.retools("Jet factory", JET_FACTORIES),
        war.bring("Boscali carrier group", war.fleet(BOSCALI, CARRIER_GROUP, 250), 5),
        war.bring("Primeva carrier group", war.fleet(PRIMEVA, ENEMY_CARRIER_GROUP, 75), 15),
        war.later("Submarines", 25, ["Spawn submarines", "Spawn enemy submarines"])])

    # Great guns: a minute's warning, then both wake up.
    trigger, forces = GUNS
    done = [war.tell("guns", "Something enormous is moving on the islands east and west of the airport. "
                             "All pilots: be ready to dive."),
            *war.economy("Great guns", *forces), war.weather("Storm", 0.7, 1500, 9)]
    for number, (side, place, (gun, x, ground, z), bunker, defence, middle, guards) in enumerate(GUN_SITES):
        site = [war.building(side, gun, "Gunmaggedon_R230N_Stonehenge", x, ground, z),
                war.building(side, f"Fire control {place}", "Gunmaggedon_Stonehenge_JammingFacility", *bunker),
                war.building(side, f"Close defence {place}", "Gunmaggedon_R110", *defence),
                *war.group(side, f"Guard {place}", middle, guards)]
        done.append(war.bring(f"Stonehenge {place}", site, 60 + 10 * number))
    done.append(war.later("Awake", 75, [
        war.tell("awake", "Stonehenge is awake, one on each side! Stay below 600 metres, or close to your own airbases."),
        war.bounty(BOSCALI, "STONEHENGE", [WEST_GUN], "Primeva's Stonehenge is burning! The sky is ours again.", 60),
        war.bounty(PRIMEVA, "STONEHENGE", [EAST_GUN], "Boscali's Stonehenge is burning! The sky is ours again.", 60)]))
    for number, (side, name, middle, degrees) in enumerate(ANTLIONS):
        done.append(war.bring(name, war.group(side, name, middle, ["Gen_Antlion"], degrees), 90 + 10 * number))
    war.phase(*trigger, done)

    # Giants
    trigger, forces = GIANTS
    war.fly("Spawn Garuda", BOSCALI, FALKENS)
    war.fly("Spawn Strigon", PRIMEVA, MORGANS)
    done = [war.tell("giants", "Large contacts! The flying fortress Aigaion is coming in from the south-east, and the "
                               "battleship Huaqing from the north-west."),
            *war.economy("Giants", *forces), *war.retools("Super factory", SUPER_FACTORIES),
            war.weather("Clearing", 0.25, 2600, 4),
            war.bring("Aerial fleet", war.fleet(BOSCALI, AERIAL_FLEET, 300), 5),
            war.bring("Battle fleet", war.fleet(PRIMEVA, BATTLE_FLEET, 100), 20),
            war.later("Giants marked", 40, [
                war.bounty(PRIMEVA, "AIGAION", ["Aigaion"], "The Aigaion is going down! Did you see that?", 100),
                war.bounty(BOSCALI, "HUAQING", ["PNS Huaqing"], "The Huaqing is sinking! The strait is open.", 100)]),
            war.later("Aces", 90, ["Spawn Garuda", "Spawn Strigon", war.tell(
                "aces", "Garuda flight is up for Boscali, Strigon flight for Primeva. The best of both sides.")])]
    for number, (side, changes) in enumerate(OFFENSIVE.items()):
        convoy = [name for name in first_convoy if war.unit(name)["faction"] == side]
        done.append(war.bring(f"{side} offensive", war.follow(convoy, f"{side} offensive 1", changes), 120 + 20 * number))
    war.phase(*trigger, done)

    # Orbit
    trigger, forces = ORBIT
    done = [war.tell("orbit", "Both sides are rolling rockets out to their pads. If one reaches orbit, there is nowhere "
                              "left to hide. Shoot it down on the pad or while it climbs."),
            *war.economy("Orbit", *forces), war.weather("Night front", 0.4, 2200, 6)]
    for number, (side, pad, (x, ground, z), degrees, (name, key, (east, north))) in enumerate(PADS):
        picket = war.fleet(side, [(name, key, (east, north), (east, north))], degrees)
        done += [war.bring(f"{name} on guard", picket, 5 + 10 * number),
                 war.bring(pad, [war.building(side, pad, "SF_LaunchPad", x, ground, z, degrees)], 40 + 5 * number)]
    war.phase(*trigger, done)

    # From eight in the morning. The clock runs ten times as fast, so the rockets go up in the evening.
    return war.finished(DESCRIPTION, {"allowEventContent": False}, {"timeOfDay": 16.5, "timeFactor": 1.0}, BANNED)


if __name__ == "__main__":
    parts.write(OUT, build())
