using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The two lasers in the shoulders. They are the Huntsman's own pulse laser, which its plugin runs, twice over and each half as strong.
/// Like the Huntsman's they kill aircraft within two kilometres and fade out by eight.
/// </summary>
internal static class Lasers
{
    private const string Key = "MY_FR88_lasers", Donor = "HW_laser_hades";
    private const float MostAngle = 25f;

    /// <summary>The middle of the window on the right, a little inside it.</summary>
    private static readonly Vector3 Window = new Vector3(1.52f, .69f, 3f);

    /// <summary>
    /// One pulse of one laser. The Huntsman's plugin reads this from the names of objects on the aircraft: energy in kJ out of the
    /// capacitor, how well it goes through armour, seconds between pulses.
    /// </summary>
    private static readonly string[] Pulse =
    {
        "report=SHOULDER LASERS", "energy=50", "pierce=300", "blast=0.05", "cooldown=0.8", "recovery=1", "burn_per_s=0", "burn_s=0", "burst=0.1", "beam_scale=5"
    };

    internal static WeaponMount Mount { get; private set; }

    internal static WeaponMount Build(Transform aircraft, Transform templates)
    {
        if (!Encyclopedia.WeaponLookup.TryGetValue(Donor, out WeaponMount donor)) throw new InvalidOperationException("the Huntsman's laser isn't there");
        Transform pulse = donor.prefab.transform.Find("pulse") ?? throw new InvalidOperationException("the Huntsman's laser no longer has pulses");
        WeaponInfo info = UnityEngine.Object.Instantiate(pulse.GetComponent<Laser>().info);
        // The Huntsman's plugin finds the numbers above by this name.
        info.name = Key + "_pulse_info";
        info.weaponName = "Shoulder Lasers";
        info.shortName = "LASER";
        info.description = "Two pulse lasers behind flush windows in the shoulders. They aim by themselves within a narrow cone ahead, and share one capacitor.";
        info.targetRequirements.minAlignment = MostAngle;

        var prefab = new GameObject(Key);
        prefab.transform.SetParent(templates, false);
        foreach (float side in new[] { 1f, -1f })
        {
            GameObject one = UnityEngine.Object.Instantiate(pulse.gameObject, prefab.transform, false);
            one.name = side > 0f ? "pulse_R" : "pulse_L";
            one.transform.localPosition = Vector3.Scale(Window, new Vector3(side, 1f, 1f));
            one.transform.localRotation = Quaternion.identity;
            Laser laser = one.GetComponent<Laser>();
            laser.info = info;
            AccessTools.Field(typeof(Laser), "maxAngle").SetValue(laser, MostAngle);
        }

        Transform numbers = aircraft.Find("NXPULSE") ?? throw new InvalidOperationException("the Huntsman no longer describes its laser pulses");
        foreach (Transform old in numbers.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(old.gameObject);
        foreach (string value in Pulse) new GameObject($"{Key}.{value}").transform.SetParent(numbers, false);

        Mount = UnityEngine.Object.Instantiate(donor);
        Mount.name = Mount.jsonKey = Key;
        Mount.prefab = prefab;
        Mount.info = info;
        Mount.mountName = "Twin Shoulder Lasers";
        Mount.drag = Mount.emptyDrag = 0f;
        return Mount;
    }
}
