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

    /// <summary>Wheels this close to the middle of the aircraft, in metres, stand on it.</summary>
    private const float OnMiddle = 0.05f;

    /// <summary>How the encyclopedia shows every aircraft.</summary>
    private const string EmptyTanks = "empty tanks";

    private static readonly AccessTools.FieldRef<LandingGear, Transform> CastPoint = AccessTools.FieldRefAccess<LandingGear, Transform>("castPoint");
    private static readonly AccessTools.FieldRef<LandingGear, GameObject> BumpStop = AccessTools.FieldRefAccess<LandingGear, GameObject>("bumpStop");
    private static readonly AccessTools.FieldRef<LandingGear, float> Travel = AccessTools.FieldRefAccess<LandingGear, float>("suspensionTravel");
    private static readonly AccessTools.FieldRef<FuelTank, float> Capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");
    private static readonly AccessTools.FieldRef<FuelTank, UnitPart> TankPart = AccessTools.FieldRefAccess<FuelTank, UnitPart>("part");
    private static readonly AccessTools.FieldRef<LandingGear, Transform> Hinge = AccessTools.FieldRefAccess<LandingGear, Transform>("gearHinge");
    private static readonly AccessTools.FieldRef<LandingGear, Vector3> HingeDown = AccessTools.FieldRefAccess<LandingGear, Vector3>("hingeBaseAngles");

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
        AircraftDefinition[] added = book.aircraft.Where(d => d != null && d.unitPrefab != null && Checked.Add(d.jsonKey)).ToArray();
        try
        {
            PartLift.Report(added);
        }
        catch (Exception e)
        {
            Plugin.Log.LogInfo($"Lift far from the camera could not be read: {e.Message}");
        }
        foreach (AircraftDefinition definition in added)
        {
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
            Plugin.Log.LogWarning($"{name} sits on its tail far from the camera{(c.Load == EmptyTanks ? " and in the encyclopedia" : "")}: its weight is {-c.Ahead:0.00} m behind the main wheels ({c.Load}).");
    }

    private static IEnumerable<Case> Cases(AircraftDefinition definition)
    {
        var aircraft = definition.unitPrefab.GetComponent<Aircraft>();
        if (aircraft == null) yield break;
        Vector3[] wheels = aircraft.GetComponentsInChildren<LandingGear>(true).Select(gear => WheelAt(aircraft, gear)).ToArray();
        if (wheels.Length < 3) yield break;
        float main = RearEdge(wheels);

        var places = new Dictionary<UnitPart, float>();
        foreach (UnitPart part in aircraft.GetComponentsInChildren<UnitPart>(true))
            places[part] = PartWeights.FarCentre(aircraft, definition.jsonKey, part).z;
        Weight[] empty = places.Select(p => new Weight(p.Key.mass, p.Value)).ToArray();
        Weight[] fuel = aircraft.GetComponentsInChildren<FuelTank>(true)
            .Select(tank => (Mass: Capacity(tank), Part: TankPart(tank) != null ? TankPart(tank) : tank.GetComponent<UnitPart>()))
            .Where(tank => tank.Part != null && places.ContainsKey(tank.Part))
            .Select(tank => new Weight(tank.Mass, places[tank.Part])).ToArray();

        yield return new Case(EmptyTanks, Centre(empty) - main);
        yield return new Case("full tanks", Centre(empty.Concat(fuel)) - main);

        HardpointSet[] stations = aircraft.weaponManager == null ? null : aircraft.weaponManager.hardpointSets;
        StandardLoadout[] ready = definition.aircraftParameters == null ? null : definition.aircraftParameters.StandardLoadouts;
        if (stations == null || ready == null) yield break;
        foreach (StandardLoadout loadout in ready)
        {
            if (loadout == null || loadout.disabled || loadout.loadout == null) continue;
            IEnumerable<Weight> weapons = stations.Zip(loadout.loadout.mounts, (station, mount) => (station, mount))
                .Where(s => s.mount.WeaponMount != null)
                .SelectMany(s => s.station.hardpoints.Where(point => point.part != null && places.ContainsKey(point.part))
                    .Select(point => new Weight(LoadMass(s.mount), places[point.part])));
            yield return new Case($"{loadout.Name}, {loadout.FuelRatio * 100f:0}% fuel",
                Centre(empty.Concat(fuel.Select(f => new Weight(f.Mass * loadout.FuelRatio, f.At))).Concat(weapons)) - main);
        }
    }

    /// <summary>
    /// What a load weighs when it hangs on one hardpoint, added up as the game does. The mount's own mass can't be used: on cargo,
    /// troops and rocket boosters it is a placeholder of 20 t.
    /// </summary>
    private static float LoadMass(Loadout.Mount mount)
    {
        WeaponMount rack = mount.WeaponMount;
        if (mount.CargoLoad != null)
            return rack.emptyMass + mount.CargoLoad.CarriedUnits.Sum(key => Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit) ? unit.mass : 0f);
        if (rack.prefab == null) return rack.emptyMass;
        return rack.emptyMass + rack.prefab.GetComponentsInChildren<Weapon>(true).Sum(weapon => WeaponMass(weapon, rack));
    }

    private static float WeaponMass(Weapon weapon, WeaponMount rack)
    {
        if (weapon is MountedUnit drone) return drone.definition.unitPrefab.GetComponent<Unit>().GetPrefabMass();
        if (weapon.info == null) return 0f;
        if (weapon is MountedMissile || weapon is MountedJATO) return weapon.info.massPerRound;
        if (weapon is Gun gun) return gun.GetFullAmmo() * weapon.info.massPerRound;
        if (weapon is MountedTroops troops) return troops.GetAmmoTotal() * weapon.info.massPerRound + rack.emptyMass; // The game counts it twice.
        return 0f;
    }

    /// <summary>Where a wheel touches the ground, seen from the aircraft, with its leg down and fully out.</summary>
    private static Vector3 WheelAt(Aircraft aircraft, LandingGear gear)
    {
        Transform leg = CastPoint(gear) != null ? CastPoint(gear) : BumpStop(gear).transform;
        Vector3 wheel = leg.position - leg.up * Travel(gear);
        // Some aircraft, such as the Q-4D, are stored with their gear up. Then the gear holds the angle of its hinge when down.
        if (HingeDown(gear) != Vector3.zero)
        {
            Transform hinge = Hinge(gear);
            Vector3 fromHinge = Vector3.Scale(hinge.localScale, hinge.InverseTransformPoint(wheel));
            wheel = hinge.parent.TransformPoint(hinge.localPosition + Quaternion.Euler(HingeDown(gear)) * fromHinge);
        }
        return aircraft.transform.InverseTransformPoint(wheel);
    }

    /// <summary>
    /// How far forward the line is over which the aircraft would tip back: the rearmost line between a wheel on the left and one
    /// on the right, where it crosses the middle of the aircraft. Wheels in front of it, as on a gear with two rows, don't count.
    /// </summary>
    internal static float RearEdge(Vector3[] wheels)
    {
        float edge = float.PositiveInfinity;
        foreach (Vector3 left in wheels.Where(w => w.x <= OnMiddle))
            foreach (Vector3 right in wheels.Where(w => w.x >= -OnMiddle))
            {
                float width = right.x - left.x;
                float at = width <= OnMiddle ? Math.Min(left.z, right.z) : Mathf.Lerp(left.z, right.z, -left.x / width);
                edge = Math.Min(edge, at);
            }
        return edge;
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
