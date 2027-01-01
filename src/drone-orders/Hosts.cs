using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// For other plugins: a carrier with bays of its own that the C-75 Mothership mod knows nothing of. Its pilot gets the same orders
/// for its drones, and its own plugin launches them and takes them back.
/// </summary>
public static class Hosts
{
    private sealed class Host
    {
        internal Func<Aircraft, bool> TakeBack;
        internal Func<string> Launch;
        internal Func<int> Ready;
    }

    private static readonly Dictionary<Aircraft, Host> hosts = new Dictionary<Aircraft, Host>();
    private const float Every = 1f;
    private static MethodInfo goesHome, forgetWay;
    private static IDictionary all;
    private static float next;
    private static bool on;

    internal static void Install(Harmony harmony)
    {
        goesHome = Mothership.Method("Flight", "GoesHome");
        forgetWay = Mothership.Method("Departure", "Forget");
        all = (IDictionary)Mothership.Field("Flight", "All").GetValue(null);
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Hosts), name);
        harmony.Patch(Mothership.Method("Wheel", "Allowed"), postfix: Ours(nameof(AfterAllowed)));
        harmony.Patch(Mothership.Method("Flight", "LaunchAll"), prefix: Ours(nameof(BeforeLaunchAll)));
        harmony.Patch(Mothership.Property("Flight", "Ready").GetGetMethod(true), postfix: Ours(nameof(AfterReady)));
        harmony.Patch(Mothership.Method("Flight", "Waits"), postfix: Ours(nameof(AfterWaits)));
        harmony.Patch(Mothership.Method("EscortPilot", "Beside"), prefix: Ours(nameof(BeforeBeside)));
        on = true;
    }

    /// <summary>
    /// Gives this carrier the orders. Call it once on every machine, when the carrier is there. False if the orders are off.
    /// </summary>
    /// <param name="takeBack">
    /// On the host, about once a second for each drone that wants to come home: ordered to, out of weapons or low on fuel. Return true
    /// once your plugin flies it from now on. Its orders end then, and nobody reports it lost. Return false while there is no room or no
    /// safe way in: it waits beside the carrier, and lands at a base once its fuel runs out.
    /// </param>
    /// <param name="launch">
    /// On the pilot's machine, for the order "launch all". Returns the short message for the pilot, which should say what happens or why
    /// nothing does.
    /// </param>
    /// <param name="ready">How many drones that order would launch.</param>
    public static bool Add(Aircraft carrier, Func<Aircraft, bool> takeBack, Func<string> launch, Func<int> ready)
    {
        if (!on || carrier == null || Fleet.Deck(carrier) != null) return false;
        foreach (Aircraft gone in hosts.Keys.Where(one => one == null || one.disabled).ToArray()) hosts.Remove(gone);
        Fleet.Make(carrier);
        hosts[carrier] = new Host { TakeBack = takeBack, Launch = launch, Ready = ready };
        return true;
    }

    /// <summary>
    /// On the host, once a drone has flown clear of the carrier, some 300 m away: it escorts it and follows its pilot's orders. Until
    /// then your plugin has to steer it out from under the carrier. Call this again after a failed recovery. Your plugin must not steer the drone until <c>takeBack</c> has returned true for it.
    /// </summary>
    /// <param name="kind">What it is armed for: the key of a drone rack, such as UCAV1_internal_A2A or UCAV1_internal_A2G.</param>
    /// <returns>Its number in the list, or 0 if it got no orders.</returns>
    public static int Join(Aircraft drone, Aircraft carrier, string kind)
    {
        if (!on || !Fleet.Host || drone == null || carrier == null || !hosts.ContainsKey(carrier) || !Drones.Is(drone.definition)) return 0;
        if (Fleet.DroneOf(drone, out _) != null) return 0;
        return Fleet.Join(drone, carrier, kind, quiet: true);
    }

    /// <summary>On the host: this drone's orders end, without a report. For one that your plugin takes back by itself.</summary>
    public static void Leave(Aircraft drone)
    {
        if (!on || !(Fleet.DroneOf(drone, out Component flight) is object its)) return;
        Fleet.Out(flight).Remove(its);
        all.Remove(drone);
        forgetWay.Invoke(null, new object[] { drone });
    }

    /// <summary>The paint of the carrier's side, BDF or PALA, to launch a drone in.</summary>
    public static LiveryKey Livery(AircraftDefinition drone, Aircraft carrier) => Paint.For(drone, carrier, carrier.NetworkHQ);

    internal static bool Is(Aircraft carrier) => carrier != null && hosts.ContainsKey(carrier);

    internal static void Tick()
    {
        if (hosts.Count == 0 || !on) return;
        float now = Time.timeSinceLevelLoad;
        if (now < next && now > next - Every - 1f) return;
        next = now + Every;
        if (!Fleet.Host) return;
        foreach (var entry in hosts.ToArray())
        {
            if (entry.Key == null || entry.Key.disabled || entry.Value.TakeBack == null || !(Fleet.Flight(entry.Key) is Component flight) || flight == null) continue;
            foreach (object drone in Fleet.Out(flight).Cast<object>().ToArray())
            {
                Aircraft craft = Fleet.Craft(drone);
                if (craft == null || craft.disabled || !(bool)goesHome.Invoke(null, new[] { drone })) continue;
                try
                {
                    if (entry.Value.TakeBack(craft)) Leave(craft);
                }
                catch (Exception e)
                {
                    entry.Value.TakeBack = null;
                    Plugin.Log.LogError($"{entry.Key.definition.unitName} can't take its drones back, so they land at a base: {e}");
                    break;
                }
            }
        }
    }

    private static Host Of(Component flight) => Fleet.Mother(flight) is Aircraft carrier && carrier != null && hosts.TryGetValue(carrier, out Host host) ? host : null;

    private static void AfterAllowed(Aircraft aircraft, ref bool __result) => __result |= Is(aircraft);

    private static bool BeforeLaunchAll(Component __instance, ref string __result)
    {
        if (!(Of(__instance) is Host host)) return true;
        try { __result = host.Launch?.Invoke() ?? ""; }
        catch (Exception e)
        {
            __result = "";
            Plugin.Log.LogError($"Another plugin's carrier can't launch its drones: {e}");
        }
        return false;
    }

    private static void AfterReady(Component __instance, ref int __result)
    {
        if (Of(__instance) is Host host && host.Ready != null) __result = host.Ready();
    }

    /// <summary>The mod sends a drone to a base if its carrier has no bays that the mod knows.</summary>
    private static void AfterWaits(Component __instance, object d, ref bool __result)
    {
        if (!__result && Of(__instance)?.TakeBack != null) __result = Fleet.Craft(d).GetFuelLevel() > LastFuel;
    }

    /// <summary>With less it can't wait any longer. The mod's own number for the C-75's drones.</summary>
    private const float LastFuel = 0.024f;

    /// <summary>The mod's places beside a carrier are measured for the C-75. Beside a wider one they move out by as much as its wing is longer.</summary>
    private static void BeforeBeside(Aircraft mother, ref Vector3 place)
    {
        if (Is(mother)) place.x += Mathf.Sign(place.x) * Further(mother.definition.width);
    }

    internal static float Further(float width) => Mathf.Max(0f, (width - MercatorWidth) / 2f);

    private const float MercatorWidth = 52f;
}
