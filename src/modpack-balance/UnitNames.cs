using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// One style for the names that players see, whichever mod a unit comes from. The game's own units set the style and are
    /// never renamed:
    /// <list type="bullet">
    /// <item>Aircraft: the designation, then the name, as in "CI-22 Cricket". No maker's name, brackets or capitals.
    /// The short code is the designation alone.</item>
    /// <item>Ships: "Dynamo Class Destroyer". Chinese and Russian type numbers stand without "Class", as in "Type 055
    /// Destroyer". A single ship is "USS Missouri (BB-63)".</item>
    /// <item>Vehicles: the chassis as the game writes it, then the job, as in "LCV25 AA" and "HLT Radar Truck".</item>
    /// </list>
    /// Only the texts change. Missions, loadouts, aces and other mods find a unit by its key. Player-made skins find their
    /// aircraft by its name, so <see cref="Install"/> keeps the old names working for them.
    /// A new unit that breaks the style gets a line here, an aircraft <c>rename</c> in units/aircraft.toml.
    /// </summary>
    internal static class UnitNames
    {
        internal static readonly Dictionary<string, string> Names = new Dictionary<string, string>(UnitTables.AircraftNames)
        {
            // Ships. The mod gave the two 956 destroyers each other's name: its own code calls Project956EM_DD the Ningbo,
            // which is a 956EM.
            ["Aryx_MissileFrigate_Styx"] = "Styx Class Missile Corvette",
            ["Aryx_StrikeCarrier1"] = "Andromeda Class Cruiser",
            ["Cyclone_PB"] = "Cyclone Class Patrol Boat",
            ["Gravely_DD"] = "Arleigh Burke Class Destroyer",
            ["Mogami_FFG"] = "Mogami Class Frigate",
            ["P_DroneBoat1"] = "Nekton Class Fast Attack Craft",
            ["Project956EM_DD"] = "Type 956EM Destroyer",
            ["Project956E_DD"] = "Type 956E Destroyer",
            ["R91CharlesDeGaulle_CVN"] = "Charles de Gaulle Class Carrier",
            ["UT_DynamoS"] = "Dynamo-S Class ASW Destroyer",
            ["UT_Fathom"] = "Fathom Class ASW Frigate",
            ["YamatoAegis_BB"] = "Yamato Aegis Class Battleship",
            ["cwnp_Atlant1164"] = "Atlant Class Cruiser",
            ["cwnp_CG47"] = "USS Ticonderoga (CG-47)",
            ["cwnp_CG52"] = "USS Bunker Hill (CG-52)",
            ["cwnp_DDG993"] = "USS Kidd (DDG-993)",
            ["cwnp_Orlan1144"] = "Orlan Class Battlecruiser",
            ["cwnp_Sarych956"] = "Sarych Class Destroyer",

            // Vehicles
            ["JP_AFV8_SPG127"] = "AFV8 SPG 127 mm",
            ["jp_aerosentry_57_2"] = "AeroSentry Twin 57 mm",
            ["jp_afv8_dual30"] = "AFV8 Terminator 30 mm",
            ["jp_afv8_mlrs_lr"] = "AFV8 MLRS (LR)",
            ["jp_lcv25_aa23"] = "LCV25 AA 23 mm",
            ["jp_lcv25_radar"] = "LCV25 Radar",
            ["cwsp_CWAR"] = "HLT AN/MPQ-62 CWAR (MIM-23)",
            ["cwsp_FlapLid"] = "MSV 5N63S Flap Lid (S-300P)",
            ["cwsp_Gammon"] = "S-200 Launcher",
            ["cwsp_HPIR"] = "HLT AN/MPQ-46 HPIR (MIM-23)",
            ["cwsp_Hawk"] = "HLT MIM-23 Hawk Launcher",
            ["cwsp_MPQ53"] = "HLT AN/MPQ-53 (Patriot)",
            ["cwsp_P12"] = "MSV P-12",
            ["cwsp_P15"] = "MSV P-15",
            ["cwsp_PAC1"] = "HLT PAC-1 Patriot Launcher",
            ["cwsp_PAC2"] = "HLT PAC-2 Patriot Launcher",
            ["cwsp_PAR"] = "HLT AN/MPQ-50 PAR (MIM-23)",
            ["cwsp_S300P"] = "MSV S-300P Launcher",
            ["cwsp_TPS77"] = "HLT AN/TPS-77",

            // Gun emplacements. Their names were bare codes, and F-120 reads like a fighter.
            ["Emplacement_203mmCoastalGun"] = "CD-203 Coastal Gun",
            ["Emplacement_203mmCoastalGun_SPECIAL"] = "CD-203S Coastal Gun",
            ["Gunmaggedon_C127"] = "C-127 Gun",
            ["Gunmaggedon_C127A"] = "C-127A Gun",
            ["Gunmaggedon_C127B"] = "C-127B Gun",
            ["Gunmaggedon_C127C"] = "C-127C Gun",
            ["Gunmaggedon_C127T"] = "C-127T Gun",
            ["Gunmaggedon_DP127"] = "DP-127 Gun",
            ["Gunmaggedon_F120S_AA"] = "F-120S AA Gun",
            ["Gunmaggedon_F120_AA"] = "F-120 AA Gun",
            ["Gunmaggedon_F88_AA"] = "F-88 AA Gun",
            ["Gunmaggedon_L25_AA"] = "L-25 AA Gun",
            ["Gunmaggedon_L40_AA"] = "L-40 AA Gun",
            ["Gunmaggedon_R110"] = "R-110 Railgun",
            ["Gunmaggedon_R110AT"] = "R-350AT Railgun",
            ["Gunmaggedon_R1200K"] = "R-1200K Railgun",
            ["Gunmaggedon_R230"] = "R-230 Railgun",
            ["Gunmaggedon_R230N"] = "R-230N Railgun",
            ["Gunmaggedon_R230NL"] = "R-230N-L Railgun",
            ["Gunmaggedon_R230N_X5"] = "R-1200 Railgun",
            ["Gunmaggedon_R230_HE"] = "RG-350 Railgun",
            ["Gunmaggedon_R90"] = "R-90 Railgun",
            ["Gunmaggedon_R9999"] = "R-9999 Railgun",
            ["Gunmaggedon_Searchlight"] = "SL-1 Searchlight",
            ["Gunmaggedon_Stonehenge_JammingFacility"] = "Stonehenge Fire Control",
        };

        /// <summary>The names that the mods gave the renamed units, by key.</summary>
        private static readonly Dictionary<string, string> before = new Dictionary<string, string>();

        /// <summary>The unit's name before it was changed here.</summary>
        internal static string GivenByMod(UnitDefinition unit)
        {
            return before.TryGetValue(unit.jsonKey, out string name) ? name : unit.unitName;
        }

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)),
                postfix: new HarmonyMethod(typeof(UnitNames), nameof(AfterCheckAircraft)));
        }

        /// <summary>
        /// A skin made for an aircraft's old name, or another name it goes by, still fits it. One made for the new name does by
        /// the game's own check.
        /// </summary>
        private static void AfterCheckAircraft(ref LiveryMetaData __instance, AircraftDefinition aircraft, ref bool __result)
        {
            if (__result || aircraft.jsonKey == null) return;
            __result = before.TryGetValue(aircraft.jsonKey, out string old) && __instance.Aircraft == old
                || UnitTables.SkinNames.TryGetValue(aircraft.jsonKey, out string[] others) && others.Contains(__instance.Aircraft);
        }

        /// <summary>Renames what the game has by now and returns how many texts changed. Safe to repeat.</summary>
        internal static int Apply(Encyclopedia book)
        {
            return Apply(book.aircraft.Cast<UnitDefinition>().Concat(book.ships).Concat(Balance.Ground(book)));
        }

        /// <summary>
        /// Runs just before Equalizer writes the names of all loaded units into its settings. Units that a mod adds late may not
        /// be in the unit list yet, so this goes through the loaded units, as Equalizer does.
        /// </summary>
        internal static void BeforeScan()
        {
            Apply(Resources.FindObjectsOfTypeAll<UnitDefinition>());
        }

        private static int Apply(IEnumerable<UnitDefinition> units)
        {
            int changed = 0;
            foreach (UnitDefinition unit in units)
            {
                if (unit == null || unit.jsonKey == null) continue;
                if (Names.TryGetValue(unit.jsonKey, out string name) && name != unit.unitName)
                {
                    before[unit.jsonKey] = unit.unitName;
                    unit.unitName = name;
                    changed++;
                }
                if (UnitTables.Codes.TryGetValue(unit.jsonKey, out string code) && code != unit.code)
                {
                    unit.code = code;
                    changed++;
                }
                if (UnitTables.BorrowedTags.Contains(unit.jsonKey) && unit.WorkshopTag != unit.unitName)
                {
                    unit.WorkshopTag = unit.unitName;
                    changed++;
                }
            }
            return changed;
        }
    }
}
