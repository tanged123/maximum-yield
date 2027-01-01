using System;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Makes the canopies of modded aircraft see-through again from the pilot's seat.
    /// <see cref="GlassRepair"/> has the reason and the repair.
    /// </summary>
    internal static class CanopyGlass
    {
        /// <summary>The plugin that did this before. It is also the name of its settings file.</summary>
        internal const string Before = "tanged123.cockpitglass";

        private const string Section = "Glass", Name = "Hide Repaired Glass";

        internal static ConfigEntry<bool> Hide;

        internal static void Install(Harmony harmony, ConfigFile settings)
        {
            // At the first start there is no settings file yet: then the earlier plugin's setting counts. Its file is only
            // read, so that going back to it loses nothing.
            bool first = !File.Exists(settings.ConfigFilePath);
            Hide = settings.Bind(Section, Name, false,
                "Draw no glass at all from the pilot's seat in the aircraft whose canopy this plugin repairs. Applies the next time the camera enters a cockpit.");
            if (first && WasHidden(Path.GetDirectoryName(settings.ConfigFilePath))) Hide.Value = true;
            harmony.PatchAll(typeof(CanopyGlass));
        }

        private static bool WasHidden(string folder)
        {
            string file = Path.Combine(folder, Before + ".cfg");
            return File.Exists(file) && new ConfigFile(file, false) { SaveOnConfigSet = false }.Bind(Section, Name, false).Value;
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
                GlassRepair.DrawOnce(__instance.name, ___cockpitRenderers);
                GlassRepair.Run(__instance.name, ___cockpitRenderers, Hide.Value);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The canopy of {__instance.name} stays as its mod made it: {e}");
            }
        }
    }
}
