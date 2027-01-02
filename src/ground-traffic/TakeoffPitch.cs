using System.Collections.Generic;
using UnityEngine;

namespace GroundTraffic;

/// <summary>
/// Keeps the tail of a jet off the runway while it takes off. The game's pilots pull up at 70% of the take-off speed and keep
/// pulling until they climb. A jet that can't fly that slowly tips back until its tail hits the runway, and may then rear up
/// and fall. Every MiG-29 was lost that way. Here such a jet raises its nose only as far as its tail allows.
/// </summary>
internal static class TakeoffPitch
{
    /// <summary>Degrees between the highest nose on the runway and the point where the tail would touch.</summary>
    private const float TailMargin = 4f;

    /// <summary>What a jet with nothing low behind its wheels, or a part we misjudge, is taken to have.</summary>
    private const float LeastTailAngle = 8f, MostTailAngle = 20f;

    /// <summary>In the air the nose may go up this many degrees more for each metre, until the game's combat pilot takes over at 75 m.</summary>
    private const float ExtraPerMetre = 0.1f;

    /// <summary>The nose is judged by where it will be this many seconds from now. The game's flight controls react late.</summary>
    private const float Lead = 1f;

    /// <summary>The pilot eases off over this many degrees before the limit.</summary>
    private const float EaseOver = 6f;

    /// <summary>A bump this fast on the take-off run is the tail, not the hangar or a kerb.</summary>
    private const float TailStrikeSpeed = 30f;

    /// <summary>
    /// The tail touches with the nose up and the wings level. A jet that has run off the runway, dropped a wing or stands on
    /// a broken leg touches too, but raising the nose later wouldn't have helped it, and only makes the run longer.
    /// </summary>
    private const float TailStrikeNose = 5f, TailStrikeBank = 10f;

    /// <summary>
    /// The pilot doesn't pull before this share of the take-off speed. At 70%, where the game's pilots start, such a jet is
    /// still far from flying, and MiG-29s were wrecked just there even with the nose limited.
    /// </summary>
    private const float PullFrom = 1.1f;

    /// <summary>That holds up to this height, in case a jet hops. Above it the pilot may need to climb.</summary>
    private const float HopHeight = 10f;

    /// <summary>Types that need this, by the game's key. Any other type joins when the first of it strikes the runway with its tail.</summary>
    private static readonly HashSet<string> careful = new HashSet<string> { "mig29_Fulcrum", "mig29smt_Fulcrum", "MY_MiG29K" };

    private readonly struct Tail
    {
        /// <summary>How far the nose can rise on the runway, in degrees, and how far behind the wheels the lowest part is.</summary>
        internal readonly float Angle, Arm;

        /// <summary>How far the wheels are behind the origin of the aircraft.</summary>
        internal readonly float Wheels;

        internal Tail(float angle, float arm, float wheels)
        {
            Angle = angle;
            Arm = arm;
            Wheels = wheels;
        }
    }

    private static readonly Dictionary<string, Tail> tails = new Dictionary<string, Tail>();

    /// <summary>The aircraft whose take-off pilot is at work right now, if it needs this.</summary>
    private static Aircraft current;

    internal static void Begin(Aircraft aircraft) =>
        current = careful.Contains(aircraft.definition.jsonKey) && !aircraft.GetAircraftParameters().verticalLanding ? aircraft : null;

    internal static void End()
    {
        if (current != null)
        {
            float nose = Nose(current);
            TakeoffRecorder.Sample(current, nose, WheelHeight(current.radarAlt, nose, Find(current).Wheels));
        }
        current = null;
    }

    /// <summary>To be called when an aircraft is damaged on its take-off run by something that isn't a weapon, with the name of what it touched.</summary>
    internal static void AfterBump(Aircraft aircraft, string touched)
    {
        if (!IsTailStrike(aircraft.speed, Nose(aircraft), Bank(aircraft), touched) || !careful.Add(aircraft.definition.jsonKey)) return;
        Plugin.Log.LogInfo($"{aircraft.definition.unitName} touched the runway with its tail while taking off, the next ones raise the nose less");
    }

    /// <summary>To be called when the pilot has chosen the controls, before the game's flight controls smooth them.</summary>
    internal static void Limit(Aircraft aircraft)
    {
        if (current == null || aircraft != current) return;
        ControlInputs inputs = aircraft.GetInputs();
        if (inputs.pitch >= 0f) return;
        float nose = Nose(aircraft);
        float rising = -aircraft.transform.InverseTransformDirection(aircraft.rb.angularVelocity).x * Mathf.Rad2Deg;
        Tail tail = Find(aircraft);
        float height = WheelHeight(aircraft.radarAlt, nose, tail.Wheels);
        float wanted = MayPull(aircraft.speed, aircraft.GetAircraftParameters().takeoffSpeed, height) ? inputs.pitch : 0f;
        inputs.pitch = Pitch(wanted, nose, rising, HighestNose(tail.Angle, tail.Arm, height));
    }

