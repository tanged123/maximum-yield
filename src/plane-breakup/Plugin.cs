using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;

namespace PlaneBreakup;

/// <summary>Modded aircraft that come apart like the game's own. The mods' files are not touched, and neither is what an aircraft withstands.</summary>
[BepInPlugin(Guid, "Plane Breakup", "1.0.5")]
[BepInDependency(Flanker.Mod, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Thunder.Mod, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Skins.Mig29, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Skins.Mig29Smt, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.planebreakup";

    internal static ManualLogSource Log;
    private static readonly HashSet<string> said = new HashSet<string>();

    private void Awake()
    {
        Log = Logger;
        bool flanker = Config.Bind("Breakup", "Su-35S comes apart", true, "The hull, tail and wings of the Su-35S break into pieces where the game breaks them. Off: the mod's own. Takes effect at the next start.").Value;
        bool debris = Config.Bind("Breakup", "Debris", true, "Modded aircraft without any debris throw the game's own when a part breaks off. Takes effect at the next start.").Value;
        bool thunder = Config.Bind("Breakup", "JF-17 wreckage falls", true, "Pieces of the JF-17 fall to the ground or into the sea wherever one looks from. Off: they can hang in the air. Takes effect at the next start.").Value;
        bool holes = Config.Bind("Breakup", "MiG-29 bullet holes everywhere", true, "Bullet holes also show on the tailplanes, ailerons and flaps of the MiG-29s. Takes effect at the next start.").Value;
        bool merging = Config.Bind("Breakup", "Parts break off safely", true, "A part shot off in the moment its aircraft's physics are simplified breaks off a frame later. Off: the game can then stop the lift and drag of all aircraft for some seconds. Takes effect at the next start.").Value;
        var harmony = new Harmony(Guid);
        if (flanker) Try("Su-35S", () => Flanker.Patch(harmony));
        if (Flanker.Found) MissionLoading.Prepare(harmony, Flanker.Steps(), line => Log.LogInfo("Su-35S " + line), problem => Log.LogWarning($"Su-35S couldn't be prepared, the first one takes longer: {problem}"));
        if (thunder) Try("JF-17", () => Thunder.Patch(harmony));
        if (holes) Try("MiG-29s", () => Skins.Patch(harmony));
        if (merging) Try("All aircraft", () => Merging.Patch(harmony));
        if (debris) harmony.PatchAll(typeof(Debris));
    }

    /// <summary>Runs one step. A mod or game that has changed costs the breakup and nothing else.</summary>
    internal static void Try(string what, Func<string> step)
    {
        try
        {
            string line = step();
            if (line != null && said.Add(what + line)) Log.LogInfo($"{what}: {line}");
        }
        catch (Exception problem)
        {
            if (said.Add(what)) Log.LogWarning($"{what} keeps the mod's own breakup: {problem}");
        }
    }
}
