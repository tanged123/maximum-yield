// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace VanillaMarkers
{
    /// <summary>What Vanilla Markers knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The units that get each map symbol, with a space between them.</summary>
        internal static readonly Dictionary<string, string> BySymbol = new Dictionary<string, string>
        {
            ["sam_ir"] = "6x6_1_AA AFV8_SAM UGV1_SAM Linebreaker_SAM TankPack_VanguardDrones jp_afv8_madgms jp_linebreaker_sam_t cwsp_Strela10",
            ["apc"] = "6x6_1_APC AFV8_APC Linebreaker_APC",
            ["anti_tank"] = "6x6_1_AT LightTruck1_AT TankPack_Pereh",
            ["ifv"] = "6x6_1_IFV AFV8_IFV Linebreaker_IFV jp_afv8_dual30",
            ["aa_gun"] = "SPAAG1 SPAAG2 LightTruck1_AA Truck2-CRAM jp_aerosentry_57_2 jp_anvil_30 jp_anvil_twin57 jp_lcv25_aa23 jp_lcv45_anvil57 cwsp_Shilka baanish_hlt_flak155",
            ["sam_fixed"] = "SAMTurret1 SAMTrailer1 MC260_SAMTurret1 Aryx_MC260_IRSAM_Turret cwsp_Neva cwsp_Gammon cwsp_Launcher",
            ["engineer"] = "HLT-E UGVDozer1 Aryx_HeavyCEV",
            ["command"] = "HLT-FC Truck2-FC TankPack_HLT_CP TankPack_MSV_CP cwsp_SquarePair cwsp_HPIR cwsp_MPQ53 cwsp_FlapLid cwsp_SNR125 cwsp_Director Gunmaggedon_Stonehenge_JammingFacility",
            ["supply"] = "HLT-L HLT-T Truck2-L Truck2-T jp_afv8_lsv ms17poacher_ddu",
            ["fuel"] = "HLT-FT Truck2-FT",
            ["artillery"] = "HLT-MART Aryx_FRCV_Artillery jp_afv8_gmc JP_AFV8_SPG127 Gen_Antlion",
            ["ammo"] = "HLT-M Truck2-M Aryx_MC260_HLT-ML",
            ["ballistic_missile"] = "HLT-TBM-N HLT-TBM Truck2-TBM Truck2-TBM-N Aryx_HLT_HSM Aryx_HLT_HSM_Nuke",
            ["radar"] = "HLT-R Truck2-R jp_lcv25_radar cwsp_BukRadar cwsp_PAR cwsp_CWAR cwsp_TPS77 cwsp_P12 cwsp_P15",
            ["aa_gun_fixed"] = "CRAMTrailer1 MC260_AAGunContainer_35 Gunmaggedon_F120_AA Gunmaggedon_F120S_AA Gunmaggedon_F88_AA Gunmaggedon_L25_AA Gunmaggedon_L40_AA",
            ["laser"] = "LaserTrailer1 Truck2-LADS TankPack_VanguardLaser",
            ["robot"] = "UGV1_grenade TankPack_Gremlin",
            ["recon"] = "LCV45 Truck2-MRAP Aryx_CRVL_1_Recon jp_afv8_recon",
            ["rocket_artillery"] = "Truck2-MLRS TankPack_TOS1A jp_afv8_mrls60 jp_afv8_mlrs_lr",
            ["sam_radar"] = "Truck2-RSAM RadarSAM1 Aryx_MC260_R9SAMLauncher Aryx_HLT_HAIL JP_AFV8_NL98 jp_lcv45_mmr_s3 cwsp_Osa cwsp_Buk cwsp_Adats cwsp_Hawk cwsp_PAC1 cwsp_PAC2 cwsp_S300P",
            ["radar_fixed"] = "RadarContainer1 MC260_RadarContainer cwsp_TinShield cwsp_ClamShell cwsp_P35 cwsp_PRV17",
            ["tank"] = "MBT1 MBT Aryx_ADLT_01 TankPack_Leopard1A5 TankPack_M1A2 TankPack_T72B3 TankPack_T90M",
            ["mortar"] = "Aryx_CRVL_1_Mortar",
            ["cruise_missile"] = "TankPack_BrahMos afv8_glcm75 jp_afv8_rgm98",
            ["drone_launcher"] = "TankPack_Shahed TankPack_DroneTruck",
            ["tank_destroyer"] = "TankPack_Railgun",
            ["heavy_tank"] = "TankPack_Behemoth TankPack_Kolos",
            ["jammer"] = "jp_afv8_ew",
            ["gun"] = "Gunmaggedon_C127 Gunmaggedon_C127A Gunmaggedon_C127B Gunmaggedon_C127C Gunmaggedon_C127T Emplacement_203mmCoastalGun Emplacement_203mmCoastalGun_SPECIAL Gunmaggedon_DP127 Gunmaggedon_RCWS145 ms17poacher_springgun",
            ["railgun"] = "Gunmaggedon_R110 Gunmaggedon_R230 Gunmaggedon_R230N Gunmaggedon_R230NL Gunmaggedon_R110AT Gunmaggedon_R90 Gunmaggedon_R230_HE",
            ["super_gun"] = "Gunmaggedon_R230N_X5 Gunmaggedon_R1200K Gunmaggedon_R9999 Gunmaggedon_R230N_Stonehenge",
            ["searchlight"] = "Gunmaggedon_Searchlight",
            ["assault_ship"] = "AssaultCarrier1 SmallCarrier1",
            ["frigate"] = "Frigate1 Aryx_HeavyFrigate1 1509_Frigate2 AdmiralGorshkov_FFG Constellation_FFG Mogami_FFG Type053H_FFG Type054A_FFG Type054B_FFG UT_Fathom",
            ["destroyer"] = "Destroyer1 Akizuki_DD Gravely_DD Shirane_DD Takanami_DD Type052C_DD Type052D_DD Type055_DD Project956E_DD Project956EM_DD cwnp_Sarych956 cwnp_DDG993 UT_DynamoS",
            ["carrier"] = "FleetCarrier1 Aryx_Supercarrier1 P_SuperCarrier1 Reasonix_Carrier004_Graybox R91CharlesDeGaulle_CVN",
            ["landing_craft"] = "LandingCraft1",
            ["corvette"] = "Corvette1 P_Corvette1 Type056A_Corvette",
            ["patrol_boat"] = "PatrolBoat1 Aryx_Gunboat1 Cyclone_PB",
            ["light_carrier"] = "Aryx_LightCATOBAR1 Aryx_EscortCarrier1",
            ["cruiser"] = "Aryx_StrikeCarrier1 Aryx_Battlecruiser1 P_Cruiser1 Liren_CG Ticonderoga_CG Battlecruiser2000_CG cwnp_Atlant1164 cwnp_Orlan1144 cwnp_CG52 cwnp_CG47",
            ["supply_ship"] = "Aryx_SupplyShip1",
            ["drone_boat"] = "Aryx_USV1 P_DroneBoat1",
            ["missile_boat"] = "Aryx_MissileFrigate_Styx Type022E_PB",
            ["ekranoplan"] = "P_Ekranoplan1",
            ["battleship"] = "1509_Battleship1 1509_Battleship1_N Huaqing_BB SuperAlsace_BB Teton_BB Defiant_BB Missouri_BB YamatoAegis_BB",
            ["flying_ship"] = "P1112_Aigaion P1113_Kottos P1114_Gyges",
            ["submarine"] = "UT_K99B UT_Maelstrom UT_Murmur UT_Scylla UT_Warden",
        };
    }
}
