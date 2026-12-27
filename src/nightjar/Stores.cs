using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// What the Nightjar carries: the KR-67's gun and what fits into its bays, all inside. There are no pylons and no hook. It has few
/// weapons for its class, and none of them is nuclear: nothing could catch a bomber that fast.
/// </summary>
internal static class Stores
{
    private const string Cannon = "autocannon_27mm_internal", Heat = "AAM3_single_internal";
    private const string LongRange = "AAM4_triple_internal", MediumRange = "AAM2_triple_internal", Glide = "bomb_250_glide_internalx3", SmallGlide = "bomb_glide1_six_inernal";

    /// <summary>The KR-67's stations that stay, in its order, and where each one's weapons hang here. Left before right.</summary>
    private static readonly (string Name, Vector3[] Places)[] Kept =
    {
        ("Internal Cannon", new[] { new Vector3(.5f, -.06f, 9.3f) }),
        ("Forward Weapon Bay", new[] { new Vector3(0f, .41f, 4.03f) }),
        ("Rear Weapon Bay", new[] { new Vector3(0f, .42f, .13f) }),
        ("Side Weapon Bays", new[] { new Vector3(-.98f, .43f, 2.63f), new Vector3(.98f, .43f, 2.63f) })
    };

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        WeaponManager weapons = aircraft.GetComponentInChildren<WeaponManager>(true);
        weapons.hardpointSets = Kept.Select(kept => weapons.hardpointSets.SingleOrDefault(set => set.name == kept.Name)
            ?? throw new InvalidOperationException($"the KR-67 has no station named {kept.Name}")).ToArray();
        int point = 0;
        for (int i = 0; i < Kept.Length; i++)
        {
            HardpointSet station = weapons.hardpointSets[i];
            if (station.hardpoints.Count != Kept[i].Places.Length) throw new InvalidOperationException($"the KR-67's {station.name} has {station.hardpoints.Count} places");
            for (int side = 0; side < station.hardpoints.Count; side++)
            {
                station.hardpoints[side].transform.position = aircraft.transform.TransformPoint(Kept[i].Places[side]);
                station.hardpoints[side].HardpointIndex = point++;
            }
            // The first choice is always to leave the station empty.
            station.weaponOptions = station.weaponOptions.Where(mount => mount != null && (mount.info == null || !mount.info.nuclear)).Prepend(null).ToList();
        }

        StandardLoadout[] loadouts =
        {
            Loadout("Interceptor", LongRange, LongRange), Loadout("Air patrol", LongRange, MediumRange),
            Loadout("Fast strike", Glide, Glide), Loadout("Escort and strike", MediumRange, SmallGlide)
        };
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();
    }

    private static StandardLoadout Loadout(string name, string front, string rear) => new StandardLoadout
    {
        Name = name, disabled = false, FuelRatio = 1f,
        loadout = new Loadout(new[] { Cannon, front, rear, Heat }.Select(Mount).Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
    };

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)
        ? mount : throw new InvalidOperationException($"the game has no weapon named {key} any more");
}
