"""What the test ranges share: the ships and targets, and the rules by which they appear. Each map's build.py gives the places.

missions/test-range/README.md explains the naming rules that NOWT's range menu relies on.
"""
import math
from dataclasses import dataclass, field

import parts
from parts import BAANISH, BOSCALI as FRIEND, GROUND_EX, GUNMAGEDDON, JPT_GROUND, LAND, NAVAL_PACK, PRIMEVA as ENEMY
from parts import SAM_PACK, SHIPS, SUBMARINES, TANK_PACK
from parts import building, mobile, objective, outcome, override, vec

# Seconds between a target area appearing and its ammunition being removed. Turrets fill
# their magazines while they start up, so doing it at once would be undone.
DISARM_DELAY = 4.0

# Ends the name of a Stonehenge that plays by the Stonehenge Duel plugin's rules: slower, announced shots that leave
# aircraft below 600 m alone. It only fires when "Targets shoot back" is on.
DUEL = " (duel)"

# ---------------------------------------------------------------- ships

# Fleets: id, name on the map, faction, ships as (key, east, north) in metres from the centre.
FLEETS = [
    ("us", "Ships: US surface group", ENEMY, [
        ("Ticonderoga_CG", 0, 0), ("Gravely_DD", 0, 900), ("Constellation_FFG", 0, -900),
        ("Battlecruiser2000_CG", 1100, 450), ("Cyclone_PB", -900, -450)]),
    ("bb1", "Ships: battleship row 1", ENEMY, [
        ("Missouri_BB", 0, 0), ("YamatoAegis_BB", 0, 1000), ("SuperAlsace_BB", 0, -1000), ("1509_Battleship1", 1300, 0)]),
    ("bb2", "Ships: battleship row 2", ENEMY, [
        ("Teton_BB", 0, 0), ("Defiant_BB", 0, 1000), ("Huaqing_BB", 0, -1000), ("1509_Battleship1_N", 1300, 0)]),
    ("cn1", "Ships: Chinese destroyers", ENEMY, [
        ("Type055_DD", 0, 0), ("Type052D_DD", 0, 900), ("Type052C_DD", 0, -900),
        ("Type054A_FFG", 1000, 450), ("Type054B_FFG", 1000, -450)]),
    ("cn2", "Ships: Chinese patrol group", ENEMY, [
        ("Liren_CG", 0, 0), ("Type053H_FFG", 0, 800), ("Type056A_Corvette", 0, -800), ("Type022E_PB", 800, 400)]),
    ("jp", "Ships: Japanese escort group", ENEMY, [
        ("Akizuki_DD", 0, 0), ("Takanami_DD", 0, 900), ("Shirane_DD", 0, -900), ("Mogami_FFG", 1000, 0)]),
    ("ru", "Ships: Russian fleet", ENEMY, [
        ("Project956E_DD", 0, 0), ("Project956EM_DD", 0, 900), ("AdmiralGorshkov_FFG", 0, -900)]),
    ("aryx", "Ships: Aryx expansion fleet", ENEMY, [
        ("Aryx_Battlecruiser1", 0, 0), ("Aryx_StrikeCarrier1", 0, 1000), ("Aryx_HeavyFrigate1", 0, -900),
        ("Aryx_MissileFrigate_Styx", 900, 450), ("Aryx_Gunboat1", 900, -450), ("Aryx_SupplyShip1", -2000, 0)]),
    ("2082", "Ships: Expansion 2082 and Rayleigh", ENEMY, [
        ("P_Cruiser1", 0, 0), ("P_Ekranoplan1", 0, 900), ("P_Corvette1", 0, -800),
        ("1509_Frigate2", 1000, 0), ("P_DroneBoat1", -700, 300)]),
    ("decks", "Carrier review (friendly, land here)", FRIEND, [
        ("P_SuperCarrier1", 0, 0), ("R91CharlesDeGaulle_CVN", 2000, 0),
        ("Aryx_LightCATOBAR1", -2000, 0), ("Aryx_EscortCarrier1", 0, 3000)]),
]

# Ships that join a fleet above once their pack is in: pack -> fleet -> ships.
MORE_SHIPS = {
    NAVAL_PACK: {
        "us": [("cwnp_CG47", 1100, -300), ("cwnp_DDG993", 1100, -1000), ("cwnp_CG52", -900, 450)],
        "ru": [("cwnp_Orlan1144", 1100, 450), ("cwnp_Atlant1164", 1100, -450), ("cwnp_Sarych956", -900, 0)],
    },
    BAANISH: {"2082": [("baanish_arsenal_188", 1100, -900), ("baanish_missile_boat", -700, -500)]},
}

