using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// The J-35's mod puts three functions on fixed keys: F9 folds the wings, F10 shows the radar reflector, F11 the refuelling
    /// probe. F10 also opens Overwatch's radio menu. The wings fold and unfold by themselves, and the other two only move a part,
    /// so the keys do nothing here. The same goes for the probe's entry in the radial menu.
    /// </summary>
    internal static class Lansha
    {
        private const string Mod = "J35Assembly.Runtime", Operations = "J35AircraftOperations";

        internal static readonly string[] Keys = { "foldKey", "lunebergKey", "refuelKey" };

        internal static void Patch(Harmony harmony)
        {
            OtherMods.Try(harmony, "J-35 keys", Mod, Operations, "Start", postfix: AccessTools.Method(typeof(Lansha), nameof(AfterStart)));
            OtherMods.Try(harmony, "J-35 radial menu", Mod, "J35RefuelRadialMenu", "Allowed", prefix: AccessTools.Method(typeof(Lansha), nameof(NoEntry)));
        }

        private static void AfterStart(object __instance) => FreeKeys(__instance);

        /// <summary>No key at all is pressed for <see cref="KeyCode.None"/>.</summary>
        internal static void FreeKeys(object operations)
        {
            foreach (string key in Keys) AccessTools.Field(operations.GetType(), key)?.SetValue(operations, KeyCode.None);
        }

        private static bool NoEntry(ref bool __result)
        {
            __result = false;
            return false;
        }
    }
}
