using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// How it flies: like a heavy KR-67 down low, and faster than anything else near 20 km, where it can hold its speed for as long as the
/// fuel lasts. It turns less tightly than any other superplane. See <see cref="SpeedRules"/> for the speed at each height.
/// Weights, lift and fuel stay the KR-67's.
/// </summary>
internal static class Handling
{
    internal const float GLimit = 6f, StallSpeed = 230f;

    /// <summary>What it reaches level at 20 km with half its fuel. model/speeds.py works it out.</summary>
    internal const float ListedSpeed = 5000f;

    private const float MoreThrust = 1.1f;

    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000.</summary>
    internal const float RadarSize = .004f;

    private static readonly AccessTools.FieldRef<Turbojet, float> ThinnestAir = AccessTools.FieldRefAccess<Turbojet, float>("minDensity");
    private static readonly AccessTools.FieldRef<Turbojet, AnimationCurve> AltitudeThrust = AccessTools.FieldRefAccess<Turbojet, AnimationCurve>("altitudeThrust");
    private static readonly AccessTools.FieldRef<Turbojet, Vector3> Vectoring = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoring");
    private static readonly AccessTools.FieldRef<SpeedGauge, float> TooFast = AccessTools.FieldRefAccess<SpeedGauge, float>("overspeedThreshold");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters, Transform templates)
    {
        foreach (Turbojet engine in aircraft.GetComponentsInChildren<Turbojet>(true))
        {
            engine.maxThrust *= MoreThrust;
            ThinnestAir(engine) = SpeedRules.ThinnestAir;
            AltitudeThrust(engine) = Straight(SpeedRules.Thrust);
            // The KR-67's nozzles swing 15 degrees. Flat slots give way a little.
            Vectoring(engine) = new Vector3(5f, 0f, Mathf.Sign(Vectoring(engine).z) * 4f);
        }
        aircraft.gameObject.AddComponent<HighSpeed>().Set(aircraft);
        aircraft.RCS = RadarSize;

        object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
        Set(controls, "gLimitPositive", GLimit);
        Set(controls, "maxPitchAngularVel", .5f);
        parameters.aircraftGLimit = GLimit;

        // The gauge would warn all the way up. The game makes each player's own from this one.
        GameObject gauges = UnityEngine.Object.Instantiate(parameters.HUDExtras, templates, false);
        gauges.name = parameters.HUDExtras.name;
        foreach (SpeedGauge gauge in gauges.GetComponentsInChildren<SpeedGauge>(true)) TooFast(gauge) = float.MaxValue;
        parameters.HUDExtras = gauges;
    }

    private static AnimationCurve Straight((float Height, float Value)[] steps)
    {
        var keys = new Keyframe[steps.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            float before = i > 0 ? Slope(steps[i - 1], steps[i]) : 0f, after = i < keys.Length - 1 ? Slope(steps[i], steps[i + 1]) : 0f;
            keys[i] = new Keyframe(steps[i].Height, steps[i].Value, before, after);
        }
        return new AnimationCurve(keys);
    }

    private static float Slope((float Height, float Value) from, (float Height, float Value) to) => (to.Value - from.Value) / (to.Height - from.Height);

    private static void Set(object controls, string name, float value)
    {
        FieldInfo field = AccessTools.Field(controls.GetType(), name) ?? throw new MissingFieldException(controls.GetType().Name, name);
        field.SetValue(controls, value);
    }
}
