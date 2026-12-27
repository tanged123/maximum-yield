using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace Su25Fixes;

/// <summary>A new skin, finer shapes and a landing gear that folds properly for the Su-25 Frogfoot. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "Su-25 Fixes", "1.1.1")]
[BepInDependency("vladzgrid.su25.flightfix", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.su25fixes";
    internal const string Key = "Su25_Frogfoot";

    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> NewSkin, NewShapes, NewGear;

    private void Awake()
    {
        Log = Logger;
        NewSkin = Config.Bind("Looks", "New skin", true, "Panels, rivets, wear and gloss, liveries and damage marks that show. Off: the mod's own. Takes effect at the next start.");
        NewShapes = Config.Bind("Looks", "New shapes", true, "Rounder hull, engines and intakes, the ladder's covers closed, and an aircraft that breaks apart where it is hit. Off: the mod's own. Takes effect at the next start.");
        NewGear = Config.Bind("Looks", "New landing gear", true, "Landing gear that folds smoothly into its bays, with new wheels and bays. Off: the mod's own. Takes effect at the next start.");
        var harmony = new Harmony(Guid);
        if (NewShapes.Value) Shapes.Prepare();
        if (NewGear.Value) GearView.Prepare();
        if (NewSkin.Value) harmony.PatchAll(typeof(Skin));
        if (NewShapes.Value || NewSkin.Value || NewGear.Value) harmony.PatchAll(typeof(Dresser));
        MissionLoading.Prepare(harmony, Steps(), line => Log.LogInfo("Su-25 " + line), problem => Log.LogWarning($"Su-25 couldn't be prepared, the first one takes longer: {problem}"));
    }

    /// <summary>What the first Su-25 would otherwise hold up the game for.</summary>
    private static IEnumerable<bool> Steps()
    {
        if (NewSkin.Value) foreach (bool ready in Skin.Steps()) yield return ready;
        if (NewShapes.Value)
        {
            foreach (bool ready in Shapes.Steps()) yield return ready;
            Breakup.Torn();
            yield return true;
        }
        if (NewGear.Value) foreach (bool ready in GearView.Steps()) yield return ready;
        foreach (bool ready in MissionLoading.Compile(typeof(Plugin).Assembly)) yield return ready;
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"Su-25 {part} stopped, the mod's own stays: {problem}");
}
