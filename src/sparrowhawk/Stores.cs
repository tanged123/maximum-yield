using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>
/// What the Sparrowhawk carries: a gun under the nose, a bay on each side with the weapons on its door, a bay in the belly, and one pylon
/// under each stub wing. All weapons and racks are the game's own, and hang the way the game's helicopters carry them.
/// </summary>
internal static class Stores
{
    private const string Cannon = "turret_20mm_rotary";
    private const string Light = "AGM1_quad_internal", Guided = "AGM2_internalx4", Heat = "IRMS1_internalx2", Heavy = "AGM_heavy_internal", Bombs = "bomb_125_internalx2";

    private static readonly string[] Side = { Light, Guided, Heat };
    private static readonly string[] Belly = { Light, Guided, Heat, Heavy, Bombs, "bomb_250_internal", "bomb_250_glide_internal" };
    private static readonly string[] Pylon = { "RocketPod1_triple", "AGM1_quad", "AGM_heavyx2", "IRMS1_triple", "AGM2_6Pod", "Rocket2_4Podx3" };

    private const float OpenFor = 1f, OpenSpeed = 3f, CloseSpeed = 1f;

    private static readonly AccessTools.FieldRef<BayDoor, float> HingeAngle = AccessTools.FieldRefAccess<BayDoor, float>("hingeAngle"),
        Opening = AccessTools.FieldRefAccess<BayDoor, float>("openSpeed"), Closing = AccessTools.FieldRefAccess<BayDoor, float>("closeSpeed");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, Airframe airframe)
    {
        int number = 0;
        HardpointSet[] stations =
        {
            Station("Chin Turret", new[] { Cannon }, Point(airframe.GunStation, "nose")),
            Station("Side Weapon Bays", Side, airframe.SidePoints.Select((point, i) => Point(point, "$", airframe.SideDoors[i])).ToArray()),
            Station("Belly Weapon Bay", Belly, Point(airframe.BellyPoint, "$", airframe.BellyDoors)),
            Station("Stub Pylons", Pylon, Point(airframe.StubPoints[0], "intake_L"), Point(airframe.StubPoints[1], "intake_R"))
        };
        aircraft.GetComponentInChildren<WeaponManager>(true).hardpointSets = stations;
        StandardLoadout[] loadouts =
        {
            Loadout("Tank hunter", Guided, Heavy, "AGM_heavyx2"), Loadout("Close support", Light, Bombs, "RocketPod1_triple"),
            Loadout("Quiet raid", Guided, "bomb_250_glide_internal", "IRMS1_triple"), Loadout("Helicopter hunter", Heat, Guided, "IRMS1_triple")
        };
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();

        Hardpoint Point(Transform at, string part, params BayDoor[] doors)
        {
            var point = new Hardpoint
            {
                transform = at, part = airframe.Part(part), bayDoors = doors, doorOpenDuration = doors.Length > 0 ? OpenFor : 0f,
                BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>(), HardpointIndex = number++
            };
            // The game goes through this list of its own pylons without asking whether there is one.
            var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions") ?? throw new MissingFieldException("Hardpoint", "pylonOptions");
            pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return point;
        }
    }

    /// <summary>Makes a door of the model one that the game opens for a shot.</summary>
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

    private static StandardLoadout Loadout(string name, string side, string belly, string pylon) => new StandardLoadout
    {
        Name = name, disabled = false, FuelRatio = 1f,
        loadout = new Loadout(new[] { Cannon, side, belly, pylon }.Select(Mount).Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
    };

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)
        ? mount : throw new InvalidOperationException($"the game has no weapon named {key} any more");
}
