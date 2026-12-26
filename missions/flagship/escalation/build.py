#!/usr/bin/env python3
"""Writes the "Modpack Escalation" mission.

Usage: python missions/flagship/escalation/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import flagship
from flagship import parts
from parts import BOSCALI, PRIMEVA

STOCK = "Escalation"  # the game's own mission, in DATA/stock
OUT = flagship.DATA / "Modpack Escalation"

# One weapon per station, in the aircraft's own order (BepInEx/ModpackBalance-loadouts.txt lists the stations).
# The submarines' standard loadouts can be nuclear, so theirs must always be written out: torpedoes only.
LOADOUTS = {
    "RafaleM_AC8": ["autocannon_27mm_internal", None, "RafaleM_S_AAM2_single", "RafaleM_S_AShM1_single",
                    "RafaleM_S_AAM2_single", "RafaleM_S_AAM3_single", "TailHook_Multirole1"],
    "Su33_FlankerD": ["Su33_30MM_AUTOCANNON", None, "Su33_AAM2_single", None, "Su33_AAM2_single", "Su33_AAM1_single",
                      "Su33_AAM1_single", "Su33_AAM3_single", "TailHook_Multirole1"],
    "X02S_StrikeWyvern": ["gun_20mm_internal", None, "X02S_Darkfire_triple_internal", "X02S_Darkfire_triple_internal",
                          "X02S_SideBay_AAM3_single_internal", None, None, None, None],
    "CFA44_Nosferatu": ["CFA44_30MM_AUTOCANNON", "CFA44_ADMM_D", "CFA44_ADMM_D", None, "AAM2_single",
                        "AAM3_single_internal", None, None, None],
    "LVT_Columbia": [None, None, "LV_Columbia_T0_Mk48", "LV_Columbia_T1_Mk48"],
    "LVT_Leviathan": [None, None, "LV_Akula_T0_Fizik", "LV_Akula_T1_Fizik"],
}

# ---------------------------------------------------------------- how the war grows
# When a phase begins: a side's score, the earliest and the latest time in minutes after the phase before it.
# Then: aircraft the game keeps in the air for each side, both sides' income, and money for every pilot (in millions).
# NOWT's battle size setting raises the number of aircraft, as in the game's own missions.
OPENING_AIRCRAFT = 2
ARMIES = ("Armies", 100, 5, 12), (3, 3, 10)
FLEETS = ("Fleets", 250, 5, 12), (4, 4, 20)
GUNS = ("Great guns", 450, 5, 14), (4, 5, 40)
GIANTS = ("Giants", 800, 5, 15), (5, 7, 80)
ORBIT = ("Orbit", 1100, 5, 15), (5, 9, 120)

# What the factories change to: factory, product, seconds for each. The Equalizer mod and both sides' depots use it.
ARMY_FACTORIES = [
    ("bdflvf2_factory_large_3", "jp_lcv45_anvil57", 600), ("NorthFac6", "cwsp_Adats", 720),
    ("NorthFac5", "jp_aerosentry_57_2", 720), ("BDF_MBTFac1", "Aryx_FRCV_Artillery", 720),
    ("BDF_SuppFac1", "jp_afv8_dual30", 600),
    ("palalvf2_factory_large_3", "cwsp_Strela10", 600), ("palalvf1_factory_large_3", "cwsp_Osa", 720),
    ("RearFac4", "cwsp_Shilka", 720), ("factory_large_11", "Aryx_ADLT_01", 720),
    ("factory_large_20", "jp_linebreaker_sam_t", 720),
]
JET_FACTORIES = [("NorthFac10", "F15EX_MTD", 700), ("CityFac9", "RafaleM_AC8", 700),
                 ("MtnFac8", "Su57_Felon", 700), ("RearFac6", "Su33_FlankerD", 700)]
SUPER_FACTORIES = [("NorthFac10", "X02S_StrikeWyvern", 1500), ("MtnFac8", "CFA44_Nosferatu", 1500)]

# ---------------------------------------------------------------- the original's reinforcements, with new types

CONVOYS = {
    BOSCALI: ["SpawnConvoyFrom" + road for road in ("CityToEastFront", "CityToWestFront", "NorthToEastFront",
                                                    "NorthToWestFront")],
    PRIMEVA: ["SpawnConvoyFrom" + road for road in ("DesertToEastFront", "DesertToWestFront", "MountainToEastFront",
                                                    "MountainToWestFront")],
}
CONVOY_SWAPS = {
    BOSCALI: {"MBT": ["Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "SPAAG1": ["jp_aerosentry_57_2"],
              "SPAAG2": ["jp_anvil_twin57"], "AFV8_IFV": ["jp_afv8_dual30", "JP_AFV8_SPG127"],
              "AFV8_SAM": ["cwsp_Adats"], "HLT-MART": ["Aryx_HLT_HAIL"]},
    PRIMEVA: {"MBT1": ["Aryx_ADLT_01"], "SPAAG1": ["cwsp_Shilka"], "SPAAG2": ["jp_anvil_30"],
              "Linebreaker_SAM": ["jp_linebreaker_sam_t"], "RadarSAM1": ["cwsp_Buk"],
              "Linebreaker_APC": ["cwsp_Strela10", "cwsp_Osa"]},
}
# The last offensive, on the same roads: old type -> new types, in turn. What isn't listed stays at home.
OFFENSIVE = {
    BOSCALI: {"MBT": ["MBT", "MBT", "Aryx_ADLT_01", "Aryx_ADLT_01"], "AFV8_IFV": ["jp_afv8_dual30", "JP_AFV8_SPG127"],
              "SPAAG1": ["jp_anvil_twin57"], "RadarSAM1": ["cwsp_Adats"], "HLT-MART": ["jp_afv8_mlrs_lr"]},
    PRIMEVA: {"MBT1": ["MBT1", "MBT1", "Aryx_ADLT_01", "Aryx_FRCV_Artillery"], "Linebreaker_APC": ["Linebreaker_IFV"] * 2,
              "SPAAG1": ["jp_anvil_30"], "RadarSAM1": ["cwsp_Buk"], "Truck2-MLRS": ["jp_afv8_mrls60"]},
}

# One of these fleets comes for each side, the game picks which. Its carrier has to be sunk to win.
FLEET_SWAPS = {
    "SpawnBDF_FleetAlt": ("", "R91CharlesDeGaulle_CVN", "Gravely_DD"),
    "SpawnBDF_FleetAlt_1": ("_1", "Aryx_Supercarrier1", "Constellation_FFG"),
    "SpawnBDFFleetAlt_2": ("_2", "P_SuperCarrier1", "Ticonderoga_CG"),
    "SpawnBDF_FleetAlt_3": ("_3", "R91CharlesDeGaulle_CVN", "Akizuki_DD"),
}
ENEMY_FLEET_SWAPS = {
    "SpawnPALA_FleetAlt": ("", "Reasonix_Carrier004_Graybox", "Type055_DD"),
    "SpawnPALA_FleetAlt_1": ("_1", "P_SuperCarrier1", "cwnp_Atlant1164"),
    "SpawnBDF_FleetAlt_2": ("_2", "Reasonix_Carrier004_Graybox", "Type052D_DD"),
}

# ---------------------------------------------------------------- what the phases add
# Every place on land was picked on the game's own terrain: level to within about 1.5 m, and clear of roads, buildings
# and the original's units. (x, height of the ground, z)

SAM_SITES = [
    (BOSCALI, "Patriot battery", (15225, 90, 22205), 180,
     ["cwsp_MPQ53", "cwsp_PAC2", "cwsp_PAC2", "cwsp_PAC2", "HLT-M", "cwsp_PAC1", "cwsp_Adats"]),
    (BOSCALI, "Hawk battery", (-20355, 133.3, 31885), 180,
     ["cwsp_HPIR", "cwsp_PAR", "cwsp_CWAR", "cwsp_Hawk", "cwsp_Hawk", "cwsp_Hawk", "HLT-M"]),
    (BOSCALI, "K92 flak", (20205, 132.7, 11925), 180, ["cwsp_Adats", "jp_aerosentry_57_2", "jp_lcv45_mmr_s3"]),
    (PRIMEVA, "S-300 battery", (25545, 66.9, -17975), 0,
     ["cwsp_FlapLid", "cwsp_S300P", "cwsp_S300P", "cwsp_S300P", "Truck2-M", "cwsp_TinShield", "cwsp_ClamShell"]),
    (PRIMEVA, "S-75 battery", (-1855, 19.2, -21855), 0,
     ["cwsp_Director", "cwsp_Launcher", "cwsp_Launcher", "cwsp_Launcher", "Truck2-M", "cwsp_P12", "cwsp_PRV17"]),
    (PRIMEVA, "Dustbowl Buks", (14045, 140, -6055), 0, ["cwsp_BukRadar", "cwsp_Buk", "cwsp_Buk"]),
]

# Name, key, from (x, z), to (x, z). They come in from the sea around the original's
# fleets, clear of where those appear, and stop in deep water in the bay.
TASK_FORCE = [("BDFS Gravely", "Gravely_DD", (-14500, 73500), (-5500, 1000)),
              ("BDFS Constellation", "Constellation_FFG", (-15800, 74800), (-6500, 2000))]
ENEMY_TASK_FORCE = [("PNS Nanchang", "Type055_DD", (-52000, -48500), (-5000, -5000)),
                    ("PNS Gorshkov", "AdmiralGorshkov_FFG", (-53500, -47500), (-5500, -6000))]
# Name, key, (x, height, z), heading, speed. Each waits on the way of the other side's fleets, more than 28 km from bases.
DEEP = -57  # puts a submarine's deck about 50 m down, the depth its crew patrols at
SUBMARINE = [("BDFS Columbia", "LVT_Columbia", (-52000, DEEP, -37000), 0, 0)]
ENEMY_SUBMARINE = [("PNS Akula", "LVT_Leviathan", (-15000, DEEP, 64500), 0, 0)]

# Our plugin Stonehenge Duel (src/stonehenge-duel) sees the end of the names and makes both guns slow, announced and
# blind below 600 m. Each only shoots at the other side's players.
SOUTH_GUN, NORTH_GUN = "Stonehenge South (duel)", "Stonehenge North (duel)"
GUN_SITES = [(PRIMEVA, SOUTH_GUN, "South", (-34695, 20, -30835), ["cwsp_Buk", "cwsp_Shilka", "cwsp_Osa", "SPAAG2"]),
             (BOSCALI, NORTH_GUN, "North", (-35595, 20, 35385), ["cwsp_Adats", "jp_aerosentry_57_2", "cwsp_Adats", "SPAAG2"])]
ANTLIONS = [(BOSCALI, "Antlion North", (13485, 144.4, 21085), 180), (PRIMEVA, "Antlion South", (16325, 141.2, -18195), 0)]

BATTLE_FLEET = [("BDFS Yamato", "YamatoAegis_BB", (-3500, 73000), (-5500, 5000)),
                ("BDFS Defiant", "Defiant_BB", (-5500, 74500), (-6000, 3000)),
                ("BDFS Ticonderoga", "Ticonderoga_CG", (-2000, 74800), (-5500, 0)),
                ("BDFS Mogami", "Mogami_FFG", (-4000, 76000), (-6500, 1000))]
AERIAL_FLEET = [("Aigaion", "P1112_Aigaion", (-46000, -44000), (-2000, -12000)),
                ("Kottos", "P1113_Kottos", (-49500, -42000), (-5500, -10500)),
                ("Gyges", "P1114_Gyges", (-44500, -47500), (1500, -13500))]
WYVERNS = [("Garuda 1", "X02S_StrikeWyvern", (24000, 6000, 39000), 200, 260),
           ("Garuda 2", "X02S_StrikeWyvern", (25500, 6000, 39500), 200, 260)]
NOSFERATUS = [("Strigon 1", "CFA44_Nosferatu", (20000, 6500, -39000), 345, 260),
              ("Strigon 2", "CFA44_Nosferatu", (21500, 6500, -39500), 345, 260)]
SKILL = {"Garuda 1": 1.3, "Garuda 2": 1.3, "Strigon 1": 1.3, "Strigon 2": 1.3}

# Star Front starts its satellite race when its pads appear. It launches from minute 25 of the mission on.
PADS = [(BOSCALI, "SF_Pad_Boscali", (27965, 20, 37125), 216, "Laser North", (29105, 36865), "North pad guard",
         (27185, 20, 36405), ["cwsp_Adats", "jp_anvil_twin57", "jp_lcv45_mmr_s3"]),
        (PRIMEVA, "SF_Pad_Primeva", (35645, 20, -36535), 316, "Laser South", (36685, -36455), "South pad guard",
         (34805, 20, -36135), ["cwsp_Buk", "cwsp_Shilka", "jp_linebreaker_sam_t"])]

BANNED = ["UFO", "ADF11F_WeaponUAV"]

DESCRIPTION = """Escalation, with everything this modpack adds. One long war that grows for more than an hour, from light \
aircraft to weapons in orbit. Fly for either side, alone or together.

