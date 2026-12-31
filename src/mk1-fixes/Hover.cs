using System;
using System.Reflection;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// With the skids out, the Mk.1 hovers and the climb keys (Custom Axis 1) move a lever that stays where it is left, so it
/// kept climbing or sinking after the key was let go. Here it holds its height again by itself, as a car stands still. In
/// the air, how fast the nose comes up is limited to what gives <see cref="LoadLimit"/>: it could pull over 100 g.
/// <para>
/// The author's hover cancels the engines' push, so with the skids out the throttle did nothing and only the pitch keys drove it.
/// Here the throttle drives it too, and at speed pulling back climbs instead of braking, so it takes off as any jet does.
/// </para>
/// <para>
/// With the skids in it is a normal jet. The author's extra lift ignored the airspeed, so it could rise straight up from
/// standing still; here it grows with the airflow like a wing's (<see cref="LiftShare"/>). And nothing kept the nose from
/// turning away from the way it flies until it tumbled; here a pull or push eases off near <see cref="SteepestAngle"/>.
/// </para>
/// </summary>
internal static class Hover
{
    /// <summary>In g. Between the CFA-44 (9) and the ADF-11F (19.5).</summary>
    internal const float LoadLimit = 13f;

    /// <summary>Below this speed the Mk.1 turns its nose as fast as its author wanted, in radians per second.</summary>
    internal const float PitchRate = 1.8f;

    /// <summary>How much of the lever's way it goes back per second.</summary>
    private const float ReturnSpeed = 1.5f;

    /// <summary>The mod drives at 60 m/s for a full pitch key. Full throttle asks for this many times as much, 90 m/s, enough to fly on.</summary>
    internal const float FullThrottle = 1.5f;

    /// <summary>Below this much throttle the pitch keys alone drive it, as its author wanted.</summary>
    private const float Idle = 0.05f;

    /// <summary>In m/s: from the first speed on pulling back begins to climb, from the second on it does nothing else.</summary>
    internal const float ClimbFrom = 25f, ClimbOnly = 45f;

    /// <summary>In m/s at sea level: from here on the extra lift is whole. It can then hold its height from about 220 km/h.</summary>
    internal const float FullLiftSpeed = 95f;

    /// <summary>In degrees between the nose and the way it flies. The stick loses its effect over the last <see cref="EaseOff"/> of them.</summary>
    internal const float SteepestAngle = 24f, EaseOff = 15f;

    /// <summary>Past the steepest angle, holding the stick turns the nose back this much of the full rate.</summary>
    private const float TurnBack = 0.4f;

    private const float SeaLevelAir = 1.225f;

    private static readonly AccessTools.FieldRef<PilotPlayerState, ControlInputs> Inputs = AccessTools.FieldRefAccess<PilotPlayerState, ControlInputs>("controlInputs");
    private static readonly AccessTools.FieldRef<PilotPlayerState, Pilot> Seat = AccessTools.FieldRefAccess<PilotPlayerState, Pilot>("pilot");
    private static readonly AccessTools.FieldRef<PilotPlayerState, Rewired.Player> Keys = AccessTools.FieldRefAccess<PilotPlayerState, Rewired.Player>("player");

    private static readonly AccessTools.FieldRef<ControlsFilter, Aircraft> Craft = AccessTools.FieldRefAccess<ControlsFilter, Aircraft>("aircraft");

    private static MethodInfo filter;
    private static MethodInfo extraLift;
    private static FieldInfo pitchRate;

