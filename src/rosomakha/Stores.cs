using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Rosomakha;

/// <summary>
/// What the Rosomakha carries: a cannon in the pod under its belly, one small missile in each of the twelve cells in its back, four
/// pylons under the hull, four under the wings and a rail on each wingtip. All weapons and racks are the game's own.
/// </summary>
internal static class Stores
{
    private const string Cannon = "autocannon_27mm_internal", HeatCell = "AAM3_single_internal", GroundCell = "AGM1_single_internal";
    private static readonly string[] Cell = { HeatCell, GroundCell };
    private static readonly string[] Belly =
    {
        "ARM1_single", "AAM1_single", "AAM2_single", "AAM4_single", "AGM_heavy_single", "AShM2_single", "AShM3_single", "bomb_250_single", "bomb_500_single", "bomb_250_glide_single",
        "bomb_500_glide_single", "bomb_penetrator1_mount"
    };
    private static readonly string[] Shoulder = { "AAM1_single", "AAM2_single", "AAM4_single", "AGM_heavy_single", "bomb_250_single", "bomb_glide1_single", "bomb_250_glide_single" };
    private static readonly string[] Inner =
    {
        "AAM1_double", "AAM1_single", "AAM2_single", "AAM2_double", "AAM4_single", "AGM_heavyx2", "ARM1_single", "AShM1_single", "AShM3_single", "bomb_glide1_triple", "bomb_250_triple",
        "bomb_500_single", "bomb_penetrator1_mount", "bomb_250_glide_double", "bomb_500_glide_single", "Rocket2_4Pod"
    };
    private static readonly string[] Outer = { "AAM1_single", "AAM2_single", "AGM_heavy_single", "bomb_250_single", "bomb_glide1_single", "bomb_250_glide_single", "Rocket2_4Pod" };
    private static readonly string[] Tip = { "AAM3_single", "IRMS1_single" };

    /// <summary>The cells open in a fifth of a second, before the missile has reached their hatch.</summary>
    private const float OpenFor = .8f, OpenSpeed = 6f, CloseSpeed = 1.5f;

    private static readonly AccessTools.FieldRef<BayDoor, float> HingeAngle = AccessTools.FieldRefAccess<BayDoor, float>("hingeAngle"),
        Opening = AccessTools.FieldRefAccess<BayDoor, float>("openSpeed"), Closing = AccessTools.FieldRefAccess<BayDoor, float>("closeSpeed");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, Airframe airframe)
    {
        int number = 0;
        HardpointSet[] stations =
        {
            Station("Internal Cannon", new[] { Cannon }, Point(airframe.Gun, "$")),
            Station("Back Cells (front)", Cell, Enumerable.Range(0, 4).Select(Back).ToArray()),
            Station("Back Cells (rear)", Cell, Enumerable.Range(4, 8).Select(Back).ToArray()),
            Station("Belly Pylons", Belly, Pair(airframe.BellyPoints, "$", "$")),
            Station("Shoulder Pylons", Shoulder, Pair(airframe.ShoulderPoints, "wingRoot_L", "wingRoot_R")),
            Station("Inner Wing Pylons", Inner, Pair(airframe.InnerPoints, "wing1a_L", "wing1a_R")),
            Station("Outer Wing Pylons", Outer, Pair(airframe.OuterPoints, "wing1a_L", "wing1a_R")),
            Station("Wingtip Rails", Tip, Pair(airframe.TipPoints, "wingtip_L", "wingtip_R"))
        };
        aircraft.GetComponentInChildren<WeaponManager>(true).hardpointSets = stations;

        StandardLoadout[] loadouts =
        {
            Loadout("Multirole", HeatCell, GroundCell, "AGM_heavy_single", "AAM2_single", "AGM_heavyx2", "AAM1_single", "AAM3_single"),
            Loadout("Air to air", HeatCell, HeatCell, "AAM4_single", "AAM2_single", "AAM2_double", "AAM1_single", "AAM3_single"),
            Loadout("Strike", HeatCell, GroundCell, "bomb_500_single", "AAM1_single", "bomb_250_triple", "bomb_250_single", "AAM3_single"),
            Loadout("Anti-ship", HeatCell, HeatCell, "AShM2_single", "AAM1_single", "AShM1_single", "AAM1_single", "AAM3_single"),
            Loadout("Vertical take-off", HeatCell, GroundCell, null, "AAM2_single", null, null, "AAM3_single")
        };
        // Light enough to go straight up: SizeRules leaves little to spare with full tanks.
        loadouts[4].FuelRatio = .7f;
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();

        Hardpoint Back(int cell) => Point(airframe.CellPoints[cell], "$", airframe.CellHatches[cell]);
        Hardpoint[] Pair(Transform[] at, string left, string right) => new[] { Point(at[0], left), Point(at[1], right) };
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

    /// <summary>Makes a hatch of the model one that the game opens for a shot.</summary>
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

    private static StandardLoadout Loadout(string name, params string[] stations) => new StandardLoadout
    {
        Name = name, disabled = false, FuelRatio = 1f,
        loadout = new Loadout(stations.Prepend(Cannon).Select(key => key == null ? null : Mount(key)).Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
    };

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)
        ? mount : throw new InvalidOperationException($"the game has no weapon named {key} any more");
}
