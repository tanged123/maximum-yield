using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CockpitGlass
{
    /// <summary>
    /// Makes the canopies of modded aircraft see-through again from the pilot's seat, without changing the mods' files.
    /// <see cref="GlassRepair"/> has the reason and the repair.
    /// </summary>
    [BepInPlugin(Guid, "Cockpit Glass", "1.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.cockpitglass";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> HideGlass;

        private void Awake()
        {
            Log = Logger;
            HideGlass = Config.Bind("Glass", "Hide Repaired Glass", false,
                "Draw no glass at all from the pilot's seat in the aircraft this plugin repairs. Applies the next time the camera enters a cockpit.");
            new Harmony(Guid).PatchAll(typeof(Plugin));
        }

        /// <summary>
        /// The camera moved into a cockpit, and the game has just switched its renderers on. Repairing here, not at startup,
        /// also covers aircraft that a mod builds late, and glass that the mod sets up itself.
        ///
        /// The renderers have to come from the game's own list. They aren't found below the aircraft: in flight the game
        /// detaches the cockpit and the other parts from it, so that each has its own physics.
        /// </summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetCockpitRenderers))]
        [HarmonyPostfix]
        private static void AfterCockpitView(Aircraft __instance, bool enabled, Renderer[] ___cockpitRenderers)
        {
            if (!enabled) return;
            try
            {
                GlassRepair.Run(__instance.name, ___cockpitRenderers, HideGlass.Value);
            }
            catch (Exception e)
            {
                Log.LogError($"The canopy of {__instance.name} stays as its mod made it: {e}");
            }
        }
    }
}
