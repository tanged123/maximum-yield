"""What the mission scripts share: aircraft and airbase tables, and the pieces of a mission file."""
import json
import math

BOSCALI, PRIMEVA = "Boscali", "Primeva"

# ---------------------------------------------------------------- what the player can fly

VANILLA_AIRCRAFT = """COIN trainer VTOLTrainer1 AttackHelo1 UtilityHelo1 QuadVTOL1 CAS1 EW1 Fighter1
SmallFighter1 Multirole1 FastBomber1 Darkreach CargoJet1 UCAV1""".split()

MODDED_AIRCRAFT = """
Aryx_F16M_KingViper Aryx_F22E_StrikeRaptor Aryx_LightFighter1 Aryx_Interceptor1 Aryx_CargoPlane1
Aryx_PropAttacker1 Aryx_LightHelicopter1 P_MiniDrone1 P_Trisurface1 A55BEvictor_Local
SuperBuccaneerS1A_Local NukeOps_Huntsmen SAH24_WildVepr 1509_palafighter1 kestrel PALA_KR44_Revenant
J20_NativeMinimum Eroge_J36_Yulong JF17_Thunder F35A_Vector2080 baanish_centurion baanish_praetor
AH16N_LittleOwl PB22Trident OH58D_Kiowa E9_Blackout P5_Mako YAL1
ASFX_ShindenII CFA44_Nosferatu X02S_StrikeWyvern XFA27_Scarface XFA33B_Fenrir ADF01_FALKEN ADFX02_Morgan
ADA01B_Adler ADF11F_Raven EA36_AC8 C31F_Transport
B1B_Lancer F15EX_MTD F15C_Eagle F15E_StrikeEagle F16XL MiG31B RafaleM_AC8 Su33_FlankerD Su57_Felon
qs46 A10E_Thunderbolt AH31_Kukri
JP_FS20_CTOL JP_FS20_E JP_EF20_G JP_KR67_B JP_KRB67_A JP_KR67_X2 JP_KC75 JP_AC75 jp_superheavy_ground_test jp_bg280_bomber
BlueThunder ka50_blackshark
MiG21K Su25_Frogfoot mig29_Fulcrum mig29smt_Fulcrum Su34_Fullback P220Primrose HeavyLiftTandem1 ms17poacher B52J
UT_Angler UT_Skua
Su35S F4E_Phantom
""".split()

# Known, but in no mission's stock: the game's joke UFO, and aircraft whose mods are new or still to be installed.
# Move a key to MODDED_AIRCRAFT to put it in the test range.
# The submarines (LVT_*) stay here: they are for the computer only. The test range's menu sends them out to hunt.
OTHER_AIRCRAFT = """
UFO ADF11F_WeaponUAV AC7_YF23_BlackWidowII PWMK1
LVT_Leviathan LVT_Borei LVT_Ohio LVT_Columbia LVT_Belgorod
""".split()

# ---------------------------------------------------------------- mods that may not be installed yet

# A mission that names a unit of a missing mod is broken, so missions ask has(pack) before using these mods' units.
# Once the game has loaded a mod, list it in PACKS_IN and run every missions/*/build.py.
SAM_PACK, NAVAL_PACK, GUNMAGEDDON, JPT_GROUND, GROUND_EX, SUBMARINES, TANK_PACK = PACKS = (
    "Cold War SAM Pack", "Cold War Naval Pack", "Gunmageddon", "Jp.T Ground Units Pack", "General's GroundEx1",
    "Submarine Pack", "Tank Pack")
PACKS_IN = [SAM_PACK, NAVAL_PACK, GUNMAGEDDON, JPT_GROUND, GROUND_EX, SUBMARINES, TANK_PACK]


def has(pack):
    return pack in PACKS_IN


def pick(pack, new, old):
    """What to use with the pack in, and what without it."""
    return new if has(pack) else old


# ---------------------------------------------------------------- ships: key -> height of its origin

