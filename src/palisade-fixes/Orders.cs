using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// The Q-4D of a player's AC-91 follow the same orders as the drones of the other carriers, on the same wheel. The mod launches them and
/// takes them back; in between Drone Orders flies them. Those of a computer-flown AC-91, and the aircraft with pilots, keep the mod's escort.
/// </summary>
internal static class Orders
{
    /// <summary>A drone falls out of the hangar below the carrier. Seconds and metres until it is clear of it.</summary>
    private const float ClearAfter = 12f, ClearAt = 300f;

    /// <summary>Seconds between two looks, and after which a drone that isn't being taken aboard any more gets its orders again.</summary>
    private const float Every = 1f, Settled = 3f;

    private sealed class Flight
    {
        internal Aircraft Drone;
        internal object Bay;
        internal float Since;
    }

    private static Func<Aircraft, Func<Aircraft, bool>, Func<string>, Func<int>, bool> add;
    private static Func<Aircraft, Aircraft, string, int> join;
    private static Action<Aircraft> leave, leaveOut;
    private static Func<AircraftDefinition, Aircraft, LiveryKey> livery;
    private static IList fleet;
    private static Type escort;
    private static FieldInfo escortHome;

    /// <summary>Carriers that were offered the orders, those that have them, drones on their way out, and drones on their way in.</summary>
    private static readonly HashSet<Aircraft> offered = new HashSet<Aircraft>(), carriers = new HashSet<Aircraft>();
    private static readonly List<Flight> leaving = new List<Flight>(), returning = new List<Flight>();
    private static object launching;
    private static float next;
    private static bool on;

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay), typeof(Hangars));
        Type hosts = AccessTools.TypeByName("DroneOrders.Hosts") ?? throw new InvalidOperationException("Drone Orders 1.2.5 or newer isn't installed");
        add = AccessTools.MethodDelegate<Func<Aircraft, Func<Aircraft, bool>, Func<string>, Func<int>, bool>>(AccessTools.DeclaredMethod(hosts, "Add"));
        join = AccessTools.MethodDelegate<Func<Aircraft, Aircraft, string, int>>(AccessTools.DeclaredMethod(hosts, "Join"));
        leave = AccessTools.MethodDelegate<Action<Aircraft>>(AccessTools.DeclaredMethod(hosts, "Leave"));
        livery = AccessTools.MethodDelegate<Func<AircraftDefinition, Aircraft, LiveryKey>>(AccessTools.DeclaredMethod(hosts, "Livery"));
        leaveOut = AccessTools.MethodDelegate<Action<Aircraft>>(AccessTools.Method("DroneOrders.Carried:LeaveOut"));
        fleet = (IList)Mod.Field("Palisade", "Fleet").GetValue(null);
        escort = Mod.Type("Escort");
        escortHome = Mod.Field("Escort", "home");
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Orders), name);
        MethodInfo assign = Mod.Method("Escort", "Assign"), launch = Mod.Method("Bay", "Launch"), recover = Mod.Method("Bay", "Recover");
        harmony.Patch(assign, postfix: Ours(nameof(AfterAssign)));
        harmony.Patch(recover, postfix: Ours(nameof(AfterRecover)));
        harmony.Patch(launch, prefix: Ours(nameof(BeforeLaunch)), finalizer: Ours(nameof(AfterLaunch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)), prefix: Ours(nameof(BeforeSpawn)));
        on = true;
    }

    private static bool Drone(AircraftDefinition definition) => definition != null && definition.jsonKey == Hangars.Hammerhead;

    /// <summary>From the plugin's own update, on every machine.</summary>
    internal static void Tick()
    {
        if (!on || fleet.Count == 0 && offered.Count == 0) return;
        float now = Time.timeSinceLevelLoad;
        if (now < next && now > next - Every - 1f) return;
        next = now + Every;
        try
        {
            Look(now);
        }
        catch (Exception e)
        {
            on = false;
            Plugin.Log.LogError($"The AC-91's drones get no more orders and only fly escort: {e}");
        }
    }

    private static void Look(float now)
    {
        offered.RemoveWhere(carrier => carrier == null || carrier.disabled);
        carriers.IntersectWith(offered);
        foreach (object ship in fleet)
            if (ship as Component != null) Enrol(ship);
        for (int i = leaving.Count - 1; i >= 0; i--)
            if (Done(leaving[i], now) || Away(leaving[i], now)) leaving.RemoveAt(i);
        for (int i = returning.Count - 1; i >= 0; i--)
            if (Done(returning[i], now) || Refused(returning[i], now)) returning.RemoveAt(i);
    }

    /// <summary>The drone is gone or aboard, or another mission has begun.</summary>
    private static bool Done(Flight flight, float now) => flight.Drone == null || flight.Drone.disabled || now < flight.Since;

    private static void Enrol(object ship)
    {
        Aircraft carrier = Ship.Plane(ship);
        if (carrier == null || carrier.disabled || carrier.Player == null || Ship.Bays(ship).Any(bay => bay == null) || !offered.Add(carrier)) return;
        if (!add(carrier, drone => TakeBack(ship, drone), () => LaunchAll(ship), () => Ready(ship)))
        {
            Plugin.Log.LogWarning("Drone Orders gives the AC-91 no orders, so its drones only fly escort.");
            return;
        }
        carriers.Add(carrier);
        leaveOut(carrier);
        Plugin.Log.LogInfo($"{carrier.definition.unitName} has the drone orders.");
    }

    // ---------- out ----------

    private static object[] DroneBays(object ship) => Ship.Bays(ship).Where(bay => bay != null && Drone(Bay.Kind(bay)) && Bay.Stock(bay) > 0).ToArray();

    private static int Ready(object ship) => DroneBays(ship).Sum(Bay.Stock);

    /// <summary>The order "launch all". With no drones aboard it launches the other aircraft.</summary>
    private static string LaunchAll(object ship)
    {
        GameManager.GetLocalPlayer(out Player captain);
        object[] bays = DroneBays(ship);
        if (bays.Length == 0) bays = Ship.Bays(ship).Where(bay => bay != null && Bay.Stock(bay) > 0).ToArray();
        if (bays.Length == 0) return "Nothing left to launch";
        string[] answers = bays.Select(bay => Bay.LaunchAll(bay, captain)).ToArray();
        return answers.Any(answer => answer == null) ? "" : answers[0];
    }

    private static void BeforeLaunch(object __instance) => launching = __instance;
    private static void AfterLaunch() => launching = null;

    /// <summary>The mod launches everything in the first paint of its list. A drone gets the one of its carrier's side.</summary>
    private static void BeforeSpawn(Player player, GameObject prefab, ref LiveryKey livery)
    {
        if (launching == null || player != null || prefab == null || !(prefab.GetComponent<Aircraft>() is Aircraft craft) || !Drone(craft.definition)) return;
        livery = Orders.livery(craft.definition, Ship.Plane(Bay.ShipOf(launching)));
    }

    /// <summary>The mod's escort steers the drone out from under the carrier first.</summary>
    private static void AfterAssign(object home, Aircraft a)
    {
        if (a != null && Drone(a.definition) && carriers.Contains(Ship.Plane(Bay.ShipOf(home)))) leaving.Add(new Flight { Drone = a, Bay = home, Since = Time.timeSinceLevelLoad });
    }

    private static bool Away(Flight flight, float now)
    {
        Aircraft carrier = Ship.Plane(Bay.ShipOf(flight.Bay));
        if (carrier == null || carrier.disabled || carrier.Player == null) return true;
        if (now - flight.Since < ClearAfter || (flight.Drone.transform.position - carrier.transform.position).magnitude < ClearAt) return false;
        Join(flight, carrier);
        return true;
    }

    private static void Join(Flight flight, Aircraft carrier)
    {
        int number = join(flight.Drone, carrier, Hangars.RackOf(flight.Bay));
        if (number == 0)
        {
            Plugin.Log.LogWarning("A drone of the AC-91 got no orders and stays an escort.");
            return;
        }
        // Two pilots would fight over the stick.
        if (flight.Drone.GetComponent(escort) is Component old && old != null)
        {
            escortHome.SetValue(old, null);
            UnityEngine.Object.Destroy(old);
        }
        Plugin.Log.LogInfo($"Drone {number} of the AC-91 follows its orders.");
    }

    // ---------- in ----------

    private static bool TakeBack(object ship, Aircraft drone) => Ship.Bays(ship).Any(bay => bay != null && Bay.TakeBack(bay, drone) == null);

    /// <summary>Also when the pilot calls one back with the switch in the cockpit: the mod flies it in from now on.</summary>
    private static void AfterRecover(object __instance, Aircraft a, string __result)
    {
        if (__result != null || a == null || !Drone(a.definition) || !carriers.Contains(Ship.Plane(Bay.ShipOf(__instance)))) return;
        leaving.RemoveAll(flight => flight.Drone == a);
        returning.RemoveAll(flight => flight.Drone == a);
        returning.Add(new Flight { Drone = a, Bay = __instance, Since = Time.timeSinceLevelLoad });
        leave(a);
    }

    /// <summary>The mod broke off the approach, so the drone waits beside the carrier and tries again.</summary>
    private static bool Refused(Flight flight, float now)
    {
        if (now - flight.Since < Settled || ReferenceEquals(Bay.Guest(flight.Bay), flight.Drone)) return false;
        Aircraft carrier = Ship.Plane(Bay.ShipOf(flight.Bay));
        if (carrier != null && !carrier.disabled && flight.Drone.Player == null) Join(flight, carrier);
        return true;
    }
}
