using System;
using System.Diagnostics;
using SmoothFrames;
using UnityEngine;

/// <summary>
/// Compares RotorMath with the same model worked out the way the game does it: with an object for the hub, each hinge
/// and each blade, whose angles are set for every sample.   dotnet run -c Release --project src/smooth-frames/check/rotor
/// </summary>
internal static class Check
{
    /// <summary>An object in a scene: a position and turn relative to its parent.</summary>
    private sealed class Node
    {
        public Node Parent;
        public Vector3 At, Angles;
        public Quaternion Turn => Parent == null ? Quaternion.Euler(Angles) : Parent.Turn * Quaternion.Euler(Angles);
        public Vector3 Position => Parent == null ? At : Parent.Position + Parent.Turn * At;
        public Vector3 Right => Turn * new Vector3(1, 0, 0);
        public Vector3 Up => Turn * new Vector3(0, 1, 0);
        public Vector3 Forward => Turn * new Vector3(0, 0, 1);
    }

    private static readonly Random Random = new Random(7);

    private static float Any(float from, float to) => from + (float)Random.NextDouble() * (to - from);

    private static Vector3 Any(float size) => new Vector3(Any(-size, size), Any(-size, size), Any(-size, size));

    private static int Main()
    {
        // Near the origin, and as far from it as a battle gets, where the game's own positions are coarse.
        bool right = Cones.Compare() & Sums.Compare() & Compare(300, 0.002) & Compare(5000, 0.01) & Compare(50000, 0.01);
        Time();
        Console.WriteLine(right ? "OK" : "WRONG");
        return right ? 0 : 1;
    }

