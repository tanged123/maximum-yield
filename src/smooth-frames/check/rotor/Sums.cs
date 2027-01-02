using System;
using SmoothFrames;
using UnityEngine;

/// <summary>Compares ForceSum's one push with what all the single forces do to a body, worked out with more digits.</summary>
internal static class Sums
{
    private static readonly Random Random = new Random(13);

    private static Vector3 Any(float size) => new Vector3(Next(size), Next(size), Next(size));
    private static float Next(float size) => ((float)Random.NextDouble() * 2 - 1) * size;

    public static bool Compare()
    {
        double worst = 0;
        for (int plane = 0; plane < 2000; plane++)
        {
            // As far from the map's origin as the game lets a plane get before it moves the origin, and farther.
            Vector3 centre = Any(plane % 2 == 0 ? 1000 : 50000);
            var sum = new ForceSum(centre);
            double fx = 0, fy = 0, fz = 0, tx = 0, ty = 0, tz = 0, size = 0;
            for (int part = 0; part < 60; part++)
            {
                Vector3 force = Any(200000), at = centre + Any(25);
                sum.Add(force, at);
                double x = (double)at.x - centre.x, y = (double)at.y - centre.y, z = (double)at.z - centre.z;
                fx += force.x; fy += force.y; fz += force.z;
                tx += y * force.z - z * force.y; ty += z * force.x - x * force.z; tz += x * force.y - y * force.x;
                size += force.magnitude;
            }
            double off = Math.Abs(fx - sum.Force.x) + Math.Abs(fy - sum.Force.y) + Math.Abs(fz - sum.Force.z)
                + (Math.Abs(tx - sum.Torque.x) + Math.Abs(ty - sum.Torque.y) + Math.Abs(tz - sum.Torque.z)) / 25;
            worst = Math.Max(worst, off / size);
        }
        bool refuses = !ForceSum.CanAdd(new Vector3(float.NaN, 0, 0)) && !ForceSum.CanAdd(new Vector3(0, float.PositiveInfinity, 0)) && ForceSum.CanAdd(Any(1000));
        Console.WriteLine($"One push per plane: 2000 planes of 60 parts, at most {worst:E1} of the forces off");
        return worst < 1e-6 && refuses;
    }
}