    internal static string Find(Assembly mod)
    {
        Type controls = mod.GetType("PWMk1.PWControlsFilter");
        filter = controls == null ? null : AccessTools.DeclaredMethod(controls, "Filter");
        pitchRate = controls == null ? null : AccessTools.DeclaredField(controls, "maxPitchAngularVel");
        if (filter == null || filter.GetParameters().Length != 5 || filter.GetParameters()[2].ParameterType != typeof(Rigidbody)) return "no PWControlsFilter.Filter";
        Type thrust = mod.GetType("PWMk1.PWOmniThrustModule");
        extraLift = thrust == null ? null : AccessTools.DeclaredMethod(thrust, "ComputeThrustAssist");
        if (extraLift?.ReturnType != typeof(Vector3) || AccessTools.DeclaredField(thrust, "aircraft")?.FieldType != typeof(Aircraft)) return "no PWOmniThrustModule.ComputeThrustAssist";
        return pitchRate?.FieldType != typeof(float) ? "no PWControlsFilter.maxPitchAngularVel" : null;
    }

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(filter, prefix: new HarmonyMethod(typeof(Hover), nameof(BeforeFilter)));
        harmony.Patch(extraLift, postfix: new HarmonyMethod(typeof(Hover), nameof(AfterExtraLift)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(PilotPlayerState), "PlayerThrottleAxis1Controls"), postfix: new HarmonyMethod(typeof(Hover), nameof(AfterLevers)));
    }

    private static void BeforeFilter(ControlsFilter __instance, ControlInputs __0, Rigidbody __2)
    {
        if (__2 == null) return;
        float speed = __2.linearVelocity.magnitude;
        Aircraft aircraft = Craft(__instance);
        if (aircraft == null || !aircraft.gearDeployed)
        {
            // The mod multiplies the stick by this rate. The stick itself stays as it is: the filter can run twice on one input.
            Vector3 flow = __2.transform.InverseTransformDirection(__2.linearVelocity);
            pitchRate.SetValue(__instance, PitchLimit(speed) * Ease(__0.pitch, Mathf.Atan2(-flow.y, flow.z) * Mathf.Rad2Deg, speed));
            return;
        }
        pitchRate.SetValue(__instance, PitchLimit(speed));
        // With the skids out the mod reads the pitch as the speed to drive at and the lever as the speed to climb at.
        (__0.pitch, __0.customAxis1) = Drive(__0.pitch, __0.throttle, __0.brake, __0.customAxis1, speed);
    }

    /// <summary>What the mod's hover gets for the player's stick (forwards is above zero), throttle, brake and climb lever.</summary>
    internal static (float Pitch, float Lever) Drive(float pitch, float throttle, float brake, float lever, float speed)
    {
        if (throttle < Idle) return (pitch, lever);
        float climbing = pitch < 0f ? Mathf.InverseLerp(ClimbFrom, ClimbOnly, speed) : 0f;
        float drive = throttle * FullThrottle * (1f - Mathf.Clamp01(brake)) + pitch * (1f - climbing);
        return (Mathf.Clamp(drive, -1f, FullThrottle), Mathf.Max(lever, 0.5f - 0.5f * pitch * climbing));
    }

    /// <summary>Turning at a rate r while flying at a speed v takes r x v of acceleration.</summary>
    internal static float PitchLimit(float speed) => Mathf.Min(PitchRate, LoadLimit * 9.81f / Mathf.Max(speed, 1f));

    /// <summary>
    /// How much of the pitch rate the stick gets, for the angle of the nose above the way it flies. A pull is below zero.
    /// Turning the nose back towards the way it flies is always free, and so is everything when it hardly moves.
    /// </summary>
    internal static float Ease(float stick, float angle, float speed)
    {
        float further = stick < 0f ? angle : -angle;
        float left = Mathf.Clamp((SteepestAngle - further) / EaseOff, -TurnBack, 1f);
        return Mathf.Lerp(1f, left, Mathf.InverseLerp(10f, 20f, speed));
    }

    /// <summary>How much of the extra lift there is: it grows with the pressure of the airflow, as a wing's does.</summary>
    internal static float LiftShare(float speed, float airDensity) =>
        Mathf.Clamp01(airDensity * speed * speed / (SeaLevelAir * FullLiftSpeed * FullLiftSpeed));

    // The author's push along the nose is in there too, but Tuning sets that to nothing.
    private static void AfterExtraLift(Aircraft ___aircraft, ref Vector3 __result)
    {
        if (___aircraft != null) __result *= LiftShare(___aircraft.speed, ___aircraft.airDensity);
    }

    private static void AfterLevers(PilotPlayerState __instance)
    {
        Aircraft aircraft = Seat(__instance)?.aircraft;
        if (aircraft == null || aircraft.definition?.jsonKey != Plugin.Key || !aircraft.gearDeployed) return;
        Rewired.Player keys = Keys(__instance);
        float climb = keys.GetAxisRaw("Custom Axis 1") + (keys.GetButton("Axis Modifier") ? keys.GetAxisRaw("Throttle") : 0f);
        ControlInputs inputs = Inputs(__instance);
        inputs.customAxis1 = Lever(inputs.customAxis1, climb, Time.deltaTime);
    }

    /// <summary>The lever goes back to the middle, which holds the height, while no climb key is held.</summary>
    internal static float Lever(float position, float climb, float seconds) =>
        Mathf.Abs(climb) > 0.1f ? position : Mathf.MoveTowards(position, 0.5f, ReturnSpeed * seconds);
}
