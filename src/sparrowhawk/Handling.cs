using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>
/// How it flies: it hovers like the VT-7, and is faster than any helicopter but far slower than a jet. Weights, wings and fuel stay the VT-7's.
/// </summary>
internal static class Handling
{
    internal const float GLimit = 4.5f;

    /// <summary>What it reaches level at sea level, in km/h. model/speeds.py works it out.</summary>
    internal const float ListedSpeed = 600f;

    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000. The SAH-46 has twice this.</summary>
    internal const float RadarSize = .01f;

    /// <summary>In m/s. Below the first it turns less tightly, and the computer pilots plan with both.</summary>
    private const float CornerSpeed = 110f, MostSpeed = 165f;

    /// <summary>The exhaust is cooled and split, so it glows like a helicopter's instead of a jet's.</summary>
    private const float LeastHeat = .5f, MostHeat = 1.2f;

    private static readonly AccessTools.FieldRef<DuctedThrustSystem, AnimationCurve> Push = AccessTools.FieldRefAccess<DuctedThrustSystem, AnimationCurve>("thrustAtAirspeed");
    private static readonly AccessTools.FieldRef<JetNozzle, float> HeatMin = AccessTools.FieldRefAccess<JetNozzle, float>("IRMin"), HeatMax = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        Push(aircraft.GetComponentInChildren<DuctedThrustSystem>(true)) = Straight(SpeedRules.Thrust);
        foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
        {
            HeatMin(nozzle) = LeastHeat;
            HeatMax(nozzle) = MostHeat;
        }
        foreach (AeroPart tip in aircraft.GetComponentsInChildren<AeroPart>(true).Where(part => part.name.StartsWith("wingtip_", StringComparison.Ordinal))) tip.dragArea += SpeedRules.TipDrag;
        aircraft.RCS = RadarSize;

        object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
        Set(controls, "gLimitPositive", GLimit);
        Set(controls, "cornerSpeed", CornerSpeed);
        Set(controls, "maxPitchAngularVel", .8f);
        Set(controls, "maxRollAngularVel", 3f);
        parameters.aircraftGLimit = GLimit;
        parameters.cornerSpeed = CornerSpeed;
        parameters.maxSpeed = MostSpeed;
        parameters.turningRadius = 700f;
    }

    private static AnimationCurve Straight((float Speed, float Force)[] steps)
    {
        var keys = new Keyframe[steps.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            float before = i > 0 ? Slope(steps[i - 1], steps[i]) : 0f, after = i < keys.Length - 1 ? Slope(steps[i], steps[i + 1]) : 0f;
            keys[i] = new Keyframe(steps[i].Speed, steps[i].Force, before, after);
        }
        return new AnimationCurve(keys);
    }

    private static float Slope((float Speed, float Force) from, (float Speed, float Force) to) => (to.Force - from.Force) / (to.Speed - from.Speed);

    private static void Set(object controls, string name, float value)
    {
        FieldInfo field = AccessTools.Field(controls.GetType(), name) ?? throw new MissingFieldException(controls.GetType().Name, name);
        field.SetValue(controls, value);
    }
}
