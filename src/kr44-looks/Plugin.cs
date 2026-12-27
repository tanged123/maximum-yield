using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Kr44Looks;

/// <summary>A slimmer nose, a rounder hull and sharper paint for the KR-44 Revenant. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "KR-44 Looks", "1.0.1")]
[BepInDependency(Mod, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.kr44looks";
    private const string Mod = "phantasm.kr44.revenant";

    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> NewShapes, NewPaint;
    private static string folder;

    private void Awake()
    {
        Log = Logger;
        NewShapes = Config.Bind("Looks", "New shapes", true, "A slimmer nose, a rounder hull and a cleaner fit of the gun and the windshield. Off: the mod's own. Takes effect at the next start.");
        NewPaint = Config.Bind("Looks", "New paint", true, "Sharp panels, rivets and wear on all of its liveries. Off: the mod's own. Takes effect at the next start.");
        Type model = AccessTools.TypeByName("Pala144.Model");
        if (model == null || !NewShapes.Value && !NewPaint.Value) return;
        try
        {
            folder = Path.GetDirectoryName(Info.Location);
            PackedFile.Prepare(folder, NewShapes.Value, NewPaint.Value);
            var harmony = new Harmony(Guid);
            harmony.Patch(AccessTools.Constructor(model), postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterModel)));
            if (NewPaint.Value) Liveries.Install(harmony, folder);
            if (NewShapes.Value) Shapes.Install(harmony, folder);
        }
        catch (Exception problem)
        {
            Report("looks", problem);
        }
    }

    /// <summary>The mod builds its model once. Every KR-44, in the hangar and in flight, is a copy of it.</summary>
    private static void AfterModel(object __instance)
    {
        if (NewShapes.Value) Try("shapes", () => Shapes.Change(Traverse.Create(__instance).Field<GameObject>("Prototype").Value.transform));
        if (NewPaint.Value) Try("paint", () => Paint.Change(__instance, folder));
    }

    private static void Try(string part, Func<string> change)
    {
        try
        {
            Log.LogInfo($"KR-44 {part}: {change()}");
        }
        catch (Exception problem)
        {
            Report(part, problem);
        }
    }

    /// <summary>A changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"KR-44 {part} stopped, the mod's own stays: {problem}");
}
