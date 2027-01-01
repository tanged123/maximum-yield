using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks.Fq20an;

/// <summary>
/// Paints the closed nose to match any livery. A livery's picture has nothing for it, because the canopy is glass there. So this takes the
/// livery's colours along the joint, where the nose meets the hull, and lets them run on across the nose: each colour field keeps
/// its edge, as camouflage does, and the fields meet where both sides are equally near. Seams and hatches come on top.
/// Nothing in here touches Unity's objects, so it may run in the background. It takes a fraction of a second.
/// </summary>
internal sealed class NoseSheet
{
    /// <summary>How wide and high the finished picture is, and the livery's that it is made from.</summary>
    internal const int Size = 1024;

    /// <summary>The fields are laid out on a coarser grid, and only their edges are drawn at full size.</summary>
    private const int Grid = 128;

    /// <summary>Colours closer than this are one field. A field of fewer places is a stencil or a seam, not camouflage.</summary>
    private const float SameField = 30f;
    private const int SmallestField = 4;

    /// <summary>How soft the edge between two fields is, in shares.</summary>
    private const float Softness = .012f;

    /// <summary>What a tone of 1 is in the file.</summary>
    private const float WholeTone = 128f;

    private readonly Vector2 metres;
    private readonly Joint[] joints;
    private readonly Vector2[] asks;
    private readonly byte[] tones;

    private struct Joint
    {
#pragma warning disable 649 // Read from the file as a whole.
        /// <summary>Where a place at the joint is on our picture and on the livery's.</summary>
        internal Vector2 Ours, Theirs;
#pragma warning restore 649
    }

    internal NoseSheet(Reader file)
    {
        metres = file.One<Vector2>();
        joints = file.Many<Joint>(file.Int());
        asks = file.Many<Vector2>(Grid * Grid);
        tones = file.Many<byte>(Size * Size);
    }

    /// <param name="livery">Size x Size pixels, the lowest row first, as Unity has them.</param>
    internal Color32[] Paint(Color32[] livery)
    {
        Vector3[] colours = ColoursAlongJoint(livery);
        int[] field = Fields(colours, out Vector3[] fields);

        // For each place on the grid: how much of it each field claims, and how far the joint's colours nearby are off their fields'.
        var shares = new float[fields.Length][];
        for (int i = 0; i < fields.Length; i++) shares[i] = new float[Grid * Grid];
        var rest = new Vector3[Grid * Grid];
        Parallel.For(0, Grid, row =>
        {
            var near = new float[joints.Length];
            for (int at = row * Grid; at < (row + 1) * Grid; at++)
            {
                float all = 0f;
                for (int i = 0; i < near.Length; i++)
                {
                    float x = asks[at].x - joints[i].Ours.x * metres.x, y = asks[at].y - joints[i].Ours.y * metres.y;
                    all += near[i] = 1f / (x * x + y * y + 1e-4f);
                }
                for (int i = 0; i < near.Length; i++)
                {
                    float share = near[i] / all;
                    shares[field[i]][at] += share;
                    rest[at] += share * (colours[i] - fields[field[i]]);
                }
            }
        });

        var picture = new Color32[Size * Size];
        Parallel.For(0, Size, y =>
        {
            var here = new float[fields.Length];
            Between(y, out int low, out int high, out float up);
            for (int x = 0; x < Size; x++)
            {
                Between(x, out int left, out int right, out float over);
                int a = low * Grid + left, b = low * Grid + right, c = high * Grid + left, d = high * Grid + right;
                float most = 0f;
                for (int i = 0; i < here.Length; i++)
                {
                    float[] of = shares[i];
                    here[i] = Mathf.Lerp(Mathf.Lerp(of[a], of[b], over), Mathf.Lerp(of[c], of[d], over), up);
                    most = Math.Max(most, here[i]);
                }
                Vector3 colour = Vector3.zero;
                float weight = 0f;
                for (int i = 0; i < here.Length; i++)
                {
                    float w = (here[i] - most) / Softness + 1f;
                    if (w <= 0f) continue;
                    weight += w;
                    colour += w * fields[i];
                }
                colour = colour / weight + Vector3.Lerp(Vector3.Lerp(rest[a], rest[b], over), Vector3.Lerp(rest[c], rest[d], over), up);
                int pixel = y * Size + x;
                colour *= tones[pixel] / WholeTone;
                picture[pixel] = new Color32(Whole(colour.x), Whole(colour.y), Whole(colour.z), byte.MaxValue);
            }
        });
        return picture;
    }

