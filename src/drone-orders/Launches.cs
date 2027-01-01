using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Puts the drones of every aircraft under its pilot's orders, as the mod does for the C-75. The mod only looks for a C-75
/// near a new Hammerhead. Here the rack that lets a drone go says whose it is.
/// </summary>
internal static class Launches
{
    /// <summary>A drone this near to the middle of its carrier goes to the outside of a turn, as in the mod.</summary>
    private const float Middle = 6f;

    private static MountedUnit leaving;
    private static int leavingFrame;
    private static Type way;
    private static IDictionary ways;

    /// <summary>The rack that lets a drone go at this moment, or null.</summary>
    internal static MountedUnit Leaving => leaving != null && leavingFrame == Time.frameCount && leaving.GetType() == typeof(MountedUnit) ? leaving : null;

    internal static void Install(Harmony harmony)
    {
        way = AccessTools.Inner(Mothership.Type("Departure"), "Way") ?? throw new MissingMemberException("Departure", "Way");
        ways = (IDictionary)Mothership.Field("Departure", "Out").GetValue(null);
        foreach (string name in new[] { "Mother", "Side", "Since", "Middle" })
            if (AccessTools.DeclaredField(way, name) == null) throw new MissingFieldException("Way", name);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedUnit), "RemoveFromHardpoint"), prefix: new HarmonyMethod(typeof(Launches), nameof(BeforeLeaving)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)),
            postfix: new HarmonyMethod(typeof(Launches), nameof(AfterSpawn)) { priority = Priority.Low });
    }

    /// <summary>The game takes a drone off its rack and makes the real one in the same step.</summary>
    private static void BeforeLeaving(MountedUnit __instance)
    {
        leaving = __instance;
        leavingFrame = Time.frameCount;
    }

    private static void AfterSpawn(Aircraft __result, Hangar spawningHangar)
    {
        MountedUnit from = leaving;
        leaving = null;
        // A rack of another type has its own pilot for its drones.
        if (__result == null || spawningHangar != null || from == null || leavingFrame != Time.frameCount || from.GetType() != typeof(MountedUnit)) return;
        if (from.definition != __result.definition || !Drones.Is(__result.definition) || !(from.attachedUnit is Aircraft carrier) || carrier == null) return;
        if (Fleet.DroneOf(__result, out _) != null) return;
        try
        {
            Component deck = Fleet.Deck(carrier);
            if (deck != null && (__result.definition.jsonKey == Drones.Hammerhead || Hydras.IsAboard(deck, from))) Fleet.LaunchedFromDeck(__result, carrier);
            else Fleet.Launched(__result, carrier, from);
            KeepClear(__result, carrier);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"{__result.definition.unitName} of {carrier.definition.unitName} flies without orders: {e}");
        }
    }

    /// <summary>The mod's own steering first takes a drone down and out from under its carrier.</summary>
    private static void KeepClear(Aircraft drone, Aircraft carrier)
    {
        float side = carrier.transform.InverseTransformPoint(drone.transform.position).x;
        object entry = Activator.CreateInstance(way, true);
        void Set(string field, object value) => AccessTools.DeclaredField(way, field).SetValue(entry, value);
        Set("Mother", carrier);
        Set("Side", side < 0f ? -1f : 1f);
        Set("Middle", Mathf.Abs(side) < Middle);
        Set("Since", Time.timeSinceLevelLoad);
        ways[drone] = entry;
    }
}
