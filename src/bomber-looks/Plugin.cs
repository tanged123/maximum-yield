using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace BomberLooks;

/// <summary>New liveries and finer fittings for big modded bombers. The mods' files are not touched.</summary>
[BepInPlugin(Guid, "Bomber Looks", "1.2.2")]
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
        if (!paint.Value) return;
        var harmony = new Harmony(Guid);
        harmony.PatchAll(typeof(Paint));
        if (shapes.Value) harmony.PatchAll(typeof(Shapes));
        Lancer.Install(harmony, shapes.Value);
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"{part} stopped, the mods' own look stays: {problem}");
}
