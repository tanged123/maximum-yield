using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PlaneVariants.F4j;

/// <summary>
/// The F-4J, the Phantom that the navy flew before the F-4E: no cannon in the nose, a radar that sees low aircraft better, and a stronger landing gear.
/// The F-4E's mod runs the gear, the hook, the folding wings and the damage of every copy of its aircraft, so they work here too.
/// </summary>
internal sealed class NavyPhantom : Variant
{
    private const string Loader = "F4PhantomMod.F4Loader", Flight = "F4PhantomMod.F4PhantomFlightBehaviour", Gun = "Chin Bay (Vulcan / F-4G Jammer)";
    private const string JayKey = "MY_F4J";

    private static FieldInfo gunSeen, flown;

    internal override string From => "F4E_Phantom";
    internal override string Key => JayKey;
    internal override string Name => "F-4J Phantom II";
    internal override int NetworkId => 1530531413;
    internal override string OwnPaint => "Navy Grey over White";
    internal override string Summary => "Adds the F-4J, an old carrier fighter, made from the installed F-4E.";

    internal override void Patch(Harmony harmony)
    {
        Type loader = AccessTools.TypeByName(Loader), flight = AccessTools.TypeByName(Flight);
        if (loader == null || flight == null) return; // without the F-4E there is no F-4J
        gunSeen = Methods.Field(flight, "lastConfiguredNoseGunMount");
        flown = Methods.Field(flight, "aircraft");
        harmony.Patch(Methods.Of(loader, "EnsureLateThirdPartyWeaponsSynced"), prefix: new HarmonyMethod(typeof(NavyPhantom), nameof(BeforeLateWeapons)));
        harmony.Patch(Methods.Of(flight, "UpdateHardpointMountsOnBrokenParts"), prefix: new HarmonyMethod(typeof(NavyPhantom), nameof(BeforeBrokenMounts)),
            finalizer: new HarmonyMethod(typeof(NavyPhantom), nameof(AfterBrokenMounts)));
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "F-4J";
        definition.description = "The Phantom that flew from aircraft carriers, older than the F-4E. It has four radar missiles in its belly, four Sidewinders under the wings and no cannon, "
            + "so a fight that gets too close is best left. Its radar finds low aircraft better than the F-4E's. It is cheap, fast and easy to see on any radar.";
        definition.value = 24f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.45f, antiAir = 0.75f, antiRadar = 0.1f };
        definition.aircraftParameters.rankRequired = 1;

        Equipment.Drop(aircraft, definition.aircraftParameters, Gun);
        Equipment.Scale<LandingGear>(aircraft, "dampingRate", 1.2f);

        Radar radar = Equipment.Only<Radar>(aircraft);
        RadarParams sees = radar.RadarParameters;
        sees.maxRange = 45000f;
        sees.clutterFactor *= 0.7f;
        radar.RadarParameters = sees;
    }

    internal override void Stock(Aircraft aircraft, Aircraft original) => Equipment.Offer(aircraft, original);

    /// <summary>The mod copies the F-4E's weapons onto its aircraft by the station's number, which is one lower here. <see cref="Stock"/> does it by name.</summary>
    private static bool BeforeLateWeapons(WeaponManager __0) => __0 == null || !IsOurs(Methods.Get<Aircraft>(__0, "aircraft"));

    /// <summary>
    /// The mod takes whatever hangs on the first station for its cannon and hides it. Here that is a Sparrow, so while the mod looks, an
    /// empty place stands in front of the list. It looks at every frame until it has seen a cannon, so it's told that it has.
    /// </summary>
    private static void BeforeBrokenMounts(object __instance, out HardpointSet[] __state)
    {
        __state = null;
        var aircraft = flown.GetValue(__instance) as Aircraft;
        if (!IsOurs(aircraft) || aircraft.weaponManager == null || aircraft.weaponManager.hardpointSets == null) return;
        if (gunSeen.GetValue(__instance) is not GameObject seen || seen == null) gunSeen.SetValue(__instance, aircraft.gameObject);
        __state = aircraft.weaponManager.hardpointSets;
        aircraft.weaponManager.hardpointSets = __state.Prepend(null).ToArray();
    }

    private static void AfterBrokenMounts(object __instance, HardpointSet[] __state)
    {
        if (__state != null) ((Aircraft)flown.GetValue(__instance)).weaponManager.hardpointSets = __state;
    }

    private static bool IsOurs(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == JayKey;
}
