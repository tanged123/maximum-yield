using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace P220Fixes;

/// <summary>New paint and finer shapes for the P220 Primrose. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "P220 Fixes", "1.2.0")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.p220fixes";

    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> NewPaint, NewWheels, NewShapes;

    private void Awake()
    {
        Log = Logger;
        NewPaint = Config.Bind("Looks", "New paint", true, "Four new liveries with panels, rivets and wear. Off: the mod's own. Takes effect at the next start.");
        NewWheels = Config.Bind("Looks", "New wheels", true, "Round tyres and real hubs. Off: the mod's own. Takes effect at the next start.");
        NewShapes = Config.Bind("Looks", "New shapes", true, "Rounder engines with new fans, detailed landing gear legs with covers, wheel wells that fit the wheels, and round ends for the radar and the tail. Off: the mod's own. Takes effect at the next start.");
        var harmony = new Harmony(Guid);
        if (NewPaint.Value) harmony.PatchAll(typeof(Paint));
        if (NewWheels.Value) Shapes.Use("wheels.bin");
        if (NewShapes.Value) Shapes.Use("shapes.bin");
        if (NewWheels.Value || NewShapes.Value) harmony.PatchAll(typeof(Shapes));
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"P220 {part} stopped, the mod's own stays: {problem}");
}
