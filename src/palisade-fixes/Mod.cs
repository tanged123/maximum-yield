using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// The parts of the AC-91's mod that this plugin uses. They are internal to it, so they are looked up by name. Each part of this plugin
/// asks for what it needs when it starts, and a missing name switches off only that part.
/// </summary>
internal static class Mod
{
    internal const string Guid = "no.airbornecarrier.palisade", Key = "AC91_Palisade";
    private const string Space = "AirborneCarrier.";

    internal static bool Installed => Chainloader.PluginInfos.ContainsKey(Guid);

    internal static Type Type(string name) => AccessTools.TypeByName(Space + name) ?? throw new MissingMemberException("AC-91", name);

    internal static MethodInfo Method(string type, string name, params Type[] parameters) =>
        (parameters.Length == 0 ? AccessTools.DeclaredMethod(Type(type), name) : AccessTools.DeclaredMethod(Type(type), name, parameters)) ?? throw new MissingMethodException(type, name);

    internal static FieldInfo Field(string type, string name) => AccessTools.DeclaredField(Type(type), name) ?? throw new MissingFieldException(type, name);

    internal static MethodInfo Getter(string type, string name) => AccessTools.DeclaredPropertyGetter(Type(type), name) ?? throw new MissingMemberException(type, name);

    /// <summary>Looks up the names that these classes use now, so that a missing one stops the part that asks and not the game later.</summary>
    internal static void Needs(params Type[] classes)
    {
        foreach (Type one in classes) RuntimeHelpers.RunClassConstructor(one.TypeHandle);
    }

    internal static bool Is(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Key;
}

/// <summary>An AC-91 in flight, as its mod sees it.</summary>
internal static class Ship
{
    private static readonly Type type = Mod.Type("Palisade");
    private static readonly FieldInfo bays = Mod.Field("Palisade", "bays"), plane = Mod.Field("Palisade", "plane");

    internal static Component Of(Aircraft aircraft) => Mod.Is(aircraft) ? aircraft.GetComponent(type) : null;
    internal static Aircraft Plane(object ship) => (Aircraft)plane.GetValue(ship);

    /// <summary>Port and starboard. Both are null until the carrier is ready.</summary>
    internal static object[] Bays(object ship) => (object[])bays.GetValue(ship);
}

/// <summary>One of its two hangars.</summary>
internal static class Bay
{
    private static readonly FieldInfo ship = Mod.Field("Bay", "ship"), wing = Mod.Field("Bay", "wing");
    private static readonly MethodInfo stock = Mod.Getter("Bay", "stock"), busy = Mod.Getter("Bay", "Busy"), next = Mod.Method("Bay", "Next"),
        loadPlan = Mod.Method("Bay", "LoadPlan"), full = Mod.Method("Berths", "Full"),
        reserve = Mod.Method("Bay", "Reserve"), recover = Mod.Method("Bay", "Recover");

    internal static object ShipOf(object bay) => ship.GetValue(bay);

    /// <summary>The aircraft that it has launched, also those with a player.</summary>
    internal static IEnumerable<Aircraft> Wing(object bay) => ((IList)wing.GetValue(bay)).Cast<Aircraft>().Where(one => one != null && !one.disabled);

    internal static int Stock(object bay) => (int)stock.Invoke(bay, null);
    internal static bool Busy(object bay) => (bool)busy.Invoke(bay, null);

    /// <summary>Fills it with one kind of aircraft, by its place in the mod's list, all with one of the mod's loadouts.</summary>
    /// <param name="other">A second kind of the same size for the last of every few places, with its usual loadout; -1 for none.</param>
    internal static void Fill(object bay, int kind, int kit, int other = -1, int every = 1)
    {
        var places = (Array)full.Invoke(null, new object[] { kind });
        FieldInfo its = Mod.Field("BerthSpec", "kit");
        FieldInfo type = Mod.Field("BerthSpec", "kind");
        for (int i = 0; i < places.Length; i++)
        {
            bool second = other >= 0 && i % every == every - 1;
            if (second) type.SetValue(places.GetValue(i), other);
            its.SetValue(places.GetValue(i), second ? 0 : kit);
        }
        loadPlan.Invoke(bay, new object[] { places });
    }

    /// <summary>Starts to launch one aircraft without a player. Null, or why it can't.</summary>
    internal static string Launch(object bay) => (string)reserve.Invoke(bay, new object[] { null, -1, null, next.Invoke(bay, new object[] { -1 }) });

    /// <summary>Starts to take an aircraft aboard for good. Null, or why it can't.</summary>
    internal static string TakeBack(object bay, Aircraft aircraft) => (string)recover.Invoke(bay, new object[] { aircraft, true, true });
}
