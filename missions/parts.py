"""What the mission scripts share: aircraft and airbase tables, and the pieces of a mission file."""
import json
import math
import tomllib
from pathlib import Path

BOSCALI, PRIMEVA = "Boscali", "Primeva"

# ---------------------------------------------------------------- what the player can fly

UNITS = {file: tomllib.loads((Path(__file__).resolve().parent.parent / "units" / f"{file}.toml").read_text(encoding="utf-8"))
         for file in ("aircraft", "ships", "vehicles")}  # units/README.md explains the fields

VANILLA_AIRCRAFT = """COIN trainer VTOLTrainer1 AttackHelo1 UtilityHelo1 QuadVTOL1 CAS1 EW1 Fighter1
SmallFighter1 Multirole1 FastBomber1 Darkreach CargoJet1 UCAV1""".split()

# The order in which the missions list the aircraft of mods. Don't add to it: new ones come last by themselves.
ORDER = """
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
Su35S F4E_Phantom AC7_YF23_BlackWidowII
UFO ADF11F_WeaponUAV PWMK1
LVT_Leviathan LVT_Borei LVT_Ohio LVT_Columbia LVT_Belgorod
""".split()


def modded_aircraft():
    """Those that missions give out, and those they only ban: the UFO, drones that are weapons, submarines, which are for
    the computer only, and records with in_missions = false. The variants that the pack hides can't appear at all."""
    known = {key: unit for key, unit in UNITS["aircraft"].items() if unit.get("kind") != "hidden" and key not in VANILLA_AIRCRAFT}
    ordered = [key for key in ORDER if key in known] + [key for key in known if key not in ORDER]
    banned = [key for key in ordered if "kind" in known[key] or "in_missions" in known[key]]
    return [key for key in ordered if key not in banned], banned


MODDED_AIRCRAFT, OTHER_AIRCRAFT = modded_aircraft()

# What the test range stocks: everything a player can fly, also what in_missions = false keeps out of the other missions.
# The game skips the ones whose mod isn't installed.
FLYABLE_AIRCRAFT = VANILLA_AIRCRAFT + MODDED_AIRCRAFT + [key for key in OTHER_AIRCRAFT if "kind" not in UNITS["aircraft"][key]]

# ---------------------------------------------------------------- mods that may not be installed yet

# A mission that names a unit of a missing mod is broken, so missions ask has(pack) before using these mods' units.
# Once the game has loaded a mod, list it in PACKS_IN and run every missions/*/build.py.
SAM_PACK, NAVAL_PACK, GUNMAGEDDON, JPT_GROUND, GROUND_EX, SUBMARINES, TANK_PACK, BAANISH = PACKS = (
    "Cold War SAM Pack", "Cold War Naval Pack", "Gunmageddon", "Jp.T Ground Units Pack", "General's GroundEx1",
    "Submarine Pack", "Tank Pack", "Baanish Industries")
PACKS_IN = [SAM_PACK, NAVAL_PACK, GUNMAGEDDON, JPT_GROUND, GROUND_EX, SUBMARINES, TANK_PACK, BAANISH]


def has(pack):
    return pack in PACKS_IN


def pick(pack, new, old):
    """What to use with the pack in, and what without it."""
    return new if has(pack) else old


# ---------------------------------------------------------------- key -> height of a unit's origin above water or ground


def heights(file, building=False):
    """A unit whose record has no height can't be placed in a mission yet."""
    return {key: unit["height"] for key, unit in UNITS[file].items() if "height" in unit and unit.get("building", False) == building}


