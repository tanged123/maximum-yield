using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace SubmarineFixes;

/// <summary>
/// Makes the Submarine Pack (ddsd.leviathan) work in missions and with the rest of the modpack, without touching its file.
/// <see cref="Submarines"/> gives a crew with <see cref="Ears"/> to the submarines that a mission places, and
/// <see cref="HunterWeapons"/> gives the pack's sonobuoys and torpedoes to aircraft that other mods add after it.
/// </summary>
[BepInPlugin("tanged123.submarinefixes", "Submarine Fixes", "1.1.0")]
[BepInDependency(ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string ModGuid = "ddsd.leviathan";

    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(ModGuid, out PluginInfo mod) || mod.Instance == null)
        {
            Logger.LogInfo("The Submarine Pack is not installed; nothing to do");
            return;
        }
        Assembly code = mod.Instance.GetType().Assembly;
        var harmony = new Harmony(Info.Metadata.GUID);
        Report("mission submarines keep no crew", Submarines.Install(harmony, code));
        string problem = HunterWeapons.Install(harmony, code);
        Report("later aircraft get no anti-submarine weapons", problem);
        if (problem == null) SceneManager.sceneLoaded += (_, _) => HunterWeapons.AddToNewAircraft();
    }

    private void Report(string effect, string problem)
    {
        if (problem != null) Logger.LogWarning($"This version of the Submarine Pack is different ({problem}), so {effect}");
    }
}
