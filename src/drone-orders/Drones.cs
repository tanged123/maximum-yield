using System;
using System.Linq;
using HarmonyLib;

namespace DroneOrders;

/// <summary>
/// The drones that the C-75 Mothership mod doesn't know: what they are called in the list, and what they cost. The mod keeps
/// a table of its own classes and looks everything up there, so each lookup is answered here when the mod has no answer.
/// </summary>
internal static class Drones
{
    internal const string Hammerhead = "UCAV1", Hydra = "P_MiniDrone1", Kestrel = "kestrel", Vortex = "JP_FQ20_A";

    /// <summary>In messages between players a drone's kind is a number up to 255. The mod counts its own from 1.</summary>
    internal const int FirstIndex = 64;

    /// <summary>
    /// The key of a weapon option or, for a drone that took off by itself, of the aircraft; and the name in the list.
    /// Players of one game must have the same order.
    /// </summary>
    internal static readonly (string Key, string Name)[] Others =
    {
        ("Aryx_UCAV1_internal_Fighter", "FIGHTER"), ("Aryx_UCAV1_internal_Strike", "STRIKE"), ("Aryx_UCAV1_internal_EWAR", "EWAR"),
        ("baanish_ucav1_karambit6", "SUPPRESSION"), ("P_MiniDrone1_single_A2A", "HYDRA A2A"), ("P_MiniDrone1_single_A2G", "HYDRA A2G"),
        (Hammerhead, "Q-4D"), (Hydra, "HYDRA"), (Kestrel, "KESTREL"), (Vortex, "FQ-20A"), (Raven.Drone, "LASER")
    };

    /// <summary>Whether this type of aircraft has nobody aboard and is meant to come back.</summary>
    internal static bool Is(UnitDefinition definition) =>
        definition != null && (definition.jsonKey == Hammerhead || definition.jsonKey == Hydra || definition.jsonKey == Kestrel || definition.jsonKey == Vortex);

    internal static void Install(Harmony harmony)
    {
        After(harmony, "KeyOf", nameof(AfterKeyOf));
        After(harmony, "IndexOf", nameof(AfterIndexOf));
        After(harmony, "KeyAt", nameof(AfterKeyAt));
        After(harmony, "Price", nameof(AfterPrice));
        After(harmony, "ShortName", nameof(AfterShortName));
    }

    private static void After(Harmony harmony, string method, string ours) =>
        harmony.Patch(Mothership.Method("Hammerheads", method), postfix: new HarmonyMethod(typeof(Drones), ours));

    private static void AfterKeyOf(WeaponInfo info, ref string __result)
    {
        if (__result != "" || info == null) return;
        __result = Others.FirstOrDefault(other => Encyclopedia.WeaponLookup.TryGetValue(other.Key, out WeaponMount mount) && mount != null && mount.info == info).Key ?? "";
    }

    private static void AfterIndexOf(string key, ref int __result)
    {
        if (__result > 0) return;
        int other = Array.FindIndex(Others, kind => kind.Key == key);
        if (other >= 0) __result = FirstIndex + other;
    }

    private static void AfterKeyAt(int index, ref string __result)
    {
        if (index >= FirstIndex && index < FirstIndex + Others.Length) __result = Others[index - FirstIndex].Key;
    }

    private static void AfterPrice(string key, ref float __result)
    {
        if (__result > 0f || !Others.Any(kind => kind.Key == key)) return;
        if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) && mount != null && mount.info != null) __result = mount.info.costPerRound;
        else if (Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition aircraft) && aircraft != null) __result = aircraft.value;
    }

    private static void AfterShortName(string key, ref string __result)
    {
        string name = Others.FirstOrDefault(kind => kind.Key == key).Name;
        if (name != null) __result = name;
    }
}