# The marker where submarines patrol: id, name on the map. Only a marker: a mission can't start the boats' own captains,
# so NOWT launches them there. It finds the place by the objective's name.
SUBMARINE_PATROL = ("Area_subs", "Submarine patrol")

# ---------------------------------------------------------------- targets on land

# Ranges: id, name on the map, armed, then groups of targets: (east, north) of the range's centre, units as (key, east, north) of the group's centre,
# and last the packs it needs, all of them.
RANGES = [
    ("land", "Bombing range: buildings, armour, guns", False, [
        ((-200, 0), [  # a depot with bunkers around it
            ("factory_large", 0, 0), ("factory_large", 0, 150), ("factory_tall", 120, 0), ("storageTank", 120, 100),
            ("storageTank", 150, 100), ("storageTank", 120, 130), ("storageTank", 150, 130), ("ammoDump", -150, 0),
            ("ammunitionBunker", -150, 120), ("shelter1", -150, -120), ("pillbox", 0, -150),
            ("gabionBunker1", 60, -150), ("radarStation1", 250, 0), ("guardTower1", 250, 120)]),
        ((400, 700), [  # an armour column, for guns, rockets and cluster bombs
            ("MBT", -160, 0), ("MBT1", -120, 0), ("Linebreaker_IFV", -80, 0), ("AFV8_IFV", -40, 0), ("LCV45", 0, 0),
            ("Truck2-T", 40, 0), ("HLT-T", 80, 0), ("HLT-L", 120, 0), ("Truck2-MRAP", 160, 0),
            ("Linebreaker_APC", 200, 0)]),
        ((600, -600), [  # vehicles the mods add
            ("Aryx_ADLT_01", -120, 0), ("Aryx_HeavyCEV", -80, 0), ("Aryx_FRCV_Artillery", -40, 0),
            ("Aryx_CRVL_1_Mortar", 0, 0), ("Aryx_CRVL_1_Recon", 40, 0), ("Aryx_HLT_HSM", 80, 0),
            ("Aryx_HLT_HAIL", 120, 0)]),
        ((-800, -600), [  # an air defence site with its radar on, for anti-radiation missiles and jamming
            ("RadarSAM1", 0, 0), ("SAMTrailer1", 80, 60), ("HLT-R", -60, 60), ("SPAAG2", 80, -60),
            ("Linebreaker_SAM", -80, -60)]),
        ((100, 1150), [("1509_406buildingarty", -120, 0), ("R6_launcher", 0, 0), ("Dynamo_ashore", 120, 0)]),
    ], ()),
    ("live", "LIVE FIRE: air defences shoot back", True, [
        ((0, 0), [("RadarSAM1", 0, 0), ("HLT-R", 60, 60), ("SPAAG2", -80, 0), ("AFV8_SAM", 80, -40),
                  ("SPAAG1", 0, -80)]),
    ], ()),
    ("sovsam", "Air defences: Soviet SAM battery", False, [
        ((-200, 120), [("cwsp_Launcher", -60, 0), ("cwsp_Launcher", 60, 0), ("cwsp_Director", 0, 0),  # S-75
                       ("cwsp_P12", 0, 80)]),
        ((60, 120), [("cwsp_Neva", -50, 0), ("cwsp_Neva", 50, 0), ("cwsp_SNR125", 0, 0)]),  # S-125
        ((-200, -80), [("cwsp_Gammon", 0, 0), ("cwsp_SquarePair", 60, 0), ("cwsp_P35", 60, 60),  # S-200
                       ("cwsp_PRV17", 0, 60)]),
        ((60, -80), [("cwsp_S300P", -50, 0), ("cwsp_S300P", 50, 0), ("cwsp_FlapLid", 0, 0),  # S-300P
                     ("cwsp_TinShield", -30, 60), ("cwsp_ClamShell", 30, 60)]),
        ((-60, -230), [("cwsp_Buk", -90, 0), ("cwsp_BukRadar", -30, 0), ("cwsp_Osa", 30, 0),
                       ("cwsp_Strela10", 90, 0), ("cwsp_Shilka", 150, 0)]),
    ], (SAM_PACK,)),
    ("westsam", "Air defences: Western SAM battery", False, [
        ((-120, 60), [("cwsp_Hawk", -60, 0), ("cwsp_Hawk", 60, 0), ("cwsp_HPIR", 0, 0), ("cwsp_PAR", -40, 60),
                      ("cwsp_CWAR", 40, 60)]),
        ((120, 60), [("cwsp_PAC1", -60, 0), ("cwsp_PAC2", 60, 0), ("cwsp_MPQ53", 0, 0)]),
        ((0, -80), [("cwsp_Adats", 0, 0), ("cwsp_TPS77", 0, -80)]),
    ], (SAM_PACK,)),
    ("guns", "Gun park: Stonehenge and coastal guns", False, [
        ((0, 0), [("Gunmaggedon_R230N_Stonehenge", 0, 0), ("Gunmaggedon_Stonehenge_JammingFacility", -220, -150),
                  ("Gunmaggedon_R230", 200, -120)]),
        ((-220, 80), [("Emplacement_203mmCoastalGun", 0, -40), ("Emplacement_203mmCoastalGun", 0, 40)]),
        ((220, 60), [("Gunmaggedon_DP127", -30, 0), ("Gunmaggedon_C127", 30, 0)]),
        ((0, -210), [("Gunmaggedon_F120_AA", -90, 0), ("Gunmaggedon_F88_AA", -30, 0), ("Gunmaggedon_L40_AA", 30, 0),
                     ("Gunmaggedon_Searchlight", 90, 0)]),
    ], (GUNMAGEDDON,)),
    ("armour", "Armour park: guns, rockets, air defence", False, [
        ((0, 120), [("jp_afv8_gmc", -120, 0), ("JP_AFV8_SPG127", -80, 0), ("jp_afv8_dual30", -40, 0),
                    ("jp_afv8_ew", 0, 0), ("jp_lcv45_anvil57", 40, 0), ("jp_lcv45_mmr_s3", 80, 0),
                    ("jp_lcv25_aa23", 120, 0)]),
        ((0, -120), [("JP_AFV8_NL98", -120, 0), ("jp_afv8_madgms", -80, 0), ("jp_linebreaker_sam_t", -40, 0),
                     ("jp_anvil_30", 0, 0), ("jp_anvil_twin57", 40, 0), ("jp_aerosentry_57_2", 80, 0),
                     ("jp_lcv25_radar", 120, 0)]),
        ((-180, 0), [("jp_afv8_rgm98", 0, -60), ("afv8_glcm75", 0, -20), ("jp_afv8_mrls60", 0, 20),
                     ("jp_afv8_mlrs_lr", 0, 60)]),
    ], (JPT_GROUND,)),
]

