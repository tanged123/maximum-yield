using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace FastStart
{
    /// <summary>
    /// A BepInEx patcher, so that it is in place before the first plugin loads. It changes no game code:
    /// each part makes one slow start-up step of BepInEx, Harmony or a mod faster with the same result,
    /// and each is installed on its own, so one that no longer fits is skipped and the rest still work.
    /// </summary>
    public static partial class Patcher
    {
        internal static readonly ManualLogSource Log = Logger.CreateLogSource("Fast Start");

        // The shape BepInEx looks for in a patcher. No assembly is rewritten.
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];
        public static void Patch(AssemblyDefinition _) { }

        /// <summary>Called by BepInEx before any patcher runs.</summary>
        public static void Initialize()
        {
            Install("startup times", StartupLog.Begin);
            Install("opening the plugin files", ColdFiles.Begin);
        }

        /// <summary>Called by BepInEx once the patchers are done, just before the plugins load.</summary>
        public static void Finish()
        {
            var harmony = new Harmony("tanged123.faststart");
            Install("startup times", StartupLog.Install);
            Install("loading panel", LoadingNotice.Install);
            Install("patch times", () => PatchTimes.Install(harmony));
            Install("building patched methods once", () => BuildOnce.Install(harmony));
            Install("closing the game", () => QuickExit.Install(harmony));
            Install("search for mod files", () => ModFileSearch.Install(harmony));
            Install("type lookup", () => TypeLookup.Install(harmony));
            Install("file checks", () => NativeSha256.Install(harmony));
            Install("checking files early", () => FileHashes.Install(harmony));
            Install("settings files", () => ConfigSaves.Install(harmony));
            Install("Overwatch recordings", () => OverwatchPreload.Install(harmony));
            Install("packs inside mods", () => EmbeddedPacks.Install(harmony));
            InstallMore(harmony);
        }

        /// <summary>Installs the parts in DataDir. Without any, the compiler leaves the call out.</summary>
        static partial void InstallMore(Harmony harmony);

        internal static void Install(string part, Action install)
        {
            try { install(); }
            catch (Exception e) { Log.LogWarning($"{part}: not sped up. {e.GetType().Name}: {e.Message}"); }
        }

        internal static HarmonyMethod Method(Type type, string name) => new HarmonyMethod(AccessTools.Method(type, name));
    }
}
