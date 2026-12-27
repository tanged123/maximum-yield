using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModpackBalance
{
    /// <summary>Where a real-world weapon comes from. NATO marks the ones that most Western air forces share.</summary>
    [Flags]
    internal enum Nation
    {
        None = 0, NATO = 1, US = 2, France = 4, Europe = 8, Israel = 16, Japan = 32, Russia = 64, China = 128, Iran = 256,
        Any = 511
    }

    /// <summary>How strong an aircraft is meant to be, from the balance audit. It limits the modded weapons it can select.</summary>
    internal enum Tier { Fodder, Workhorse, Advanced, Elite, Bomber, Ace }

    /// <summary>The default tier and weapon nations of one aircraft.</summary>
    internal sealed class AircraftRule
    {
        internal readonly string Key;
        internal readonly string Name;
        internal readonly string Text;

        /// <summary>The default of an earlier version, which existing settings files still contain. Null if unchanged.</summary>
        internal readonly string Before;

        internal AircraftRule(string key, string name, Tier tier, string nations, string nationsBefore = null, Tier? tierBefore = null)
        {
            Key = key;
            Name = name;
            Text = $"{tier}; {nations}";
            if (nationsBefore != null || tierBefore != null) Before = $"{tierBefore ?? tier}; {nationsBefore ?? nations}";
        }
    }

    /// <summary>
    /// What each aircraft may select. Weapons are named as the hangar shows them. A weapon that is in none of these
    /// lists is a mod's own fictional one: every nation may use it, within the price limit of the aircraft's tier.
    /// </summary>
    internal static class Arsenal
    {
        /// <summary>The game's own missiles and bombs. They are never taken away from an aircraft.</summary>
        internal static readonly HashSet<string> Vanilla = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Piledriver TBM (20kt)", "ALND-4 (20kt)", "GPO-N (1.5kt)", "GPO-N (250kt)", "Q-4D (A2A)", "Q-4D (A2G)",
            "AIR-2 Genie", "Piledriver TBM", "StratoLance R9", "GBM-500LR", "AAM-36 Scimitar", "AShM-300",
            "Tusko-B (HE)", "ALM-C450", "AAM-29 Scythe", "NL-98", "ARAD-116", "AGM-99", "MMR-S3", "MLRS Rocket",
            "RAM-45", "IRM-S2", "Demolition Bomb", "AGM-68", "PAB-250LR", "ATP-1", "AGM-48", "Eyeball Mk.II",
            "AGR-24 Kingpin", "AT-145", "PAB-80LR", "AGR-18 Lynchpin", "IRM-S1", "GPO-500", "PAB-250", "PAB-125HD",
            "PAB-125", "70mm Light AT", "40mm Grenade"
        };

        internal static readonly Dictionary<string, Nation> Origin = Flatten(new Dictionary<Nation, string[]>
        {
            [Nation.NATO] = new[]
            {
                "AIM-9M", "AIM-9X", "AIM-120B", "AIM-120C-5", "AIM-120D", "GBU-12 Paveway II", "GBU-24 Paveway III",
                "GBU-54B LJDAM", "AGM-88C HARM", "GBU-31V2/B", "GBU-32B", "GBU-38/B", "ATMACA-AL", "MK 54 MAKO"
            },
            [Nation.US] = new[]
            {
                "AIM-7M", "AIM-9B", "AIM-54C", "AIM-174B", "GBU-39 SDB", "GBU-53/B SDB II", "GBU-62 LJDAM-ER",
                "GBU-64 JDAM-ER", "AGM-12C Bullpup", "AGM-62A Walleye II", "AGM-84H SLAM-ER", "AGM-88G AARGM-ER",
                "AGM-122 Sidearm", "AGM-130A-12", "AGM-154 JSOW", "AGM-154A JSOW", "AGM-158 JASSM", "AIM-160X SACM", "AIM-9Z Sidewinder II",
                "HAAWC MK 54",
                "Mk 82", "Mk 84", "CBU-87 CEM", "GBU-28", "GBU-31 JDAM", "GBU-38 JDAM", "AGM-158B JASSM-ER", "AGM-158C LRASM",
                "ADM-160B MALD", "ADM-160C MALD-J", "Mk 62 Quickstrike", "Mk 65 Quickstrike", "AGM-86B ALCM", "B83", "AN/ASQ-153 Pave Spike", "BLU-27/B Napalm"
            },
            [Nation.France] = new[]
            {
                "MICA-EM", "AS-30L", "AS-37 ARMAT", "AASM 250 HAMMER", "ASN4G", "AM39E Exocet"
            },
            [Nation.Europe] = new[]
            {
                "AIM-132 ASRAAM", "IRIS-T", "Brimstone", "PGM 500", "PGM 2000", "RBS-15", "Stratus RS", "MBDA METEOR", "StormX Shadow"
            },
            [Nation.Israel] = new[]
            {
                "Python-5", "Derby", "Delilah", "SPICE 250", "SPICE 1000", "SPICE 2000", "Spike-ER", "Spike NLOS"
            },
            [Nation.Japan] = new[]
            {
                "AAM-3", "AAM-4", "ASM-2", "ASM-3"
            },
            [Nation.Russia] = new[]
            {
                "R-24R", "R-24T", "R-27R", "R-27T", "R-77", "Kh-29L", "R-27ER", "R-27ET", "R-60M", "R-73", "R-77-1", "Kh-25ML", "Kh-29T",
                "Kh-31P", "Kh-35U", "Kh-38ML", "Kh-38MT", "Kh-58UShK", "Kh-59", "Kh-59MK2", "KAB-500L", "KAB-500Kr",
                "KAB-1500L", "UPAB-1500B", "Grom-2", "PJ-10 BrahMos", "P-270 Moskit", "P-500 Bazalt", "K-30M",
                "3M22 Zircon", "3N22 Zircon 250kt", "APR-3M ORLAN", "PLAB-250",
                "S-8KOM", "S-8OFP2", "S-8OM", "S-8TsM", "S-13B", "S-13T", "S-13DF", "Vikhr", "9M39", "FAB-250 M62",
                "FAB-250 N1", "FAB-500 N3", "PTAB", "AO",
                "R-74M2", "Kh-31PD", "Kh-31AD", "Kh-59M", "Kh-59MK", "Kh-69", "Kh-69 Cluster", "Grom-1", "KAB-250LG", "KAB-500Kr-M", "KAB-500LG", "KAB-500L-K"
            },
            [Nation.China] = new[]
            {
                "PL-2", "PL-5EII", "PL-8B", "PL-10", "PL-11", "PL-12A", "PL-15E", "PL-16E", "PL-17E", "TY-90",
                "KD-88", "LS-6 250", "LS-6 500", "GB250", "GB500", "GB6A Cluster", "GB6B Penetrating Warhead",
                "LD-10", "CM-102", "CM-401", "YJ-12", "YJ-15E", "YJ-17", "YJ-18E", "YJ-19", "YJ-20 ASBM",
                "YJ-20A TNBM", "YJ-91"
            },
            [Nation.Iran] = new[]
            {
                "Yasser", "Sedjeel", "Shahed-136"
            },
        });

        /// <summary>Real weapons that a newer one in the same lists replaces. Only the weakest aircraft still offer them.</summary>
        internal static readonly HashSet<string> Outdated = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AIM-7M", "AIM-9B", "AIM-9M", "AIM-54C", "AIM-120B", "AGM-12C Bullpup", "AGM-62A Walleye II", "AGM-88C HARM",
            "AGM-122 Sidearm", "AGM-130A-12", "GBU-24 Paveway III", "GBU-62 LJDAM-ER", "AS-30L", "AS-37 ARMAT", "PGM 500",
            "PGM 2000", "R-24R", "R-24T", "R-27R", "R-27ER", "R-27ET", "R-60M", "Kh-25ML", "Kh-29T", "Kh-59", "PL-2",
            "PL-5EII", "PL-8B", "PL-11", "PL-12A", "GB250", "GB500"
        };

        /// <summary>Weapons that the audit keeps for aces and special missions.</summary>
        internal static readonly HashSet<string> AceOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AAM-45N Sabre", "GSB-N Repentance (3.0MT)", "GTX-690", "???", "3M22 Zircon", "3N22 Zircon 250kt" // ??? is the UFO's
        };

        /// <summary>
        /// Weapons that a mod made for its own special aircraft, and the ordinary aircraft that keep them. Other mods copy
        /// them, but nothing else carries them, apart from the superplanes, which share theirs.
        /// </summary>
        internal static readonly Dictionary<string, string> MadeFor = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Ace Combat
            ["Darkfire"] = "EA36_AC8", ["Starfire"] = "", ["AAM-I"] = "", ["ADMM Pod"] = "", ["MPBM (1.5kt)"] = "", ["LSWM"] = "",
            ["MSTM Multi-Role"] = "", ["FAEB Fuel-Air Bomb"] = "", ["SFFS Cluster Dispenser"] = "", ["UAV-45 Malgebolg"] = "",
            ["Weapon UAV (PLSL)"] = "", ["Electromagnetic Launcher"] = "", ["Arclight EML (24 rounds)"] = "", ["Tactical Laser (TLS)"] = "",
            ["Tactical Laser System"] = "", ["Z.O.E. Tactical Laser System"] = "", ["Zoisite TLS Pod"] = "",
            // FR-80 Huntsman
            ["AIM-X Stratos"] = "NukeOps_Huntsmen", ["AIM-Y Archangel"] = "NukeOps_Huntsmen", ["AShM-X Sea Wraith"] = "NukeOps_Huntsmen",
            ["AGM-X Maul"] = "NukeOps_Huntsmen", ["AGM-X Maul-250"] = "NukeOps_Huntsmen", ["AGM-XP Maul-P"] = "NukeOps_Huntsmen",
            ["AGM-XH Helios"] = "NukeOps_Huntsmen", ["AGM-XH Helios-M"] = "NukeOps_Huntsmen", ["AGM-XN Helios-N (20kt)"] = "NukeOps_Huntsmen",
            ["Solstice (1 Mt)"] = "NukeOps_Huntsmen", ["M92 Kestrel  /  92× Dart II"] = "NukeOps_Huntsmen",
            ["120kw Medusa Laser"] = "NukeOps_Huntsmen", ["220kw HADES Laser"] = "NukeOps_Huntsmen", ["Stealth Jammer Pod"] = "NukeOps_Huntsmen",
            // FS-41 Eclipse
            ["AAM-45 Sabre"] = "Aryx_Interceptor1"
        };

        private const string TorpedoBombers =
            "P5_Mako, Aryx_CargoPlane1, QuadVTOL1, Darkreach, FastBomber1, PB22Trident, B1B_Lancer, baanish_centurion, baanish_praetor";

        /// <summary>
        /// Weapons for a special job, and the only aircraft that offer them, whatever their tier. The Submarine Pack puts its
        /// anti-submarine weapons on nearly everything, but hunting submarines is for patrol planes and helicopters. The
        /// Torpedo mod's large torpedoes are for patrol planes and bombers. Its nuclear one follows the rule for nuclear weapons.
        /// </summary>
        internal static readonly Dictionary<string, HashSet<string>> OnlyOn = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["MK 54 MAKO"] = Keys("P5_Mako, Aryx_CargoPlane1, QuadVTOL1, UtilityHelo1, AttackHelo1, OH58D_Kiowa, AH16N_LittleOwl"),
            ["HAAWC MK 54"] = Keys("P5_Mako, Aryx_CargoPlane1"),
            ["APR-3M ORLAN"] = Keys("SAH24_WildVepr"),
            ["PLAB-250"] = Keys("SAH24_WildVepr"),
            ["AN/SSQ-53F"] = Keys("P5_Mako, Aryx_CargoPlane1, QuadVTOL1, UtilityHelo1, AttackHelo1, OH58D_Kiowa, AH16N_LittleOwl, SAH24_WildVepr"),
            ["SCT-350 'Mako'"] = Keys(TorpedoBombers), ["Type-88 'Lemon'"] = Keys(TorpedoBombers), ["HT-200 'Hammerhead'"] = Keys(TorpedoBombers),
            // A nuclear depth bomb. Superplanes had it even on wingtips and missile doors.
            ["B57 NDB"] = Keys(TorpedoBombers),
            // Undertow puts its own on nearly every aircraft too. Its light torpedo does the MK 54's job, so it stays with
            // Undertow's own two aircraft. Its small depth charge has no counterpart, the heavy ones need a large aircraft.
            ["LT-324 ASW torpedo"] = Keys("UT_Angler, UT_Skua"),
            ["LT-324G glide ASW torpedo"] = Keys("UT_Skua"),
            ["DCB-200 depth charge"] = Keys("UT_Angler, UT_Skua, P5_Mako, Aryx_CargoPlane1, QuadVTOL1, UtilityHelo1, AttackHelo1"),
            ["DCB-500 depth charge"] = Keys("UT_Skua, " + TorpedoBombers),
            ["DCB-1500 depth charge"] = Keys("UT_Skua, " + TorpedoBombers),
            ["DCB-C6 depth charge"] = Keys("UT_Skua, " + TorpedoBombers),
            ["DCB-N15 nuclear depth bomb"] = Keys("UT_Skua, " + TorpedoBombers),
            // One to an aircraft: StarFront and our Star Front Carriers hang a single one from the middle of these. Any other
            // aircraft with a copy of the Ifrit's pylons would take one on every pylon.
            ["ASM-9A Mjolnir"] = Keys("Multirole1, Fighter1, Aryx_Interceptor1, Aryx_F22E_StrikeRaptor, ADA01B_Adler, ADF01_FALKEN, ADFX02_Morgan, ASFX_ShindenII, CFA44_Nosferatu, X02S_StrikeWyvern, XFA27_Scarface")
        };

        /// <summary>
        /// Weapons that a second mod adds under another name, and the one that stays. The R-27ER has the same name in both
        /// mods, so it goes by the key of its rack.
        /// </summary>
        internal static readonly Dictionary<string, string> SameAs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["AIM-9M Sidewinder"] = "AIM-9M", ["AIM-9X Sidewinder"] = "AIM-9X", ["AIM-120D AMRAAM"] = "AIM-120D", ["AIM-2000 IRIS-T"] = "IRIS-T",
            ["MBDA Brimstone"] = "Brimstone", ["GBU-39"] = "GBU-39 SDB", ["GBU-53 StormBreaker"] = "GBU-53/B SDB II",
            ["AGM-84K SLAM-ER"] = "AGM-84H SLAM-ER", ["r_27er"] = "R-27ER"
        };

        /// <summary>
        /// Aircraft whose mod has racks of its own for real weapons that a weapon pack also adds, and how the keys of those
        /// racks start. Where a station has both, the aircraft's own rack stays: it was made for that pylon.
        /// </summary>
        internal static readonly Dictionary<string, string> OwnRacks = new Dictionary<string, string> { ["Su35S"] = "Su35S_" };

        /// <summary>
        /// The answers to StarFront's rockets and satellites. They cost more than a super weapon but threaten nothing else, so
        /// every aircraft from Elite up may carry them.
        /// </summary>
        internal static readonly HashSet<string> HighEnd = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ASM-9A Mjolnir", "AAM-44 Bifrost" };

        /// <summary>
        /// The most a modded weapon may cost per round, in millions, for an aircraft of this tier. From 5 on a weapon
        /// counts as a super weapon, the same line that Equalizer draws for ordinary AI aircraft.
        /// </summary>
        internal static float PriceLimit(Tier tier)
        {
            switch (tier)
            {
                case Tier.Fodder: return 1f;
                case Tier.Workhorse: return 3f;
                case Tier.Advanced:
                case Tier.Elite: return 4.9f;
                default: return float.PositiveInfinity;
            }
        }

        /// <summary>
        /// Units that the game counts as aircraft but only the computer controls, with their home nation: the Submarine
        /// Pack's boats. See <see cref="AiOnly"/> for what players can't do with them.
        /// </summary>
        internal static readonly Dictionary<string, Nation> AiOnly = new Dictionary<string, Nation>
        {
            ["LVT_Belgorod"] = Nation.Russia,
            ["LVT_Borei"] = Nation.Russia,
            ["LVT_Leviathan"] = Nation.Russia,
            ["LVT_Ohio"] = Nation.US,
            ["LVT_Columbia"] = Nation.US
        };

        internal static readonly AircraftRule[] Aircraft =
        {
            new AircraftRule("COIN", "CI-22 Cricket", Tier.Fodder, "US, NATO"),
            new AircraftRule("trainer", "T/A-30 Compass", Tier.Fodder, "NATO"),
            new AircraftRule("VTOLTrainer1", "VT-7 Vagrant", Tier.Fodder, "NATO"),
            new AircraftRule("UtilityHelo1", "UH-90 Ibis", Tier.Fodder, "US, NATO"),
            new AircraftRule("UCAV1", "Q-4D Hammerhead", Tier.Fodder, "US, NATO"),
            new AircraftRule("Aryx_PropAttacker1", "OA-27 Cavalier", Tier.Fodder, "US, NATO"),
            new AircraftRule("JF17_Thunder", "JF-17 Thunder", Tier.Fodder, "China"),
            new AircraftRule("Aryx_LightFighter1", "F-99 Shrike", Tier.Fodder, "US, NATO"),
            new AircraftRule("P_MiniDrone1", "FQ-102 Hydra", Tier.Fodder, "US, NATO"),
            new AircraftRule("OH58D_Kiowa", "OH-58G Kiowa Chief", Tier.Fodder, "US, NATO"),
            new AircraftRule("AH16N_LittleOwl", "AH-16N Little Owl", Tier.Fodder, "US, NATO, Israel"),
            new AircraftRule("qs46", "QS-46 Vandal", Tier.Fodder, "US, NATO"),
            new AircraftRule("ms17poacher", "MS-17 Poacher", Tier.Fodder, "US, NATO"),
            new AircraftRule("MiG21K", "MiG-21K Koshchei", Tier.Fodder, "Russia"),
            new AircraftRule("F4E_Phantom", "F-4E Phantom II", Tier.Fodder, "US, NATO"),
            new AircraftRule("CAS1", "A-19 Brawler", Tier.Workhorse, "US, NATO"),
            new AircraftRule("Fighter1", "FS-12 Revoker", Tier.Workhorse, "US, NATO"),
            new AircraftRule("AttackHelo1", "SAH-46 Chicane", Tier.Workhorse, "US, NATO, Israel"),
            new AircraftRule("QuadVTOL1", "VL-49 Tarantula", Tier.Workhorse, "US, NATO"),
            new AircraftRule("Aryx_F16M_KingViper", "F-16M King Viper", Tier.Workhorse, "US, NATO"),
            new AircraftRule("F16XL", "F-16XL Strike Viper", Tier.Workhorse, "US, NATO"),
            new AircraftRule("F15C_Eagle", "F-15D", Tier.Workhorse, "US, NATO, Israel, Japan"),
            new AircraftRule("1509_palafighter1", "KR-33 Agni", Tier.Workhorse, "Russia"),
            new AircraftRule("RafaleM_AC8", "Rafale M", Tier.Workhorse, "France, Europe, NATO"),
            new AircraftRule("Su33_FlankerD", "Su-33M Flanker-D", Tier.Workhorse, "Russia"),
            new AircraftRule("SuperBuccaneerS1A_Local", "SB-3 Super Buccaneer", Tier.Workhorse, "Europe, NATO"),
            new AircraftRule("SAH24_WildVepr", "SAH-24 Wild Vepr", Tier.Workhorse, "Russia"),
            new AircraftRule("Aryx_LightHelicopter1", "RAH-72 Knockout", Tier.Workhorse, "US, NATO, Israel"),
            new AircraftRule("P5_Mako", "P-5 Mako", Tier.Workhorse, "US, NATO"),
            new AircraftRule("A10E_Thunderbolt", "A-10E Thunderbolt II", Tier.Workhorse, "US, NATO"),
            new AircraftRule("AH31_Kukri", "AH-31 Kukri", Tier.Workhorse, "US, NATO"),
            new AircraftRule("BlueThunder", "BT-01 Thunderbolt", Tier.Workhorse, "US, NATO"),
            new AircraftRule("ka50_blackshark", "Ka-50", Tier.Workhorse, "Russia"),
            new AircraftRule("Su25_Frogfoot", "Su-25 Frogfoot", Tier.Workhorse, "Russia"),
            new AircraftRule("mig29_Fulcrum", "MiG-29 Fulcrum", Tier.Workhorse, "Russia"),
            new AircraftRule("mig29smt_Fulcrum", "MiG-29SMT", Tier.Workhorse, "Russia"),
            new AircraftRule("UT_Angler", "SH-52 Angler", Tier.Workhorse, "US, NATO"),
            new AircraftRule("HeavyLiftTandem1", "VL-85 Goliath", Tier.Workhorse, "US, NATO", nationsBefore: "Any"),
            new AircraftRule("SmallFighter1", "FS-20 Vortex", Tier.Advanced, "US, NATO"),
            new AircraftRule("JP_FS20_CTOL", "FS-20C Vortex", Tier.Advanced, "US, NATO"),
            new AircraftRule("F15EX_MTD", "F-15EX", Tier.Advanced, "US, NATO, Israel, Japan"),
            new AircraftRule("F15E_StrikeEagle", "F-15E", Tier.Advanced, "US, NATO, Israel, Japan"),
            new AircraftRule("MiG31B", "MiG-31B", Tier.Advanced, "Russia"),
            new AircraftRule("PALA_KR44_Revenant", "KR-44 Revenant", Tier.Advanced, "Russia"),
            new AircraftRule("P_Trisurface1", "FS-3 Ternion", Tier.Advanced, "US, NATO"),
            new AircraftRule("Su57_Felon", "Su-57", Tier.Advanced, "Russia"),
            new AircraftRule("kestrel", "FQ-106 Kestrel", Tier.Advanced, "US, NATO"),
            new AircraftRule("EW1", "EW-25 Medusa", Tier.Advanced, "US, NATO"),
            new AircraftRule("E9_Blackout", "E-9 Blackout", Tier.Advanced, "US, NATO"),
            new AircraftRule("Su34_Fullback", "Su-34 Fullback", Tier.Advanced, "Russia"),
            new AircraftRule("Su35S", "Su-35S Flanker-E", Tier.Advanced, "Russia"),
            new AircraftRule("UT_Skua", "Skua MR-7", Tier.Advanced, "US, NATO"),
            new AircraftRule("P220Primrose", "P220 Primrose", Tier.Advanced, "Europe, NATO", nationsBefore: "Any"),
            new AircraftRule("Multirole1", "KR-67 Ifrit", Tier.Elite, "Russia"),
            new AircraftRule("JP_KR67_B", "KR-67B Ifrit", Tier.Elite, "Russia"),
            new AircraftRule("JP_KRB67_A", "KRB-67A", Tier.Elite, "Russia"),
            new AircraftRule("JP_KR67_X2", "KR-67-X2", Tier.Elite, "Russia"),
            new AircraftRule("JP_FS20_E", "FS-20E Strike Vortex", Tier.Elite, "US, NATO"),
            new AircraftRule("JP_EF20_G", "E/F-20G", Tier.Elite, "US, NATO"),
            new AircraftRule("Aryx_F22E_StrikeRaptor", "F-22E Strike Raptor", Tier.Elite, "US, NATO"),
            new AircraftRule("AC7_YF23_BlackWidowII", "YF-23 Black Widow II", Tier.Elite, "US, NATO"),
            new AircraftRule("F35A_Vector2080", "F-35A", Tier.Elite, "US, NATO, Europe, Israel"),
            new AircraftRule("J20_NativeMinimum", "J-20", Tier.Elite, "China"),
            new AircraftRule("Eroge_J36_Yulong", "J-36", Tier.Elite, "China"),
            new AircraftRule("Aryx_Interceptor1", "FS-41 Eclipse", Tier.Elite, "US, NATO"),
            new AircraftRule("ASFX_ShindenII", "ASF-X Shinden II", Tier.Elite, "Japan, US, NATO"),
            new AircraftRule("EA36_AC8", "EA-36", Tier.Elite, "US, NATO"),
            new AircraftRule("A55BEvictor_Local", "A-55B Evictor", Tier.Elite, "US, NATO"),
            new AircraftRule("CargoJet1", "C-75 Mercator", Tier.Elite, "Any"),
            new AircraftRule("JP_KC75", "KC-75 Mercator", Tier.Elite, "Any"),
            new AircraftRule("JP_AC75", "AC-75 Mercator", Tier.Elite, "Any"),
            new AircraftRule("jp_superheavy_ground_test", "JFD-28 Courier", Tier.Elite, "Any"),
            new AircraftRule("jp_bg280_bomber", "BG-280 Bastion", Tier.Bomber, "Any"),
            new AircraftRule("Aryx_CargoPlane1", "MC-260 Chimera", Tier.Elite, "US, NATO"),
            new AircraftRule("C31F_Transport", "C-31F", Tier.Ace, "Any", tierBefore: Tier.Elite),
            new AircraftRule("Darkreach", "SFB-81 Darkreach", Tier.Bomber, "US, NATO"),
            new AircraftRule("FastBomber1", "Alkyon AB-4", Tier.Bomber, "Any"),
            new AircraftRule("B1B_Lancer", "B-1B", Tier.Bomber, "US, NATO"),
            new AircraftRule("B52J", "B-52J Stratofortress", Tier.Bomber, "US, NATO"),
            new AircraftRule("PB22Trident", "PB-22 Trident", Tier.Bomber, "Russia", nationsBefore: "US, NATO"),
            new AircraftRule("NukeOps_Huntsmen", "FR-80 Huntsman", Tier.Bomber, "US, NATO"),
            new AircraftRule("baanish_centurion", "MRB-100 Centurion", Tier.Bomber, "US, NATO"),
            new AircraftRule("baanish_praetor", "SB-150 Praetor", Tier.Ace, "Any"),
            new AircraftRule("YAL1", "YAL-1", Tier.Ace, "US, NATO"),
            new AircraftRule("CFA44_Nosferatu", "CFA-44 Nosferatu", Tier.Ace, "Russia", nationsBefore: "US, NATO, France, Europe"),
            new AircraftRule("XFA27_Scarface", "XFA-27", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("ADF01_FALKEN", "ADF-01", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("ADFX02_Morgan", "ADFX-02", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("ADA01B_Adler", "ADA-01B", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("X02S_StrikeWyvern", "X-02S", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("ADF11F_Raven", "ADF-11F", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("XFA33B_Fenrir", "XFA-33B Fenrir", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("PWMK1", "PW-Mk.I", Tier.Ace, "US, NATO, France, Europe"),
            new AircraftRule("UFO", "UFO", Tier.Ace, "Any"),
        };

        /// <summary>
        /// Real jets carry only these modded weapons, besides the ones in their own standard loadouts. The list
        /// replaces the limits by nation and price.
        /// </summary>
        internal static readonly Dictionary<string, string> Chosen = new Dictionary<string, string>
        {
            ["F35A_Vector2080"] = "AIM-9X, AIM-132 ASRAAM, AIM-120C-5, AIM-120D, GBU-12 Paveway II, GBU-39 SDB, GBU-53/B SDB II, " +
                "GBU-54B LJDAM, GBU-64 JDAM-ER, AGM-88G AARGM-ER, AGM-154 JSOW, AGM-158 JASSM",
            ["F15EX_MTD"] = "AIM-9X, AIM-120C-5, AIM-120D, AIM-174B, GBU-12 Paveway II, GBU-24 Paveway III, GBU-39 SDB, GBU-53/B SDB II, " +
                "GBU-54B LJDAM, GBU-64 JDAM-ER, AGM-84H SLAM-ER, AGM-88G AARGM-ER, AGM-130A-12, AGM-154 JSOW, AGM-158 JASSM",
            ["F15E_StrikeEagle"] = "AIM-9X, AIM-120C-5, AIM-120D, AIM-160X SACM, GBU-12 Paveway II, GBU-24 Paveway III, GBU-31V2/B, GBU-38/B, GBU-39 SDB, " +
                "GBU-53/B SDB II, GBU-54B LJDAM, GBU-64 JDAM-ER, AGM-84H SLAM-ER, AGM-88G AARGM-ER, AGM-130A-12, AGM-154 JSOW, AGM-158 JASSM",
            ["F15C_Eagle"] = "AIM-9X, AIM-120C-5, AIM-120D, AIM-160X SACM, GBU-12 Paveway II",
            ["B1B_Lancer"] = "GBU-39 SDB, GBU-53/B SDB II, GBU-54B LJDAM, GBU-64 JDAM-ER, AGM-154 JSOW, AGM-158 JASSM",
            ["RafaleM_AC8"] = "MICA-EM, AASM 250 HAMMER, AS-30L, GBU-12 Paveway II, GBU-24 Paveway III, Stratus RS",
            ["Su33_FlankerD"] = "R-27R, R-27ER, R-27ET, R-60M, R-73, R-77-1, Kh-25ML, Kh-29T, Kh-31P, KAB-500Kr, P-270 Moskit",
            ["MiG31B"] = "R-60M, R-73, R-77-1, Kh-29T, Kh-31P, Kh-58UShK, KAB-500L, KAB-500Kr, KAB-1500L",
            ["Su57_Felon"] = "R-73, R-77-1, Kh-31P, Kh-35U, Kh-38ML, Kh-38MT, Kh-58UShK, Kh-59MK2, KAB-500L, KAB-500Kr, Grom-2",
            ["JF17_Thunder"] = "PL-5EII, PL-10, PL-12A, LS-6 250, LS-6 500, GB250, GB500, LD-10, CM-102",
            ["J20_NativeMinimum"] = "PL-10, PL-12A, PL-15E, PL-16E, PL-17E, LS-6 250, LS-6 500, LD-10",
            ["Eroge_J36_Yulong"] = "PL-10, PL-15E, PL-16E, PL-17E, LS-6 250, LS-6 500, GB500, LD-10, CM-102, KD-88, YJ-12, YJ-91",
            ["MiG21K"] = "R-60M, R-73, PL-2, Kh-25ML, KAB-500Kr",
            ["F4E_Phantom"] = "AIM-7M, AIM-9B, AIM-9M, AGM-12C Bullpup, AGM-62A Walleye II, AGM-88C HARM, GBU-12 Paveway II, BLU-27/B Napalm, " +
                "AN/ASQ-153 Pave Spike",
            ["Su25_Frogfoot"] = "R-60M, R-73, Kh-25ML, Kh-29T, Kh-58UShK, KAB-500L, KAB-500Kr",
            ["mig29_Fulcrum"] = "R-27R, R-27T, R-60M, R-73, Kh-25ML, Kh-29T, KAB-500Kr",
            ["mig29smt_Fulcrum"] = "R-27R, R-27T, R-60M, R-73, R-77, Kh-29L, Kh-29T, Kh-31P, Kh-35U, KAB-500L, KAB-500Kr",
            ["Su34_Fullback"] = "R-73, R-77-1, Kh-29T, Kh-31P, Kh-35U, Kh-38ML, Kh-38MT, Kh-59MK2, KAB-500L, KAB-500Kr, KAB-1500L, UPAB-1500B",
            // Everything its own mod brings.
            ["Su35S"] = "R-74M2, R-77-1, R-27ER, R-27ET, Kh-31PD, Kh-31AD, Kh-38MT, Kh-58UShK, Kh-59M, Kh-59MK, Kh-59MK2, Kh-69, Kh-69 Cluster, " +
                "Grom-1, Grom-2, KAB-250LG, KAB-500Kr-M, KAB-500LG, UPAB-1500B",
            // One weapon for each job out of the 32 its mod offers per station.
            ["B52J"] = "Mk 82, Mk 84, CBU-87 CEM, GBU-28, GBU-31 JDAM, GBU-38 JDAM, AGM-154A JSOW, AGM-158B JASSM-ER, AGM-158C LRASM, " +
                "ADM-160B MALD, ADM-160C MALD-J, Mk 62 Quickstrike, Mk 65 Quickstrike, AGM-86B ALCM, B83",
            // Fictional, but its mod adds single real missiles below the wings that its bays do better.
            ["jp_bg280_bomber"] = "AGM-111 Nemesis, PAB-3000LR, PGM-400LR, AGM-158 JASSM",
            ["jp_superheavy_ground_test"] = "PAB-3000LR, PGM-400LR, AGM-158 JASSM",
            // Everything its own mod brings. The mod also adds every installed rack with a name like "rocket" or "Hydra".
            ["ka50_blackshark"] = "S-8KOM, S-8OFP2, S-8OM, S-8TsM, S-13B, S-13T, S-13DF, Vikhr, Kh-25ML, 9M39, " +
                "FAB-250 M62, FAB-250 N1, FAB-500 N3, PTAB, AO"
        };

        /// <summary>
        /// Weapons that the last version added to the lists above, from the Multi-Missile and StarFront mods. A settings file
        /// that still has the list without them gets the new one, once.
        /// </summary>
        internal static readonly Dictionary<string, string> ChosenAdded = new Dictionary<string, string>
        {
            ["F35A_Vector2080"] = "AIM-160X SACM, MBDA METEOR, GBU-31V2/B, GBU-32B, GBU-38/B, ASM-9A Mjolnir, AAM-44 Bifrost",
            ["F15EX_MTD"] = "AIM-160X SACM, GBU-31V2/B, GBU-38/B, ASM-9A Mjolnir, AAM-44 Bifrost",
            ["B1B_Lancer"] = "GBU-31V2/B, GBU-38/B",
            ["RafaleM_AC8"] = "MBDA METEOR, AM39E Exocet, StormX Shadow",
            ["Su33_FlankerD"] = "K-30M",
            ["MiG31B"] = "ASM-9A Mjolnir, AAM-44 Bifrost",
            ["Su57_Felon"] = "K-30M",
            ["J20_NativeMinimum"] = "ASM-9A Mjolnir, AAM-44 Bifrost",
            ["Eroge_J36_Yulong"] = "ASM-9A Mjolnir, AAM-44 Bifrost"
        };

        /// <summary>
        /// Exceptions to "the game's own weapons always stay". The F-35A's mod copies every rack that fits its bay, so it
        /// also took ballistic missiles, a strategic bomb and whole drones from bombers, ships and transports.
        /// </summary>
        internal static readonly Dictionary<string, HashSet<string>> Unfit = new Dictionary<string, HashSet<string>>
        {
            ["F35A_Vector2080"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Piledriver TBM", "Piledriver TBM (20kt)", "StratoLance R9", "ALND-4 (20kt)", "Demolition Bomb", "Q-4D (A2A)", "Q-4D (A2G)"
            },
            // The two old jets at rank 1 keep the game's lighter weapons. A Scimitar outranges everything else at their price.
            ["F4E_Phantom"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "AAM-36 Scimitar", "AShM-300", "AGM-99", "ALM-C450", "Tusko-B (HE)", "ALND-4 (20kt)", "AIR-2 Genie", "StratoLance R9",
                "Piledriver TBM", "Piledriver TBM (20kt)", "Demolition Bomb", "Q-4D (A2A)", "Q-4D (A2G)",
                "SB-3 Pave Spike" // the A-55B's copy of the pod that the F-4E's mod brings itself
            },
            ["MiG21K"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AAM-36 Scimitar", "AGM-99" }
        };

        /// <summary>
        /// Aircraft whose author's loadouts don't widen what they may select. The F-4E's hold one of nearly every strong weapon,
        /// so counting them would lift all limits.
        /// </summary>
        internal static readonly HashSet<string> OwnLoadoutsIgnored = new HashSet<string> { "F4E_Phantom" };

        /// <summary>
        /// Weapons that some stations of an aircraft may not carry, by the start of the station's name. The MS-17 could take 40
        /// guided missiles in its four side bays and heavy anti-ship missiles in the middle, more than a crewed attack aircraft.
        /// </summary>
        internal static readonly Dictionary<string, (string Station, HashSet<string> Weapons)[]> Overloaded = new Dictionary<string, (string, HashSet<string>)[]>
        {
            ["ms17poacher"] = new[]
            {
                ("Bay Rear", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AGM-13", "AGM-14" }),
                ("Cargo Bay", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AShM-300", "AGM-99" })
            },
            // Four radar missiles below the fuselage and four Sidewinders, as in reality. Its mod allows twelve and more.
            ["F4E_Phantom"] = new[]
            {
                ("Inner Wing", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AIM-7M", "AIM-9B", "AIM-9M", "AAM-29 Scythe", "MMR-S3" }),
                ("Outer Wing", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AGM-12C Bullpup", "AGM-62A Walleye II" })
            }
        };

        /// <summary>
        /// Aircraft that get no nuclear weapon at all, not even the game's own bombs or a nuclear gun shell. The Courier's
        /// mod fills its belly bay with 27 nuclear bombs, and the AC-75's adds a nuclear 155 mm gun. The F-4E's offers three kinds,
        /// two of them strategic, on a 22M aircraft of rank 1.
        /// </summary>
        internal static readonly HashSet<string> NoNuclear = new HashSet<string> { "jp_superheavy_ground_test", "JP_AC75", "F4E_Phantom" };

        /// <summary>Whole drones are priced as one round, so the price limit skips them.</summary>
        internal static readonly string[] SoldAsOne = { "Q-4D (", "F-99 (", "FQ-102 Hydra (" };

        /// <summary>The game's own aircraft. They keep every quantity of the game's own weapons.</summary>
        internal static readonly HashSet<string> VanillaAircraft = new HashSet<string>
        {
            "COIN", "trainer", "VTOLTrainer1", "UtilityHelo1", "UCAV1", "CAS1", "Fighter1", "AttackHelo1", "QuadVTOL1", "SmallFighter1",
            "EW1", "Multirole1", "CargoJet1", "Darkreach", "FastBomber1", "UFO"
        };

        /// <summary>The nation a real-world weapon comes from. None for a fictional one.</summary>
        internal static Nation OriginOf(string name)
        {
            if (Origin.TryGetValue(name, out Nation nation)) return nation;
            // A pallet's name can leave out the end of the weapon's, such as "AGM-158" for the AGM-158 JASSM.
            if (!IsPallet(name, out _, out string missile)) return Nation.None;
            return Origin.FirstOrDefault(pair => pair.Key.StartsWith(missile, StringComparison.OrdinalIgnoreCase)).Value;
        }

        /// <summary>"Rapid Loong · 3 x 15 AGM-158" is three pallets of 15 AGM-158 each, and "Rapid Dragon" reads the same. A pallet is priced as one round.</summary>
        internal static bool IsPallet(string name, out int missiles, out string missile)
        {
            Match pallet = Regex.Match(name, @"^Rapid (?:Loong|Dragon) \S \d+ x (\d+) (.+)$");
            missiles = pallet.Success ? int.Parse(pallet.Groups[1].Value) : 0;
            missile = pallet.Groups[2].Value;
            return pallet.Success;
        }

        private static HashSet<string> Keys(string list)
        {
            return new HashSet<string>(list.Split(',').Select(key => key.Trim()));
        }

        private static Dictionary<string, Nation> Flatten(Dictionary<Nation, string[]> lists)
        {
            return lists.SelectMany(list => list.Value.Select(name => new { name, nation = list.Key }))
                .ToDictionary(item => item.name, item => item.nation, StringComparer.OrdinalIgnoreCase);
        }
    }
}
