using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace BlackWidow;

/// <summary>
/// What the YF-23 carries: a gun, and everything else inside. The two halves of the weapon bay take the F-22E's internal racks,
/// and each bay door carries one short range missile. There are no pylons, which is what it pays for being harder to see.
/// </summary>
internal static class Stores
{
    private const string Pair = "AAM1_double_internal", Short = "CFA44_POD_AAM1_single_internal", Cannon = "gun_20mm_internal_500";
    private const string Scythe = "Aryx_KingRaptor_AAM2_x3_Internal_Compact", Scimitar = "Aryx_KingRaptor_AAM4_x3_Internal_Compact";
    private const string SmallGlide = "Aryx_KingRaptor_Bomb80Glide_8x_Internal";

    /// <summary>For each half of the bay. The game's and the F-22E's; other weapon packs add their own beside these.</summary>
    private static readonly string[] Bay =
    {
        Scythe, Scimitar, "Aryx_KingRaptor_AAM3_x4_Internal", Pair, SmallGlide, "bomb_250_glide_internalx2", "aryx_glidebomb400_double_internal",
        "bomb_350_glide_internalx2", "CFA44_POD_bomb_500_glide_internalx1", "bomb_250_internalx3", "bomb_500_internalx2", "ARM2_single_internal",
        "baanish_karambit_6_internal", "JP_AAM98i_mount_Aryx_KingRaptor_AAM4_x3_Internal_Compact", "aim_9z_double_internal"
    };

    private static readonly string[] Door = { Short, "Aryx_SRIRM1_Single_Internal", "aim_9z_single_internal" };


    internal static void Apply(Aircraft aircraft, Airframe airframe, AircraftParameters parameters)
    {
        // Without the packs that bring the best racks, the game's own fill the bays.
        string scythe = First(Scythe, Pair), scimitar = First(Scimitar, Scythe, Pair), glide = First(SmallGlide, "bomb_250_glide_internalx2");
        string[] missing = new[] { Short, Scythe, Scimitar, SmallGlide }.Where(key => Mount(key) == null).ToArray();
        if (missing.Length > 0) Plugin.Log.LogWarning($"Weapon racks that aren't installed: {string.Join(", ", missing)}.");
        WeaponManager weapons = aircraft.GetComponentInChildren<WeaponManager>(true);
        Transform root = aircraft.transform;
        AeroPart body = airframe.Part("fuselage_F");
        BayDoor[] doors = new[] { "L", "R" }.Select(side => Airframe.Find(body.transform, $"weaponDoor_F{side}_hinge2").GetComponent<BayDoor>()).ToArray();

        HardpointSet gun = weapons.hardpointSets.Single(set => set.name == "Internal Cannon");
        gun.weaponOptions = Options(new[] { Cannon });
        // The gun fires out of the port on the right shoulder.
        gun.hardpoints.Single().transform.position = root.TransformPoint(1.55f, 0.36f, 1f);

        weapons.hardpointSets = new[]
        {
            gun,
            Station("Bay Doors", Door, Rail(0), Rail(1)),
            Station("Left Bay", Bay, Rack(-1)),
            Station("Right Bay", Bay, Rack(1))
        };
        for (int i = 0; i < weapons.hardpointSets.Length; i++)
            foreach (Hardpoint hardpoint in weapons.hardpointSets[i].hardpoints) hardpoint.HardpointIndex = i;

        StandardLoadout[] loadouts =
        {
            Loadout("Stealth", scythe, scythe), Loadout("Strike", glide, glide), Loadout("Multirole", scythe, glide),
            Loadout("Long range", scimitar, scimitar)
        };
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();

        Hardpoint Rack(int side) => Point(side < 0 ? "bay_L" : "bay_R", body.transform, new Vector3(0.41f * side, 0.28f, 2.9f), 0f, doors);

        // The missile lies on the inside of the closed door, and points inwards once that is open.
        Hardpoint Rail(int side)
        {
            float sign = side == 0 ? -1f : 1f;
            return Point(side == 0 ? "door_L" : "door_R", doors[side].transform, new Vector3(0.42f * sign, -0.44f, 2.9f), 180f, doors[side]);
        }

        Hardpoint Point(string name, Transform holder, Vector3 place, float roll, params BayDoor[] opens)
        {
            var point = new GameObject("YF23_" + name) { layer = body.gameObject.layer };
            point.transform.SetParent(holder, false);
            point.transform.SetPositionAndRotation(root.TransformPoint(place), root.rotation * Quaternion.Euler(0f, 0f, roll));
            var hardpoint = new Hardpoint
            {
                transform = point.transform, part = body, bayDoors = opens, doorOpenDuration = 0.7f,
                BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>()
            };
            var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
            pylons.SetValue(hardpoint, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return hardpoint;
        }
    }

    private static HardpointSet Station(string name, string[] keys, params Hardpoint[] hardpoints) => new HardpointSet
    {
        name = name, hardpoints = hardpoints.ToList(), weaponOptions = Options(keys), precludingHardpointSets = new List<byte>()
    };

    /// <summary>The first choice is always to leave the station empty. Weapons of packs that aren't installed are left out.</summary>
    private static List<WeaponMount> Options(IEnumerable<string> keys) => keys.Select(Mount).Where(mount => mount != null).Prepend(null).ToList();

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) ? mount : null;

    /// <summary>The first of these racks that is installed.</summary>
    private static string First(params string[] keys) => keys.FirstOrDefault(key => Mount(key) != null) ?? keys.Last();

    private static StandardLoadout Loadout(string name, string left, string right) => new StandardLoadout
    {
        Name = name, disabled = false, FuelRatio = 1f,
        loadout = new Loadout(new[] { Cannon, Short, left, right }.Select(Mount).Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
    };
}