SHIPS = {
    # Eroge Naval Collection
    "Constellation_FFG": 6.7, "Akizuki_DD": 8.5, "Type055_DD": 8.4, "Type052C_DD": 6.9, "SuperAlsace_BB": 11.9,
    "Battlecruiser2000_CG": 12.5, "Shirane_DD": 8.2, "Takanami_DD": 7.7, "Type054B_FFG": 6.6, "YamatoAegis_BB": 11.5,
    "AdmiralGorshkov_FFG": 7.6, "Defiant_BB": 8.0, "Huaqing_BB": 10.9, "Type054A_FFG": 4.6, "Project956EM_DD": 8.1,
    "Type022E_PB": 1.4, "Type056A_Corvette": 4.0, "Ticonderoga_CG": 10.2, "Liren_CG": 9.3, "Type052D_DD": 7.3,
    "Gravely_DD": 8.8, "Mogami_FFG": 6.2, "Project956E_DD": 7.8, "Type053H_FFG": 4.1, "Cyclone_PB": 2.1,
    "Missouri_BB": 10.3, "Teton_BB": 7.5, "R91CharlesDeGaulle_CVN": 10.1,
    # Aryx Naval Expansion and FS-41
    "Aryx_SupplyShip1": 5.0, "Aryx_Battlecruiser1": 5.3, "Aryx_MissileFrigate_Styx": 3.0, "Aryx_HeavyFrigate1": 1.5,
    "Aryx_Gunboat1": 1.8, "Aryx_StrikeCarrier1": 7.5, "Aryx_EscortCarrier1": 7.5, "Aryx_LightCATOBAR1": 7.5,
    "Aryx_Supercarrier1": 8.8,
    # Expansion 2082
    "P_Corvette1": 3.0, "P_SuperCarrier1": 5.0, "P_DroneBoat1": 0.5, "P_Ekranoplan1": 2.0, "P_Cruiser1": 8.8,
    # 1509 ShipPack
    "1509_Frigate2": 3.5, "1509_Battleship1": 3.0, "1509_Battleship1_N": 3.0,
    # Type 004
    "Reasonix_Carrier004_Graybox": 8.8,
    # Cold War Naval Pack
    "cwnp_CG47": 7.1, "cwnp_CG52": 7.1, "cwnp_DDG993": 7.1, "cwnp_Atlant1164": 7.1, "cwnp_Orlan1144": 7.1,
    "cwnp_Sarych956": 7.1,
}

