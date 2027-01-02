using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PlaneVariants.B1r;

/// <summary>The B-1R: a stealthier B-1B with fighter engines, a radar that finds aircraft, and eight long-range missiles in the two front bays.</summary>
internal sealed class Regional : Variant
{
    internal const string Mod = "local.b1b.lancer", Front = "Forward Bay Missiles", Rear = "Intermediate Bay Missiles";
    private const float Stronger = 1.35f;

    /// <summary>A fifth of the B-1B's. The Darkreach has 0.01.</summary>
    private const float Signature = 0.02f;

    /// <summary>How far a missile drops before its motor starts (m), how fast (m/s), and how long the doors get before that (s). The bays' own stores do the same.</summary>
    private const float Drop = 2.6f, DropSpeed = 5f, DoorsTake = 0.5f;

    /// <summary>From the longest reach down. The game's own are last, for a pack without the others.</summary>
    private static readonly string[] missiles = { "EWP_AIM260A", "EWP_AIM120D", "AAM4_single", "AAM2_single" };

    internal override string From => "B1B_Lancer";
    internal override string Key => "MY_B1R";
    internal override string Name => "B-1R Lancer";
    internal override int NetworkId => 1530531415;
    internal override string OwnPaint => "Dark Grey";
    internal override string Summary => "Adds the B-1R, a faster bomber with air-to-air missiles, made from the installed B-1B.";

    /// <summary>His weapon bays refuse whatever isn't theirs, so they aren't told that this is a B-1B.</summary>
    internal override void Patch(Harmony harmony)
    {
        Macmillan.Adopt(harmony, Mod, this, "B1BWeaponBays.BeforeSpawnMount", "B1BWeaponBays.AfterGetAvailableWeapons");
        harmony.Patch(Methods.Of(typeof(Hardpoint), nameof(Hardpoint.SpawnMount)), postfix: new HarmonyMethod(typeof(Regional), nameof(AfterSpawnMount)));
        var hidden = new HarmonyMethod(typeof(Regional), nameof(BeforeModify));
        harmony.Patch(Methods.Of(typeof(Hardpoint), nameof(Hardpoint.ModifyRCS)), hidden);
        harmony.Patch(Methods.Of(typeof(Hardpoint), nameof(Hardpoint.ModifyDrag)), hidden);
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        Macmillan.Enter(this);
        definition.code = "B-1R";
        definition.description = "A B-1B made for the first day of a war: a smoother body with sharp edges, canted fins and flat nozzles make it much harder to find on radar. It has a fighter's engines and a radar that "
            + "finds aircraft 120 km away. Eight long-range missiles in its two front bays let it shoot from behind its own fighters, or the bays take the B-1B's bombs and cruise missiles. It is faster than the B-1B, but it turns no better.";
        definition.value = 215f;
        definition.radarSize = Signature;
        definition.roleIdentity = new RoleIdentity { antiSurface = 1f, antiAir = 0.5f, antiRadar = 0.33f };
        definition.aircraftInfo.maxSpeed *= 1.25f;
        definition.aircraftParameters.rankRequired = 5;

        Equipment.Scale<Turbofan>(aircraft, "staticThrust", Stronger);
        Equipment.Afterburners(aircraft, Stronger);
        AeroPart nose = Equipment.Part(aircraft, "fuselage_FF"), middle = Equipment.Part(aircraft, "fuselage_F");
        Equipment.Part(aircraft, "fuselage_R").mass += 1500f;
        nose.mass += 500f;
        FillBay(aircraft, Front, "Forward Weapon Bay", nose, 7.6f);
        FillBay(aircraft, Rear, "Intermediate Weapon Bay", middle, 3f);

        Radar radar = Equipment.Only<Radar>(aircraft);
        radar.RadarParameters = new RadarParams(120000f, 4f, 0.5f, 0.15f, 0.05f);
    }

    /// <summary>Four missiles, two above two, in place of what the bay takes otherwise. They use its doors.</summary>
    /// <param name="bay">The B-1B's station there.</param>
    private static void FillBay(Aircraft aircraft, string name, string bay, AeroPart carrier, float ahead)
    {
        HardpointSet theirs = Equipment.Station(aircraft, bay), both = Equipment.Station(aircraft, "Combined Weapon Bays");
        HardpointSet ours = Equipment.Pylons(aircraft, name, carrier, new Vector3(-0.42f, 0.30f, ahead), new Vector3(-0.42f, 1.0f, ahead));
        HardpointSet[] all = aircraft.weaponManager.hardpointSets;
        foreach (HardpointSet other in new[] { theirs, both })
        {
            other.precludingHardpointSets = other.precludingHardpointSets.Append((byte)Array.IndexOf(all, ours)).ToList();
            ours.precludingHardpointSets.Add((byte)Array.IndexOf(all, other));
        }
        foreach (Hardpoint point in ours.hardpoints)
        {
            point.bayDoors = theirs.hardpoints[0].bayDoors;
            point.doorOpenDuration = theirs.hardpoints[0].doorOpenDuration;
        }
    }

    /// <summary>Only ours have such names.</summary>
    private static bool IsInBay(Hardpoint point) => point.transform != null && (point.transform.name.StartsWith(Front, StringComparison.Ordinal) || point.transform.name.StartsWith(Rear, StringComparison.Ordinal));

    /// <summary>These missiles are made for rails under a wing, which they leave ahead. Here they drop out of the doors first, the lower ones before the upper ones.</summary>
    private static void AfterSpawnMount(Hardpoint __instance, GameObject __result)
    {
        if (__result == null || !IsInBay(__instance)) return;
        foreach (MountedMissile missile in __result.GetComponentsInChildren<MountedMissile>(true))
        {
            System.Reflection.FieldInfo direction = Methods.Field(typeof(MountedMissile), "railDirection");
            direction.SetValue(missile, Enum.Parse(direction.FieldType, "Down"));
            Methods.Set(missile, "railDelay", DoorsTake);
            Methods.Set(missile, "railLength", Drop);
            Methods.Set(missile, "railSpeed", DropSpeed);
            missile.priority = __instance.transform.name.EndsWith("2", StringComparison.Ordinal) ? 1 : 0;
        }
    }

    /// <summary>What is inside neither shows on radar nor slows it down.</summary>
    private static bool BeforeModify(Hardpoint __instance) => !IsInBay(__instance);

    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        Equipment.Offer(aircraft, original);
        foreach (string name in new[] { Front, Rear }) Equipment.Offer(Equipment.Station(aircraft, name), Equipment.Installed(missiles));
    }
}