# Groups that join a range above once their pack is in: pack -> range -> groups.
MORE_TARGETS = {
    GROUND_EX: {"armour": [((0, 0), [("Gen_Antlion", 0, 0)])]},  # a heavy railgun carrier, alone in the middle
    BAANISH: {
        "armour": [((80, 0), [("baanish_hlt_flak155", -30, 0), ("baanish_hlt_coastal", 0, 0), ("baanish_msv_drone", 30, 0)])],
        "live": [((0, 0), [("baanish_hlt_flak155", -60, 70)])],  # the only place to see its flak burst
    },
    TANK_PACK: {"armour": [
        ((0, 220), [("TankPack_M1A2", -120, 0), ("TankPack_Leopard1A5", -80, 0), ("TankPack_Pereh", -40, 0),
                    ("TankPack_VanguardLaser", 0, 0), ("TankPack_VanguardDrones", 40, 0), ("TankPack_Gremlin", 80, 0)]),
        ((0, -220), [("TankPack_T90M", -120, 0), ("TankPack_T72B3", -80, 0), ("TankPack_TOS1A", -40, 0),
                     ("TankPack_Railgun", 0, 0), ("TankPack_Behemoth", 40, 0), ("TankPack_Shahed", 80, 0),
                     ("TankPack_BrahMos", 120, 0)]),
    ]},
}

FLEET_RANGE = 15000
AREA_MARGIN = 300  # metres between an area's outermost unit and the ring round it
LARGEST_RING = 1500  # wider fleets stick out of their ring rather than filling the HUD with it


@dataclass
class Layout:
    """Where one map has everything. Places are in metres, x to the east and z to the north."""

    terrain: str
    airbases: dict  # the map's table in parts.py
    home_bases: dict  # airbase -> the name that players read. They are open and friendly, the map's other ones are closed.
    view: dict  # the camera's start: "Position" and "Rotation"
    home_carriers: list  # ships that are there from the start: key, x, z
    fleets: dict  # fleet -> centre (x, z), for every one in FLEETS
    ranges: dict  # range -> (x, ground height, z), distance at which it appears, for every one in RANGES
    submarines: tuple  # where they patrol, (x, 0, z), at least 35 m deep
    targets: dict = field(default_factory=dict)  # range -> groups that stand there instead of those in RANGES


