using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndertowModels;

/// <summary>
/// Undertow's weapons have one normal for each flat face, so a round body shows its 36 sides as stripes. This gives every
/// corner the average of the faces round it that lie within an angle of its own, so round shapes look round and edges stay sharp.
/// </summary>
internal static class SmoothNormals
{
    internal const float Angle = 48f;

    /// <summary>One normal for each corner of the triangles. The given normals only tell which side of a face is its front.</summary>
    internal static Vector3[] Of(Vector3[] points, int[] triangles, Vector3[] given)
    {
        int corners = triangles.Length;
        var face = new Vector3[corners / 3];
        var weight = new float[corners];
        var next = new int[corners];                          // the corners in one place, as linked lists
        var first = new Dictionary<(int, int, int), int>(points.Length);
        for (int f = 0; f < face.Length; f++)
        {
            Vector3 a = points[triangles[3 * f]], b = points[triangles[3 * f + 1]], c = points[triangles[3 * f + 2]];
            Vector3 normal = Unit(Cross(b - a, c - a));
            Vector3 front = given[3 * f] + given[3 * f + 1] + given[3 * f + 2];
            face[f] = Dot(normal, front) < 0f ? -1f * normal : normal;
            weight[3 * f] = Corner(b - a, c - a);
            weight[3 * f + 1] = Corner(c - b, a - b);
            weight[3 * f + 2] = Corner(a - c, b - c);
            for (int k = 0; k < 3; k++)
            {
                int corner = 3 * f + k;
                Vector3 p = points[triangles[corner]];
                var place = ((int)Math.Round(p.x * 20000.0), (int)Math.Round(p.y * 20000.0), (int)Math.Round(p.z * 20000.0));
                next[corner] = first.TryGetValue(place, out int other) ? other : -1;
                first[place] = corner;
            }
        }
        var result = new Vector3[corners];
        float limit = (float)Math.Cos(Angle * Math.PI / 180.0);
        foreach (int start in first.Values)
            for (int corner = start; corner >= 0; corner = next[corner])
            {
                Vector3 own = face[corner / 3], sum = default;
                for (int other = start; other >= 0; other = next[other])
                    if (Dot(own, face[other / 3]) > limit) sum += weight[other] * face[other / 3];
                sum = Unit(sum);
                result[corner] = Dot(sum, sum) > .5f ? sum : given[corner];
            }
        return result;
    }

    // Plain arithmetic instead of Unity's own, so that check/ can run it outside the game.
    private static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

    private static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

    private static Vector3 Unit(Vector3 a)
    {
        float length = (float)Math.Sqrt(Dot(a, a));
        return length > 1e-12f ? a / length : default;
    }

    private static float Corner(Vector3 a, Vector3 b)
    {
        float length = (float)Math.Sqrt(Dot(a, a) * Dot(b, b));
        return length > 1e-12f ? (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Dot(a, b) / length))) : 0f;
    }
}
