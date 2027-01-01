using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Two numbers of the J-16 and the Su-30VXN that are no settings of their own, and one fault of the J-16's mod: every frame
    /// it switches the light of every flare in the game back on, also of those that have burnt out.
    /// </summary>
    internal static class Flankers
    {
        internal const string J16 = "J16_StrikeFlanker", Su30 = "solar_su30";

        /// <summary>In metres, like the F-15EX and the Su-35S. The author's 120 km is more than the J-20A's.</summary>
        internal const float J16RadarRange = 50000f;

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
            foreach (Radar radar in Find(book, J16)?.unitPrefab?.GetComponentsInChildren<Radar>(true) ?? new Radar[0])
            {
                RadarParams values = radar.RadarParameters;
                if (values.maxRange == J16RadarRange) continue;
                values.maxRange = J16RadarRange;
                radar.RadarParameters = values;
                changed++;
            }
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
