using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The laser drones of the ADF-11F Raven. Its mod flies them for less than four minutes and can't take them back or land
/// them. They get the same orders and the same list as all others, and "come home" brings them back beside the Raven.
/// </summary>
internal static class Raven
{
    internal const string Drone = "ADF11F_WeaponUAV";
    private const string Space = "ADF11FRaven.";

    /// <summary>A pilot's order may send one further than the 15 km around the Raven in which it looks for targets itself.</summary>
    private const float OrderedRange = 40000f;

    private static MethodInfo addGone;
    private static object expired;
    private static FieldInfo targets;

    internal static bool Installed => AccessTools.TypeByName(Space + "RavenUavBrain") != null;

    internal static bool Is(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Drone;
    internal static bool Is(object drone) => Is(Fleet.Craft(drone));

    internal static void Install(Harmony harmony)
    {
        Type brain = AccessTools.TypeByName(Space + "RavenUavBrain");
        MethodInfo Of(string name) => AccessTools.DeclaredMethod(brain, name) ?? throw new MissingMethodException("RavenUavBrain", name);
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Raven), name);
        expired = Mothership.Field("Deck", "Gone").GetValue(null);
        addGone = expired.GetType().GetMethod("Add");
        targets = Mothership.Field("Drone", "Targets");
        harmony.Patch(Of("Attach"), postfix: Ours(nameof(AfterAttach)));
        harmony.Patch(Of("Expire"), prefix: Ours(nameof(BeforeExpire)));
        harmony.Patch(Of("ResolvePreferredTarget"), prefix: Ours(nameof(BeforePreferred)));
        harmony.Patch(Of("IsValidHostileTarget"), prefix: Ours(nameof(BeforeValid)));
        harmony.Patch(Mothership.Method("Flight", "GoesHome"), postfix: Ours(nameof(AfterGoesHome)));
        harmony.Patch(Mothership.Method("Flight", "Do"), prefix: Ours(nameof(BeforeDo)));
    }

    private static void AfterAttach(Aircraft uav, Aircraft parentAircraft, Unit initialTarget)
    {
        if (uav == null || parentAircraft == null || !Fleet.Host || Fleet.DroneOf(uav, out _) != null) return;
        try
        {
            Fleet.Launched(uav, parentAircraft, null);
            object drone = Fleet.DroneOf(uav, out Component flight);
            if (drone == null) return;
            Fleet.Name(flight, drone, Drone);
            Fleet.Give(flight, drone, Fleet.Order.Escort, null, parentAircraft.GlobalPosition());
            if (initialTarget != null) Fleet.Give(flight, drone, Fleet.Order.Attack, new System.Collections.Generic.List<Unit> { initialTarget }, initialTarget.GlobalPosition());
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"A drone of the Raven flies without orders: {e}");
        }
    }

    /// <summary>Its time is up. That is no loss, so nobody reports one.</summary>
    private static void BeforeExpire(Aircraft ___uav, bool ___expiring)
    {
        if (!___expiring && ___uav != null) addGone.Invoke(expired, new object[] { ___uav });
    }

    /// <summary>With an order, only what it was told to attack. Otherwise it would take whatever the Raven's pilot selects.</summary>
    private static bool BeforePreferred(Aircraft aircraft, ref Unit __result)
    {
        object drone = Fleet.DroneOf(aircraft, out _);
        if (drone == null) return true;
        __result = null;
        foreach (Unit target in (IEnumerable)targets.GetValue(drone))
            if (target != null && !target.disabled) { __result = target; break; }
        return false;
    }

    private static void BeforeValid(Aircraft uav, Unit candidate, ref float maxRange)
    {
        if (candidate != null && Fleet.DroneOf(uav, out _) is object drone && ((IList)targets.GetValue(drone)).Contains(candidate)) maxRange = OrderedRange;
    }

    private static void AfterGoesHome(object d, ref bool __result)
    {
        if (__result && Is(d)) __result = false;
    }

    private static void BeforeDo(object d, ref object order)
    {
        if (Is(d) && order.ToString() == nameof(Fleet.Order.Home)) order = Enum.Parse(order.GetType(), nameof(Fleet.Order.Escort));
    }
}
