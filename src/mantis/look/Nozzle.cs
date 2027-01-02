using System;
using System.Collections.Generic;
using System.Numerics;
using Mantis.Family;

namespace Mantis.Look;

/// <summary>
/// The Mantis's new exhaust: a round steel nozzle that narrows to a thin lip, and 1.2 m of engine to look into. The author's was an open
/// tube with a flat disc 30 cm inside. Only numbers, in metres from the Mantis's origin, so that check/rules can look at them too.
/// </summary>
internal static class Nozzle
{
    /// <summary>The engine's axis runs along z at this height. The old tube ended at z -6.28.</summary>
    internal const float Height = 0.18f, Lip = -6.40f, LipRadius = 0.40f;

    /// <summary>The hull is closed here by a lid of this radius, which would hide the inside.</summary>
    internal const float Lid = -5.83f, LidRadius = 0.5f;

    /// <summary>How far behind the lip the hot air starts. At the lip itself its shimmer bent the picture of the rim into a dark, ragged ring.</summary>
    internal const float HazeBehind = 0.7f;

    private const int Lobes = 12, Around = 72;

    // Where each part lies on the picture, from bottom to top.
    private static readonly (float From, float To) Cowl = (0.02f, 0.30f), Wall = (0.34f, 0.60f), Mixer = (0.64f, 0.76f), Cone = (0.80f, 0.88f), Turbine = (0.92f, 0.99f);

    /// <summary>Profiles as radius and z, each in the direction that leaves the side one sees on the left.</summary>
    private static readonly (float R, float Z)[] cowl =
    {
        (0.470f, -5.58f), (0.492f, -5.66f), (0.495f, -5.80f), (0.488f, -5.95f), (0.470f, -6.10f), (0.445f, -6.25f), (0.415f, -6.385f), (0.408f, -6.398f), (LipRadius, Lip)
    };

    private static readonly (float R, float Z)[] wall =
    {
        (LipRadius, Lip), (0.392f, -6.392f), (0.388f, -6.30f), (0.392f, -6.10f), (0.405f, -5.85f), (0.415f, -5.50f), (0.415f, -5.18f)
    };

    private static readonly (float R, float Z)[] cone =
    {
        (0.175f, -5.18f), (0.172f, -5.35f), (0.155f, -5.52f), (0.125f, -5.68f), (0.082f, -5.82f), (0.040f, -5.90f), (0.012f, -5.925f), (0f, -5.927f)
    };

    internal static Sheet Shape()
    {
        var made = new Builder();
        made.Turned(cowl, Cowl);
        made.Turned(wall, Wall);
        made.Lobed();
        made.Turned(cone, Cone);
        made.Turned(new[] { (0.415f, -5.19f), (0.17f, -5.19f) }, Turbine);
        return made.Done();
    }

    /// <summary>The radius of the lobed sheet that mixes cold and hot air, which grows from a ring into waves.</summary>
    private static float Lobed(float angle, float share) => 0.30f - 0.01f * share + 0.075f * share * share * (3f - 2f * share) * MathF.Cos(Lobes * angle);

    private sealed class Builder
    {
        private readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> faces = new List<int>();

        internal void Turned((float R, float Z)[] profile, (float From, float To) picture) =>
            Grid(profile.Length, Around, picture, true, (row, angle) => (profile[row].R, profile[row].Z));

        internal void Lobed()
        {
            const int Rows = 9;
            foreach (bool outside in new[] { true, false })
                Grid(Rows, Lobes * 12, Mixer, outside, (row, angle) => (Nozzle.Lobed(angle, row / (Rows - 1f)), -5.30f - 0.42f * row / (Rows - 1f)));
        }

        /// <summary>A surface around the axis. Rows follow the profile towards the back.</summary>
        private void Grid(int rows, int around, (float From, float To) picture, bool outside, Func<int, float, (float R, float Z)> place)
        {
            int first = at.Count;
            Vector3 At(int row, float angle)
            {
                (float r, float z) = place(row, angle);
                return new Vector3(r * MathF.Cos(angle), Height + r * MathF.Sin(angle), z);
            }
            for (int row = 0; row < rows; row++)
                for (int step = 0; step <= around; step++)
                {
                    float angle = 2f * MathF.PI * step / around, bit = 0.01f;
                    Vector3 along = At(Math.Min(row + 1, rows - 1), angle) - At(Math.Max(row - 1, 0), angle), round = At(row, angle + bit) - At(row, angle - bit);
                    Vector3 out1 = Vector3.Cross(along, round);
                    if (out1.LengthSquared() < 1e-14f) out1 = -Vector3.UnitZ; // the cone's tip
                    Vector3 away = Vector3.Normalize(out1);
                    at.Add(At(row, angle));
                    normal.Add(outside ? away : -away);
                    uv.Add(new Vector2((float)step / around, picture.From + (picture.To - picture.From) * row / (rows - 1f)));
                }
            for (int row = 0; row < rows - 1; row++)
                for (int step = 0; step < around; step++)
                {
                    int low = first + row * (around + 1) + step, over = low + around + 1;
                    Face(low, over, low + 1);
                    Face(low + 1, over, over + 1);
                }
        }