    private static bool Compare(float distance, double allowed)
    {
        double worstForce = 0, worstTorque = 0, worstBeyond = 0, worstFlap = 0;
        for (int rotor = 0; rotor < 400; rotor++)
        {
            var craft = new Node { At = Any(distance), Angles = Any(180) };
            var shaft = new Node { Parent = craft, At = Any(3), Angles = Any(8) };
            var swash = new Node { Parent = shaft, Angles = new Vector3(0, Any(-90, 90), 0) };
            var hub = new Node { Parent = shaft, At = new Vector3(0, Any(0, 0.5f), 0) };
            int count = Random.Next(2, 7);
            var hinges = new Node[count];
            var spans = new Node[count];
            var blades = new RotorBlade[count];
            var step = new RotorStep
            {
                Direction = Random.Next(2) * 2 - 1, Parts = Random.Next(1, 6), Samples = Random.Next(1, 6), Density = Any(0.6f, 1.2f), Lift = Any(0.02f, 0.2f),
                StallAngle = Any(8, 18), DragBase = Any(0.005f, 0.05f), DragExponent = Any(0.05f, 0.5f), AngularSpeed = Any(0, 45),
                Pitch = Any(-1, 1), Roll = Any(-1, 1), Collective = Any(-0.2f, 1.1f),
            };
            step.DeltaTime = 1f / 60 / step.Parts;
            float length = Any(3, 9), full = Random.Next(4) == 0 ? length * 1.6f : length, washout = Any(-8, 8), mass = Any(60, 200);
            for (int i = 0; i < count; i++)
            {
                hinges[i] = new Node { Parent = hub, Angles = new Vector3(Any(-5, 5), 360f * i / count, 0) };
                hinges[i].At = Quaternion.Euler(hinges[i].Angles) * new Vector3(0, 0, Any(0.1f, 0.6f));
                var arm = new Node { Parent = hinges[i], Angles = Any(3), At = Any(0.05f) };
                spans[i] = new Node { Parent = arm, Angles = new Vector3(0, Any(-3, 3), 0) };
                blades[i] = new RotorBlade
                {
                    Length = length, FullLength = full, FullMass = mass, Inertia = mass * length * length / 3, SpringUp = Any(2e3f, 3e4f), SpringDown = Any(2e3f, 3e4f),
                    Damping = Any(1e2f, 3e3f), CyclicTravel = 5, CollectiveTravel = 8, HubRadius = 0.4f, Washout = washout, Stiffness = Any(0.8f, 1.5f), TipDistance = full,
                };
            }
            float turned = Any(0, 360);
            for (int time = 0; time < 60; time++)
            {
                // As the hub stands before the step.
                hub.Angles = new Vector3(0, turned, 0);
                step.Velocity = Any(90);
                step.Spin = Any(2);
                step.Air = Any(15);
                step.CentreOfMass = craft.Position + Any(1);
                step.Hub = hub.Turn;
                step.HubPosition = hub.Position;
                step.Shaft = shaft.Turn * -hub.At;
                step.SwashForward = swash.Forward;
                step.SwashRight = swash.Right;
                Quaternion back = Quaternion.Inverse(hub.Turn);
                var expected = new RotorBlade[count];
                for (int i = 0; i < count; i++)
                {
                    Node arm = spans[i].Parent;
                    blades[i].Hinge = hinges[i].At;
                    blades[i].HingeRight = back * hinges[i].Right;
                    blades[i].HingeForward = back * hinges[i].Forward;
                    blades[i].Root = hinges[i].At + Quaternion.Euler(hinges[i].Angles) * arm.At;
                    blades[i].ParentRight = back * arm.Right;
                    blades[i].ParentUp = back * arm.Up;
                    blades[i].ParentForward = back * arm.Forward;
                    blades[i].FlapAngle = Any(-0.7f, 0.7f); // a new state each time, so that no random rotor shakes itself apart
                    blades[i].FlapSpeed = Any(-2, 2);
                    spans[i].Angles.x = -blades[i].FlapAngle * 57.29578f;
                    blades[i].Angles = spans[i].Angles;
                    expected[i] = blades[i];
                }
                Vector3 force = default, torque = default;
                for (int part = 0; part < step.Parts; part++)
                {
                    hub.Angles.y += step.AngularSpeed * step.Direction * step.DeltaTime * Mathf.Rad2Deg;
                    for (int i = 0; i < count; i++) LikeTheGame(step, ref expected[i], hinges[i], spans[i], shaft, swash, ref force, ref torque);
                }
                RotorMath.Run(step, blades, count, out Vector3 ourForce, out Vector3 ourTorque, out _);
                worstForce = Math.Max(worstForce, (force - ourForce).magnitude / (force.magnitude + 1000));
                float torqueOff = (torque - ourTorque).magnitude;
                worstTorque = Math.Max(worstTorque, torqueOff / (torque.magnitude + 1000));
                worstBeyond = Math.Max(worstBeyond, (torqueOff - RotorMath.Rounding(step, blades, count)) / (torque.magnitude + 1000));
                for (int i = 0; i < count; i++)
                {
                    worstFlap = Math.Max(worstFlap, Math.Abs(expected[i].FlapAngle - blades[i].FlapAngle));
                }
                turned = hub.Angles.y;
            }
        }
        Console.WriteLine($"Within {distance} m, largest differences: force {worstForce:P3}, torque {worstTorque:P3} ({worstBeyond:P3} beyond rounding), flapping {worstFlap * Mathf.Rad2Deg:F5} degrees");
        return worstForce < allowed && worstBeyond < allowed && worstFlap < 1e-4;
    }

