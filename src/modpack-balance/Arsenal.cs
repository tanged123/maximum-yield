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
                "ADM-160B MALD", "ADM-160C MALD-J", "Mk 62 Quickstrike", "Mk 65 Quickstrike", "AGM-86B ALCM", "B83", "AN/ASQ-153 Pave Spike", "BLU-27/B Napalm",
                "AIM-260A JATM", "AIM-424 Malice", "GBU-8", "AGM-131 SRAM"
            },
            [Nation.France] = new[]
            {
                "MICA-EM", "AS-30L", "AS-37 ARMAT", "AASM 250 HAMMER", "ASN4G", "AM39E Exocet",
                "MICA-IR", "Matra Magic 2", "SCALP-EG", "ASMP"
            },
            [Nation.Europe] = new[]
            {
                "AIM-132 ASRAAM", "IRIS-T", "Brimstone", "PGM 500", "PGM 2000", "RBS-15", "Stratus RS", "MBDA METEOR", "StormX Shadow",
                "Taurus KEPD-350", "Taurus KEPD-350K-2", "CVS401 Perseus", "AGM Armiger", "JSM"
            },
            [Nation.Israel] = new[]
            {
                "Python-5", "Derby", "Delilah", "SPICE 250", "SPICE 1000", "SPICE 2000", "Spike-ER", "Spike NLOS", "SEA BREAKER"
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
                "R-74M2", "Kh-31PD", "Kh-31AD", "Kh-59M", "Kh-59MK", "Kh-69", "Kh-69 Cluster", "Grom-1", "KAB-250LG", "KAB-500Kr-M", "KAB-500LG", "KAB-500L-K", "R-37M", "Kh-47M2 Kinzhal",
                "VK-24M Striga", "SR-31R Halberd" // Primeva's own, which arms itself with Russian weapons
            },
            [Nation.China] = new[]
            {
                "PL-2", "PL-5EII", "PL-8B", "PL-10", "PL-11", "PL-12A", "PL-15E", "PL-16E", "PL-17E", "TY-90",
                "KD-88", "LS-6 250", "LS-6 500", "GB250", "GB500", "GB6A Cluster", "GB6B Penetrating Warhead",
                "LD-10", "CM-102", "CM-401", "YJ-12", "YJ-15E", "YJ-17", "YJ-18E", "YJ-19", "YJ-20 ASBM",
                "YJ-20A TNBM", "YJ-91", "YJ-9E", "YJ-21", "LD-8A", "AKF-98A", "TY-95 XDS", "KB-1 Jia",
                "MPHM-60", "MPS-90" // our guess: no text names their maker, and they came with the pack's other new Chinese missiles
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
            "PL-5EII", "PL-8B", "PL-11", "PL-12A", "GB250", "GB500", "Matra Magic 2", "GBU-8"
        };

        /// <summary>Weapons that the audit keeps for aces and special missions.</summary>
        internal static readonly HashSet<string> AceOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AAM-45N Sabre", "GSB-N Repentance (3.0MT)", "GTX-690", "???", "3M22 Zircon", "3N22 Zircon 250kt" // ??? is the UFO's
        };

        /// <summary>How the keys of racks start that only one aircraft may carry, whatever hangs in them, and that aircraft.</summary>
        internal static readonly Dictionary<string, string> RacksOf = new Dictionary<string, string> { ["JP_FS42_"] = "JP_FS42" };

        /// <summary>
        /// Weapons that a mod made for its own special aircraft, and the ordinary aircraft that may carry them. Other mods copy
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
            ["Solstice (1 Mt)"] = "NukeOps_Huntsmen", ["M92 Kestrel / 92× Dart II"] = "NukeOps_Huntsmen",
            ["120kw Medusa Laser"] = "NukeOps_Huntsmen", ["220kw HADES Laser"] = "NukeOps_Huntsmen", ["Stealth Jammer Pod"] = "NukeOps_Huntsmen",
            // FR-88 Peregrine
            ["Micromissile"] = "", ["Shoulder Lasers"] = "",
            // FS-41 Eclipse
            ["AAM-45 Sabre"] = "Aryx_Interceptor1",
            // FS-42 Opala. Its own pods have the rack name "SWP-42 (...)" and never leave it. Its other two missiles are in LikeVanilla
            ["SRKIM-12"] = "JP_FS42"
        };

        /// <summary>
        /// Modded missiles that count as the game's own: no limit by side, nation or aircraft, and ordinary for computer pilots.
        /// Where they fit decides who has them, see <see cref="WeaponGaps.Stores"/>.
        /// </summary>
        internal static readonly HashSet<string> LikeVanilla = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AAM-42", "AAM-62" };

        private const string TorpedoBombers =
            "P5_Mako, Aryx_CargoPlane1, QuadVTOL1, Darkreach, FastBomber1, PB22Trident, B1B_Lancer, baanish_centurion, baanish_praetor";

        /// <summary>
        /// Weapons for a special job, and the only aircraft that offer them, whatever their tier. The Submarine Pack puts its
        /// anti-submarine weapons on nearly everything, but hunting submarines is for patrol planes and helicopters. The
        /// Torpedo mod's large torpedoes are for patrol planes and bombers. Its nuclear one follows the rule for nuclear weapons.
        /// </summary>
        internal static readonly Dictionary<string, HashSet<string>> OnlyOn = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["MK 54 MAKO"] = Keys("P5_Mako, Aryx_CargoPlane1, QuadVTOL1, UtilityHelo1, AttackHelo1, OH58D_Kiowa, AH16N_LittleOwl, MY_MQ53N"),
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
            ["ASM-9A Mjolnir"] = Keys("Multirole1, JP_KR67_B, JP_KR67_X2, JP_KRB67_A, Fighter1, BS_Nightjar, Aryx_Interceptor1, Aryx_F22E_StrikeRaptor, ADA01B_Adler, ADF01_FALKEN, ADFX02_Morgan, ASFX_ShindenII, CFA44_Nosferatu, X02S_StrikeWyvern, XFA27_Scarface")
        };

        private const string Meteor = "MBDA METEOR";

        /// <summary>
        /// Weapons that a second mod adds under another name, and the one that stays. The R-27ER has the same name in both
        /// mods, so it goes by the key of its rack. So does the Meteor: the Multi Missile pack's flies 45 km, the Eroge Weapon Pack's 150.
        /// </summary>
        internal static readonly Dictionary<string, string> SameAs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["AIM-9M Sidewinder"] = "AIM-9M", ["AIM-9X Sidewinder"] = "AIM-9X", ["AIM-120D AMRAAM"] = "AIM-120D", ["AIM-2000 IRIS-T"] = "IRIS-T",
            ["MBDA Brimstone"] = "Brimstone", ["GBU-39"] = "GBU-39 SDB", ["GBU-53 StormBreaker"] = "GBU-53/B SDB II",
            ["AGM-84K SLAM-ER"] = "AGM-84H SLAM-ER", ["r_27er"] = "R-27ER",
            ["METEOR_Single"] = Meteor, ["METEOR_Double"] = Meteor, ["METEOR_Single_f22"] = Meteor, ["METEOR_Triple_f22"] = Meteor,
            // The same numbers under another name, on one aircraft beside the original.
            ["3S-RMM"] = "MMR-S3", ["FAB-250 N1"] = "FAB-250 M62"
        };

        /// <summary>
        /// The copies in <see cref="SameAs"/> that may stay where a station doesn't offer the original, which often has no rack for
        /// a small bay or a rail. The other copies differ too much from their original.
        /// </summary>
        internal static readonly HashSet<string> StandIns = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AIM-9M Sidewinder", "AIM-9X Sidewinder", "AIM-2000 IRIS-T" };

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

        /// <summary>Whole drones are priced as one round, so the price limit skips them.</summary>
        internal static readonly string[] SoldAsOne = { "Q-4D (", "F-99 (", "FQ-102 Hydra (", "MQ-53L Mantis (" };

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

        /// <summary>A set of weapon names, which may differ in capitals.</summary>
        internal static HashSet<string> Names(params string[] names)
        {
            return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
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
