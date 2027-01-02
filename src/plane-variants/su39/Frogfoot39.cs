using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PlaneVariants.Su39;

/// <summary>
/// The Su-39 (Su-25TM), the Su-25's tank hunter: a radar in a pod under the belly, a better sight in the nose, a jammer that is hard to
/// burn through, stronger engines and guided missiles that reach further.
/// </summary>
internal sealed class Frogfoot39 : Variant
{
    internal override string From => "Su25_Frogfoot";
    internal override string Key => "MY_Su39";
    internal override string Name => "Su-39 Frogfoot";
    internal override int NetworkId => 1530531410;
    internal override string Summary => "Adds the Su-39, a tank hunter with a radar pod, made from the installed Su-25.";

    /// <summary>What the Su-25 doesn't take, by station number: 1 is the innermost pair of pylons. Weapons of other mods, in case they are there.</summary>
    private static readonly (int Station, string[] Keys)[] added =
    {
        (1, new[] { "EWP_KH29T", "EWP_KH31P", "EWP_KH35U", "EWP_KH58USHK" }),
        (2, new[] { "ka50iii_APU6", "EWP_KH29T", "EWP_KH25ML", "EWP_KH31P", "EWP_KH35U" }),
        (3, new[] { "ka50iii_APU6", "EWP_KH29T", "EWP_KH25ML" }),
        (4, new[] { "ka50iii_APU6", "EWP_KH25ML", "EWP_R73" }),
    };

    internal override void Patch(Harmony harmony)
    {
        harmony.Patch(Methods.Of(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: new HarmonyMethod(typeof(Frogfoot39), nameof(AfterAwake)));
        harmony.Patch(Methods.Of(typeof(Aircraft), nameof(Aircraft.SetComplexPhysics)), postfix: new HarmonyMethod(typeof(Frogfoot39), nameof(AfterPhysics)));
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "Su-39";
        definition.description = "The Su-25 rebuilt to hunt tanks by day and night. A sight in its blunt nose finds ground units from further away, and the radar in the pod "
            + "under its belly finds aircraft at 35 km and ships beyond that. It takes packs of Vikhr missiles, Kh-31 and Kh-35 in place of some bombs, and a jammer in its tail "
            + "protects it from radar missiles. It is as slow as the Su-25, so it still needs fighters above it.";
        definition.value = 52f;
        definition.radarSize = 0.6f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.9f, antiAir = 0.3f, antiRadar = 0.2f };
        definition.aircraftInfo.maxWeight = 21500f;
        definition.aircraftInfo.maxSpeed = 760f;
        definition.aircraftParameters.rankRequired = 3;

        // Spine, nose and pod: 900 kg more, and more air to push aside.
        Equipment.Part(aircraft, "nose").mass += 150f;
        Equipment.Part(aircraft, "fuselage_F").mass += 400f;
        Equipment.Part(aircraft, "fuselage_R").mass += 250f;
        Equipment.Part(aircraft, "tail").mass += 100f;
        Equipment.Part(aircraft, "fuselage_F").dragArea += 0.15f;
        // The R-195 engines.
        foreach (Turbofan engine in aircraft.GetComponentsInChildren<Turbofan>(true)) engine.staticThrust *= 1.1f;

        Equipment.Radar(aircraft, Equipment.Part(aircraft, "fuselage_F"), new Vector3(0f, -1.17f, 2f), new RadarParams(35000f, 4f, 0.5f, 0.15f, 0.05f), cone: 60f);
        TargetDetector sight = aircraft.GetComponents<TargetDetector>().First(one => one is not Radar);
        Methods.Set(sight, "visualRange", 14000f);
        Methods.Set(sight, "magnification", 2f);
        Methods.Set(Equipment.Only<RadarJammer>(aircraft), "jammingIntensity", 12f);
        Equipment.Only<FlareEjector>(aircraft).ammo = 192;
    }

    /// <summary>All that the Su-25 takes by now, and its own.</summary>
    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        HardpointSet[] ours = aircraft.weaponManager.hardpointSets, theirs = original.weaponManager.hardpointSets;
        for (int i = 0; i < ours.Length && i < theirs.Length; i++) Equipment.Offer(ours[i], theirs[i].weaponOptions);
        foreach ((int station, string[] keys) in added) Equipment.Offer(ours[station], Equipment.Installed(keys));
    }

    /// <summary>The Su-25's plugin moves the landing gear of its own aircraft only. Looks draws another gear over it, if it is there.</summary>
    private static void AfterAwake(Aircraft __instance)
    {
        if (!IsOurs(__instance) || __instance.transform.Find("Su25GearVisuals") == null) return;
        System.Type animation = AccessTools.TypeByName("Su25GearAnimation");
        if (animation != null && __instance.GetComponent(animation) == null) __instance.gameObject.AddComponent(animation);
    }

    /// <summary>It also puts each part's weight 0.4 m further ahead, or the aircraft would sit on its tail. The same for ours.</summary>
    private static void AfterPhysics(Aircraft __instance)
    {
        if (!IsOurs(__instance)) return;
        var done = new HashSet<Rigidbody>();
        foreach (AeroPart part in __instance.partLookup.OfType<AeroPart>())
            if (part.rb != null && done.Add(part.rb)) part.rb.centerOfMass = part.rb.transform.InverseTransformPoint(part.transform.position + __instance.transform.forward * 0.4f);
    }

    private static bool IsOurs(Aircraft aircraft) => aircraft.definition != null && aircraft.definition.jsonKey == "MY_Su39";
}
