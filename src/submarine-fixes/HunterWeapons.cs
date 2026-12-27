using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SubmarineFixes;

/// <summary>
/// The pack offers its sonobuoys, torpedoes and depth bombs to every aircraft in the unit list, and gives anti-submarine
/// rockets to every warship in it, once, when the game has loaded that list. Units that other mods add afterwards, such as
/// the P-5 Mako patrol plane and most modded destroyers, are left out. Here the pack goes over the list again whenever it
/// has grown. It skips weapons that a unit already has.
/// </summary>
internal static class HunterWeapons
{
    /// <summary>The price, in millions, from which a later ship is a warship that can hunt submarines. A missile boat isn't.</summary>
    private const float WarshipPrice = 100f;

    internal static Action<Encyclopedia> mount, mountOnShips;
    private static Encyclopedia list;
    private static int aircraftDone, shipsDone;

    /// <summary>Returns what is missing in the pack, or null when everything was found.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        Type weapons = mod.GetType("Akula941.AswWeapons");
        Action<Encyclopedia> aircraft = Find(weapons, "MountOnAircraft"), ships = Find(weapons, "MountOnShips");
        if (aircraft == null) return "no AswWeapons.MountOnAircraft";
        if (ships == null) return "no AswWeapons.MountOnShips";
        mount = aircraft;
        mountOnShips = ships;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes),
            postfix: new HarmonyMethod(typeof(HunterWeapons), nameof(AfterListLoaded)));
        return null;
    }

    private static Action<Encyclopedia> Find(Type weapons, string name)
    {
        MethodInfo method = AccessTools.Method(weapons, name, new[] { typeof(Encyclopedia) });
        if (method == null || !method.IsStatic || method.ReturnType != typeof(void)) return null;
        return (Action<Encyclopedia>)Delegate.CreateDelegate(typeof(Action<Encyclopedia>), method);
    }

    /// <summary>Asking the game for its list before it is ready would load it too early, so wait until it was seen.</summary>
    private static void AfterListLoaded(Encyclopedia __instance) => list = __instance;

    internal static void AddToNewUnits()
    {
        if (HasGrown(list?.aircraft?.Count ?? 0, ref aircraftDone)) Try("aircraft", () => mount(list));
        if (HasGrown(list?.ships?.Count ?? 0, ref shipsDone)) Try("ships", AddToShips);
    }

    private static bool HasGrown(int count, ref int done)
    {
        if (count == done) return false;
        done = count;
        return true;
    }

    /// <summary>The pack takes the whole list, so it gets to see a shorter one.</summary>
    private static void AddToShips()
    {
        List<ShipDefinition> all = list.ships;
        try
        {
            list.ships = all.Where(ship => ship != null && IsHunter(ship.jsonKey, ship.value)).ToList();
            mountOnShips(list);
        }
        finally
        {
            list.ships = all;
        }
    }

    /// <summary>No submarines, no small boats, and not the P-1112 family, which flies.</summary>
    internal static bool IsHunter(string key, float price) =>
        key != null && price >= WarshipPrice && !Submarines.IsUndertowKey(key) && !key.StartsWith("P111", StringComparison.Ordinal);

    private static void Try(string units, Action add)
    {
        try
        {
            add();
        }
        catch (Exception ex)
        {
            Plugin.Log?.LogWarning($"Could not add anti-submarine weapons to later {units}: {ex}");
        }
    }
}
