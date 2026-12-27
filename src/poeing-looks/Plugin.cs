using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace PoeingLooks;

/// <summary>Rounder models and new paint for the E-9, P-5 and YAL-1 of Poeing Pack (checked with 1.0.5). The mod's files aren't touched.</summary>
[BepInPlugin(Guid, "Poeing Looks", "1.1.3")]
[BepInDependency(PoeingGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.poeinglooks", PoeingGuid = "nuclearoption.poeingpack";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        Assembly poeing = Chainloader.PluginInfos[PoeingGuid].Instance.GetType().Assembly;
        try { Loadouts.Install(new Harmony(Guid + ".loadouts"), poeing); }
        catch (Exception problem) { Logger.LogWarning("The E-9's radome can't be taken off with this version of Poeing Pack: " + problem.Message); }

        string folder = Path.GetDirectoryName(Info.Location);
        Plane[] planes = Plane.All.Where(plane => Config.Bind("Aircraft", plane.Name, true, "New model and paint. Takes effect at the next start of the game.").Value && Complete(plane, folder)).ToArray();
        if (planes.Length == 0) return;
        var harmony = new Harmony(Guid);
        try
        {
            Swap.Install(harmony, poeing, folder, planes);
            Logger.LogInfo("New looks for the " + string.Join(", ", planes.Select(plane => plane.Name)));
            MissionLoading.Prepare(harmony, Swap.Steps().Concat(MissionLoading.Compile(typeof(Plugin).Assembly)), line => Logger.LogInfo("Damaged paint " + line),
                problem => Logger.LogWarning($"The damaged paint couldn't be prepared, the first hit takes longer: {problem}"));
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning("This version of Poeing Pack is different, so its aircraft keep their own looks: " + problem.Message);
        }
    }

    /// <summary>A model and its paint only fit each other, so an aircraft changes completely or not at all.</summary>
    private bool Complete(Plane plane, string folder)
    {
        string[] missing = plane.Files.Where(file => !File.Exists(Path.Combine(folder, file))).ToArray();
        if (missing.Length > 0) Logger.LogWarning($"The {plane.Name} keeps its own looks, because these files are missing: {string.Join(", ", missing)}");
        return missing.Length == 0;
    }
}
