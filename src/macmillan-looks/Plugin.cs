using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace MacmillanLooks;

/// <summary>Rounder shapes and sharper paint for the Ace Combat jets of the Macmillan pack. The mods' files are not touched.</summary>
[BepInPlugin(Guid, "Macmillan Looks", "1.3.0")]
[BepInDependency("local.ada01b.adler", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.xfa27.scarface", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.macmillanlooks";

    internal static ManualLogSource Log;

    /// <summary>The pictures and shapes lie beside the plugin, so that only what an aircraft wears is read.</summary>
    internal static string Folder;

    private void Awake()
    {
        Log = Logger;
        Folder = Path.Combine(Path.GetDirectoryName(Info.Location), "data");
        var harmony = new Harmony(Guid);
        foreach (Jet jet in Jet.All)
        {
            ConfigEntry<bool> wanted = Config.Bind("Looks", jet.Name, true, $"{(jet.Model == null ? "Sharper paint" : "Rounder shapes and sharper paint")} for the {jet.Name}. Off: the mod's own look. Takes effect at the next start.");
            if (wanted.Value) Look.Install(harmony, jet);
        }
        // The runtime compiles our methods at their first call, which would hold up the first aircraft.
        MissionLoading.Prepare(harmony, MissionLoading.Compile(typeof(Plugin).Assembly), line => Log.LogInfo("Code " + line), problem => Log.LogWarning($"The first aircraft takes longer: {problem}"));
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"{part} stopped, the mod's own look stays: {problem}");
}
