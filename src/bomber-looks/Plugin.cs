using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace BomberLooks;

/// <summary>New liveries and finer fittings for big modded bombers. The mods' files are not touched.</summary>
[BepInPlugin(Guid, "Bomber Looks", "1.4.0")]
[BepInDependency(Lancer.Mod, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.bomberlooks";

    internal static ManualLogSource Log;

    /// <summary>The pictures and shapes lie beside the plugin, so that only what an aircraft wears is read.</summary>
    internal static string Folder;

    private void Awake()
    {
        Log = Logger;
        Folder = Path.Combine(Path.GetDirectoryName(Info.Location), "data");
        ConfigEntry<bool> paint = Config.Bind("Looks", "New paint", true, "New liveries with panels, rivets and wear. Off: the mods' own. Takes effect at the next start.");
        ConfigEntry<bool> shapes = Config.Bind("Looks", "New shapes", true, "Sensors, aerials, flare dispensers, engine edges and wing vanes, and a rounder B-1B. Needs the new paint. Off: the mods' own. Takes effect at the next start.");
        ConfigEntry<bool> trident = Config.Bind("Looks", "PB-22 Trident", true, "New paint for the PB-22. Needs the new paint above. Off: the mod's own. Takes effect at the next start.");
        if (!paint.Value) return;
        Look.Trident.On = trident.Value;
        var harmony = new Harmony(Guid);
        harmony.PatchAll(typeof(Paint));
        if (shapes.Value)
        {
            Shapes.Prepare();
            harmony.PatchAll(typeof(Shapes));
        }
        Lancer.Install(harmony, shapes.Value);
        MissionLoading.Prepare(harmony, Steps(shapes.Value), line => Log.LogInfo("Shapes " + line), problem => Log.LogWarning($"Shapes couldn't be prepared, the first aircraft takes longer: {problem}"));
    }

    /// <summary>What the first aircraft would otherwise hold up the game for. The pictures are too big to load for nothing, so they wait for one.</summary>
    private static IEnumerable<bool> Steps(bool shapes)
    {
        if (shapes) foreach (bool ready in Shapes.Steps()) yield return ready;
        foreach (bool ready in MissionLoading.Compile(typeof(Plugin).Assembly)) yield return ready;
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"{part} stopped, the mods' own look stays: {problem}");
}
