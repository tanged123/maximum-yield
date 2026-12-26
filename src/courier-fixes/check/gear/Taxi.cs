using System;
using System.Collections.Generic;
using System.Numerics;

namespace CourierFixes;

/// <summary>
/// The Courier as one rigid body on its 13 wheels. Wheel positions, springs, tyres and steering are the mod's, the
/// forces are those of the game's LandingGear.FixedUpdate. Weight and centre of gravity come from the mod and the game's log;
/// the moments of inertia are those of a C-5, scaled to the weight.
/// </summary>
internal sealed class Taxi
{
    private const float Step = 0.02f, Gravity = 9.81f, Friction = 0.8f, CastHeight = 0.83f, NoseHeight = 1.26f;
    private const float Wheelbase = GearRules.Wheelbase;

    private sealed class Wheel
    {
        internal Vector3 At;
        internal float Travel, Rate, Damping, Limit, Angle, Compression;
        internal bool Nose, Broken;
    }

    internal sealed class Result
    {
        internal int Broken;
        internal float Deepest, HardestTurn, MaxLean, BrokeAtKmh, StaticMain;
    }

    /// <summary>
    /// Rolls straight for a moment, then holds full rudder. With <paramref name="slide"/> (degrees a second) the tail
    /// is pushed round at least that fast, whatever the tyres do: the game's log shows the real aircraft swinging
    /// harder than wheels alone explain, so the check hands that swing to the gear instead of guessing its source.
    /// </summary>
    internal static Result Run(float tonnes, float kmh, bool fixedGear, bool strongerOnly = false, float brake = 0f,
        float slide = 0f, float sinkSpeed = 0f, float seconds = 12f)
    {
        float mass = tonnes * 1000f;
        var inertia = new Vector3(6e7f, 1e8f, 4.5e7f) * (tonnes / 412.6f); // pitch, yaw, roll
        var centre = new Vector3(0f, 6.4f, 0.4f);
        var wheels = Wheels();
        var position = centre - new Vector3(0f, 0.2f, 0f);
        if (sinkSpeed > 0f) position.Y = centre.Y + 1f;
        var turn = Quaternion.Identity;
        Vector3 velocity = new Vector3(0f, -sinkSpeed, kmh / 3.6f), spin = Vector3.Zero;
        var result = new Result();
        float settle = sinkSpeed > 0f ? seconds : 4f;

        for (float time = 0f; time < settle + seconds; time += Step)
        {
            bool turning = time >= settle;
            Vector3 up = Vector3.Transform(Vector3.UnitY, turn), force = new Vector3(0f, -mass * Gravity, 0f), torque = Vector3.Zero;
            // Lift carries an aircraft that is touching down.
            if (sinkSpeed > 0f) force = Vector3.Zero;
            float speed = velocity.Length(), noseAngle = 0f;
            // How far the nose wheel points away from the way it rolls, in radians.
            float Slip(Wheel wheel, bool grounded)
            {
                Vector3 moving = velocity + Vector3.Cross(spin, Vector3.Transform(wheel.At - centre, turn));
                moving = Vector3.Transform(moving, Quaternion.Conjugate(turn));
                return grounded && moving.Z > 1f ? MathF.Atan2(moving.X, moving.Z) - wheel.Angle : 0f;
            }
            foreach (Wheel wheel in wheels)
            {
                if (wheel.Broken) continue;
                Vector3 cast = position + Vector3.Transform(wheel.At - centre, turn), arm = cast - position;
                float distance = up.Y > 0.1f ? cast.Y / up.Y : float.MaxValue;
                float compression = Math.Max(wheel.Travel - distance, 0f);
                if (distance < 0f) compression = wheel.Travel;
                Steer(wheel, turning, speed, Slip(wheel, compression > 0f), fixedGear && !strongerOnly, ref noseAngle);
                if (compression <= 0f) { wheel.Compression = 0f; continue; }
                float before = wheel.Compression;
                wheel.Compression = compression;
                result.Deepest = Math.Max(result.Deepest, compression / wheel.Limit);
                if (compression > wheel.Limit)
                {
                    wheel.Broken = true;
                    if (result.Broken++ == 0) result.BrokeAtKmh = speed * 3.6f;
                    continue;
                }
                Vector3 contact = cast - up * distance, moving = velocity + Vector3.Cross(spin, contact - position);
                float stiff = fixedGear ? GearRules.Stiffness(before, wheel.Limit) : 1f;
                float load = compression * wheel.Rate * stiff - moving.Y * wheel.Damping * MathF.Sqrt(stiff);
                Vector3 push = new Vector3(0f, Math.Max(load, 0f), 0f);
                var along = new Vector3(moving.X, 0f, moving.Z);
                if (along.Length() > 1f)
                {
                    along = Vector3.Normalize(along);
                    Vector3 facing = Vector3.Transform(new Vector3(MathF.Sin(wheel.Angle), 0f, MathF.Cos(wheel.Angle)), turn);
                    facing = Vector3.Normalize(new Vector3(facing.X, 0f, facing.Z));
                    float slip = MathF.Atan2(Vector3.Cross(facing, along).Y, Vector3.Dot(facing, along)) * 180f / MathF.PI;
                    float grip = Math.Clamp(Math.Clamp(slip, -10f, 10f) * (0.2f + speed * 0.01f), -1f, 1f);
                    var across = new Vector3(along.Z, 0f, -along.X); // to the right of the way it moves
                    // Full rudder adds 0.3 of the brakes on the inner side below 108 km/h.
                    float inner = turning && wheel.At.X > 0f && speed < 30f ? 0.3f : 0f;
                    float brakes = wheel.Nose ? 0f : (turning ? brake : 0f) + inner;
                    float back = 0.023f + (MathF.Abs(Vector3.Dot(facing, across)) + brakes) * Friction;
                    Vector3 tyre = (across * -grip * Friction - along * back) * load;
                    float most = Math.Max(load * Friction, 0f);
                    if (tyre.Length() > most) tyre *= most / tyre.Length();
                    push += tyre;
                }
                force += push;
                torque += Vector3.Cross(arm, push); // the game pushes at the top of the strut
            }
            velocity += force / mass * Step;
            Vector3 local = Vector3.Transform(torque, Quaternion.Conjugate(turn)) / inertia;
            spin += Vector3.Transform(local, turn) * Step;
            if (turning && slide > 0f && speed > 15f)
                spin.Y = Math.Max(spin.Y, Math.Min(slide * MathF.PI / 180f, (time - settle) * 0.2f));
            position += velocity * Step;
            turn = Quaternion.Normalize(new Quaternion(spin * (0.5f * Step), 0f) * turn + turn);
            float lean = MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, turn).Y, -1f, 1f)) * 180f / MathF.PI;
            if (turning)
            {
                result.HardestTurn = Math.Max(result.HardestTurn, MathF.Abs(spin.Y) * speed / Gravity);
                result.MaxLean = Math.Max(result.MaxLean, lean);
            }
            else result.StaticMain = wheels[4].Compression;
            if (lean > 60f || result.Broken >= 6) break;
        }
        return result;
    }

    /// <summary>The nose wheel follows the rudder at 60 degrees a second; below 54 km/h the mod's rear axles help.</summary>
    private static void Steer(Wheel wheel, bool turning, float speed, float slip, bool limited, ref float noseAngle)
    {
        const float Radians = MathF.PI / 180f;
        if (wheel.Nose)
        {
            float full = limited ? GearRules.SteeringLimit(45f, speed, Wheelbase) : 45f, target = turning ? full * Radians : 0f;
            wheel.Angle += slip * Math.Min(speed * 0.1f, 10f) * 5f * Step; // the wheel trails the way it rolls
            wheel.Angle += Math.Clamp(target - wheel.Angle, -60f * Radians * Step, 60f * Radians * Step);
            wheel.Angle = Math.Clamp(wheel.Angle, -full * Radians, full * Radians);
            noseAngle = wheel.Angle;
            return;
        }
        if (wheel.At.Z > -2f) return;
        float part = Math.Clamp((speed - 6f) / 9f, 0f, 1f), help = 1f - part * part * (3f - 2f * part), tangent = MathF.Tan(noseAngle);
        float angle = MathF.Atan2((wheel.At.Z + 4.65f) * tangent, Math.Max(Wheelbase * 0.35f, Wheelbase - wheel.At.X * tangent));
        wheel.Angle = Math.Clamp(angle, -14f * Radians, 14f * Radians) * help;
    }

    private static List<Wheel> Wheels()
    {
        var wheels = new List<Wheel>
        {
            new Wheel { At = new Vector3(0f, NoseHeight, 23.5f), Travel = 1.5f, Rate = 987867f, Damping = 193143f, Limit = 1.45f, Nose = true },
        };
        for (int i = 0; i < 12; i++)
            wheels.Add(new Wheel
            {
                At = new Vector3(i % 2 == 0 ? -4.85f : 4.85f, CastHeight, 3.75f - 2.1f * (i / 2)),
                Travel = 1.05f, Rate = 697967f, Damping = 130654f, Limit = 1f,
            });
        return wheels;
    }
}