# Height of each unit's origin above the ground, from the game's own missions and the mods' definitions.
LAND = {
    "vehicles": {
        "MBT": 1.5, "MBT1": 1.2, "Linebreaker_IFV": 1.2, "Linebreaker_APC": 1.2, "AFV8_IFV": 1.4, "AFV8_APC": 1.4,
        "LCV45": 1.3, "HLT-T": 0.9, "HLT-L": 0.9, "Truck2-T": 1.3, "Truck2-MRAP": 1.4,
        "RadarSAM1": 1.5, "SPAAG1": 1.3, "SPAAG2": 1.3, "Linebreaker_SAM": 1.3, "AFV8_SAM": 1.6, "HLT-R": 0.9,
        "SAMTrailer1": 2.0, "Truck2-TBM": 1.3,
        "Gunmaggedon_Searchlight": 0.9, "Gunmaggedon_L40_AA": 0.9, "Gunmaggedon_F88_AA": 0.1, "Gunmaggedon_F120_AA": 0.1,
        "Aryx_ADLT_01": 1.3, "Aryx_HeavyCEV": 1.6, "Aryx_FRCV_Artillery": 1.3, "Aryx_CRVL_1_Mortar": 1.0,
        "Aryx_CRVL_1_Recon": 1.0, "Aryx_HLT_HSM": 0.9, "Aryx_HLT_HAIL": 0.9,
        # Cold War SAM Pack: copies of the game's vehicles, so they stand as high as those
        "cwsp_Launcher": 2.0, "cwsp_Neva": 2.0, "cwsp_Gammon": 2.0,
        "cwsp_Director": 1.5, "cwsp_P12": 1.5, "cwsp_P15": 1.5, "cwsp_SNR125": 1.5, "cwsp_SquarePair": 1.5,
        "cwsp_P35": 1.5, "cwsp_PRV17": 1.5, "cwsp_S300P": 1.5, "cwsp_FlapLid": 1.5, "cwsp_ClamShell": 1.5,
        "cwsp_TinShield": 1.5, "cwsp_BukRadar": 1.5,
        "cwsp_Hawk": 0.9, "cwsp_HPIR": 0.9, "cwsp_PAR": 0.9, "cwsp_CWAR": 0.9, "cwsp_PAC1": 0.9, "cwsp_PAC2": 0.9,
        "cwsp_MPQ53": 0.9, "cwsp_TPS77": 0.9,
        "cwsp_Buk": 1.6, "cwsp_Osa": 1.6, "cwsp_Adats": 1.6, "cwsp_Strela10": 1.6, "cwsp_Shilka": 1.3,
        # Jp.T Ground Units Pack, copies like those, and General's GroundEx1
        "JP_AFV8_NL98": 1.6, "JP_AFV8_SPG127": 1.6, "jp_afv8_rgm98": 1.6, "afv8_glcm75": 1.6, "jp_afv8_gmc": 1.6,
        "jp_afv8_mrls60": 1.6, "jp_afv8_mlrs_lr": 1.6, "jp_afv8_dual30": 1.6, "jp_afv8_madgms": 1.6, "jp_afv8_ew": 1.6,
        "jp_linebreaker_sam_t": 1.3, "jp_anvil_30": 1.3, "jp_anvil_twin57": 1.3, "jp_aerosentry_57_2": 1.3,
        "jp_lcv25_aa23": 1.3, "jp_lcv25_radar": 1.3, "jp_lcv45_anvil57": 1.3, "jp_lcv45_mmr_s3": 1.3,
        "Gen_Antlion": 4.5,
        # Tank Pack
        "TankPack_M1A2": 1.4, "TankPack_Leopard1A5": 1.4, "TankPack_T90M": 1.4, "TankPack_T72B3": 1.4, "TankPack_TOS1A": 1.4,
        "TankPack_Pereh": 1.4, "TankPack_VanguardLaser": 1.4, "TankPack_VanguardDrones": 1.4, "TankPack_Railgun": 1.4,
        "TankPack_Behemoth": 1.4, "TankPack_Gremlin": 0.7, "TankPack_Shahed": 1.3, "TankPack_BrahMos": 1.3,
    },
    "buildings": {
        "factory_large": 10.5, "factory_tall": 24.7, "storageTank": 2.0, "ammoDump": 0.3, "ammunitionBunker": -1.5,
        "pillbox": 4.3, "radarStation1": 10.3, "guardTower1": 9.6, "shelter1": 0.1, "gabionBunker1": 0.7,
        "1509_406buildingarty": 6.0, "R6_launcher": 4.0, "Dynamo_ashore": 20.0,
        # Gunmageddon and its expansion
        "Gunmaggedon_R230N_Stonehenge": 0.0, "Gunmaggedon_Stonehenge_JammingFacility": 0.0,
        "Gunmaggedon_R230": 0.0, "Gunmaggedon_R110": 0.0,
        "Gunmaggedon_DP127": 0.0, "Gunmaggedon_C127": 0.0, "Emplacement_203mmCoastalGun": 0.15,
    },
}

# ---------------------------------------------------------------- airbases of each map

IGNUS = {  # Terrain_naval. Centre, capture range, view position: as the game's own missions on this map give them
    "City Airport": ((2206.0, 8.08, 4153.0), 2100.0, (2206.0, 8.08, 4153.0)),
    "SE Airbase": ((74648.0, 0.0, -28520.0), 2600.0, (73798.7, 13.29, -30105.7)),
    "NW Airbase": ((-75861.84, 13.6, 33605.49), 2283.0, (-76375.84, 10.97, 33652.69)),
    "Island7 Airstrip": ((-37929.88, 14.6, 11240.94), 713.0, (-38201.08, 14.6, 11257.04)),
    "Island9 Airstrip": ((-13454.6, 11.0, 30503.2), 1100.0, (-13327.36, 11.04, 31289.8)),
    "Island14 Airstrip": ((55365.0, 10.0, -27038.0), 1032.0, (55121.8, 9.84, -27373.5)),
    "SW Airbase": ((-74591.8, 12.5, -28639.36), 1394.0, (-75528.51, 9.38, -28557.09)),
    "NE Airbase": ((69687.6, 11.58, 26056.8), 1592.0, (70792.99, 7.73, 26749.83)),
    "Island5 Airstrip": ((42140.1, 9.64, -213.2), 879.0, (42324.8, 6.65, 95.2)),
}