    private static void LikeTheGame(in RotorStep step, ref RotorBlade b, Node hinge, Node span, Node shaft, Node swash, ref Vector3 force, ref Vector3 torque)
    {
        float d = step.Direction;
        float ahead = Vector3.Dot(hinge.Forward, swash.Forward), aside = Vector3.Dot(hinge.Forward, -swash.Right);
        span.Angles.z = (ahead * step.Pitch * -b.CyclicTravel + aside * step.Roll * b.CyclicTravel + step.Collective * b.CollectiveTravel) * d;

        Vector3 hingeRight = hinge.Right, along = span.Forward, side = hingeRight * d, flapUp = Vector3.Cross(along, hingeRight);
        float flapCos = MathF.Cos(MathF.Abs(b.FlapAngle)), moment = 0, share = b.Length / (b.FullLength * step.Samples);
        Vector3 sum = default, sumTorque = default;
        for (int i = 0; i < step.Samples; i++)
        {
            float reach = b.Length * (i + 1) * share;
            Vector3 point = hinge.Position + along * reach;
            var twisted = new Node { Parent = span, Angles = new Vector3(-b.Washout * (1 - reach / b.FullLength), 90 * d, 0) };
            float speed = step.AngularSpeed * (reach + b.HubRadius) * flapCos;
            Vector3 v = speed * side - step.Air + step.Velocity + Vector3.Cross(step.Spin, point - step.CentreOfMass) + reach * b.FlapSpeed * flapUp;

            var tip = new Node { Parent = span, Angles = new Vector3(0, 90 * d, 0) };
            Vector3 square = Vector3.Cross(v, -tip.Right).normalized, local = Quaternion.Inverse(twisted.Turn) * v;
            float angle = MathF.Atan2(local.y, local.z) * 57.29578f, lift = angle * step.Lift;
            if (MathF.Abs(angle) > step.StallAngle)
                lift = Mathf.SmoothStep(lift, MathF.Sin(2 * angle * Mathf.Deg2Rad) * (step.Lift * step.StallAngle), (MathF.Abs(angle) - step.StallAngle) * 0.1f);
            float drag = step.DragBase + (0f - MathF.Cos(2 * angle * Mathf.Deg2Rad)) * step.DragExponent + step.DragExponent;
            Vector3 f = drag * Vector3.Dot(v, v) * -v.normalized + lift * Vector3.Dot(v, v) * square;
            f += b.FullMass * share * -9.81f * Vector3.up;
            f += b.FullMass * share * (speed * speed) / (reach + b.HubRadius) * hinge.Forward;
            moment += Vector3.Dot(f, flapUp) * reach;
            sum += f;
            sumTorque += Vector3.Cross(f, shaft.Position - point);
        }
        sum *= step.Density;
        moment /= b.Stiffness;
        float spring = b.FlapAngle < 0 ? b.SpringDown : b.SpringUp;
        if (MathF.Abs(b.FlapAngle) > 0.5f) spring *= 5;
        moment += spring * -b.FlapAngle;
        moment += -b.FlapSpeed * b.Damping;
        b.FlapSpeed += step.DeltaTime * moment / b.Inertia;
        b.FlapAngle += step.DeltaTime * b.FlapSpeed;
        float held = moment / (b.Length * 0.7f);
        sum -= held * flapUp;
        Vector3 end = span.Position + along * b.TipDistance;
        sumTorque -= Vector3.Cross(held * flapUp, (shaft.Position - end) * 0.7f);
        span.Angles.x = -b.FlapAngle * 57.29578f;
        force += sum;
        torque += sumTorque;
    }

    private static void Time()
    {
        var step = new RotorStep { Hub = Quaternion.Euler(new Vector3(3, 4, 5)), Direction = 1, Parts = 4, Samples = 3, Density = 1, Lift = 0.1f, StallAngle = 12, DragBase = 0.01f, DragExponent = 0.1f, AngularSpeed = 30, DeltaTime = 1f / 240 };
        var blades = new RotorBlade[4];
        for (int i = 0; i < 4; i++)
            blades[i] = new RotorBlade { HingeRight = new Vector3(1, 0, 0), HingeForward = new Vector3(0, 0, 1), ParentRight = new Vector3(1, 0, 0), ParentUp = Vector3.up, ParentForward = new Vector3(0, 0, 1), Length = 6, FullLength = 6, FullMass = 50, Inertia = 600, SpringUp = 5e4f, SpringDown = 5e4f, Damping = 5e3f, HubRadius = 0.4f, Stiffness = 1, TipDistance = 6 };
        const int Runs = 20000;
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < Runs; i++) RotorMath.Run(step, blades, 4, out _, out _, out _);
        Console.WriteLine($"{clock.Elapsed.TotalMilliseconds * 1000 / Runs:F1} microseconds for a rotor of 4 blades");
    }
}
