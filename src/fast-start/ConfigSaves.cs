using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// BepInEx rewrites a mod's whole settings file each time the mod adds one setting, so a mod with 300
    /// settings writes its file 300 times at start-up. While the plugins load, the automatic saving is off
    /// and each file is written once, when the next plugin starts loading. A mod's own Save() still saves
    /// at once, and saving works as usual after start-up.
    /// </summary>
    internal static class ConfigSaves
    {
        private static readonly List<ConfigFile> Waiting = new List<ConfigFile>();
        private static bool loading = true;

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Constructor(typeof(ConfigFile), new[] { typeof(string), typeof(bool), typeof(BepInPlugin) }),
                postfix: Patcher.Method(typeof(ConfigSaves), nameof(Created)));
            Logger.Listeners.Add(new PluginSteps());
        }

        private static void Created(ConfigFile __instance)
        {
            if (!loading) return;
            __instance.SaveOnConfigSet = false;
            lock (Waiting) Waiting.Add(__instance);
        }

        private static void Flush()
        {
            ConfigFile[] files;
            lock (Waiting)
            {
                files = Waiting.ToArray();
                Waiting.Clear();
            }
            foreach (ConfigFile file in files)
            {
                file.SaveOnConfigSet = true;
                try { if (file.Keys.Any()) file.Save(); }
                catch (Exception e) { Patcher.Log.LogWarning($"{file.ConfigFilePath}: not saved. {e.Message}"); }
            }
        }

        /// <summary>BepInEx logs each plugin just before it loads it, and a last line once all have loaded.</summary>
        private sealed class PluginSteps : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                if (!loading || e.Source.SourceName != "BepInEx" || !(e.Data is string text)) return;
                bool done = text == "Chainloader startup complete";
                if (done) loading = false;
                if (done || text.StartsWith("Loading [", StringComparison.Ordinal)) Flush();
            }

            public void Dispose() { }
        }
    }
}
