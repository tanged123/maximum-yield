using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace AngelFlares;

/// <summary>
/// Gives the angel flare salvo of Better Flares to every big plane, flown by the player or the computer.
/// Better Flares itself stays as its author made it.
/// </summary>
[BepInPlugin("tanged123.angelflares", "Angel Flares", "1.0.0")]
[BepInDependency(BetterFlaresId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string BetterFlaresId = "local.betterflares";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> on = Config.Bind("Angel Flares", "Every Big Plane", true,
            "Big transports and bombers pour out the angel flare salvo of Better Flares, flown by you or by the computer. " +
            "Off: only what Better Flares itself does. Single player only.");
        if (!Chainloader.PluginInfos.TryGetValue(BetterFlaresId, out PluginInfo mod))
        {
            Logger.LogInfo("Better Flares isn't installed, so there is nothing to do.");
            return;
        }
        try
        {
            Salvo.Install(new Harmony(Info.Metadata.GUID), mod.Instance.GetType().Assembly, mod.Instance.Config, () => on.Value);
            Logger.LogInfo($"On: the angel flare salvo for {UnitTables.BigPlanes.Count} big planes.");
        }
        catch (Exception e)
        {
            Logger.LogError($"Off, because Better Flares or the game is different in this version. {e}");
        }
    }
}
