using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Makes the drones of the C-75 Mothership mod part of the pack, and gives the drones of every other aircraft the same
/// orders: a key that nothing else uses, a short list in the pack's own HUD, and only the messages a pilot needs. The mod's
/// own file stays as its author made it.
/// </summary>
[BepInPlugin("tanged123.droneorders", "Drone Orders", "1.3.9")]
[BepInDependency(Mothership.Guid, BepInDependency.DependencyFlags.SoftDependency)]
// Loaded first, because parts of them are changed here.
[BepInDependency("fs20vortexfamily", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("NOAcesHigh", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.modpackbalance", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("tanged123.groundtraffic", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("reasonix.j20.single-dll", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.equalizer.unified", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        if (!Mothership.Installed)
        {
            Logger.LogInfo("C-75 Mothership isn't installed, so there are no drones to order.");
            return;
        }

        var harmony = new Harmony("tanged123.droneorders");
        Try("a key of its own for the orders", () => FreeKey(Mothership.WheelKey()));
        Try("the parts of the mod that other carriers need", Fleet.Find);
        Try("names and prices for other mods' drones", () => Drones.Install(harmony));
        Try("orders for the drones of every aircraft", () => Launches.Install(harmony));
        Try("the paint of the leader's side", () => Paint.Install(harmony));
        Try("orders without bays to come back to", () => Homeless.Install(harmony));
        Try("larger carriers that take drones back", () => Carriers.Install(harmony));
        Try("carriers that take Hydras back", () => Hydras.Install(harmony));
        Try("other plugins' carriers", () => Hosts.Install(harmony));
        Try("drones that take off with a fighter", () => Wingmen.Install(harmony));
        Try("orders that a jammed FQ-20A doesn't hear", () => Jammed.Install(harmony));
        Try("tactics for the computer's drones", () => Tactics.Install(harmony));
        if (Raven.Installed) Try("orders for the Raven's drones", () => Raven.Install(harmony));
        if (Aces.Installed) Try("drones that come with aces", () => Aces.Install(harmony));
        Try("the drone list", () => DroneList.Install(harmony));
        Try("fewer messages", () => Messages.Install(harmony));
        Try("the aircraft limit without a carrier's drones", () => SideLimit.Install(harmony));
        Try("telling a carrier's drones from other aircraft", Carried.Find);
    }

    private void Update()
    {
        Hosts.Tick();
        Wingmen.Tick();
        Aces.Tick();
        Tactics.Tick();
    }

    /// <summary>
    /// The mod's own key, C, is Free Look in the pack. Only that default is replaced: a key that the player chose stays.
    /// </summary>
    internal static void FreeKey(ConfigEntry<KeyCode> key)
    {
        if (key.Value == KeyCode.C) key.Value = KeyCode.O;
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
            Logger.LogError($"Off, because the code it needs is different in this version: {what}. {e}");
        }
    }
}
