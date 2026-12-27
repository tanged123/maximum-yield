using System.Collections.Generic;

namespace VanillaMarkers;

/// <summary>
/// Which map symbol a vehicle or ship gets: one symbol per type of unit, the same for the game's units and those of mods.
/// Plain names only, so this can be checked without the game. The names are those in symbols/symbols.txt.
/// </summary>
internal static class MapSymbols
{
    /// <summary>The short type that the game shows for its vehicles, which many mods use as well.</summary>
    private static readonly Dictionary<string, string> ByCode = new Dictionary<string, string>
    {
        ["MBT"] = "tank", ["HT"] = "heavy_tank", ["TD"] = "tank_destroyer", ["IFV"] = "ifv", ["APC"] = "apc",
        ["MRAP"] = "recon", ["REC"] = "recon", ["AT"] = "anti_tank", ["ATGM"] = "anti_tank", ["UGV"] = "robot",
        ["ARTY"] = "artillery", ["MLRS"] = "rocket_artillery", ["TBM"] = "ballistic_missile", ["ASM"] = "cruise_missile", ["UAV"] = "drone_launcher",
        ["SPAAG"] = "aa_gun", ["AAA"] = "aa_gun", ["C-UAS"] = "sam_ir", ["AA"] = "sam_ir", ["SAM IR"] = "sam_ir", ["MANPADS"] = "sam_ir",
        ["SAM R"] = "sam_radar", ["LADS"] = "laser", ["RDR"] = "radar", ["EW"] = "jammer", ["CMD"] = "command",
        ["TRK"] = "supply", ["AMMO"] = "ammo", ["FUEL"] = "fuel", ["CEV"] = "engineer",
    };

