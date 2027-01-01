using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace AngelFlares;

/// <summary>
/// Gives the angel flare salvo of Better Flares to every big plane, flown by the player or the computer.
/// Keeps the cost of flares down in large battles. Better Flares itself stays as its author made it.
/// </summary>
[BepInPlugin("tanged123.angelflares", "Angel Flares", "1.1.0")]
[BepInDependency(BetterFlaresId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string BetterFlaresId = "local.betterflares";

    private void Awake()
    {
        ConfigEntry<bool> on = Config.Bind("Angel Flares", "Every Big Plane", true,
            "Big transports and bombers pour out the angel flare salvo of Better Flares, flown by you or by the computer. " +
            "Off: only what Better Flares itself does. Single player only.");
        ConfigEntry<bool> spare = Config.Bind("Angel Flares", "Simulate Near Flares Only", true,
            "Saves frame rate in large battles: your own flares and those near the camera keep the smoke of Better Flares, and only some of those farther away get it. " +
            "Off: every flare on the map gets it.");
        if (!Chainloader.PluginInfos.TryGetValue(BetterFlaresId, out PluginInfo mod))
        {
            Logger.LogInfo("Better Flares isn't installed, so there is nothing to do.");
            return;
        }
        Assembly betterFlares = mod.Instance.GetType().Assembly;
        Try("the angel flare salvo", () =>
        {
            Salvo.Install(new Harmony(Info.Metadata.GUID), betterFlares, mod.Instance.Config, () => on.Value);
            Logger.LogInfo($"On: the angel flare salvo for {UnitTables.BigPlanes.Count} big planes.");
        });
        Try("simulating near flares only", () =>
        {
            Sparing.Install(new Harmony(Info.Metadata.GUID + ".sparing"), betterFlares, mod.Instance.Config, () => spare.Value, Logger);
            Logger.LogInfo($"On: all flare smoke within {Sparing.Near / 1000f:0} km of the camera, at most {Sparing.Most} flares from there to {Sparing.Far / 1000f:0} km.");
        });
    }

    private void Try(string what, Action install)
    {
        try { install(); }
        catch (Exception e) { Logger.LogError($"Off: {what}, because Better Flares or the game is different in this version. {e}"); }
    }
}
