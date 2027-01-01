using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Chaff;

/// <summary>
/// Fits the game's own chaff dispenser to the older jets in units/aircraft.toml. The bundles, their look, sound and symbol are
/// those of the MiG-29, the only aircraft that comes with chaff. They leave where the flares do.
/// </summary>
internal static class Dispensers
{
    private const string Donor = "mig29_Fulcrum";

    private static readonly FieldInfo FlarePoints = Methods.Field(typeof(FlareEjector), "ejectionPoints");
    private static readonly FieldInfo Points = Methods.Field(typeof(ChaffEjector), "ejectionPoints");
    private static readonly FieldInfo Doors = Methods.Field(typeof(ChaffEjector), "flareDoors");
    private static readonly FieldInfo Interval = Methods.Field(typeof(ChaffEjector), "ejectionInterval");
    private static readonly FieldInfo Prefab = Methods.Field(typeof(ChaffEjector), "chaffPrefab");
    private static readonly FieldInfo[] Copied =
        new[] { "chaffPrefab", "ejectionVelocity", "ejectionVelocityVariance", "ejectionGrouping", "ejectionSound", "ejectionVolume" }
            .Select(name => Methods.Field(typeof(ChaffEjector), name)).ToArray();
    private static readonly FieldInfo Stations = Methods.Field(typeof(CountermeasureManager), "countermeasureStations");

    private static ChaffEjector model;
    private static bool looked;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(Methods.Of(typeof(Aircraft), "OnStartClient"), prefix: new HarmonyMethod(typeof(Dispensers), nameof(Fit)));
        harmony.Patch(Methods.Of(typeof(CountermeasureManager), nameof(CountermeasureManager.RegisterCountermeasure)),
            postfix: new HarmonyMethod(typeof(Dispensers), nameof(ChaffLast)));
    }

    /// <summary>Before the game sets the aircraft up, so that the cockpit and the HUD find the chaff aboard.</summary>
    private static void Fit(Aircraft __instance)
    {
        try
        {
            string key = __instance.definition == null ? null : __instance.definition.jsonKey;
            if (key == null || !UnitTables.Bundles.TryGetValue(key, out int bundles)) return;
            if (__instance.GetComponentInChildren<ChaffEjector>(true) != null) return; // its mod has given it some
            FlareEjector flares = __instance.GetComponentInChildren<FlareEjector>(true);
            ChaffEjector from = Model();
            if (flares == null || from == null) return;
            var holder = new GameObject("Chaff");
            holder.SetActive(false); // the dispenser reports to the aircraft when it wakes up, and has to be complete by then
            holder.transform.SetParent(__instance.transform, false);
            Fill(holder.AddComponent<ChaffEjector>(), from, flares, __instance, bundles);
            holder.SetActive(true);
            Plugin.Once(key, $"{__instance.definition.unitName} carries {bundles} bundles of chaff");
        }
        catch (Exception problem)
        {
            Plugin.Once("fit", $"An aircraft goes without chaff: {problem}", fault: true);
        }
    }

    internal static void Fill(ChaffEjector chaff, ChaffEjector from, FlareEjector flares, Aircraft aircraft, int bundles)
    {
        foreach (FieldInfo field in Copied) field.SetValue(chaff, field.GetValue(from));
        chaff.displayName = from.displayName;
        chaff.displayImage = from.displayImage;
        chaff.ammo = bundles;
        chaff.aircraft = aircraft;
        Interval.SetValue(chaff, Rules.Interval);
        Doors.SetValue(chaff, Array.CreateInstance(Doors.FieldType.GetElementType(), 0));
        Points.SetValue(chaff, ((FlareEjector.EjectionPoint[])FlarePoints.GetValue(flares))
            .Select(point => new ChaffEjector.EjectionPoint { part = point.part, transform = point.transform }).ToArray());
    }

    private static ChaffEjector Model()
    {
        if (looked) return model;
        looked = true;
        AircraftDefinition donor = Encyclopedia.i.aircraft.FirstOrDefault(definition => definition != null && definition.jsonKey == Donor);
        ChaffEjector found = donor == null || donor.unitPrefab == null ? null : donor.unitPrefab.GetComponentInChildren<ChaffEjector>(true);
        if (found != null && Prefab.GetValue(found) is GameObject bundle && bundle != null) model = found;
        else Plugin.Once("model", "No chaff for the older jets: the MiG-29, whose bundles they use, isn't there", fault: true);
        return model;
    }

    /// <summary>
    /// The game sorts countermeasures by name, chaff before ECM, and the computer takes the first that answers a missile. So an
    /// AI MiG-29 never used its ECM, and the F-4's back-seater would take chaff for a jammer. Chaff goes to the end.
    /// </summary>
    private static void ChaffLast(CountermeasureManager __instance) => MoveToEnd((IList)Stations.GetValue(__instance));

    internal static void MoveToEnd(IList stations)
    {
        for (int i = 0, left = stations.Count; left > 0; left--)
        {
            object station = stations[i];
            if (First(station) is not ChaffEjector) { i++; continue; }
            stations.RemoveAt(i);
            stations.Add(station);
        }
    }

    private static MethodInfo first;

    private static object First(object station) =>
        (first ??= Methods.Of(station.GetType(), "GetFirstCountermeasure")).Invoke(station, null);
}
