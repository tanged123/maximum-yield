using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Looks.F4j;

/// <summary>
/// The F-4J's nose, bent from the F-4E's: shorter and rounder, and without the cannon's bulge below it. All numbers are metres from the
/// middle of the F-4E's model, with y up and z ahead.
/// </summary>
internal static class Nose
{
    /// <summary>Where the change begins, where the F-4E's radome ends, and where the F-4J's does. The pitot in front of it goes into the tip.</summary>
    internal const float Begin = 5.75f, OldEnd = 9.45f, NewEnd = 8.62f;

    /// <summary>It goes over from the old outline to the new one within this length.</summary>
    private const float Blend = .75f;

    private static readonly (float At, float Value)[]
        radius = { (5.75f, .64f), (6.2f, .625f), (6.7f, .60f), (7.2f, .55f), (7.6f, .475f), (8.0f, .365f), (8.3f, .262f), (8.457f, .185f), (8.5f, .155f), (8.58f, .082f), (8.62f, 0f) },
        middle = { (5.75f, .28f), (6.4f, .16f), (7.2f, .06f), (8.62f, -.03f) },
        taller = { (5.75f, 1f), (6.2f, 1f), (6.7f, 1.02f), (7.2f, 1f), (8.62f, 1f) },
        oldMiddle = { (5.75f, .3f), (7.2f, .06f), (9f, .007f), (9.25f, -.015f), (9.41f, -.04f), (9.75f, -.078f), (10.06f, -.11f) },
        oldRadius = { (5.75f, .6f), (8.3f, .48f), (9.45f, .05f) };

    private static float Curve((float At, float Value)[] points, float z)
    {
        if (z <= points[0].At) return points[0].Value;
        for (int i = 1; i < points.Length; i++)
            if (z <= points[i].At) return Mathf.Lerp(points[i - 1].Value, points[i].Value, (z - points[i - 1].At) / (points[i].At - points[i - 1].At));
        return points[points.Length - 1].Value;
    }

    /// <summary>Whether this point belongs to the nose. The windscreen's frame and the intakes don't.</summary>
    internal static bool Has(Vector3 point) => point.z > Begin && Mathf.Abs(point.x) < .75f && !(point.y > .95f && point.z < 6.3f);

    internal static float Ahead(float z) => Mathf.Min(Begin + (z - Begin) * (NewEnd - Begin) / (OldEnd - Begin), NewEnd);

    internal static Vector3 Bend(Vector3 point)
    {
        if (!Has(point)) return point;
        float z = Ahead(point.z), up = point.y - Curve(oldMiddle, point.z), out_ = Mathf.Sqrt(point.x * point.x + up * up);
        // What is inside goes with it, smaller.
        if (point.z < 9f && out_ < .55f * Curve(oldRadius, point.z)) return new Vector3(point.x * .8f, Mathf.Lerp(.28f, -.03f, (z - Begin) / (NewEnd - Begin)) + up * .55f, z);
        float round = Curve(radius, z), angle = Mathf.Atan2(up, point.x), share = Mathf.Clamp01((point.z - Begin) / Blend);
        var target = new Vector3(round * Mathf.Cos(angle), Curve(middle, z) + round * 1.03f * Curve(taller, z) * Mathf.Sin(angle), z);
        return Vector3.Lerp(new Vector3(point.x, point.y, z), target, share * share * (3f - 2f * share));
    }

    /// <summary>The normals of the bent surface at each place, over all pieces of the nose, so that no seam shows between them.</summary>
    internal static Dictionary<Vector3Int, Vector3> Normals(IEnumerable<(Vector3[] Points, int[] Corners)> pieces)
    {
        var sums = new Dictionary<Vector3Int, Vector3>();
        foreach ((Vector3[] points, int[] corners) in pieces)
        {
            Vector3Int[] places = System.Array.ConvertAll(points, Place);
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = points[corners[i]], face = Vector3.Cross(points[corners[i + 1]] - a, points[corners[i + 2]] - a);
                for (int k = 0; k < 3; k++)
                {
                    sums.TryGetValue(places[corners[i + k]], out Vector3 sum);
                    sums[places[corners[i + k]]] = sum + face;
                }
            }
        }
        foreach (Vector3Int place in sums.Keys.ToArray()) sums[place] = sums[place].normalized;
        return sums;
    }

    internal static Vector3Int Place(Vector3 point) => new Vector3Int(Mathf.RoundToInt(point.x * 10000f), Mathf.RoundToInt(point.y * 10000f), Mathf.RoundToInt(point.z * 10000f));
}
