using System;
using System.Collections;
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
    private static MethodInfo make, launched, launchedAboard, adopt, grab, act, find;
    private static FieldInfo ships, craft, mother;
    private static PropertyInfo host;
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
        host = Mothership.Property("Deck", "Server");
        foreach (Order name in Enum.GetValues(typeof(Order))) Enum.Parse(order, name.ToString());
    }

    /// <summary>Whether this machine decides what the drones do.</summary>
    internal static bool Host => (bool)host.GetValue(null);

    internal static Component Deck(Component aircraft) => aircraft != null ? aircraft.GetComponent(deck) : null;
    internal static Component Flight(Component aircraft) => aircraft != null ? aircraft.GetComponent(flight) : null;
    internal static Component Make(Aircraft carrier) => (Component)make.Invoke(null, new object[] { carrier });
    internal static Aircraft Mother(Component flight) => (Aircraft)mother.GetValue(flight);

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
        if (drone.definition.jsonKey == Drones.Hammerhead)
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

    private static object Default(ParameterInfo parameter)
    {
        object value = parameter.HasDefaultValue ? parameter.DefaultValue : null;
        return value ?? (parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null);
    }

    /// <summary>On the host: this drone's next order, as if its pilot had given it.</summary>
    internal static void Give(Component flight, object drone, Order what, System.Collections.Generic.List<Unit> targets, GlobalPosition at, bool there = false) =>
        act.Invoke(flight, new[] { drone, Enum.Parse(order, what.ToString()), targets ?? new System.Collections.Generic.List<Unit>(), at, "", false, there });
}
