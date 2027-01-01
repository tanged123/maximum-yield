using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using NuclearOption.AddressableScripts;

namespace DroneOrders;

/// <summary>
/// Paints a drone for the same side as its leader, Boscali (BDF) or Primeva (PALA). The leader's own livery decides, because a
/// player may fly either side's paint. If it belongs to neither, the side that the leader fights for does.
/// </summary>
internal static class Paint
{
    private static readonly Regex Boscali = new Regex(@"\b(BDFN?|BMDF|Boscali)\b"), Primeva = new Regex(@"\b(PALAN?|PALAAF|Primevan?)\b");

    internal static void Install(Harmony harmony) =>
        // Before Launches, which forgets the rack once the drone is made.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)), prefix: new HarmonyMethod(typeof(Paint), nameof(BeforeSpawn)));

    /// <summary>A rack gives every drone the same paint, whoever carries it. The C-75 Mothership mod paints the C-75's over this.</summary>
    private static void BeforeSpawn(ref LiveryKey livery)
    {
        if (!(Launches.Leaving is MountedUnit from) || !(from.definition is AircraftDefinition drone) || !Drones.Is(drone) || !(from.attachedUnit is Aircraft carrier)) return;
        try { livery = For(drone, carrier, carrier.NetworkHQ); }
        catch (Exception e) { Plugin.Log.LogWarning($"{drone.unitName} keeps its rack's paint: {e}"); }
    }

    internal static LiveryKey For(AircraftDefinition drone, Aircraft leader, FactionHQ hq)
    {
        (string worn, string side) = Worn(leader);
        string from = side == null ? "the side it fights for" : "its livery";
        side = side ?? hq?.faction?.factionName;
        List<AircraftParameters.Livery> all = drone.aircraftParameters.liveries;
        int choice = Choose(all.Select(livery => livery.name).ToArray(), all.Select(livery => livery.faction?.factionName).ToArray(), side);
        string name = choice < 0 ? null : all[choice].name;
        LiveryKey key = new LiveryKey(Math.Max(choice, 0));
        if (choice < 0 && side != null && !FromFiles(drone, side, ref key, ref name))
        {
            Plugin.Log?.LogInfo($"{drone.unitName} keeps its own paint, it has none for {side}.");
            return key;
        }
        if (side == null) return key;
        Plugin.Log?.LogInfo($"{drone.unitName} wears \"{name}\" for {side}: {leader.definition.unitName} wears \"{worn}\", decided by {from}.");
        return key;
    }

    /// <summary>
    /// A livery file of the side, for a drone with none of its own: the game's Q-4D has only a black one, which is nobody's.
    /// The game's own list of liveries is asked for first, because that is what reads the files.
    /// </summary>
    private static bool FromFiles(AircraftDefinition drone, string side, ref LiveryKey key, ref string name)
    {
        var offered = new List<(LiveryKey Key, string Label)>();
        LoadoutSelector.GetLiveryOptions(offered, drone, side, true);
        List<LiveryMetaData> files = ModLoadCache.SkinMetaData.Where(file => file.CheckAircraft(drone)).ToList();
        int choice = Choose(files.Select(file => file.DisplayName).ToArray(), files.Select(file => file.Faction).ToArray(), side);
        if (choice < 0) return false;
        LiveryKey subscribed = new LiveryKey(files[choice], true), own = new LiveryKey(files[choice], false);
        int found = offered.FindIndex(option => option.Key.Equals(subscribed) || option.Key.Equals(own));
        if (found < 0) return false;
        name = files[choice].DisplayName;
        key = offered[found].Key;
        return true;
    }

    /// <summary>The first livery of the side, which is its standard paint, so that two drones of one leader match. -1 if it has none.</summary>
    internal static int Choose(string[] names, string[] sides, string side)
    {
        if (string.IsNullOrEmpty(side)) return -1;
        for (int i = 0; i < names.Length; i++)
            if (sides[i] == side) return i;
        for (int i = 0; i < names.Length; i++)
            if (SideOf(names[i], sides[i]) == side) return i;
        return -1;
    }

    /// <summary>Whose livery it is: what the livery says itself, or else its title. Null if it is anybody's.</summary>
    internal static string SideOf(string title, string side)
    {
        if (side == "Boscali" || side == "Primeva") return side;
        bool boscali = Boscali.IsMatch(title ?? ""), primeva = Primeva.IsMatch(title ?? "");
        return boscali == primeva ? null : boscali ? "Boscali" : "Primeva";
    }

    private static (string Name, string Side) Worn(Aircraft leader)
    {
        LiveryKey key = leader.NetworkLiveryKey;
        if (key.Type == LiveryKey.KeyType.Builtin)
        {
            AircraftParameters.Livery own = leader.definition.aircraftParameters.liveries.ElementAtOrDefault(key.Index);
            return own == null ? (key.ToString(), null) : (own.name, SideOf(own.name, own.faction?.factionName));
        }
        bool workshop = key.Type == LiveryKey.KeyType.Workshop;
        foreach (LiveryMetaData file in ModLoadCache.SkinMetaData)
            if (new LiveryKey(file, workshop).Equals(key)) return (file.DisplayName, SideOf(file.DisplayName, file.Faction));
        return (key.ToString(), null);
    }
}