SHIPS = heights("ships")
LAND = {
    "vehicles": heights("vehicles"),
    "buildings": heights("vehicles", building=True) | {
        "factory_large": 10.5, "factory_tall": 24.7, "storageTank": 2.0, "ammoDump": 0.3, "ammunitionBunker": -1.5,
        "pillbox": 4.3, "radarStation1": 10.3, "guardTower1": 9.6, "shelter1": 0.1, "gabionBunker1": 0.7,
        "1509_406buildingarty": 6.0, "R6_launcher": 4.0, "Dynamo_ashore": 20.0,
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


# The maps of the New Maps plugin. Centres and towers as missions/new-maps/wars.py takes them from the map data.


def strips(map_name, *places):
    """The airfields of one of these maps, which are numbered in the map's own order: centre, control tower."""
    return {f"{map_name} Strip {number}": (centre, 1500.0, centre, tower)
            for number, (centre, tower) in enumerate(places, 1)}


HVITSUND = strips(  # bs.hvitsund, a fjord in the Antarctic
    "Hvitsund",
    ((9121.0, 124.29, -18578.0), "bs_controlTower1_6"),  # Polaris Field
    ((-9421.0, 81.36, -20070.0), ""),  # Nordkapp
    ((-11469.0, 1573.89, 21299.0), "bs_controlTower1_68"),  # Breen
    ((-21300.0, 1264.79, 11470.0), ""),  # Blåis
    ((25600.0, 178.16, -12950.0), ""),  # Tørrdal
    ((1000.0, 521.09, -6100.0), ""),  # Midtisen
    ((-17260.0, 542.41, -6500.0), ""),  # Vestbreen
    ((16460.0, 1521.89, 21460.0), ""),  # Storvidda
)

MARISOL = strips(  # bs.marisol, two tropical islands
    "Marisol Islands",
    ((37168.0, 15.92, -12698.0), "bs_controlTower1_10"),  # Marisol Main
    ((-38100.0, 9.32, 11469.0), "bs_controlTower1_29"),  # Isla Brava
    ((36650.0, 2.04, 5550.0), ""),  # Punta Ceniza
    ((-30195.0, 1.91, -5325.0), ""),  # Cayo Largo
)

KAIZEN = strips(  # bs.kaizen, a floating city around a space elevator
    "Kaizen",
    ((0.0, 9.0, 10600.0), "bs_controlTower1_3"),  # Kaizen International
    ((-14600.0, 13.0, -1000.0), ""),  # Republic Float
    ((14600.0, 13.0, -1000.0), ""),  # PALA Float
    ((0.0, 800.0, 0.0), ""),  # Kaizen Tower
)
# The land that New Maps adds beside the floats, each with a copy of the airport. Level, 12.95 m high, from 300 to 4,500 m south of the
# middle of the map. Closed unless a mission opens them, so missions that don't name them stay as they were. src/new-maps/NewLand.cs
KAIZEN_FIELDS = {
    "Kaizen Strip 5": ((-15900.0, 12.95, -2400.0), 1500.0, (-15900.0, 12.95, -2400.0), "bs_controlTower1_22"),  # Republic Field
    "Kaizen Strip 6": ((15900.0, 12.95, -2400.0), 1500.0, (15900.0, 12.95, -2400.0), "bs_controlTower1_30"),  # PALA Field
}

BASE_NAMES = {  # the names that players read, where a mission wants them instead of the keys above
    "City Airport": "Feldspar International Airport", "SE Airbase": "Ashwood Airbase", "NW Airbase": "Harmony Sands Airstrip",
    "Island7 Airstrip": "Bifurca Airport", "Island9 Airstrip": "Hogshead Airbase",
    "Island14 Airstrip": "Ashwood Auxiliary Airstrip", "SW Airbase": "Broken Atoll Airbase",
    "NE Airbase": "Cliffline Airbase", "Island5 Airstrip": "Opal Airport",
    "Airbase1": "Baftan Airbase", "Airbase2": "Karst Airbase", "Airbase3": "Red Belt Airstrip", "Airbase4": "Kuria Airbase",
    "Airbase5": "Durgha Mountain Complex", "Airbase6": "Murani Airbase", "Airbase7": "Badlands Airbase",
    "Airbase8": "Tyrzo Airbase", "Airbase9": "Bayer Airbase", "Airbase10": "Turowicz Spaceport", "Airbase11": "Lahar Airbase",
    "Airbase12": "Larix Airbase", "Airbase13": "Olis Airbase", "Airport1": "Pathara Airport",
    "Airport2": "Borealis International Airport", "Airport3": "Kramenka Airport",
    "Hvitsund Strip 1": "Polaris Field", "Hvitsund Strip 2": "Nordkapp", "Hvitsund Strip 3": "Breen",
    "Hvitsund Strip 4": "Blåis", "Hvitsund Strip 5": "Tørrdal", "Hvitsund Strip 6": "Midtisen",
    "Hvitsund Strip 7": "Vestbreen", "Hvitsund Strip 8": "Storvidda",
    "Marisol Islands Strip 1": "Marisol Main", "Marisol Islands Strip 2": "Isla Brava",
    "Marisol Islands Strip 3": "Punta Ceniza", "Marisol Islands Strip 4": "Cayo Largo",
    "Kaizen Strip 1": "Kaizen International", "Kaizen Strip 2": "Republic Float", "Kaizen Strip 3": "PALA Float",
    "Kaizen Strip 4": "Kaizen Tower", "Kaizen Strip 5": "Republic Field", "Kaizen Strip 6": "PALA Field",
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
        centre, capture_range, view, *tower = table[name]
        return {"IsOverride": True, "faction": side or "None", "UniqueName": name,
                "DisplayName": title or name, "Disabled": side is None, "Capturable": name in capturable,
                "CaptureDefense": float(capture_defense), "CaptureRange": capture_range, "Center": vec(*centre),
                "SelectionPosition": vec(*view), "Tower": tower[0] if tower else "", "VerticalLandingPoints": [], "ServicePoints": [],
                "roads": {"roads": []}, "runways": []}

    return [entry(name, *sides.get(name, ())) for name in table]


def district(name, title, side, centre, capture_range, capture_defense):
    """A place that the sides fight over: for the game an airbase, but without anything to land on or take off from."""
    return {"IsOverride": False, "faction": side, "UniqueName": name, "DisplayName": title, "Disabled": False, "Capturable": True,
            "CaptureDefense": float(capture_defense), "CaptureRange": float(capture_range), "Center": vec(*centre),
            "SelectionPosition": vec(*centre), "Tower": "", "VerticalLandingPoints": [], "ServicePoints": [],
            "roads": {"roads": []}, "runways": []}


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


NEVER = 86400  # seconds, for something that only a plugin can bring about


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

    def reveal(self, name, units):
        """Shows units to the side whose objective leads here, as if it had found them. Its missiles can then reach them."""
        self.outcomes.append(outcome("RevealUnit", name, UnitsToReveal=list(units)))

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

    def spent(self, name, targets, share, done):
        """When this share of the targets is destroyed, by whom ever. It belongs to neither side: vehicles drive towards the
        objectives of their own side, hidden ones too, and would leave the streets for a target that only this counts."""
        self.objectives.append(objective("DestroyUnits", name, outcomes=done, side="", completeOrder="CompleteSome",
                                         completeSomePercent=share, targetUnits=list(targets)))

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

    def weather(self, name, minutes, **changes):
        """Changes the weather over so many minutes: weather (0 to 1), cloudAltitude, windSpeed and so on."""
        fields = ("timeOfDay", "weather", "cloudAltitude", "windSpeed", "windTurbulence", "windHeading")
        self.outcomes.append(outcome("ModifyEnvironment", name, **{key: override(changes.get(key)) for key in fields},
                                     changeDelay=override(60.0 * minutes)))

    def open_base(self, name, airbase, defence):
        """From now on an airbase can be captured, against this much defence."""
        same = {"IsOverride": False, "Value": False}
        self.outcomes.append(outcome("ModifyAirbase", name, airbase=airbase, faction={"IsOverride": False, "Value": ""},
                                     disabled=same, capturable={"IsOverride": True, "Value": True},
                                     captureDefense=override(float(defence))))

    def take(self, name, airbase, done, side=BOSCALI, title=""):
        """Capturing an airbase, or holding several at the same time. Done at once if the side holds them already. It also
        shows the side's pilots where to go, and the player too if it has a title."""
        self.objectives.append(objective("CaptureAirbase", name, title, not title, done, side,
                                         completeOrder="CompleteAll", completeSomePercent=0.5,
                                         targetAirbases=[airbase] if isinstance(airbase, str) else list(airbase)))

    def after(self, name, targets, done, share=None):
        """When all these objectives are complete, or this share of them."""
        self.objectives.append(objective("CompleteOtherObjective", name, outcomes=done,
                                         completeOrder="CompleteSome" if share else "CompleteAll",
                                         completeSomePercent=share or 0.5, targetObjectives=list(targets)))


    # The ace squadrons of the plugin Ace Tiers. Its README, "For missions", explains the names, by which it finds these.

    def aces(self, squadron, done):
        """Calls a named squadron against the player's side. Done when it is beaten or has left. Without the plugin the
        time runs out instead, so the mission still gets to its end."""
        self.wait(f"Aces: {squadron}", 1800, done)

    def allied_aces(self, squadron, done):
        """Calls a named squadron to help against the one that is up. Done as soon as it is on its way."""
        self.wait(f"Allied aces: {squadron}", 1800, done)

    def ace_down(self, callsign, done):
        """Done when this pilot is shot down, and never if they leave."""
        self.wait(f"Ace down: {callsign}", NEVER, done)

    def aces_left(self, squadron, left, done):
        """Done when no more than so many of the squadron haven't been shot down."""
        self.wait(f"Aces left: {squadron} {left}", NEVER, done)

    def crashes(self, name, title, lives, done):
        """Losing so many aircraft. Every further player brings one more life. Bailing out counts when the aircraft hits
        the ground, not twice."""
        self.objectives.append(objective("CrashAircraft", name, title, not title, done, livesPerPlayer=1,
                                         extraLives=lives - 1, includeDestroy=True, includeEject=False))

    def join(self, name, title, units, done):
        """Shows friendly units on the HUD until a player has flown past one of them."""
        self.objectives.append(objective("ReachUnits", name, title, False, done, completeOrder="CompleteAny",
                                         completeSomePercent=0.5,
                                         targets=[{"TargetUnit": unit_name, "Range": 1500.0} for unit_name in units]))


def write(folder, mission):
    """Writes the mission under the name of its folder, which is the name the game shows."""
    folder.mkdir(exist_ok=True)
    text = json.dumps(mission, indent=1, ensure_ascii=False) + "\n"
    (folder / f"{folder.name}.json").write_text(text, encoding="utf-8", newline="\n")
    (folder / "meta.json").write_text(json.dumps({"FileName": folder.name}) + "\n", encoding="utf-8", newline="\n")