    /// <summary>For the log: how an aircraft lies that hit something on its take-off run. Empty for all others.</summary>
    internal static string Describe(Aircraft aircraft)
    {
        if (aircraft.pilots == null || aircraft.pilots.Length == 0 || !(aircraft.pilots[0].currentState is AIPilotTakeoffState)) return "";
        Transform body = aircraft.transform;
        Vector3 velocity = body.InverseTransformDirection(aircraft.rb.linearVelocity);
        return $", nose {Nose(aircraft):0.0} degrees up, bank {Bank(aircraft):0.0}, {velocity.x:0.0} m/s sideways, {aircraft.radarAlt:0.0} m up, pitch input {aircraft.GetInputs().pitch:0.0}";
    }

    /// <summary>The game only lets a leg collide once it has broken off, so touching one is never the tail's fault.</summary>
    internal static bool IsTailStrike(float speed, float nose, float bank, string touched) =>
        speed >= TailStrikeSpeed && nose >= TailStrikeNose && Mathf.Abs(bank) <= TailStrikeBank && touched?.StartsWith("gear_") != true;

    private static float Bank(Aircraft aircraft) => Mathf.Asin(Mathf.Clamp(aircraft.transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;

    private static float Nose(Aircraft aircraft) => Mathf.Asin(Mathf.Clamp(aircraft.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

    /// <summary>
    /// The game measures the height at the aircraft's origin. That is ahead of the main wheels, so it rises with the nose
    /// while they are still on the runway.
    /// </summary>
    internal static float WheelHeight(float height, float nose, float wheelsBehind) =>
        Mathf.Max(height - wheelsBehind * Mathf.Sin(nose * Mathf.Deg2Rad), 0f);

    /// <summary>Whether the jet is fast enough to lift its nose, or so high that it has to be left to the pilot.</summary>
    internal static bool MayPull(float speed, float takeoffSpeed, float height) => speed >= takeoffSpeed * PullFrom || height > HopHeight;

    /// <summary>The highest nose, in degrees, at this height of the wheels above the runway.</summary>
    internal static float HighestNose(float tailAngle, float tailArm, float height) =>
        Mathf.Min(tailAngle - TailMargin + Mathf.Atan2(height, tailArm) * Mathf.Rad2Deg, tailAngle + height * ExtraPerMetre);

    /// <summary>The pilot's pitch input, where -1 is a full pull, held back near the limit and pushed above it.</summary>
    internal static float Pitch(float input, float nose, float risingPerSecond, float highest) =>
        Mathf.Max(input, -Mathf.Clamp((highest - nose - risingPerSecond * Lead) / EaseOver, -1f, 1f));

    /// <summary>How far the nose can rise before a part this far behind the wheels and this far above the runway touches it.</summary>
    internal static float Angle(float behindWheels, float aboveRunway) => Mathf.Atan2(aboveRunway, behindWheels) * Mathf.Rad2Deg;

    private static Tail Find(Aircraft aircraft)
    {
        string key = aircraft.definition.jsonKey;
        if (tails.TryGetValue(key, out Tail tail)) return tail;
        tails[key] = tail = Measure(aircraft);
        Plugin.Log.LogInfo($"{aircraft.definition.unitName} may raise its nose by {tail.Angle - TailMargin:0.0} degrees on the runway, its tail touches at {tail.Angle:0.0}");
        return tail;
    }

    /// <summary>Looks for the part that touches first. The game keeps the height of the origin above the runway in the definition.</summary>
    private static Tail Measure(Aircraft aircraft)
    {
        Transform body = aircraft.transform;
        float ground = -aircraft.definition.spawnOffset.y, wheels = float.MaxValue;
        foreach (UnitPart part in aircraft.partLookup)
        {
            if (part == null || part.IsDetached()) continue;
            foreach (LandingGear gear in part.GetComponentsInChildren<LandingGear>())
                wheels = Mathf.Min(wheels, body.InverseTransformPoint(gear.transform.position).z);
        }
        float angle = MostTailAngle, arm = aircraft.definition.length * 0.3f;
        if (wheels == float.MaxValue) return new Tail(LeastTailAngle, arm, 0f);
        foreach (UnitPart part in aircraft.partLookup)
        {
            if (part == null || part.IsDetached() || !part.TryGetComponent(out MeshCollider hull) || !hull.enabled || hull.sharedMesh == null) continue;
            Bounds bounds = hull.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 at = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 2) * 2 - 1));
                at = body.InverseTransformPoint(part.transform.TransformPoint(at));
                float behind = wheels - at.z;
                if (behind < 1f || Angle(behind, at.y - ground) >= angle) continue;
                angle = Angle(behind, at.y - ground);
                arm = behind;
            }
        }
        return new Tail(Mathf.Max(angle, LeastTailAngle), arm, -wheels);
    }
}
