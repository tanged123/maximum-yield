using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace DroneReloads;

/// <summary>Lets aircraft launch the drones that a reload or rearm puts back on their racks, and limits the spares.</summary>
[BepInPlugin("tanged123.dronereloads", "Drone Reloads", "1.2.0")]
[BepInDependency(AceCombatReloadsId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("c75.mothership", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string AceCombatReloadsId = "AceCombatReloads";

    internal static ManualLogSource Log;
    internal static ConfigEntry<int> Spares;
    internal static ConfigEntry<float> SecondsPerDrone;

    private void Awake()
    {
        Log = Logger;
        Spares = Config.Bind("Ace Combat Reloads", "Spare drones", 8,
            new ConfigDescription("Spare drones an aircraft carries of each type, besides those on its racks. 0 = drones do not reload in flight. Applies from the next spawn or base rearm.", new AcceptableValueRange<int>(0, 100)));
        SecondsPerDrone = Config.Bind("Ace Combat Reloads", "Seconds per drone", 60f,
            new ConfigDescription("Time until a launched drone is replaced by a spare. Applies to the next launch.", new AcceptableValueRange<float>(1f, 600f)));

        var harmony = new Harmony("tanged123.dronereloads");
        Try("launching reloaded drones", () => Apply(harmony));
        if (Chainloader.PluginInfos.ContainsKey(AceCombatReloadsId))
            Try("the limit on spare drones", () => SpareDrones.Install(harmony));
    }

    private void Try(string what, Action install)
    {
        try
        {
            install();
            Logger.LogInfo($"On: {what}.");
        }
        catch (Exception e)
        {
            Logger.LogError($"Off, because the code it changes is different in this version: {what}. {e}");
        }
    }

    internal static void Apply(Harmony harmony)
    {
        // Looks up the game's private members first, so a changed game leaves both methods alone.
        DroneRack.FindMembers();
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.Rearm)),
            prefix: new HarmonyMethod(typeof(DroneRack), nameof(DroneRack.BeforeRearm)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.LaunchMount)),
            prefix: new HarmonyMethod(typeof(DroneRack), nameof(DroneRack.BeforeLaunch)));
    }
}
