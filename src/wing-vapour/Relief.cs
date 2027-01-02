using System;
using System.Collections.Generic;

namespace WingVapour;

/// <summary>
/// The drawn shape of one aircraft as plain triangles, to be felt from above for <see cref="Layout"/>. No Unity in here: it runs beside the
/// game on a thread of its own, and check/rules runs it on a GitHub machine.
/// </summary>
internal sealed class Relief
{
    /// <summary>Surfaces steeper than this (1 is level) are left out, so that fins don't count as the top of a wing.</summary>
    private const float Level = .5f;

    /// <summary>Where a slice from front to back cuts a triangle.</summary>
    private readonly struct Cut
    {
        internal readonly float Front, FrontHeight, Back, BackHeight;
        internal readonly int Part;
        internal Cut(float front, float frontHeight, float back, float backHeight, int part)
        {
            Front = front; FrontHeight = frontHeight; Back = back; BackHeight = backHeight; Part = part;
        }
    }

    private readonly List<(float[] points, int part)> shapes = new();
    private readonly List<Cut> slice = new();
    private float sliced = float.NaN;

    internal float HalfSpan { get; private set; }
    internal float Front { get; private set; } = float.MinValue;
    internal float Back { get; private set; } = float.MaxValue;

    /// <summary>
    /// Adds the triangles of one piece: <paramref name="points"/> holds x, y, z of each corner in metres from the aircraft's origin,
    /// <paramref name="corners"/> three numbers of points for each triangle.
    /// </summary>
    internal void Add(float[] points, int[] corners, int part)
    {
        var level = new List<float>();
        for (int i = 0; i + 2 < corners.Length; i += 3)
        {
            int a = 3 * corners[i], b = 3 * corners[i + 1], c = 3 * corners[i + 2];
            float ux = points[b] - points[a], uy = points[b + 1] - points[a + 1], uz = points[b + 2] - points[a + 2];
            float vx = points[c] - points[a], vy = points[c + 1] - points[a + 1], vz = points[c + 2] - points[a + 2];
            float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            float size = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (!(size > 1e-9f) || Math.Abs(ny) < Level * size) continue;
            foreach (int p in new[] { a, b, c })
            {
                float x = points[p], z = points[p + 2];
                HalfSpan = Math.Max(HalfSpan, Math.Abs(x));
                Front = Math.Max(Front, z);
                Back = Math.Min(Back, z);
                level.Add(x);
                level.Add(points[p + 1]);
                level.Add(z);
            }
        }
        if (level.Count > 0) shapes.Add((level.ToArray(), part));
    }

    /// <summary>The topmost surface under a point.</summary>
    internal Layout.Touch Feel(float x, float z)
    {
        if (x != sliced) Slice(x);
        var best = Layout.Touch.Nothing;
        foreach (Cut cut in slice)
        {
            if (z > cut.Front || z < cut.Back) continue;
            float deep = cut.Front - cut.Back;
            float height = deep < 1e-5f ? Math.Max(cut.FrontHeight, cut.BackHeight)
                : cut.FrontHeight + (cut.BackHeight - cut.FrontHeight) * (cut.Front - z) / deep;
            if (best.Part < 0 || height > best.Height) best = new Layout.Touch(height, cut.Part);
        }
        return best;
    }

    /// <summary>A number of two bytes, as some shapes are stored.</summary>
    internal static float Half(ushort bits)
    {
        int exponent = bits >> 10 & 31, rest = bits & 1023;
        float size = exponent == 0 ? rest / 1024f / 16384f : (1f + rest / 1024f) * (float)Math.Pow(2, exponent - 15);
        return (bits & 32768) == 0 ? size : -size;
    }

    private void Slice(float x)
    {
        sliced = x;
        slice.Clear();
        foreach ((float[] points, int part) in shapes)
            for (int t = 0; t < points.Length; t += 9)
            {
                float az = 0f, ay = 0f, bz = 0f, by = 0f;
                int found = 0;
                for (int side = 0; side < 3 && found < 2; side++)
                {
                    int p = t + 3 * side, q = t + 3 * ((side + 1) % 3);
                    float from = points[p] - x, to = points[q] - x;
                    if (from < 0f == to < 0f) continue;
                    float share = from / (from - to);
                    float y = points[p + 1] + share * (points[q + 1] - points[p + 1]);
                    float z = points[p + 2] + share * (points[q + 2] - points[p + 2]);
                    if (found++ == 0) { az = z; ay = y; } else { bz = z; by = y; }
                }
                if (found == 2) slice.Add(az > bz ? new Cut(az, ay, bz, by, part) : new Cut(bz, by, az, ay, part));
            }
    }
}
