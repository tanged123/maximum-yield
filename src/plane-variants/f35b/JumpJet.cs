using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace PlaneVariants.F35b;

/// <summary>
/// The F-35B: an F-35A that hovers, so it can use the small decks that so far only the Vortex could. It pays for that with a third of its fuel and some turning.
/// The F-35A's mod dresses every copy of its aircraft, but asks for the key where it works out the radar signature.
/// </summary>
internal sealed class JumpJet : Variant
{
    internal const string Mod = "vector2080.fs12";

    /// <summary>Where the mod holds the flame, from the aircraft's middle.</summary>
    private static readonly Vector3 exit = new Vector3(0f, -0.067f, -5.04f);

    private static FieldInfo exhausts, exhaust;

    internal override string From => "F35A_Vector2080";
    internal override string Key => "MY_F35B";
    internal override string Name => "F-35B Lightning II";
    internal override int NetworkId => 1530531418;
    internal override string OwnPaint => "Dark Grey";
    internal override string Summary => "Adds the F-35B, a stealth fighter that can hover, made from the installed F-35A.";

    internal override void Patch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Mod, out BepInEx.PluginInfo info) || info.Instance == null) return; // without the F-35A there is no F-35B
        Patch(harmony, info.Instance.GetType().Assembly);
    }

    internal void Patch(Harmony harmony, Assembly mod)
    {
        Type driver = mod.GetType("Vector2080.Driver") ?? throw new TypeLoadException("no Driver");
        Macmillan.Answer(harmony, Methods.Of(driver, "Signature"), this);
        exhausts = Methods.Field(driver, "exhausts");
        exhaust = Methods.Field(exhausts.FieldType.GetGenericArguments()[0], "t");
        harmony.Patch(Methods.Of(driver, "AlignExhaust"), postfix: new HarmonyMethod(typeof(JumpJet), nameof(AfterAlign)));
    }

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "F-35B";
        definition.description = "The F-35 for small decks and broken runways. A fan behind the cockpit and a nozzle that turns down let it take off within a few lengths, hover and land on the spot. "
            + "The fan sits where the F-35A has fuel, so it can't go as far, and it turns less tightly. Hovering with a full load is more than its engine can do.";
        definition.value = 150f;
        AircraftParameters flies = definition.aircraftParameters;
        flies.rankRequired = 4;
        flies.verticalLanding = true;
        flies.takeoffDistance = 120f;
        flies.takeoffSpeed = 45f;
        flies.approachSpeed = 50f;
        flies.shortLandingSpeed = 35f;
        flies.hoverPID = new Vector3(0.1f, 0.001f, 0.15f);

        if (!Encyclopedia.Lookup.TryGetValue(LiftSystem.Donor, out UnitDefinition vortex) || vortex.unitPrefab == null) throw new InvalidOperationException("the game has no FS-20 Vortex to take the hover from");
        LiftSystem.Fit(aircraft, vortex.unitPrefab.GetComponent<Aircraft>());

        Equipment.Part(aircraft, "fuselage").mass += 900f;
        Equipment.Scale<FuelTank>(aircraft, "fuelCapacity", 0.7f);
        object turning = Methods.Get<object>(Equipment.Only<ControlsFilter>(aircraft), "flyByWire");
        Methods.Set(turning, "gLimitPositive", 7.5f);
    }

    internal override void Stock(Aircraft aircraft, Aircraft original) => Equipment.Offer(aircraft, original);

    /// <summary>The mod holds the flame behind the tail at every frame. Here it goes where the nozzle has turned to.</summary>
    private static void AfterAlign(Component __instance)
    {
        Transform root = __instance.transform, last = Nozzles.Of(root);
        if (last == null) return;
        Vector3 turned = last.TransformPoint(exit - LiftSystem.Joint + new Vector3(0f, 0f, 2f * LiftSystem.Short)) - root.TransformPoint(exit);
        foreach (object one in (IEnumerable)exhausts.GetValue(__instance))
            if (exhaust.GetValue(one) is Transform flame && flame != null) flame.position += turned;
    }

    /// <summary>The last joint of each aircraft's nozzle. This is asked at every frame, also by every F-35A, which has none.</summary>
    private static class Nozzles
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Transform, Transform[]> known = new System.Runtime.CompilerServices.ConditionalWeakTable<Transform, Transform[]>();

        internal static Transform Of(Transform aircraft)
        {
            if (!known.TryGetValue(aircraft, out Transform[] found))
                known.Add(aircraft, found = aircraft.GetComponentsInChildren<Transform>(true).Where(one => one.name == LiftSystem.Last).Take(1).ToArray());
            return found.Length == 0 ? null : found[0];
        }
    }
}
