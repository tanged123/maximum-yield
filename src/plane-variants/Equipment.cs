using System;
using System.Collections.Generic;
using System.Linq;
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
}
