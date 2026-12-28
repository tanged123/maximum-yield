using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Lawin;

/// <summary>
/// What the Lawin carries: a cannon in the pack under its belly, two pylons under each wing and a rail on each wingtip. It has no radar,
/// so it gets no missile that needs one. All weapons and racks are the game's own.
/// </summary>
internal static class Stores
{
    private const string Cannon = "autocannon_27mm_internal";
    private static readonly string[] Inner =
    {
        "AGM_heavy_single", "AGM_heavyx2", "AGM1_triple", "AGM1_double", "bomb_250_single", "bomb_250_triple", "bomb_500_single", "bomb_250_glide_single", "bomb_500_glide_single", "bomb_glide1_triple",
        "Rocket2_4Pod", "RocketPod1_triple", "AShM1_single", "AAM1_single", "AAM3_double", "ECMPod1"
    };
    private static readonly string[] Outer =
    {
        "AGM_heavy_single", "AGM1_double", "AGM1_single", "bomb_250_single", "bomb_250_glide_single", "bomb_glide1_double", "bomb_glide1_single", "Rocket2_4Pod", "RocketPod1_single", "AAM1_single",
        "AAM3_double"
    };
    private static readonly string[] Tip = { "AAM3_single", "IRMS1_single" };

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, Airframe airframe)
    {
        int number = 0;
        aircraft.GetComponentInChildren<WeaponManager>(true).hardpointSets = new[]
        {
            Station("Internal Cannon", new[] { Cannon }, Point(airframe.Gun, "$")),
            Station("Inner Wing Pylons", Inner, Pair(airframe.InnerPoints, "wing1_")),
            Station("Outer Wing Pylons", Outer, Pair(airframe.OuterPoints, "wing2_")),
            Station("Wingtip Rails", Tip, Pair(airframe.TipPoints, "wingtip_"))
        };

        StandardLoadout[] loadouts =
        {
            Loadout("Strike", "bomb_250_triple", "AGM_heavy_single", "AAM3_single"),
            Loadout("Anti-armor", "AGM1_triple", "AGM1_double", "AAM3_single"),
            Loadout("Close support", "RocketPod1_triple", "Rocket2_4Pod", "AAM3_single"),
            Loadout("Precision bombing", "bomb_500_glide_single", "bomb_250_glide_single", "AAM3_single"),
            Loadout("Anti-ship", "AShM1_single", "AAM1_single", "AAM3_single"),
            Loadout("Air defense", "AAM1_single", "AAM3_double", "AAM3_single")
        };
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();

        Hardpoint[] Pair(Transform[] at, string part) => new[] { Point(at[0], part + "L"), Point(at[1], part + "R") };
        Hardpoint Point(Transform at, string part)
        {
            var point = new Hardpoint
            {
                transform = at, part = airframe.Part(part), bayDoors = Array.Empty<BayDoor>(), BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>(), HardpointIndex = number++
            };
            // The game goes through this list of its own pylons without asking whether there is one.
            var pylons = Handling.Field(typeof(Hardpoint), "pylonOptions");
            pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return point;
        }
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
