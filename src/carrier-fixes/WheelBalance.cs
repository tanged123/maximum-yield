using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarrierFixes;

/// <summary>
/// Checks at the menu that no aircraft's weight is behind its main wheels, which would sit it on its tail. It adds up the
/// weights the way the game does far from the camera and in the encyclopedia: empty tanks, full tanks and each ready-made
/// loadout. Only writes to the log.
/// </summary>
internal static class WheelBalance
{
    private const int Shown = 5;

    private static readonly AccessTools.FieldRef<LandingGear, Transform> CastPoint = AccessTools.FieldRefAccess<LandingGear, Transform>("castPoint");
    private static readonly AccessTools.FieldRef<LandingGear, GameObject> BumpStop = AccessTools.FieldRefAccess<LandingGear, GameObject>("bumpStop");
    private static readonly AccessTools.FieldRef<LandingGear, float> Travel = AccessTools.FieldRefAccess<LandingGear, float>("suspensionTravel");
    private static readonly AccessTools.FieldRef<FuelTank, float> Capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");

    private static readonly HashSet<string> Checked = new HashSet<string>();
    private static Encyclopedia book;

    /// <summary>One way to load an aircraft, and how far its weight is ahead of the main wheels then, in metres.</summary>
    internal readonly struct Case
    {
        internal readonly string Load;
        internal readonly float Ahead;

        internal Case(string load, float ahead)
        {
            Load = load;
            Ahead = ahead;
        }
    }

    /// <summary>Something heavy, in kg, and how far forward it is, in metres.</summary>
    internal readonly struct Weight
    {
        internal readonly float Mass;
        internal readonly float At;

        internal Weight(float mass, float at)
        {
            Mass = mass;
            At = at;
        }
    }

    internal static void AfterLoad(Encyclopedia __instance)
    {
        if (book == null) SceneManager.sceneLoaded += (_, _) => Report();
        book = __instance;
    }

    /// <summary>Mods add aircraft until the menu is there, so each scene checks the ones that are new.</summary>
    private static void Report()
    {
        var worst = new List<(string Name, Case Case)>();
        foreach (AircraftDefinition definition in book.aircraft)
        {
            if (definition == null || definition.unitPrefab == null || !Checked.Add(definition.jsonKey)) continue;
            try
            {
                Case[] cases = Cases(definition).ToArray();
                if (cases.Length > 0) worst.Add((definition.unitName, cases.OrderBy(c => c.Ahead).First()));
            }
            catch (Exception e)
            {
                Plugin.Log.LogInfo($"Balance of {definition.unitName} could not be read: {e.Message}");
            }
        }
        if (worst.Count == 0) return;
        worst.Sort((a, b) => a.Case.Ahead.CompareTo(b.Case.Ahead));
        Plugin.Log.LogInfo($"Balance over the wheels: {worst.Count} aircraft checked, least room: "
            + string.Join(", ", worst.Take(Shown).Select(w => $"{w.Name} {w.Case.Ahead:0.00} m ({w.Case.Load})")));
        foreach ((string name, Case c) in worst.Where(w => w.Case.Ahead < 0f))
            Plugin.Log.LogWarning($"{name} sits on its tail far from the camera and in the encyclopedia: its weight is {-c.Ahead:0.00} m behind the main wheels ({c.Load}).");
    }

    private static IEnumerable<Case> Cases(AircraftDefinition definition)
    {
        var aircraft = definition.unitPrefab.GetComponent<Aircraft>();
        if (aircraft == null) yield break;
        float[] wheels = aircraft.GetComponentsInChildren<LandingGear>(true).Select(gear => WheelAt(aircraft, gear)).ToArray();
        if (wheels.Length < 3) yield break;
        float main = MainWheels(wheels);

        var places = new Dictionary<UnitPart, float>();
        foreach (UnitPart part in aircraft.GetComponentsInChildren<UnitPart>(true))
            places[part] = PartWeights.FarCentre(aircraft, definition.jsonKey, part).z;
        Weight[] empty = places.Select(p => new Weight(p.Key.mass, p.Value)).ToArray();
        Weight[] fuel = aircraft.GetComponentsInChildren<FuelTank>(true)
            .Select(tank => new Weight(Capacity(tank), places.TryGetValue(tank.GetComponent<UnitPart>(), out float at) ? at : 0f)).ToArray();

        yield return new Case("empty tanks", Centre(empty) - main);
        yield return new Case("full tanks", Centre(empty.Concat(fuel)) - main);

        HardpointSet[] stations = aircraft.weaponManager == null ? null : aircraft.weaponManager.hardpointSets;
        StandardLoadout[] ready = definition.aircraftParameters == null ? null : definition.aircraftParameters.StandardLoadouts;
        if (stations == null || ready == null) yield break;
        foreach (StandardLoadout loadout in ready)
        {
            if (loadout == null || loadout.disabled || loadout.loadout == null) continue;
            IEnumerable<Weight> weapons = stations.Zip(loadout.loadout.mounts, (station, mount) => (station, mount.WeaponMount))
                .Where(s => s.WeaponMount != null)
                .SelectMany(s => s.station.hardpoints.Where(point => point.part != null && places.ContainsKey(point.part))
                    .Select(point => new Weight(s.WeaponMount.mass, places[point.part])));
            yield return new Case($"{loadout.Name}, {loadout.FuelRatio * 100f:0}% fuel",
                Centre(empty.Concat(fuel.Select(f => new Weight(f.Mass * loadout.FuelRatio, f.At))).Concat(weapons)) - main);
        }
    }

    /// <summary>How far forward a wheel touches the ground, with its leg fully out.</summary>
    private static float WheelAt(Aircraft aircraft, LandingGear gear)
    {
        Transform leg = CastPoint(gear) != null ? CastPoint(gear) : BumpStop(gear).transform;
        return aircraft.transform.InverseTransformPoint(leg.position - leg.up * Travel(gear)).z;
    }

    /// <summary>
    /// The place of the rear wheels: the mean of all in the rear half of the wheelbase. On an aircraft with a tail wheel that is
    /// the tail wheel, which its weight can't be behind.
    /// </summary>
    internal static float MainWheels(float[] wheels)
    {
        float middle = (wheels.Min() + wheels.Max()) / 2f;
        return wheels.Where(at => at <= middle).Average();
    }

    internal static float Centre(IEnumerable<Weight> weights)
    {
        float mass = 0f, sum = 0f;
        foreach (Weight weight in weights)
        {
            mass += weight.Mass;
            sum += weight.Mass * weight.At;
        }
        return sum / mass;
    }
}