    private static byte Whole(float value) => (byte)Mathf.Clamp(value, 0f, 255f);

    /// <summary>Which two rows or columns of the grid a pixel lies between, and how far it is on the way to the second.</summary>
    private static void Between(int pixel, out int first, out int second, out float way)
    {
        float at = Mathf.Clamp((pixel + .5f) * Grid / Size - .5f, 0f, Grid - 1);
        first = (int)at;
        second = Math.Min(first + 1, Grid - 1);
        way = at - first;
    }

    /// <summary>The livery's colour at each place along the joint. Medians keep seams and stencils out.</summary>
    private Vector3[] ColoursAlongJoint(Color32[] livery)
    {
        var found = new Vector3[joints.Length];
        var around = new Color32[9];
        for (int i = 0; i < found.Length; i++)
        {
            int x = (int)(joints[i].Theirs.x * Size), y = (int)(joints[i].Theirs.y * Size);
            for (int n = 0; n < around.Length; n++)
                around[n] = livery[Mathf.Clamp(y + n / 3 - 1, 0, Size - 1) * Size + Mathf.Clamp(x + n % 3 - 1, 0, Size - 1)];
            found[i] = new Vector3(Median(around.Select(c => (float)c.r)), Median(around.Select(c => (float)c.g)), Median(around.Select(c => (float)c.b)));
        }
        return found.Select((_, i) =>
        {
            Vector3[] three = { found[(i + found.Length - 1) % found.Length], found[i], found[(i + 1) % found.Length] };
            return new Vector3(Median(three.Select(c => c.x)), Median(three.Select(c => c.y)), Median(three.Select(c => c.z)));
        }).ToArray();
    }

    private static float Median(IEnumerable<float> values)
    {
        float[] sorted = values.OrderBy(value => value).ToArray();
        return sorted[sorted.Length / 2];
    }

    /// <summary>Sorts the colours into the livery's fields. Returns each place's field.</summary>
    private static int[] Fields(Vector3[] colours, out Vector3[] fields)
    {
        var sums = new List<Vector3>();
        var counts = new List<int>();
        foreach (Vector3 colour in colours)
        {
            int nearest = Nearest(colour, sums.Select((sum, i) => sum / counts[i]).ToArray());
            if (nearest < 0 || Vector3.Distance(colour, sums[nearest] / counts[nearest]) >= SameField)
            {
                sums.Add(colour);
                counts.Add(1);
                continue;
            }
            sums[nearest] += colour;
            counts[nearest]++;
        }
        // A wild picture may have no field of any size: then its most common colour is one.
        int smallest = Math.Min(SmallestField, counts.Max());
        Vector3[] kept = sums.Select((sum, i) => (mean: sum / counts[i], count: counts[i])).Where(one => one.count >= smallest).Select(one => one.mean).ToArray();
        fields = kept;
        return colours.Select(colour => Nearest(colour, kept)).ToArray();
    }

    private static int Nearest(Vector3 colour, Vector3[] of)
    {
        int nearest = -1;
        for (int i = 0; i < of.Length; i++)
            if (nearest < 0 || (colour - of[i]).sqrMagnitude < (colour - of[nearest]).sqrMagnitude) nearest = i;
        return nearest;
    }
}
