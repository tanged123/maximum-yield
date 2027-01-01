using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SubmarineFixes;

/// <summary>
/// Makes the Submarine Pack (ddsd.leviathan) work in missions and with the rest of the modpack, without touching its file.
/// <see cref="Submarines"/> keeps the pack from sending boats into every mission and gives a crew to those that a mission
/// places, and <see cref="Crews"/> makes all crews
/// decide better. <see cref="HunterWeapons"/> gives the pack's anti-submarine weapons to aircraft and ships that other mods
/// add after it, and <see cref="Hunters"/> teaches computer-flown aircraft to use them.
/// <see cref="ShipRockets"/> lets ships' rockets get away from the ship.
/// <see cref="Donors"/> has the pack copy the game's own weapons and not those of other mods.
/// </summary>
[BepInPlugin("tanged123.submarinefixes", "Submarine Fixes", "1.4.1")]
[BepInDependency(ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string ModGuid = "ddsd.leviathan";

    /// <summary>In seconds. Hunting aircraft cover less than 100 m in that time.</summary>
    private const float HuntInterval = 0.5f;

    internal static ManualLogSource Log { get; private set; }

    /// <summary>Whether the pack sends out its own two submarines a side in missions that place none.</summary>
    internal static ConfigEntry<bool> PackBoats { get; private set; }

    private bool hunting;
    private float nextHunt;

    private void Awake()
    {
        Log = Logger;
        PackBoats = Config.Bind("Missions", "Submarines In Every Mission", false,
            "The Submarine Pack sends two submarines a side into every mission with deep water near an airbase, also in the "
            + "RTS mode. Off: only missions that place submarines have them.");
        if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(ModGuid, out PluginInfo mod) || mod.Instance == null)
        {
            Logger.LogInfo("The Submarine Pack is not installed; nothing to do");
            return;
        }
        Assembly code = mod.Instance.GetType().Assembly;
        var harmony = new Harmony(Info.Metadata.GUID);
        Report("mission submarines get no crew, and the pack sends its own into every mission", Submarines.Install(harmony, code));
        Report("its crews decide as before", Crews.Install(harmony, code));
        Report("its weapons may look and explode like another mod's", Donors.Install(harmony, code));
        string problem = HunterWeapons.Install(harmony, code);
        Report("later aircraft and ships get no anti-submarine weapons", problem);
        if (problem == null) SceneManager.sceneLoaded += (_, _) => HunterWeapons.AddToNewUnits();
        problem = ShipRockets.Install(harmony, code);
        Report("ships' anti-submarine rockets go off above their own deck", problem);
        if (problem == null) SceneManager.sceneLoaded += (_, _) => ShipRockets.Forget();
        problem = Hunters.Install(harmony, code);
        Report("aircraft don't hunt submarines", problem);
        hunting = problem == null;
        if (hunting) SceneManager.sceneLoaded += (_, _) => Hunters.Forget();
    }

    private void Update()
    {
        if (!hunting || Time.time < nextHunt) return;
        nextHunt = Time.time + HuntInterval;
        Hunters.Tick();
    }

    private void Report(string effect, string problem)
    {
        if (problem != null) Logger.LogWarning($"This version of the Submarine Pack is different ({problem}), so {effect}");
    }
}
