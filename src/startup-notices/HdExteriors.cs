using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace StartupNotices;

/// <summary>
/// Cosmetic Enhancement's aircraft exteriors are made from the game's own models and paint the first time they run.
/// They start two seconds into the program, when the game may still be loading its aircraft. What isn't there yet is
/// reported as missing, 70 lines for the Vortex, and is made when the first one appears in a mission, which can stutter.
/// Until the aircraft are loaded, the exteriors wait.
/// <para>The Chicane is the only one that reads its models when the first one appears, all 58 in one frame. That took 0.4
/// seconds in a battle. They are now read in the main menu, one a frame, as the other three do it.</para>
/// </summary>
internal static class HdExteriors
{
    private const string Chicane = "local.nuclearoption.chicanehd";

    internal static readonly string[] ModGuids =
    {
        "local.nuclearoption.vortexhd",
        Chicane,
        "local.nuclearoption.brawlerhd",
        "local.nuclearoption.vagranthd",
    };

    internal static void Install(Harmony harmony)
    {
        foreach (string guid in ModGuids)
        {
            if (!Chainloader.PluginInfos.TryGetValue(guid, out var mod) || mod.Instance == null) continue;
            var exterior = mod.Instance.GetType().Assembly;
            if (!MakeWait(harmony, exterior))
                Plugin.Log.LogInfo($"This version of {mod.Metadata.Name} loads its paint differently. Left alone.");
            else if (guid == Chicane && mod.Instance.enabled) ReadModelsEarly(harmony, exterior, Path.GetDirectoryName(mod.Location)!);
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

    // The names of the Chicane's models that are still to be read, and the mod's method that reads one and keeps it.
    private static readonly Queue<string> models = new();
    private static Func<string, object?>? read;

    internal static bool ReadModelsEarly(Harmony harmony, Assembly exterior, string folder)
    {
        var get = exterior.GetType("Files")?.GetMethod("Get", AccessTools.all, null, new[] { typeof(string) }, null);
        var plugin = exterior.GetType("ChicaneHD");
        // Its settings "Enabled" and "LoadEarly".
        if (get == null || plugin?.GetField("on", AccessTools.all)?.GetValue(null) is not true
            || plugin.GetField("preload", AccessTools.all)?.GetValue(null) is not true) return false;
        read = (Func<string, object?>)Delegate.CreateDelegate(typeof(Func<string, object?>), get);
        // .chm: the mod's own model. .mrc: how to make one from the game's.
        foreach (string file in Directory.GetFiles(folder).Where(f => f.EndsWith(".chm") || f.EndsWith(".mrc")))
            models.Enqueue(Path.GetFileNameWithoutExtension(file));
        harmony.Patch(exterior.GetType("Skins")!.GetMethod("Step", AccessTools.all), postfix: new HarmonyMethod(typeof(HdExteriors), nameof(ReadNextModel)));
        return true;
    }

    internal static int ModelsLeft => models.Count;

    // Harmony runs this also while the exterior waits.
    private static void ReadNextModel()
    {
        if (models.Count == 0 || !AreAircraftLoaded()) return;
        string name = models.Dequeue();
        try
        {
            read!(name);
        }
        catch (Exception ex)
        {
            // The mod tries again when a Chicane appears, and reports it then.
            Plugin.Log.LogWarning($"Chicane model {name} could not be read early: {ex.Message}");
        }
    }

    // The encyclopedia holds every aircraft. It fills this list when it has loaded.
    // Encyclopedia.i can't be asked: it would load the encyclopedia at once, on this frame.
    private static bool AreAircraftLoaded() => Encyclopedia.Lookup != null;
}
