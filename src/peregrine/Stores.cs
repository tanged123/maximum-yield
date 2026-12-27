using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// What the FR-88 carries. Everything is inside: the Huntsman's bays with the game's own weapons and the Huntsman's ordinary ones, the
/// lasers and the micromissiles. The pylons, all nuclear weapons and the Huntsman's Maul-P and Helios are left out, so that it isn't the
/// best at everything.
/// </summary>
internal static class Stores
{
    private const string Heaters = "HW_archangel_x2_heater", Heater = "HW_archangel_single_internal", LongRange = "HW_stratos_single_internal", Hook = "TailHook_Multirole1";

    /// <summary>How the keys of the Huntsman's own weapons begin. Everything else in its bays is the game's.</summary>
    private const string Huntsmans = "HW_";

    /// <summary>
    /// The Huntsman's stations that stay, each with those of its own weapons that stay. Its plugin limits the weight at the back by their number, so these come first and in its order.
    /// </summary>
    private static readonly (string Name, string[] Options)[] Kept =
    {
        ("Heater Wide", new[] { Heaters, Heater }),
        ("Heater Long", new[] { Heater, LongRange }),
        ("Forward Bays", new[] { "HW_archangel_x6_bay", "HW_stratos_x4_bay", "HW_maul_x3_bay", "HW_maul_250_x6_bay", "HW_ashm_x3_bay" }),
        ("Rear Bays", new[] { "HW_archangel_x6_bay", "HW_stratos_x4_bay", "HW_maul_x3_bay", "HW_maul_250_x6_bay", "HW_ashm_x3_bay" }),
        ("Whole Bay", new[] { "HW_stratos_x8_combined", "HW_maul_x6_combined", "HW_maul_250_x12_combined", "HW_ashm_x6_combined" })
    };

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, WeaponMount lasers, WeaponMount missiles)
    {
        WeaponManager weapons = aircraft.GetComponentInChildren<WeaponManager>(true);
        HardpointSet[] before = weapons.hardpointSets;
        for (int i = 0; i < Kept.Length; i++)
        {
            if (before.Length <= i || before[i].name != Kept[i].Name) throw new InvalidOperationException($"the Huntsman's station {i} is no longer its {Kept[i].Name}");
            // The empty entry comes first, then the game's weapons as the Huntsman lists them.
            before[i].weaponOptions = before[i].weaponOptions.Where(GamesOwn).Concat(Kept[i].Options.Select(Mount)).Prepend(null).ToList();
        }
        HardpointSet hook = before.Single(set => set.name == "Tail Hook");
        UnitPart body = before[2].hardpoints[0].part;
        weapons.hardpointSets = before.Take(Kept.Length).Concat(new[]
        {
            Station("Shoulder Lasers", lasers), hook, Station("Micromissiles", missiles)
        }).ToArray();
        int point = 0;
        foreach (Hardpoint hardpoint in weapons.hardpointSets.SelectMany(set => set.hardpoints)) hardpoint.HardpointIndex = point++;

        StandardLoadout[] loadouts =
        {
            Loadout("Superiority", Heaters, LongRange, "HW_archangel_x6_bay", "HW_stratos_x4_bay", null),
            Loadout("Fast Strike", Heaters, LongRange, null, null, "HW_maul_250_x12_combined"),
            Loadout("Interceptor", Heaters, LongRange, null, null, "HW_stratos_x8_combined"),
            Loadout("Ship Strike", Heaters, LongRange, null, null, "HW_ashm_x6_combined")
        };
        parameters.StandardLoadouts = loadouts;
        parameters.DefaultPlayerLoadout = loadouts[0].loadout.Clone();

        // Both weapons have their places in the aircraft's own axes.
        HardpointSet Station(string name, WeaponMount mount)
        {
            var place = new GameObject("FR88 " + name);
            place.transform.SetParent(aircraft.transform, false);
            var hardpoint = new Hardpoint
            {
                transform = place.transform, part = body, bayDoors = Array.Empty<BayDoor>(),
                BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>()
            };
            var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
            pylons.SetValue(hardpoint, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
            return new HardpointSet
            {
                name = name, hardpoints = new List<Hardpoint> { hardpoint }, weaponOptions = new List<WeaponMount> { null, mount }, precludingHardpointSets = new List<byte>()
            };
        }

        StandardLoadout Loadout(string name, params string[] inside) => new StandardLoadout
        {
            Name = name, disabled = false, FuelRatio = 1f,
            loadout = new Loadout(inside.Select(key => key == null ? null : Mount(key)).Concat(new[] { lasers, HookOf(hook), missiles })
                .Select(NuclearOption.SavedMission.Loadout.Mount.FromWeaponMountSafe).ToList())
        };
    }

    /// <summary>Whether a rack stays that isn't the Huntsman's own: the game's weapons do, apart from the nuclear ones.</summary>
    private static bool GamesOwn(WeaponMount mount) =>
        mount != null && mount.jsonKey?.StartsWith(Huntsmans, StringComparison.Ordinal) != true && (mount.info == null || !mount.info.nuclear);

    private static WeaponMount HookOf(HardpointSet hook) => hook.weaponOptions.FirstOrDefault(mount => mount != null && mount.jsonKey == Hook);

    private static WeaponMount Mount(string key) => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount)
        ? mount : throw new InvalidOperationException($"the Huntsman's {key} isn't there");
}
