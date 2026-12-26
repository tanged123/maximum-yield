using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace StartupNotices;

/// <summary>
/// Cosmetic Enhancement's aircraft exteriors are made from the game's own models and paint the first time they run.
/// They start two seconds into the program, when the game may still be loading its aircraft. What isn't there yet is
/// reported as missing, 70 lines for the Vortex, and is made when the first one appears in a mission, which can stutter.
/// Until the aircraft are loaded, the exteriors wait.
/// </summary>
internal static class HdExteriors
{
    internal static readonly string[] ModGuids =
    {
        "local.nuclearoption.vortexhd",
        "local.nuclearoption.chicanehd",
        "local.nuclearoption.brawlerhd",
        "local.nuclearoption.vagranthd",
    };

    internal static void Install(Harmony harmony)
    {
        foreach (string guid in ModGuids)
        {
            if (!Chainloader.PluginInfos.TryGetValue(guid, out var mod) || mod.Instance == null) continue;
            if (!MakeWait(harmony, mod.Instance.GetType().Assembly))
                Plugin.Log.LogInfo($"This version of {mod.Metadata.Name} loads its paint differently. Left alone.");
        }
    }

    internal static bool MakeWait(Harmony harmony, Assembly exterior)
    {
        // Runs once a frame and loads or builds one model or picture.
        var step = exterior.GetType("Skins")?.GetMethod("Step", AccessTools.all);
        if (step == null) return false;
        harmony.Patch(step, prefix: new HarmonyMethod(typeof(HdExteriors), nameof(AreAircraftLoaded)));
        return true;
    }

    // The encyclopedia holds every aircraft. It fills this list when it has loaded.
    // Encyclopedia.i can't be asked: it would load the encyclopedia at once, on this frame.
    private static bool AreAircraftLoaded() => Encyclopedia.Lookup != null;
}
