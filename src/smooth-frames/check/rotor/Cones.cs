using System;
using SmoothFrames;
using UnityEngine;

/// <summary>Compares ConeTest with the game's way of asking whether a turret's firing cones allow a direction.</summary>
internal static class Cones
{
    private static readonly Random Random = new Random(11);

    private static float Any(float from, float to) => from + (float)Random.NextDouble() * (to - from);

    private static Vector3 Direction()
    {
        Vector3 v;
        do v = new Vector3(Any(-1, 1), Any(-1, 1), Any(-1, 1)); while (v.magnitude > 1 || v.magnitude < 0.1f);
        return v / v.magnitude;
    }

    public static bool Compare()
    {
        int asked = 0, wrong = 0, yes = 0;
        const int count = 2000000;
        var cones = new ConeTest[3];
        var angles = new float[3];
        for (int n = 0; n < count; n++)
        {
            int used = Random.Next(1, 4);
            for (int i = 0; i < used; i++)
            {
                angles[i] = Random.Next(8) == 0 ? 180 : Any(2, 180);
                cones[i] = new ConeTest(Direction(), angles[i], Random.Next(3) == 0);
            }
            Vector3 to = Direction() * (Random.Next(4) == 0 ? Any(0, 100) : Any(50, 80000));
            // Often right at the edge of the first cone.
            if (Random.Next(4) == 0) to = Turn(cones[0].Forward, Direction(), (angles[0] + Any(-0.1f, 0.1f)) * Mathf.Deg2Rad, 0) * to.magnitude;
            ConeTest.Answer answer = ConeTest.Within(cones, used, to);
            if (answer == ConeTest.Answer.AskTheGame) asked++;
            else if (answer == ConeTest.Answer.Yes != Game(cones, angles, used, to)) wrong++;
            else if (answer == ConeTest.Answer.Yes) yes++;
        }
        Console.WriteLine($"Firing cones: {count} directions, {yes} allowed, {100.0 * asked / count:F1} % left to the game, {wrong} wrong");
        return wrong == 0 && yes > count / 10;
    }

    private static bool Game(ConeTest[] cones, float[] angles, int count, Vector3 target)
    {
        Vector3 nearest = target;
        for (int i = 0; i < count; i++)
        {
            Vector3 allowed = nearest;
            float angle = Angle(nearest, cones[i].Forward);
            if (!cones[i].Exclusion && angle > angles[i]) allowed = Turn(cones[i].Forward, nearest, angles[i] * Mathf.Deg2Rad, 1);
            if (cones[i].Exclusion && angle < angles[i]) allowed = Turn(nearest, cones[i].Forward, -(angles[i] - angle) * Mathf.Deg2Rad, 1);
            if (!Same(nearest, allowed)) nearest = allowed;
        }
        return Same(target, nearest);
    }

    private static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944e-11f;

    private static float Angle(Vector3 a, Vector3 b) =>
        (float)Math.Acos(Math.Max(-1, Math.Min(1, Vector3.Dot(a, b) / (float)Math.Sqrt(a.sqrMagnitude * b.sqrMagnitude)))) * Mathf.Rad2Deg;

    /// <summary>Unity's Vector3.RotateTowards: turned by at most <paramref name="angle"/>, and longer or shorter by at most <paramref name="length"/>.</summary>
    private static Vector3 Turn(Vector3 from, Vector3 to, float angle, float length)
    {
        float a = from.magnitude, b = to.magnitude;
        if (a < 1e-6f || b < 1e-6f) return from;
        float size = a + Math.Max(-length, Math.Min(length, b - a)), between = Angle(from, to) * Mathf.Deg2Rad;
        if (between < 1e-6f) return from / a * size;
        // Away from the target when the angle is negative, but never past the opposite direction.
        float turn = Math.Max(between - (float)Math.PI, Math.Min(between, angle));
        Vector3 axis = to / b - from / a * (float)Math.Cos(between);
        axis /= axis.magnitude;
        return (from / a * (float)Math.Cos(turn) + axis * (float)Math.Sin(turn)) * size;
    }
}