    /// <summary>Units whose short type is missing, their own name, or too broad. By the name that missions use.</summary>
    private static readonly Dictionary<string, string> ByKey = Lines(@"
        recon             Aryx_CRVL_1_Recon jp_afv8_recon
        supply            jp_afv8_lsv ms17poacher_ddu
        ifv               jp_afv8_dual30
        tank              Aryx_ADLT_01
        anti_tank         LightTruck1_AT
        mortar            Aryx_CRVL_1_Mortar
        artillery         jp_afv8_gmc JP_AFV8_SPG127 Aryx_FRCV_Artillery Gen_Antlion
        rocket_artillery  TankPack_TOS1A jp_afv8_mrls60 jp_afv8_mlrs_lr
        cruise_missile    jp_afv8_rgm98 afv8_glcm75
        aa_gun            LightTruck1_AA jp_lcv25_aa23 jp_lcv45_anvil57 jp_aerosentry_57_2 jp_anvil_30 jp_anvil_twin57 cwsp_Shilka
        sam_ir            UGV1_SAM jp_afv8_madgms jp_linebreaker_sam_t cwsp_Strela10
        sam_radar         jp_lcv45_mmr_s3 JP_AFV8_NL98 cwsp_Osa cwsp_Adats cwsp_Buk cwsp_Hawk cwsp_PAC1 cwsp_PAC2 cwsp_S300P
        sam_fixed         cwsp_Launcher cwsp_Neva cwsp_Gammon SAMTrailer1 SAMTurret1 MC260_SAMTurret1 Aryx_MC260_IRSAM_Turret Emplacement1_MANPADS
        radar             jp_lcv25_radar cwsp_PAR cwsp_CWAR cwsp_P12 cwsp_P15 cwsp_TPS77 cwsp_BukRadar
        radar_fixed       cwsp_TinShield cwsp_ClamShell cwsp_PRV17 cwsp_P35 RadarContainer1 MC260_RadarContainer
        command           cwsp_HPIR cwsp_MPQ53 cwsp_FlapLid cwsp_SNR125 cwsp_Director cwsp_SquarePair Gunmaggedon_Stonehenge_JammingFacility
        searchlight       Gunmaggedon_Searchlight
        gun               Emplacement_203mmCoastalGun Emplacement_203mmCoastalGun_SPECIAL 1509_406buildingarty ms17poacher_springgun Gunmaggedon_RCWS145
        gun               Gunmaggedon_C127 Gunmaggedon_C127A Gunmaggedon_C127B Gunmaggedon_C127C Gunmaggedon_C127T Gunmaggedon_DP127
        aa_gun_fixed      Gunmaggedon_L25_AA Gunmaggedon_L40_AA Gunmaggedon_F88_AA Gunmaggedon_F120_AA Gunmaggedon_F120S_AA
        aa_gun_fixed      CRAMTrailer1 MC260_AAGunContainer_35 Emplacement1_23mm
        railgun           Gunmaggedon_R90 Gunmaggedon_R110 Gunmaggedon_R110AT Gunmaggedon_R230 Gunmaggedon_R230_HE Gunmaggedon_R230N Gunmaggedon_R230NL
        super_gun         Gunmaggedon_R230N_Stonehenge Gunmaggedon_R230N_X5 Gunmaggedon_R1200K Gunmaggedon_R9999

        patrol_boat       PatrolBoat1 Aryx_Gunboat1 Cyclone_PB
        landing_craft     LandingCraft1
        drone_boat        Aryx_USV1 P_DroneBoat1
        missile_boat      Aryx_MissileFrigate_Styx Type022E_PB
        corvette          Corvette1 P_Corvette1 Type056A_Corvette
        frigate           Frigate1 1509_Frigate2 AdmiralGorshkov_FFG Aryx_HeavyFrigate1 Constellation_FFG Mogami_FFG UT_Fathom
        frigate           Type053H_FFG Type054A_FFG Type054B_FFG
        destroyer         Destroyer1 UT_DynamoS cwnp_Sarych956 cwnp_DDG993 Akizuki_DD Gravely_DD Project956EM_DD Project956E_DD Shirane_DD
        destroyer         Takanami_DD Type052C_DD Type052D_DD Type055_DD
        cruiser           cwnp_Atlant1164 cwnp_CG47 cwnp_CG52 cwnp_Orlan1144 Aryx_Battlecruiser1 Aryx_StrikeCarrier1 Battlecruiser2000_CG
        cruiser           Liren_CG P_Cruiser1 Ticonderoga_CG
        battleship        1509_Battleship1 1509_Battleship1_N Defiant_BB Huaqing_BB Missouri_BB SuperAlsace_BB Teton_BB YamatoAegis_BB
        carrier           FleetCarrier1 Aryx_Supercarrier1 P_SuperCarrier1 Reasonix_Carrier004_Graybox R91CharlesDeGaulle_CVN
        light_carrier     Aryx_EscortCarrier1 Aryx_LightCATOBAR1
        assault_ship      AssaultCarrier1 SmallCarrier1
        submarine         UT_K99B UT_Maelstrom UT_Murmur UT_Scylla UT_Warden
        supply_ship       Aryx_SupplyShip1
        ekranoplan        P_Ekranoplan1
        flying_ship       P1112_Aigaion P1113_Kottos P1114_Gyges");

    /// <summary>Every symbol that a rule can give.</summary>
    internal static IEnumerable<string> Used
    {
        get
        {
            foreach (string symbol in ByCode.Values) yield return symbol;
            foreach (string symbol in ByKey.Values) yield return symbol;
            foreach (string symbol in new[] { "carrier", "frigate", "submarine", "sam_radar", "tank", "radar", "supply", "ammo_crate", "fuel_crate", "naval_crate" }) yield return symbol;
        }
    }

    /// <summary>Null for units that keep their own picture: aircraft, missiles, scenery, and buildings except the guns in the list.</summary>
    internal static string For(UnitKind kind, string key, string code, float antiAir, float antiSurface, float radar, string shownName = null)
    {
        if (kind == UnitKind.Submarine) return "submarine";
        if (kind == UnitKind.Other) return Cargo(code, key + shownName);
        bool ship = kind == UnitKind.Ship || kind == UnitKind.Carrier;
        if (!ship && kind != UnitKind.Vehicle && kind != UnitKind.Building) return null;
        if (key != null && ByKey.TryGetValue(key, out string symbol)) return symbol;
        if (kind == UnitKind.Building) return null; // the game draws it as a rectangle of its size
        // A unit of a mod that this list doesn't know yet.
        if (ship) return kind == UnitKind.Carrier ? "carrier" : "frigate";
        if (code != null && ByCode.TryGetValue(code, out symbol)) return symbol;
        if (antiAir > antiSurface) return "sam_radar";
        if (antiSurface > 0f) return "tank";
        return radar > 0f ? "radar" : "supply";
    }

    /// <summary>The game's containers and pallets, and those of mods. Its container-shaped scenery has another short type.</summary>
    private static string Cargo(string code, string names) =>
        code == "FUEL" ? "fuel_crate"
        : code != "CTNR" ? null
        : names.IndexOf("naval", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "naval_crate" : "ammo_crate";

    /// <summary>Each line is a symbol and the units that get it.</summary>
    private static Dictionary<string, string> Lines(string text)
    {
        var all = new Dictionary<string, string>();
        foreach (string line in text.Split('\n'))
        {
            string[] words = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < words.Length; i++) all.Add(words[i], words[0]);
        }
        return all;
    }
}