1. OPENING: light aircraft over the front.
2. ARMIES: Patriot, Hawk, S-300 and S-75 batteries go up. New vehicles leave the factories.
3. FLEETS: carriers, destroyers and submarines arrive.
4. GREAT GUNS: both sides wake a Stonehenge. Above 600 metres it can hit you from seventy-five kilometres away.
5. GIANTS: the flying fortress Aigaion against the battleship Yamato, with the best pilots of both sides.
6. ORBIT: rockets go up. A radar satellite sees everything, and a strike satellite can wipe out an airbase.

Each phase begins once a side has fought well enough, or a while after the last one.

You win as in the game's own Escalation: destroy all of the enemy's aircraft factories and sink the carrier that arrives \
with their fleet. Rank, money and your side's score unlock better aircraft and, late in the war, nuclear weapons."""


def build():
    war = flagship.War(STOCK, LOADOUTS, SKILL)
    for faction in war.mission["factions"]:
        faction["AIAircraftLimit"] = OPENING_AIRCRAFT

    # The original's own reinforcements bring the new types.
    for side, convoys in CONVOYS.items():
        for convoy in convoys:
            war.swap_group(convoy, CONVOY_SWAPS[side])
    for suffix, carrier, escort in FLEET_SWAPS.values():
        war.swap(f"BDF_Carrier{suffix}", carrier)
        war.swap(f"Frigate1{suffix}", escort)
        war.swap(f"BDF_Esc1{suffix}", "P_Corvette1")
        war.take_off(f"BDF_navyplane1{suffix}", "RafaleM_AC8", 1)
        war.take_off(f"BDF_navyplane2{suffix}", "RafaleM_AC8", 2)
        war.take_off(f"BDF_navyplane3{suffix}", "RafaleM_AC8", 3)
    for suffix, carrier, escort in ENEMY_FLEET_SWAPS.values():
        war.swap(f"PALA_Carrier{suffix}", carrier)
        war.swap(f"Destroyer1{suffix}", escort)
        war.swap(f"PALA_Esc1{suffix}", "Type056A_Corvette")
        war.take_off(f"PALA_navyplane1{suffix}", "Su33_FlankerD", 1)
        war.take_off(f"PALA_navyplane2{suffix}", "Su33_FlankerD", 2)
        war.take_off(f"PALA_navyplane3{suffix}", "Su33_FlankerD", 3)
    # The original describes the deck of one of its carriers, which now is another ship.
    war.mission["airbases"] = [base for base in war.mission["airbases"] if "PALA_Carrier" not in base["UniqueName"]]

    # Armies. The original's convoys set off now at the latest, and its fleets are under way.
    trigger, forces = ARMIES
    war.start("Mobilise", "NavalReinfMessageDelay", "Reinf_FromCityToEast", "Reinf_FromNorthToWest",
              "Reinf_FromDesertToEast", "Reinf_FromMountainToWest")
    done = [war.tell("armies", "Both sides are mobilising. Expect heavy air defences and new vehicles at the front."),
            *war.economy("Armies", *forces), *war.retools("Army factory", ARMY_FACTORIES), "Mobilise"]
    for number, (side, name, middle, degrees, keys) in enumerate(SAM_SITES):
        done.append(war.bring(name, war.group(side, name, middle, keys, degrees), 5 + 8 * number))
    war.phase(*trigger, done)

    # Fleets
    trigger, forces = FLEETS
    war.fly("Spawn submarines", BOSCALI, SUBMARINE)
    war.fly("Spawn enemy submarines", PRIMEVA, ENEMY_SUBMARINE)
    war.phase(*trigger, [
        war.tell("fleets", "Task forces are entering the bay from the north and the south-west. Sonar reports submarines "
                      "in both sea lanes."),
        *war.economy("Fleets", *forces), *war.retools("Jet factory", JET_FACTORIES),
        war.bring("Boscali task force", war.fleet(BOSCALI, TASK_FORCE, 180), 5),
        war.bring("Primeva task force", war.fleet(PRIMEVA, ENEMY_TASK_FORCE, 60), 15),
        war.later("Submarines", 25, ["Spawn submarines", "Spawn enemy submarines"])])

    # Great guns: a minute's warning, then both wake up.
    trigger, forces = GUNS
    done = [war.tell("guns", "Something enormous is moving on the western coast, in the north and in the south. "
                        "All pilots: be ready to dive."),
            *war.economy("Great guns", *forces), war.weather("Storm", 0.7, 1500, 9)]
    for number, (side, gun, place, (x, ground, z), guards) in enumerate(GUN_SITES):
        site = [war.building(side, gun, "Gunmaggedon_R230N_Stonehenge", x, ground, z),
                war.building(side, f"Fire control {place}", "Gunmaggedon_Stonehenge_JammingFacility", x + 900, ground, z),
                war.building(side, f"Close defence {place} 1", "Gunmaggedon_R110", x + 350, ground, z + 350),
                war.building(side, f"Close defence {place} 2", "Gunmaggedon_R110", x + 350, ground, z - 350),
                *war.group(side, f"Guard {place}", (x + 600, ground, z), guards, 90)]
        done.append(war.bring(f"Stonehenge {place}", site, 60 + 10 * number))
    done.append(war.later("Awake", 75, [
        war.tell("awake", "Stonehenge is awake, one on each side! Stay below 600 metres, or close to your own airbases."),
        war.bounty(BOSCALI, "STONEHENGE", [SOUTH_GUN], "Primeva's Stonehenge is burning! The sky is ours again.", 60),
        war.bounty(PRIMEVA, "STONEHENGE", [NORTH_GUN], "Boscali's Stonehenge is burning! The sky is ours again.", 60)]))
    for number, (side, name, middle, degrees) in enumerate(ANTLIONS):
        done.append(war.bring(name, war.group(side, name, middle, ["Gen_Antlion"], degrees), 90 + 10 * number))
    war.phase(*trigger, done)

    # Giants
    trigger, forces = GIANTS
    war.fly("Spawn Garuda", BOSCALI, WYVERNS)
    war.fly("Spawn Strigon", PRIMEVA, NOSFERATUS)
    done = [war.tell("giants", "Large contacts! The flying fortress Aigaion is coming in from the south-west, and the "
                          "battleship Yamato from the north."),
            *war.economy("Giants", *forces), *war.retools("Super factory", SUPER_FACTORIES),
            war.weather("Clearing", 0.25, 2600, 4),
            war.bring("Battle fleet", war.fleet(BOSCALI, BATTLE_FLEET, 180), 5),
            war.bring("Aerial fleet", war.fleet(PRIMEVA, AERIAL_FLEET, 55), 20),
            war.later("Giants marked", 40, [
                war.bounty(BOSCALI, "AIGAION", ["Aigaion"], "The Aigaion is going down! Did you see that?", 100),
                war.bounty(PRIMEVA, "YAMATO", ["BDFS Yamato"], "The Yamato is sinking! The bay is open.", 100)]),
            war.later("Aces", 90, ["Spawn Garuda", "Spawn Strigon", war.tell(
                "aces", "Garuda flight is up for Boscali, Strigon flight for Primeva. The best of both sides.")])]
    for number, (side, convoys) in enumerate(CONVOYS.items()):
        for part, convoy in enumerate(convoys[::3]):
            name = f"{side} offensive {part + 1}"
            done.append(war.bring(name, war.follow(war.convoy(convoy), name, OFFENSIVE[side]), 120 + 20 * (2 * number + part)))
    war.phase(*trigger, done)

    # Orbit
    trigger, forces = ORBIT
    done = [war.tell("orbit", "Both sides are rolling rockets out to their pads. If one reaches orbit, there is nowhere left "
                         "to hide. Shoot it down on the pad or while it climbs."),
            *war.economy("Orbit", *forces), war.weather("Night front", 0.4, 2200, 6)]
    for number, (side, pad, (x, ground, z), degrees, laser, (lx, lz), guard, middle, keys) in enumerate(PADS):
        site = [war.building(side, laser, "JP_STRATEGIC_LASER_300M", lx, ground, lz), *war.group(side, guard, middle, keys)]
        done += [war.bring(f"{guard} site", site, 5 + 10 * number),
                 war.bring(pad, [war.building(side, pad, "SF_LaunchPad", x, ground, z, degrees)], 40 + 5 * number)]
    done.append(war.later("Lasers", 70, [war.tell(
        "lasers", "Each pad has a laser tower. It burns ships and large aircraft from a hundred kilometres away. "
                  "Fighters are too small for it.")]))
    war.phase(*trigger, done)

    # From eight in the morning. The clock runs ten times as fast, so the rockets go up in the evening.
    return war.finished(DESCRIPTION, {"allowEventContent": False}, {"timeOfDay": 8.0, "timeFactor": 1.0}, BANNED)


if __name__ == "__main__":
    parts.write(OUT, build())
