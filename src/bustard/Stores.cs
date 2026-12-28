using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Bustard;

/// <summary>
/// What the Bustard carries: one hold with a ramp, a gun at each side door and four light pylons under the wings. All cargo, weapons and
/// racks are the game's own, and the game loads, drops and unloads them as it does for its Ibis.
/// </summary>
internal static class Stores
{
    private const string Cargo = "UnitCargo", DoorGun = "Turret_12.7mm_door", Grenades = "Turret_40mm_grenade";
    private static readonly string[] Inner = { "Gunpod12.7mm", "gunpod_20mm", "RocketPod1_single", "AGM1_single", "AAM3_single", "ECMPod1" };
    private static readonly string[] Outer = { "AAM3_single", "ECMPod1", "RocketPod1_single" };
    /// <summary>What fits between the walls and behind the cockpit (m), and what the floor carries (kg).</summary>
    private static readonly Vector3 HoldSize = new Vector3(1.8f, 1.7f, 5.3f);
    private const float HoldLimit = 6500f;
    /// <summary>The ramp stays open for this long after a load has left (s), and opens and shuts by this much of its way a second.</summary>
    private const float OpenFor = 5f, OpenSpeed = .5f, CloseSpeed = .35f;

    private static readonly AccessTools.FieldRef<BayDoor, float> HingeAngle = AccessTools.FieldRefAccess<BayDoor, float>("hingeAngle"),
        Opening = AccessTools.FieldRefAccess<BayDoor, float>("openSpeed"), Closing = AccessTools.FieldRefAccess<BayDoor, float>("closeSpeed");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, Airframe airframe)
    {
        int number = 0;
        HardpointSet hold = Station("Cargo Bay", new[] { Cargo }, Point(airframe.Hold, "$", airframe.HoldDoors));
        hold.dimensions = HoldSize;
        hold.massLimit = HoldLimit;
        aircraft.GetComponentInChildren<WeaponManager>(true).hardpointSets = new[]
        {
            hold,
            Station("Door guns", new[] { DoorGun, Grenades }, Point(airframe.DoorGuns[0], "pylon_L"), Point(airframe.DoorGuns[1], "pylon_R")),
            Station("Inner Wing Pylons", Inner, Point(airframe.InnerPoints[0], "wing2_L"), Point(airframe.InnerPoints[1], "wing2_R")),
            Station("Outer Wing Pylons", Outer, Point(airframe.OuterPoints[0], "wing3_L"), Point(airframe.OuterPoints[1], "wing3_R"))
        };
        parameters.StandardLoadouts = new[]
        {
            Ready("Vehicle Rearming", "MunitionsPallet1"), Ready("Naval Rearming", "NavalPallet1"), Ready("Engineers", "UGVDozer1"), Ready("UGVs", "UGV1_SAM", "UGV1_grenade")
        };
        parameters.DefaultPlayerLoadout = parameters.StandardLoadouts[0].loadout.Clone();

        Hardpoint Point(Transform at, string part, params BayDoor[] doors)
        {
            var point = new Hardpoint
            {
                transform = at, part = airframe.Part(part), bayDoors = doors, doorOpenDuration = doors.Length > 0 ? OpenFor : 0f,
                BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>(), HardpointIndex = number++
            };
            // The game goes through this list of its own pylons without asking whether there is one.
            var pylons = Handling.Field(typeof(Hardpoint), "pylonOptions");
            pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return point;
        }
    }

    /// <summary>Makes a door of the model one that the game opens for a load.</summary>
    internal static BayDoor Door(Transform hinge, float angle)
    {
        BayDoor door = hinge.gameObject.AddComponent<BayDoor>();
        HingeAngle(door) = angle;
        Opening(door) = OpenSpeed;
        Closing(door) = CloseSpeed;
        return door;
    }

    /// <summary>The first choice is always to leave the station empty.</summary>
    private static HardpointSet Station(string name, IEnumerable<string> choices, params Hardpoint[] points) => new HardpointSet
    {
        name = name, hardpoints = points.ToList(), weaponOptions = choices.Select(Mount).Prepend(null).ToList(), precludingHardpointSets = new List<byte>()
    };

    /// <summary>A load in the hold, guns at the doors, and jammers and short range missiles against whoever finds it.</summary>
    private static StandardLoadout Ready(string name, params string[] units)
    {
        foreach (string unit in units)
            if (!Encyclopedia.Lookup.ContainsKey(unit)) throw new InvalidOperationException($"the game has no cargo named {unit} any more");
        var mounts = new List<Loadout.Mount>
        {
            new Loadout.Mount(Mount(Cargo), new CargoLoad(units.ToList())), Loadout.Mount.FromWeaponMountSafe(Mount(DoorGun)), Loadout.Mount.FromWeaponMountSafe(Mount("ECMPod1")),
            Loadout.Mount.FromWeaponMountSafe(Mount("AAM3_single"))
        };
        return new StandardLoadout { Name = name, disabled = false, FuelRatio = .6f, loadout = new Loadout(mounts) };
    }

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)
        ? mount : throw new InvalidOperationException($"the game has no weapon named {key} any more");
}
