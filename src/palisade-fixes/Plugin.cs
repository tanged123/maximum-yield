using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace PalisadeFixes;

/// <summary>Makes the AC-91 Palisade, a flying carrier by Leopodeo, into a flying ship that the computer fights with. Its author's files stay untouched.</summary>
[BepInPlugin("tanged123.palisadefixes", "Palisade Fixes", "1.1.5")]
[BepInDependency(Mod.Guid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.mantis", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.modpackbalance", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;
    private bool ready;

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
        Launches.Most = Config.Bind("Drones", "Most Out At Once", 24,
            new ConfigDescription("How many aircraft without a player an AC-91 may have in the air. More cost frames.", new AcceptableValueRange<int>(1, 48)));

        var harmony = new Harmony(Info.Metadata.GUID);
        Try("the mod's own panels are off", !panels.Value, () => Screens.Install(harmony));
        Try("only the computer flies it", true, () => NotForPlayers.Install(harmony));
        Try("at most so many aircraft of one AC-91 are out at once", true, () => Launches.Install(harmony));
        Try("both hangars are full of drones", true, () => Hangars.Install(harmony));
        Try("a quarter of them are small Mantises", Hangars.MantisInstalled, () => Hangars.AddMantis(harmony));
        Try("it stays until its wreck is down", true, () => Wreck.Install(harmony));
        Try("it has plain exhausts without slats", true, () => Exhaust.Install(harmony));
        Try("its lasers hit what they aim at", true, () => PointDefence.Install(harmony));
        Try("it has its own weapons and crew", true, () => { Refit.Install(harmony); ready = true; });
    }

    private void Update()
    {
        if (ready) Refit.Tick();
    }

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