HEARTLAND = {  # Terrain1
    "North Boscali Airbase": ((-18632.0, 138.8, 32049.0), 1561.0, (-18550.0, 137.1, 32192.7)),
    "Maris Airport": ((13042.0, 135.4, 19565.0), 1473.0, (12651.2, 136.3, 19059.4)),
    "K92 Highway Strip": ((18756.0, 136.2, 12406.0), 746.0, (18943.9, 132.8, 12575.0)),
    "Dustbowl Highway Strip": ((13326.0, 146.1, -7450.0), 746.0, (13351.4, 145.9, -7709.1)),
    "Sandrift Airbase": ((27807.9, 135.4, -18907.2), 975.0, (27574.7, 135.4, -19348.6)),
    "Agrapol Airbase": ((-1178.0, 140.0, -26941.0), 1463.0, (-1300.6, 141.5, -26787.9)),
    "Vigil Cay Naval Airbase": ((-33994.5, 18.4, -12111.0), 1332.0, (-34213.6, 20.0, -12459.1)),
    "South Boscali General Aviation": ((-9895.2, 136.6, -6309.6), 900.0, (-10265.0, 136.4, -6532.1)),
}

INVERNO = {  # Inland, the Inverno Highlands
    "Airbase1": ((-11267.0, 583.5, -30358.0), 1500.0, (-11248.9, 583.6, -30197.2)),
    "Airbase2": ((-37870.8, 337.7, 17986.0), 1250.0, (-37753.0, 337.9, 18560.0)),
    "Airbase3": ((-29634.0, 1355.0, -27806.0), 1000.0, (-29748.3, 1354.6, -27643.6)),
    "Airbase4": ((66087.0, 548.2, -22457.0), 2000.0, (66491.0, 543.9, -22544.0)),
    "Airbase5": ((40392.0, 1085.0, -66836.0), 1500.0, (40264.0, 1082.8, -66474.0)),
    "Airbase6": ((-48724.0, 1683.0, 5622.0), 1500.0, (-48673.9, 1684.9, 5882.8)),
    "Airbase7": ((15374.0, 849.7, -15775.0), 1200.0, (15548.1, 849.4, -16036.7)),
    "Airbase8": ((-3029.0, 1251.1, 6879.0), 1500.0, (-3209.3, 1252.8, 7372.8)),
    "Airbase9": ((23083.0, 341.8, 11047.0), 1000.0, (23369.2, 337.9, 11614.7)),
    "Airbase10": ((-52089.0, 697.9, -64254.0), 2500.0, (-52396.4, 698.2, -64195.2)),
    "Airbase11": ((57441.0, 512.0, 63596.0), 2000.0, (58308.5, 494.3, 63714.0)),
    "Airbase12": ((-36117.0, 112.0, 62250.0), 1300.0, (-35828.0, 110.7, 62619.7)),
    "Airbase13": ((49574.0, 385.2, 2830.0), 800.0, (49922.2, 384.6, 2545.2)),
    "Airport1": ((50994.0, 601.5, -51544.0), 1500.0, (50510.4, 604.5, -51994.7)),
    "Airport2": ((-15673.0, 99.0, 50629.0), 2500.0, (-14680.0, 97.7, 51216.2)),
    "Airport3": ((2853.0, 634.8, -50393.0), 2000.0, (3414.0, 637.6, -50396.0)),
}


def vec(x, y, z):
    return {"x": float(x), "y": float(y), "z": float(z)}


def heading(degrees):
    half = math.radians(degrees) / 2
    return {"x": 0.0, "y": round(math.sin(half), 6), "z": 0.0, "w": round(math.cos(half), 6)}


def override(value=None):
    return {"IsOverride": value is not None, "Value": 0.0 if value is None else value}


