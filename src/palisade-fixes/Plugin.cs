using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace PalisadeFixes;

/// <summary>Fits the AC-91 Palisade, a flying carrier by Leopodeo, into the pack. Its author's files stay untouched.</summary>
[BepInPlugin("tanged123.palisadefixes", "Palisade Fixes", "1.0.0")]
[BepInDependency(Mod.Guid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.droneorders", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.modpackbalance", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("nowt.ui", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        if (!Mod.Installed)
        {
            Log.LogInfo("The AC-91 Palisade isn't installed, so there is nothing to do.");
            return;
        }
        ConfigEntry<bool> panels = Config.Bind("Screens", "Own Panels", false,
            "The mod's own panel on the End key, its button in the hangar, its box on the map that calls a computer-flown AC-91, and its two exercises. Restart to apply.");
        ConfigEntry<bool> stations = Config.Bind("Hangars", "Choose As Loadout", true,
            "Choose and pay for the aircraft in the two hangars like any other load. Off: every AC-91 gets those of the mod's own settings for free. Restart to apply.");
        ConfigEntry<bool> orders = Config.Bind("Drones", "Same Orders", true,
            "The AC-91's Q-4D follow the same orders as the drones of the other carriers (Drone Orders). Off: they only fly escort. Restart to apply.");
        Launches.Most = Config.Bind("Drones", "Most Out At Once", 24,
            new ConfigDescription("How many aircraft without a player an AC-91 may have in the air. More cost frames.", new AcceptableValueRange<int>(1, 48)));

        var harmony = new Harmony(Info.Metadata.GUID);
        Try("the mod's own panels are off", !panels.Value, () => Screens.Install(harmony));
        Try("at most so many aircraft of one AC-91 are out at once", true, () => Launches.Install(harmony));
        Try("its hangars are filled like any other station", stations.Value, () => Hangars.Install(harmony));
        Try("it can start in the air on the test range", true, () => AirStart.Install(harmony));
        Try("its Q-4D follow the drone orders", orders.Value, () => Orders.Install(harmony));
    }

    private void Update() => Orders.Tick();

    /// <summary>A part that fails leaves the others alone.</summary>
    private static void Try(string what, bool wanted, Action install)
    {
        if (!wanted) return;
        try
        {
            install();
            Log.LogInfo($"On: {what}.");
        }
        catch (Exception e)
        {
            Log.LogError($"Off: {what}. This version of the AC-91 may be a different one: {e}");
        }
    }
}
