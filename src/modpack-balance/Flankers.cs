using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// A number of the Su-30VXN that is no setting of its own, and one fault of the J-16's mod: every frame
    /// it switches the light of every flare in the game back on, also of those that have burnt out.
    /// </summary>
    internal static class Flankers
    {
        internal const string Su30 = "solar_su30";

        /// <summary>What the Su-30's flight computer allows. The author's 12 is shown in the hangar but never flown.</summary>
        internal const float Su30GLimit = 10.5f;

        internal static void PatchFlares(Harmony harmony)
        {
            OtherMods.Try(harmony, "J-16 flare lights", "J16_Compat035", "Patches", "OnIRFlareUpdate", prefix: AccessTools.Method(typeof(Flankers), nameof(Skip)));
        }

        /// <summary>Safe to repeat. Returns how many numbers changed.</summary>
        internal static int Apply(Encyclopedia book)
        {
            int changed = 0;
            AircraftParameters su30 = Find(book, Su30)?.aircraftParameters;
            if (su30 != null && su30.aircraftGLimit != Su30GLimit)
            {
                su30.aircraftGLimit = Su30GLimit;
                changed++;
            }
            return changed;
        }

        internal static bool Skip() => false;

        internal static AircraftDefinition Find(Encyclopedia book, string key)
        {
            return book.aircraft.FirstOrDefault(aircraft => aircraft != null && string.Equals(aircraft.jsonKey, key, StringComparison.Ordinal));
        }
    }
}
