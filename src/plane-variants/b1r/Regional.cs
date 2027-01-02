using HarmonyLib;
using UnityEngine;

namespace PlaneVariants.B1r;

/// <summary>The B-1R: the B-1B with fighter engines, a radar that finds aircraft, and eight long-range missiles under the belly.</summary>
internal sealed class Regional : Variant
{
    internal const string Mod = "local.b1b.lancer", Front = "Forward Belly Pylons", Rear = "Rear Belly Pylons";
    private const float Stronger = 1.35f;

    /// <summary>From the longest reach down. The game's own are last, for a pack without the others.</summary>
    private static readonly string[] missiles = { "EWP_AIM260A", "EWP_AIM120D", "AAM4_single", "AAM2_single" };

    internal override string From => "B1B_Lancer";
    internal override string Key => "MY_B1R";
    internal override string Name => "B-1R Lancer";
    internal override int NetworkId => 1530531415;
    internal override string OwnPaint => "Dark Grey";
    internal override string Summary => "Adds the B-1R, a faster bomber with air-to-air missiles, made from the installed B-1B.";

    /// <summary>His weapon bays refuse whatever isn't theirs, so they aren't told that this is a B-1B.</summary>
    internal override void Patch(Harmony harmony) => Macmillan.Adopt(harmony, Mod, this, "B1BWeaponBays.BeforeSpawnMount", "B1BWeaponBays.AfterGetAvailableWeapons");

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        Macmillan.Enter(this);
        definition.code = "B-1R";
        definition.description = "The B-1B with a fighter's engines and a radar that finds aircraft 120 km away. Eight long-range missiles under its belly let it shoot from behind its own fighters, "
            + "and the bays still take bombs and cruise missiles. It is faster than the B-1B, but it turns no better, and the missiles outside make it easier to see.";
        definition.value = 230f;
        definition.radarSize *= 1.5f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 1f, antiAir = 0.5f, antiRadar = 0.33f };
        definition.aircraftInfo.maxSpeed *= 1.25f;
        definition.aircraftParameters.rankRequired = 5;

        Equipment.Scale<Turbofan>(aircraft, "staticThrust", Stronger);
        Equipment.Afterburners(aircraft, Stronger);
        AeroPart nose = Equipment.Part(aircraft, "fuselage_FF"), middle = Equipment.Part(aircraft, "fuselage_F");
        Equipment.Part(aircraft, "fuselage_R").mass += 1500f;
        nose.mass += 500f;
        Equipment.Pylons(aircraft, Front, nose, Rails(9f));
        Equipment.Pylons(aircraft, Rear, middle, Rails(3.9f));

        Radar radar = Equipment.Only<Radar>(aircraft);
        radar.RadarParameters = new RadarParams(120000f, 4f, 0.5f, 0.15f, 0.05f);
    }

    /// <summary>Two rails on each side of the bay doors.</summary>
    private static Vector3[] Rails(float ahead) => new[] { new Vector3(-1.35f, -0.43f, ahead), new Vector3(-1.8f, -0.14f, ahead) };

    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        Equipment.Offer(aircraft, original);
        foreach (string name in new[] { Front, Rear }) Equipment.Offer(Equipment.Station(aircraft, name), Equipment.Installed(missiles));
    }
}
