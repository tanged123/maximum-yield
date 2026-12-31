using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// How it flies: heavily. It is weaker down low and turns less tightly than the other superplanes, needs speed to turn at all, and is
/// at home above 15 km, where its scramjets drive it faster than anything else for as long as the fuel lasts. See <see cref="SpeedRules"/>.
/// Weights and fuel stay the KR-67's.
/// </summary>
internal static class Handling
{
    internal const float GLimit = 6.5f, StallSpeed = 245f;

    /// <summary>What it reaches level at 22 km with half its fuel. model/speeds.py works it out.</summary>
    internal const float ListedSpeed = 5250f;

    private const float MoreThrust = 1.1f;

    /// <summary>
    /// How much of the KR-67's lift its small wings have. The same share for every part, so that it stays as well balanced.
    /// </summary>
    private const float Lift = .9f;

    /// <summary>
    /// Below this speed (m/s, at sea level; higher up it is more) the controls no longer allow a full turn. The KR-67 has 160.
    /// </summary>
    private const float CornerSpeed = 190f;

    /// <summary>How much faster than the KR-67 the computer flies it where it needs lift: landing, taking off and turning.</summary>
    private const float Faster = 1.1f;

    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000.</summary>
    internal const float RadarSize = .0015f;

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
            // HighSpeed sets the thrust at each height.
            AltitudeThrust(engine) = AnimationCurve.Constant(0f, 1f, 1f);
            // The KR-67's nozzles swing 15 degrees. Flat slots give way a little.
            Vectoring(engine) = new Vector3(5f, 0f, Mathf.Sign(Vectoring(engine).z) * 4f);
        }
        aircraft.GetComponent<HighSpeed>().Set(aircraft);
        aircraft.RCS = RadarSize;

        object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
        Set(controls, "gLimitPositive", GLimit);
        Set(controls, "cornerSpeed", CornerSpeed);
        Set(controls, "maxPitchAngularVel", .43f);
        Set(controls, "maxRollAngularVel", 5f);
        parameters.aircraftGLimit = GLimit;
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true)) part.SetWingArea(part.WingArea * Lift);
        parameters.takeoffSpeed *= Faster;
        parameters.landingSpeed *= Faster;
        parameters.approachSpeed *= Faster;
        parameters.cornerSpeed = CornerSpeed;
        parameters.turningRadius *= 9f / GLimit;

        // The gauge would warn all the way up. The game makes each player's own from this one.
        GameObject gauges = UnityEngine.Object.Instantiate(parameters.HUDExtras, templates, false);
        gauges.name = parameters.HUDExtras.name;
        foreach (SpeedGauge gauge in gauges.GetComponentsInChildren<SpeedGauge>(true)) TooFast(gauge) = float.MaxValue;
        parameters.HUDExtras = gauges;
    }

    private static void Set(object controls, string name, float value)
    {
        FieldInfo field = AccessTools.Field(controls.GetType(), name) ?? throw new MissingFieldException(controls.GetType().Name, name);
        field.SetValue(controls, value);
    }
}
