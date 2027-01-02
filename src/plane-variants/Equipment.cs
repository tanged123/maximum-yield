using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace PlaneVariants;

/// <summary>Changes that several variants need, all with the game's own equipment.</summary>
internal static class Equipment
{
    internal static AeroPart Part(Aircraft aircraft, string name) =>
        aircraft.GetComponentsInChildren<AeroPart>(true).FirstOrDefault(part => part.name == name) ?? throw new InvalidOperationException($"no part named {name}");

    internal static T Only<T>(Aircraft aircraft) where T : Component => aircraft.GetComponentsInChildren<T>(true).FirstOrDefault() ?? throw new InvalidOperationException($"no {typeof(T).Name}");

    /// <summary>A radar that looks ahead, built in.</summary>
    /// <param name="at">From the aircraft's middle.</param>
    /// <param name="cone">How far to each side it looks, in degrees.</param>
    internal static void Radar(Aircraft aircraft, AeroPart carrier, Vector3 at, RadarParams sees, float cone)
    {
        var scanner = new GameObject("Radar");
        scanner.transform.SetParent(aircraft.transform, false);
        scanner.transform.localPosition = at;
        scanner.transform.SetParent(carrier.transform, true);
        var radar = scanner.AddComponent<Radar>();
        Methods.Set(radar, "attachedUnit", aircraft);
        Methods.Set(radar, "scanner", scanner.transform);
        Methods.Set(radar, "checkInterval", 2f);
        Methods.Set(radar, "radarCone", cone);
        Methods.Set(radar, "jamTolerance", 0.5f);
        Methods.Set(radar, "powerDraw", 3f);
        radar.RadarParameters = sees;
        System.Reflection.FieldInfo rotators = Methods.Field(typeof(TargetDetector), "rotators");
        rotators.SetValue(radar, Array.CreateInstance(rotators.FieldType.GetElementType(), 0));
    }

    /// <summary>Offers weapons on a station, those that are installed and not on it yet.</summary>
    internal static void Offer(HardpointSet station, IEnumerable<WeaponMount> mounts)
    {
        foreach (WeaponMount mount in mounts)
            if (mount != null && !station.weaponOptions.Contains(mount)) station.weaponOptions.Add(mount);
    }