def unit(key, faction, name, position, degrees):
    return {"type": key, "faction": faction, "UniqueName": name, "globalPosition": vec(*position),
            "rotation": heading(degrees), "CaptureStrength": override(), "CaptureDefense": override()}


def aircraft(key, faction, name, position, degrees, speed, loadout, skill=1.0, bravery=1.0):
    """An aircraft in the air. loadout has one weapon key per station, None for an empty one. It must list every station
    in the aircraft's own order, or the game ignores it and uses the standard loadout."""
    weapons = [{"Type": "Weapon", "Key": weapon} if weapon else {"Type": "Empty"} for weapon in loadout]
    return unit(key, faction, name, position, degrees) | {
        "playerControlled": False, "playerControlledPriority": 0, "savedLoadout": {"Selected": weapons}, "livery": 0,
        "liveryType": "Builtin", "liveryName": "", "fuel": 1.0, "skill": skill, "bravery": bravery,
        "startingSpeed": float(speed)}


def mobile(*args):
    return unit(*args) | {"holdPosition": True, "skill": 0.5, "waypoints": []}


def driving(*args, to):
    """A vehicle that sets off for a place, by road where there is one, as soon as it appears."""
    return unit(*args) | {"holdPosition": False, "skill": 0.7,
                          "waypoints": [{"position": vec(*to), "objective": "Unit Spawn"}]}


def building(*args, builds="", every=900.0):
    """A building. A factory adds one aircraft of the type it builds to its side's stock, every so many seconds."""
    return unit(*args) | {"capturable": False, "Airbase": "",
                          "factoryOptions": {"productionType": builds, "productionTime": float(every)}}


def objective(kind, name, title="", hidden=True, outcomes=(), side=BOSCALI, **extra):
    return {"Type": kind, "UniqueName": name, "Faction": side, "DisplayName": title, "Hidden": hidden,
            "Outcomes": list(outcomes)} | extra


def outcome(kind, name, **extra):
    return {"Type": kind, "UniqueName": name} | extra


def faction(name, view, supplies=None, **changes):
    """One side, with nothing in stock but its supplies and no aircraft launched by the game itself."""
    return {
        "factionName": name, "preventJoin": False, "preventDonation": True,
        "supplies": [{"UnitType": key, "Count": count} for key, count in (supplies or {}).items()],
        "startingBalance": 999999.0, "playerJoinAllowance": 99999.0, "playerTaxRate": 0.0, "regularIncome": 0.0,
        "excessFundsDistributePercent": 0.25, "killReward": 1.0, "airSkillMultiplier": 1.0,
        "surfaceSkillMultiplier": 1.0, "startingWarheads": 0, "reserveWarheads": 0,
        "reserveAirframes": 0, "extraReservesPerPlayer": 0, "AIAircraftLimit": 0, "reduceAIPerFriendlyPlayer": 0.0,
        "addAIPerEnemyPlayer": 0.0, "reserveVehicles": 0, "ignoreCargoSupply": True,
        "restrictions": {"aircraft": [], "weapons": []},
        "cameraStartPosition": {"IsOverride": True, "Value": view},
    } | changes


def player_side(name, view, aircraft, money, **changes):
    """The side people play in a story mission: a short list of aircraft (key -> how many) and money for weapons.

    An aircraft is free from its rank on, and anyone may buy one earlier. So the rank a mission starts at decides what
    is free, and money (in millions) keeps the rest a goal. Aircraft that aren't listed are banned rather than just left
    out of stock, because the Equalizer mod gives out modded ones by itself.
    """
    known = VANILLA_AIRCRAFT + MODDED_AIRCRAFT + OTHER_AIRCRAFT
    unknown = set(aircraft) - set(known)
    if unknown:
        raise ValueError(f"add these to the aircraft lists first: {sorted(unknown)}")
    return faction(name, view, supplies=aircraft, **{
        "startingBalance": 1000.0, "playerJoinAllowance": float(money), "regularIncome": 4.0, "killReward": 2.0,
        "restrictions": {"aircraft": [key for key in known if key not in aircraft], "weapons": []}} | changes)


def story_settings(rank, multiplier):
    """Mission settings that go with player_side: the starting rank, how fast it rises, and no nuclear weapons."""
    return {"playerStartingRank": rank, "rankMultiplier": multiplier, "allowEventContent": False,
            "nuclearEscalationThreshold": 10000.0, "strategicEscalationThreshold": 10000.0}