        /// <summary>Turned so that it is seen from where its normals point.</summary>
        private void Face(int a, int b, int c)
        {
            Vector3 facing = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
            if (facing.LengthSquared() < 1e-14f) return;
            faces.AddRange(Vector3.Dot(facing, normal[a] + normal[b] + normal[c]) > 0f ? new[] { a, b, c } : new[] { a, c, b });
        }

        internal Sheet Done()
        {
            var tangent = new Vector4[at.Count];
            Array.Fill(tangent, new Vector4(0f, 0f, 1f, 1f));
            return new Sheet { At = at.ToArray(), Normal = normal.ToArray(), Tangent = tangent, Uv = uv.ToArray(), Faces = new[] { faces.ToArray() } };
        }
    }

    internal const int Width = 512, Rows = 256;

    /// <summary>
    /// The picture on it, row by row from the bottom, with red, green and blue of each point from 0 to 1. The shade inside is painted on, because the
    /// game's light doesn't know how deep it is.
    /// </summary>
    internal static Vector3[] Picture()
    {
        var picture = new Vector3[Width * Rows];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Width; x++)
                picture[y * Width + x] = Colour((x + 0.5f) / Width, (y + 0.5f) / Rows, x * 7919 + y * 104729);
        return picture;
    }

    private static Vector3 Colour(float around, float v, int seed)
    {
        float streak = Grain((int)(around * Width) / 3), dust = Grain(seed);
        if (v < (Cowl.To + Wall.From) / 2f)
        {
            float back = Share(v, Cowl);
            Vector3 steel = Vector3.Lerp(new Vector3(0.36f, 0.365f, 0.37f), new Vector3(0.33f, 0.30f, 0.265f), Smooth(0.35f, 0.8f, back)); // straw coloured by the heat
            steel = Vector3.Lerp(steel, new Vector3(0.20f, 0.20f, 0.225f), Smooth(0.78f, 1f, back));
            steel *= 0.95f + 0.07f * streak + 0.03f * dust;
            if (MathF.Abs(back - 0.42f) < 0.012f || Near(around * 8f, 0.012f) && back < 0.42f) steel *= 0.62f; // seams
            return steel;
        }
        if (v < (Wall.To + Mixer.From) / 2f)
        {
            float deep = Share(v, Wall);
            Vector3 soot = Vector3.Lerp(new Vector3(0.30f, 0.28f, 0.26f), new Vector3(0.12f, 0.11f, 0.10f), Smooth(0f, 0.75f, deep));
            return soot * (Near(deep * 5f, 0.05f) ? 0.7f : 0.92f + 0.12f * streak);
        }
        if (v < (Mixer.To + Cone.From) / 2f)
        {
            float back = Share(v, Mixer), crest = 0.5f + 0.5f * MathF.Cos(2f * MathF.PI * Lobes * around);
            return Vector3.Lerp(new Vector3(0.13f, 0.12f, 0.11f), new Vector3(0.46f, 0.41f, 0.36f), back * (0.45f + 0.55f * crest)) * (0.92f + 0.12f * dust);
        }
        if (v < (Cone.To + Turbine.From) / 2f)
            return Vector3.Lerp(new Vector3(0.13f, 0.12f, 0.11f), new Vector3(0.44f, 0.39f, 0.34f), Share(v, Cone)) * (0.92f + 0.12f * streak);
        float blade = Fraction(around * 36f);
        return new Vector3(0.24f, 0.215f, 0.195f) * (blade < 0.3f ? 0.15f : 0.5f + 0.5f * blade);
    }

    private static float Share(float v, (float From, float To) part) => Math.Clamp((v - part.From) / (part.To - part.From), 0f, 1f);

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Fraction(float x) => x - MathF.Floor(x);

    private static bool Near(float x, float width) => MathF.Abs(x - MathF.Round(x)) < width;

    private static float Grain(int seed)
    {
        uint mixed = (uint)seed * 2654435761u;
        mixed ^= mixed >> 15;
        return (mixed * 2246822519u >> 16) / 65535f;
    }
}
