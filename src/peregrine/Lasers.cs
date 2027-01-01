using System;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The two lasers in the shoulders: steady beams that burn for as long as the trigger is held. They have the Huntsman's shape and
/// colour, and the damage, reach and power of the CFA-44's twin lasers. <see cref="LaserBeams"/> runs them.
/// </summary>
internal static class Lasers
{
    private const string Key = "MY_FR88_lasers", Donor = "HW_laser_hades";
    private const float MostAngle = 25f;

    /// <summary>The middle of the window on the right, a little inside it.</summary>
    private static readonly Vector3 Window = new Vector3(1.52f, .69f, 3f);

    /// <summary>What one of the two burns at full strength, in the game's fire damage, and the seconds between two burns.</summary>
    internal const float Damage = 825f, Tick = .5f;
    /// <summary>How much thicker the beam is than the Huntsman's.</summary>
    private const float Thicker = 3f;
    /// <summary>The beam starts to burn this far ahead of its window (m), clear of the nose.</summary>
    private const float Clear = 9f;
    /// <summary>The Mercator's laser, which sets the reach of every superplane's.</summary>
    private const string Reach = "laser_CargoJet1";

    internal static WeaponMount Mount { get; private set; }

    internal static WeaponMount Build(Transform templates)
    {
        if (!Encyclopedia.WeaponLookup.TryGetValue(Donor, out WeaponMount donor)) throw new InvalidOperationException("the Huntsman's laser isn't there");
        Transform pulse = donor.prefab.transform.Find("pulse") ?? throw new InvalidOperationException("the Huntsman's laser no longer has the part we use");
        WeaponInfo info = UnityEngine.Object.Instantiate(pulse.GetComponent<Laser>().info);
        // The Huntsman's plugin makes a laser pulse if its name ends in "_pulse_info".
        info.name = Key + "_info";
        info.weaponName = "Shoulder Lasers";
        info.shortName = "LASER";
        info.description = "Two lasers behind flush windows in the shoulders. They burn for as long as the trigger is held, and aim by themselves within a narrow cone ahead.";
        info.targetRequirements.minAlignment = MostAngle;

        var prefab = new GameObject(Key);
        prefab.transform.SetParent(templates, false);
        foreach (float side in new[] { 1f, -1f })
        {
            GameObject one = UnityEngine.Object.Instantiate(pulse.gameObject, prefab.transform, false);
            one.name = side > 0f ? "laser_R" : "laser_L";
            one.transform.localPosition = Vector3.Scale(Window, new Vector3(side, 1f, 1f));
            one.transform.localRotation = Quaternion.identity;
            Laser laser = one.GetComponent<Laser>();
            laser.info = info;
            void Set(string field, object value) => AccessTools.Field(typeof(Laser), field).SetValue(laser, value);
            Set("maxAngle", MostAngle);
            Set("nearClip", Clear);
            Set("blastDamage", 0f);
            Set("fireDamage", Damage);
            Set("damageTickRate", Tick);
            // LaserBeams draws the power.
            Set("vehicularPowerSupply", true);
            Transform beam = ((Renderer)AccessTools.Field(typeof(Laser), "beamRenderer").GetValue(laser)).transform;
            beam.localScale = Vector3.Scale(beam.localScale, new Vector3(Thicker, Thicker, 1f));
        }
        prefab.AddComponent<LaserBeams>();
        TakeReach(prefab.GetComponentsInChildren<Laser>(true));

        Mount = UnityEngine.Object.Instantiate(donor);
        Mount.name = Mount.jsonKey = Key;
        Mount.prefab = prefab;
        Mount.info = info;
        Mount.mountName = "Twin Shoulder Lasers";
        Mount.drag = Mount.emptyDrag = 0f;
        return Mount;
    }

    /// <summary>
    /// Gives them the reach of the Mercator's laser, as the other superplanes' have it. Its mod may load after this one, so every
    /// aircraft tries again. Without that mod they keep the Huntsman's.
    /// </summary>
    internal static void TakeReach(Laser[] lasers)
    {
        if (!Encyclopedia.WeaponLookup.TryGetValue(Reach, out WeaponMount other) || other == null || other.prefab == null || other.info == null) return;
        Laser model = other.prefab.GetComponentInChildren<Laser>(true);
        if (model == null) return;
        foreach (Laser laser in lasers)
        {
            foreach (string field in new[] { "damageAtRange", "considerAirDensity" })
                AccessTools.Field(typeof(Laser), field).SetValue(laser, AccessTools.Field(typeof(Laser), field).GetValue(model));
            laser.info.targetRequirements.minRange = other.info.targetRequirements.minRange;
            laser.info.targetRequirements.maxRange = other.info.targetRequirements.maxRange;
        }
    }
}
