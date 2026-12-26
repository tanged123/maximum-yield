using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Su25Fixes;

/// <summary>Gives each Su-25 its new parts when the game sets it up, in the hangar, the encyclopedia and in flight alike.</summary>
internal static class Dresser
{
    private static readonly HashSet<string> stopped = new HashSet<string>(), reported = new HashSet<string>();

    /// <summary>After the mod's own plugin, which looks for its parts at the same moment.</summary>
    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void AfterAwake(Aircraft __instance)
    {
        if (!Ours(__instance)) return;
        if (Plugin.NewShapes.Value) Try("shapes", () => Shapes.Change(__instance));
        if (Plugin.NewGear.Value) Try("landing gear", () => GearView.Attach(__instance));
        if (Plugin.NewShapes.Value) Try("breakup", () => Breakup.Attach(__instance));
        if (Plugin.NewSkin.Value) Try("skin", () => Skin.Connect(__instance));
    }

    internal static bool Ours(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Plugin.Key;

    private static void Try(string what, Func<string> step)
    {
        if (stopped.Contains(what)) return;
        try
        {
            string line = $"Su-25 {what}: {step()}";
            if (reported.Add(line)) Plugin.Log.LogInfo(line);
        }
        catch (Exception problem)
        {
            stopped.Add(what);
            Plugin.Report(what, problem);
        }
    }
}