NEUTRAL = "None"  # as an airbase's side: open, but nobody holds it yet


def airbases(table, sides, capturable=(), capture_defense=10.0):
    """All airbases of a map. sides gives (side, title) for the open ones, the rest are closed. A capturable one changes
    hands when units with a CaptureStrength outweigh its owner's within its capture range. That takes about
    capture_defense / strength seconds."""
    def entry(name, side=None, title=None):
        centre, capture_range, view = table[name]
        return {"IsOverride": True, "faction": side or "None", "UniqueName": name,
                "DisplayName": title or name, "Disabled": side is None, "Capturable": name in capturable,
                "CaptureDefense": float(capture_defense), "CaptureRange": capture_range, "Center": vec(*centre),
                "SelectionPosition": vec(*view), "Tower": "", "VerticalLandingPoints": [], "ServicePoints": [],
                "roads": {"roads": []}, "runways": []}

    return [entry(name, *sides.get(name, ())) for name in table]


def mission(terrain, description, view, factions, airbases, environment, settings=None, **units):
    """A whole mission file. units are its lists: aircraft, ships, objectives and so on."""
    lists = {key: [] for key in ("aircraft", "vehicles", "ships", "buildings", "scenery", "containers", "missiles",
                                 "pilots", "factions", "airbases", "unitGroups", "objectives", "outcomes")}
    return {
        "JsonVersion": 6,
        "MapKey": {"Type": "GameWorldPrefab", "Path": terrain},
        "missionSettings": {
            "description": description.replace("\n", "\v"), "allowEventContent": True, "Tags": [],
            "playerMode": "SingleAndMultiplayer", "allowRespawn": True, "playerStartingRank": 6, "rankMultiplier": 1.0,
            "successfulSortieBonus": 0.25, "nuclearEscalationThreshold": 0.0, "strategicEscalationThreshold": 0.0,
            "minRankTacticalWarhead": 0, "minRankStrategicWarhead": 0,
            "cameraStartPosition": {"IsOverride": True, "Value": view},
            "missionRoads": {"roads": []}, "missionSeaLanes": {"roads": []},
            "wrecksMaxNumber": 0, "wrecksDecayTime": 0.0,
        } | (settings or {}),
        "environment": {"timeOfDay": 12.0, "timeFactor": 0.0, "weatherIntensity": 0.0, "cloudAltitude": 2500.0,
                        "windSpeed": 0.0, "windTurbulence": 0.0, "windHeading": 0.0, "windRandom": 0.0,
                        "moonPhase": 14.0} | environment,
    } | lists | {"factions": factions, "airbases": airbases} | units


