using System;
using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>
    /// Client Effects &amp; Weather puts lifeboats in the water when a ship sinks. The game also marks a ship as destroyed
    /// when it only removes it, such as on leaving its encyclopedia page or a mission, so a lifeboat stayed behind there
    /// for 15 minutes. A ship that sinks is marked long before it is removed, so removals get none.
    /// </summary>
    internal static class Lifeboats
    {
        private static bool removing;

        /// <summary>Has to run once every plugin has loaded, because that mod unpacks this part of itself.</summary>
        internal static void Install()
        {
            var shipSank = AccessTools.TypeByName("KropClientEffects.LocalLifeboats")?.GetMethod("ShipSank", AccessTools.all);
            if (shipSank == null) return;
            var harmony = new Harmony(Plugin.Guid);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Unit), "OnDestroy"),
                prefix: new HarmonyMethod(typeof(Lifeboats), nameof(Begin)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(Lifeboats), nameof(End)));
            harmony.Patch(shipSank, prefix: new HarmonyMethod(typeof(Lifeboats), nameof(HasSunk)));
            Plugin.Log.LogInfo("Lifeboats only appear for ships that sink");
        }

        private static void Begin() => removing = true;

        private static void End() => removing = false;

        private static bool HasSunk() => !removing;
    }
}
