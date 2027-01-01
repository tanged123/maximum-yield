using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The mod's own objects as this plugin uses them: a Flight is the drones of one aircraft and their orders, and a Deck the
/// bays that take them back. An aircraft can have a Flight without a Deck.
/// </summary>
internal static class Fleet
{
    /// <summary>By the names that the mod gives them.</summary>
    internal enum Order { Attack, Escort, Hold, Hunt, Home }

    private static Type deck, flight;
    private static MethodInfo make, launched, launchedAboard, adopt, grab, act, find, report, shortName;
    private static FieldInfo ships, craft, mother, kind, name, number, joined, allKnown, bays;
    private static PropertyInfo host, full;
    private static Type order;

    internal static void Find()
    {
        deck = Mothership.Type("Deck");
        flight = Mothership.Type("Flight");
        order = Mothership.Type("Order");
        make = Mothership.Method("Flight", "Make");
        find = Mothership.Method("Flight", "Find");
        launched = Mothership.Method("Flight", "Launched");
        launchedAboard = Mothership.Method("Deck", "Launched");
        adopt = Mothership.Method("Deck", "Adopt");
        grab = Mothership.Method("GrabPoint", "Fit");
        act = Mothership.Method("Flight", "Do");
        ships = Mothership.Field("Flight", "Out");
        mother = Mothership.Field("Flight", "Mother");
        craft = Mothership.Field("Drone", "Craft");
        bays = Mothership.Field("Deck", "Bays");
        kind = Mothership.Field("Drone", "Kind");
        name = Mothership.Field("Drone", "Name");
        number = Mothership.Field("Drone", "Number");
        joined = Mothership.Field("Drone", "Joined");
        allKnown = Mothership.Field("Flight", "Known");
        report = Mothership.Method("Flight", "Report");
        shortName = Mothership.Method("Hammerheads", "ShortName");
        host = Mothership.Property("Deck", "Server");
        foreach (Order name in Enum.GetValues(typeof(Order))) Enum.Parse(order, name.ToString());
    }

    /// <summary>Whether this machine decides what the drones do.</summary>
    internal static bool Host => (bool)host.GetValue(null);

    internal static Component Deck(Component aircraft) => aircraft != null ? aircraft.GetComponent(deck) : null;
    internal static Component Flight(Component aircraft) => aircraft != null ? aircraft.GetComponent(flight) : null;
    internal static Component Make(Aircraft carrier) => (Component)make.Invoke(null, new object[] { carrier });
    internal static Aircraft Mother(Component flight) => (Aircraft)mother.GetValue(flight);

    /// <summary>Whether it has bays with drones in them that it takes back.</summary>
    internal static bool Loaded(Component aircraft)
    {
        Component its = Deck(aircraft);
        return its != null && ((IEnumerable)bays.GetValue(its)).Cast<object>().Any(bay => (bool)(full ??= AccessTools.DeclaredProperty(bay.GetType(), "Loaded")).GetValue(bay));
    }

    /// <summary>The drones that are out, as the mod's own objects.</summary>
    internal static IList Out(Component flight) => (IList)ships.GetValue(flight);
    internal static Aircraft Craft(object drone) => (Aircraft)craft.GetValue(drone);

    /// <summary>The mod's object for a drone, and the aircraft it belongs to; null if it has none.</summary>
    internal static object DroneOf(Aircraft aircraft, out Component of)
    {
        var found = new object[] { aircraft, null, null };
        bool known = aircraft != null && (bool)find.Invoke(null, found);
        of = known ? (Component)found[1] : null;
        return known ? found[2] : null;
    }

    /// <summary>A drone has left a bay that takes it back. The mod finds the bay itself.</summary>
    internal static void LaunchedFromDeck(Aircraft drone, Aircraft carrier) => launchedAboard.Invoke(null, new object[] { drone, carrier });

    /// <summary>A drone has left an aircraft that can't take it back. A Hammerhead may still go to another carrier of its side.</summary>
    internal static void Launched(Aircraft drone, Aircraft carrier, MountedUnit from)
    {
        if (drone.definition.jsonKey == Drones.Hammerhead && !Hosts.Is(carrier))
        {
            adopt.Invoke(null, new object[] { drone, carrier });
            // Its other parameters are optional ones.
            ParameterInfo[] parameters = grab.GetParameters();
            var values = new object[parameters.Length];
            values[0] = drone.transform;
            for (int i = 1; i < values.Length; i++) values[i] = Default(parameters[i]);
            grab.Invoke(null, values);
        }
        launched.Invoke(Make(carrier), new object[] { drone, from });
    }

    /// <summary>A drone that took off by itself goes with this aircraft from now on, first as its escort. Its number, or 0.</summary>
    internal static int Join(Aircraft drone, Aircraft leader, string kind, bool arrived = true, bool quiet = false)
    {
        Launched(drone, leader, null);
        Component flight = Flight(leader);
        object its = DroneOf(drone, out _);
        if (its == null) return 0;
        Name(flight, its, kind);
        Give(flight, its, Order.Escort, null, leader.GlobalPosition());
        if (!quiet) Report(flight, $"Hammerhead {number.GetValue(its)} {(arrived ? "has joined you" : "airborne, on its way to you")}");
        return (int)number.GetValue(its);
    }

    /// <summary>Whether the mod takes a drone for being in its place: beside its aircraft, or circling over it while that is on the ground.</summary>
    internal static bool Joined(Aircraft drone) => DroneOf(drone, out _) is object its && (bool)joined.GetValue(its);

    /// <summary>What kind of drone it is. The mod knows that only from the rack that a drone came from.</summary>
    internal static void Name(Component flight, object drone, string key)
    {
        kind.SetValue(drone, key);
        name.SetValue(drone, (string)shortName.Invoke(null, new object[] { key }));
        var known = (IDictionary)allKnown.GetValue(null);
        known[Craft(drone).persistentID] = Activator.CreateInstance(allKnown.FieldType.GetGenericArguments()[1], flight, number.GetValue(drone), key);
    }

    internal static string Kind(object drone) => (string)kind.GetValue(drone);

    /// <summary>To the pilot, on whichever machine he plays.</summary>
    internal static void Report(Component flight, string text) => report.Invoke(flight, new object[] { text });

    private static object Default(ParameterInfo parameter)
    {
        object value = parameter.HasDefaultValue ? parameter.DefaultValue : null;
        return value ?? (parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null);
    }

    /// <summary>On the host: this drone's next order, as if its pilot had given it.</summary>
    internal static void Give(Component flight, object drone, Order what, System.Collections.Generic.List<Unit> targets, GlobalPosition at, bool there = false, bool again = false) =>
        act.Invoke(flight, new[] { drone, Enum.Parse(order, what.ToString()), targets ?? new System.Collections.Generic.List<Unit>(), at, "", again, there });
}
