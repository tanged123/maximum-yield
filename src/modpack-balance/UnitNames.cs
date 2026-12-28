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
    /// A new unit that breaks the style gets <c>rename</c> in its record in units/.
    /// </summary>
    internal static class UnitNames
    {
        /// <summary>The names that the mods gave the renamed units, by key.</summary>
        private static readonly Dictionary<string, string> before = new Dictionary<string, string>();

        /// <summary>
        /// Aircraft whose mod shows a joke instead of the aircraft's name on the player's Steam and Discord profile. The
        /// Super Ibis is "Didy Ibis" there.
        /// </summary>
        private static readonly HashSet<string> JokeOnProfile = new HashSet<string> { "SolFaith_TankHelo1" };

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
                if (UnitTables.Names.TryGetValue(unit.jsonKey, out string name) && name != unit.unitName)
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
                if (JokeOnProfile.Contains(unit.jsonKey) && !string.IsNullOrEmpty(unit.RichPresenceOverride))
                {
                    unit.RichPresenceOverride = null; // the game then shows the name that its skins go by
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