def build(layout, description):
    ships, vehicles, buildings, objectives, outcomes = [], [], [], [], []
    first = []  # objectives that start with the mission

    def area(area_id, title, centre, size, distance, armed, names):
        """A marker, and an unmarked trigger that brings its units in when the player gets near, then empties
        their magazines. They are separate because the game draws a marker's range as a ring on the HUD."""
        spawn = f"Spawn_{area_id}"
        done = [spawn]
        outcomes.append(outcome("SpawnUnit", spawn, UnitsToSpawn=names))
        if not armed:
            disarm(area_id, names)
            done.append(f"StartDisarm_{area_id}")
        reach(f"Trigger_{area_id}", "", True, centre, [distance], done)
        # Flying over the area completes the first point. Nothing can complete the second, which has no range,
        # so the marker stays to find the way back by.
        reach(f"Area_{area_id}", title, False, centre, [size, 0], [])

    def reach(name, title, hidden, centre, ranges, done):
        objectives.append(objective(
            "ReachWaypoints", name, title, hidden, done, completeOrder="InOrder", completeSomePercent=0.5,
            completeOnEnterRange=True, waypoints=[{"Position": vec(*centre), "Range": float(r)} for r in ranges]))
        first.append(name)

    def size_of(offsets):
        """The radius of a circle about the centre that holds every unit, with a little room, up to a limit."""
        return min(LARGEST_RING, round(max(math.hypot(east, north) for east, north in offsets) + AREA_MARGIN, -2))

    def disarm(area_id, names):
        outcomes.append(outcome("StartObjective", f"StartDisarm_{area_id}", objectivesToStart=[f"Wait_{area_id}"]))
        objectives.append(objective("WaitSeconds", f"Wait_{area_id}", outcomes=[f"Disarm_{area_id}"],
                                    seconds=DISARM_DELAY))
        outcomes.append(outcome("ModifyUnit", f"Disarm_{area_id}", UnitsToModify=names, ammoLevel=override(0.0)))

    home = []
    for key, x, z in layout.home_carriers:
        home.append(f"TR_home_{key}")
        ships.append(mobile(key, FRIEND, home[-1], (x, SHIPS[key], z), 0))
    disarm("home", home)
    first.append("Wait_home")

    for fleet_id, title, side, members in FLEETS:
        x, z = layout.fleets[fleet_id]
        members = members + [ship for pack, fleets in MORE_SHIPS.items() if parts.has(pack) for ship in fleets.get(fleet_id, [])]
        names = []
        for key, east, north in members:
            names.append(f"TR_{fleet_id}_{key}")
            ships.append(mobile(key, side, names[-1], (x + east, SHIPS[key], z + north), 0 if side == FRIEND else 90))
        size = size_of([(east, north) for _, east, north in members])
        area(fleet_id, title, (x, 0, z), size, FLEET_RANGE, False, names)

    for range_id, title, armed, groups, packs in RANGES:
        (x, ground, z), distance = layout.ranges[range_id]
        if not all(parts.has(pack) for pack in packs):
            continue
        groups = layout.targets.get(range_id, groups) + [group for pack, ranges in MORE_TARGETS.items() if parts.has(pack)
                           for group in ranges.get(range_id, [])]
        names = []
        for (group_east, group_north), members in groups:
            for key, east, north in members:
                kind = next(k for k in LAND if key in LAND[k])
                names.append(f"TR_{range_id}_{len(names) + 1}_{key}" + (DUEL if key.endswith("_Stonehenge") else ""))
                make, into = (mobile, vehicles) if kind == "vehicles" else (building, buildings)
                position = (x + group_east + east, ground + LAND[kind][key], z + group_north + north)
                into.append(make(key, ENEMY, names[-1], position, 90))
        size = size_of([(group_east + east, group_north + north)
                        for (group_east, group_north), members in groups for _, east, north in members])
        area(range_id, title, (x, ground, z), size, distance, armed, names)

    if parts.has(SUBMARINES):
        name, title = SUBMARINE_PATROL
        reach(name, title, False, layout.submarines, [LARGEST_RING, 0], [])

    objectives.insert(0, objective("None", "Mission Start", outcomes=["StartRange"]))
    outcomes.insert(0, outcome("StartObjective", "StartRange", objectivesToStart=first))

    aircraft = {key: 99 for key in parts.FLYABLE_AIRCRAFT}
    return parts.mission(
        layout.terrain, description, layout.view,
        factions=[parts.faction(FRIEND, layout.view, supplies=aircraft, startingWarheads=999),
                  parts.faction(ENEMY, layout.view, preventJoin=True)],
        airbases=parts.airbases(layout.airbases, {name: (FRIEND, title) for name, title in layout.home_bases.items()}),
        environment={"timeOfDay": 10.0, "weatherIntensity": 0.15, "cloudAltitude": 2500.0},
        settings={"playerMode": "Singleplayer", "playerStartingRank": 7},  # 7 is Modpack Balance's; without it the game gives 6
        vehicles=vehicles, ships=ships, buildings=buildings, objectives=objectives, outcomes=outcomes)