    internal static IEnumerable<WeaponMount> Installed(params string[] keys) =>
        keys.Select(key => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) ? mount : null).Where(mount => mount != null);

    /// <summary>
    /// Takes stations off an aircraft. Stations and loadouts know each other by their place in the list, so both follow.
    /// </summary>
    internal static void Drop(Aircraft aircraft, AircraftParameters parameters, params string[] names)
    {
        HardpointSet[] before = aircraft.weaponManager.hardpointSets;
        string missing = names.FirstOrDefault(name => !before.Any(set => set.name == name));
        if (missing != null) throw new InvalidOperationException($"no station named {missing}");
        int[] kept = Enumerable.Range(0, before.Length).Where(i => !names.Contains(before[i].name)).ToArray();
        foreach (HardpointSet set in before)
            if (set.precludingHardpointSets != null)
                set.precludingHardpointSets = set.precludingHardpointSets.Where(i => Array.IndexOf(kept, i) >= 0).Select(i => (byte)Array.IndexOf(kept, i)).ToList();
        aircraft.weaponManager.hardpointSets = Array.ConvertAll(kept, i => before[i]);

        Loadout Shorter(Loadout old) => old == null ? null : new Loadout(kept.Select(i => i < old.mounts.Count ? old.mounts[i].Clone() : Loadout.Mount.Empty).ToList());
        parameters.DefaultPlayerLoadout = Shorter(parameters.DefaultPlayerLoadout);
        parameters.StandardLoadouts = parameters.StandardLoadouts?.Select(old => new StandardLoadout { Name = old.Name, disabled = old.disabled, FuelRatio = old.FuelRatio, loadout = Shorter(old.loadout) }).ToArray();
    }

    /// <summary>One more pair of pylons, mirrored, at the end of the list.</summary>
    /// <param name="left">Where the left one is, from the aircraft's middle.</param>
    internal static HardpointSet Pylons(Aircraft aircraft, string name, Vector3 left, AeroPart leftWing, AeroPart rightWing)
    {
        var set = new HardpointSet
        {
            name = name, SymmetryName = "", precludingHardpointSets = new List<byte>(), weaponOptions = new List<WeaponMount> { null },
            hardpoints = new List<Hardpoint> { Pylon(aircraft, name + " L", left, leftWing), Pylon(aircraft, name + " R", new Vector3(-left.x, left.y, left.z), rightWing) }
        };
        aircraft.weaponManager.hardpointSets = aircraft.weaponManager.hardpointSets.Append(set).ToArray();
        return set;
    }

    /// <summary>Like the other, with several pairs side by side as one station. They come in the order in which they are given, left before right.</summary>
    internal static HardpointSet Pylons(Aircraft aircraft, string name, AeroPart carrier, params Vector3[] left)
    {
        HardpointSet set = Pylons(aircraft, name, left[0], carrier, carrier);
        for (int i = 1; i < left.Length; i++)
        {
            set.hardpoints.Add(Pylon(aircraft, $"{name} L{i + 1}", left[i], carrier));
            set.hardpoints.Add(Pylon(aircraft, $"{name} R{i + 1}", new Vector3(-left[i].x, left[i].y, left[i].z), carrier));
        }
        return set;
    }

    /// <summary>A station in one place, at the end of the list. Loadouts get an empty place for it.</summary>
    internal static HardpointSet Single(Aircraft aircraft, AircraftParameters parameters, string name, Vector3 at, AeroPart carrier)
    {
        var set = new HardpointSet
        {
            name = name, SymmetryName = "", precludingHardpointSets = new List<byte>(), weaponOptions = new List<WeaponMount> { null },
            hardpoints = new List<Hardpoint> { Pylon(aircraft, name, at, carrier) }
        };
        aircraft.weaponManager.hardpointSets = aircraft.weaponManager.hardpointSets.Append(set).ToArray();
        foreach (Loadout loadout in (parameters.StandardLoadouts ?? new StandardLoadout[0]).Select(one => one.loadout).Append(parameters.DefaultPlayerLoadout)) loadout?.mounts.Add(Loadout.Mount.Empty);
        return set;
    }

    private static Hardpoint Pylon(Aircraft aircraft, string name, Vector3 at, AeroPart wing)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(aircraft.transform, false);
        place.localPosition = at;
        place.SetParent(wing.transform, true);
        var point = new Hardpoint { transform = place, part = wing, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0] };
        System.Reflection.FieldInfo options = Methods.Field(typeof(Hardpoint), "pylonOptions");
        options.SetValue(point, Array.CreateInstance(options.FieldType.GetElementType(), 0));
        return point;
    }

    /// <summary>What the original takes by now, station by station. They are matched by name, because a variant may have others.</summary>
    internal static void Offer(Aircraft aircraft, Aircraft original)
    {
        foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
            if (original.weaponManager.hardpointSets.FirstOrDefault(theirs => theirs.name == station.name) is HardpointSet same) Offer(station, same.weaponOptions);
    }

    internal static HardpointSet Station(Aircraft aircraft, string name) =>
        aircraft.weaponManager.hardpointSets.FirstOrDefault(set => set.name == name) ?? throw new InvalidOperationException($"no station named {name}");

    /// <summary>Multiplies what the afterburners add to the engines' thrust.</summary>
    internal static void Afterburners(Aircraft aircraft, float by)
    {
        System.Reflection.FieldInfo all = Methods.Field(typeof(JetNozzle), "afterburners"), thrust = Methods.Field(all.FieldType.GetElementType(), "thrust");
        foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
            foreach (object one in (Array)all.GetValue(nozzle) ?? Array.Empty<object>()) thrust.SetValue(one, (float)thrust.GetValue(one) * by);
    }

    /// <summary>Multiplies a number of every component of one kind.</summary>
    internal static void Scale<T>(Aircraft aircraft, string field, float by) where T : Component
    {
        foreach (T one in aircraft.GetComponentsInChildren<T>(true)) Methods.Set(one, field, Methods.Get<float>(one, field) * by);
    }
}