class Story:
    """Collects the flights, objectives and outcomes of a scripted mission. "done" is always a list of outcomes."""

    def __init__(self, loadouts, skill=None):
        self.loadouts, self.skill = loadouts, skill or {}
        self.aircraft, self.objectives, self.outcomes = [], [], []

    # What happens

    def start(self, name, *targets):
        self.outcomes.append(outcome("StartObjective", name, objectivesToStart=list(targets)))

    def stop(self, name, *targets):
        """Ends objectives without their outcomes, also those that never started."""
        self.outcomes.append(outcome("StopOrCompleteObjective", name, options="Stop", objectivesToStart=list(targets)))

    def say(self, name, text):
        self.outcomes.append(outcome("ShowMessage", name, Message=text, PlaySound=True, ObjectiveFactionOnly=False))

    def end(self, name, delay=6):
        """The side whose objective leads here wins, after a delay in which the last words are spoken."""
        self.outcomes.append(outcome("EndGame", name, endType="Victory", endDelay=float(delay)))

    def appear(self, name, units):
        """Makes ships, vehicles or buildings appear that the mission lists."""
        self.outcomes.append(outcome("SpawnUnit", name, UnitsToSpawn=list(units)))

    def fly(self, name, side, *groups):
        """Makes flights appear: (name, key, position, heading, speed). Returns their names."""
        flights = [flight for group in groups for flight in group]
        for unit_name, key, position, degrees, speed in flights:
            self.aircraft.append(aircraft(key, side, unit_name, position, degrees, speed, self.loadouts[key],
                                          skill=self.skill.get(unit_name, 1.0), bravery=10.0))
        names = [flight[0] for flight in flights]
        self.appear(name, names)
        return names

    def launch(self, name, limit):
        """How many aircraft the game keeps in the air for each side from now on."""
        self.outcomes.append(outcome("ModifyFaction", name, bothFactions=True, aiAircraftLimit=override(float(limit))))

    def retool(self, name, factory, builds, every):
        """Makes a factory build another aircraft, one every so many seconds."""
        self.outcomes.append(outcome("ModifyFactory", name, UnitsToModify=[factory], productionType=override(builds),
                                     productionTime=override(float(every)), productionChangeType="Set"))

    def disarm(self, name, units):
        """Takes away the units' ammunition. Turrets fill their magazines as they start, so wait a few seconds."""
        self.outcomes.append(outcome("ModifyUnit", name, UnitsToModify=list(units), ammoLevel=override(0.0)))

    def arm(self, name, units):
        """Fills up the units' ammunition again."""
        self.outcomes.append(outcome("ModifyUnit", name, UnitsToModify=list(units), ammoLevel=override(1.0)))

    # What it waits for

    def begin(self, done):
        self.objectives.append(objective("None", "Mission Start", outcomes=done, side=""))

    def wait(self, name, seconds, done, side=BOSCALI):
        self.objectives.append(objective("WaitSeconds", name, outcomes=done, side=side, seconds=float(seconds)))

    def kill(self, name, title, targets, done, share=None, hidden=False):
        """Destroying all targets, or this share of them."""
        self.objectives.append(objective("DestroyUnits", name, title, hidden, done,
                                         completeOrder="CompleteSome" if share else "CompleteAll",
                                         completeSomePercent=share or 0.5, targetUnits=list(targets)))

    def spot(self, name, targets, done):
        """The player's side finding any of these, by radar, sonar or eye. Hidden, as a marker would give them away."""
        self.objectives.append(objective("SpotUnit", name, outcomes=done, completeOrder="CompleteAny",
                                         completeSomePercent=0.5, targetUnits=list(targets)))

    def lose(self, name, title, targets, share, done):
        """Primeva's own goal, which also shows its pilots where to go: destroying this share of the targets."""
        self.objectives.append(objective("DestroyUnits", name, title, outcomes=done, side=PRIMEVA,
                                         completeOrder="CompleteSome", completeSomePercent=share,
                                         targetUnits=list(targets)))

    def reach(self, name, title, position, size, done, hidden=False):
        """Only players count. The HUD draws a marker's size as a ring, so give a wide area a hidden objective."""
        self.objectives.append(objective("ReachWaypoints", name, title, hidden, done, completeOrder="CompleteAll",
                                         completeSomePercent=0.5, completeOnEnterRange=True,
                                         waypoints=[{"Position": vec(*position), "Range": float(size)}]))

    def take(self, name, airbase, done, side=BOSCALI, title=""):
        """Capturing an airbase. It also shows the side's pilots where to go, and the player too if it has a title."""
        self.objectives.append(objective("CaptureAirbase", name, title, not title, done, side,
                                         completeOrder="CompleteAll", completeSomePercent=0.5,
                                         targetAirbases=[airbase]))

    def after(self, name, targets, done, share=None):
        """When all these objectives are complete, or this share of them."""
        self.objectives.append(objective("CompleteOtherObjective", name, outcomes=done,
                                         completeOrder="CompleteSome" if share else "CompleteAll",
                                         completeSomePercent=share or 0.5, targetObjectives=list(targets)))


def write(folder, mission):
    """Writes the mission under the name of its folder, which is the name the game shows."""
    folder.mkdir(exist_ok=True)
    text = json.dumps(mission, indent=1, ensure_ascii=False) + "\n"
    (folder / f"{folder.name}.json").write_text(text, encoding="utf-8", newline="\n")
    (folder / "meta.json").write_text(json.dumps({"FileName": folder.name}) + "\n", encoding="utf-8", newline="\n")
