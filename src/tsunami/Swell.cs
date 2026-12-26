using System;
using UnityEngine;

namespace Tsunami;

/// <summary>
/// One wave running outwards from a blast at sea: how high it is, how far it has come, and how much land has left of it in
/// each direction. Numbers only: <see cref="WaveRunner"/> asks the game for the ground and the units.
/// Heights are metres above the sea, distances metres from the blast.
/// </summary>
internal sealed class Swell
{
    /// <summary>The ring is cut into this many directions; each loses strength over land by itself.</summary>
    internal const int Directions = 192;

    /// <summary>Points from the foot of the front to the end of the back.</summary>
    internal const int Points = 13;

    private const float Speed = 75f;
    private const float Lowest = 2f;

    /// <summary>Where each point sits, in wave lengths behind the front, and its height as a share of the crest.</summary>
    internal static readonly float[] Behind = { 0f, 0.05f, 0.09f, 0.13f, 0.17f, 0.21f, 0.26f, 0.33f, 0.42f, 0.54f, 0.68f, 0.84f, 1f };
    internal static readonly float[] Rise = { -0.15f, 0.12f, 0.42f, 0.76f, 0.95f, 1f, 0.94f, 0.76f, 0.53f, 0.31f, 0.14f, 0.02f, -0.15f };

    private static readonly float[] Sin = new float[Directions + 1], Cos = new float[Directions + 1], Uneven = new float[Directions + 1];

    private readonly float[] strength = new float[Directions];
    private readonly float[] checkedAt = new float[Directions];
    private readonly float birth;
    private int next;

    internal readonly float FirstHeight, Range, Length;

    /// <summary>How far the front has come.</summary>
    internal float Front { get; private set; }

    static Swell()
    {
        for (int i = 0; i <= Directions; i++)
        {
            double a = 2 * Math.PI * (i % Directions) / Directions;
            Sin[i] = (float)Math.Sin(a);
            Cos[i] = (float)Math.Cos(a);
            Uneven[i] = 1f + 0.06f * (float)Math.Sin(5 * a) + 0.05f * (float)Math.Sin(13 * a + 1) + 0.04f * (float)Math.Sin(31 * a + 2);
        }
    }

    /// <param name="kilotons">Yield of the blast.</param>
    /// <param name="heightFactor">The height setting.</param>
    internal Swell(float kilotons, float heightFactor)
    {
        float size = Mathf.Pow(kilotons, 1f / 3f);
        FirstHeight = Mathf.Clamp(11f * size, 8f, 45f) * heightFactor;
        birth = 60f + 40f * size;
        Length = 60f + 7f * FirstHeight;
        Range = Mathf.Clamp(birth * (FirstHeight / 5f) * (FirstHeight / 5f), 1500f, 6000f);
        Front = birth;
        for (int i = 0; i < Directions; i++)
        {
            strength[i] = 1f;
            checkedAt[i] = birth;
        }
    }

    internal bool Over => Front >= Range;

    internal void Advance(float seconds) => Front = Mathf.Min(Range, Front + Speed * seconds);

    /// <summary>Crest height at the front, before land takes its share: falls with distance, rises at birth, sinks away at the end.</summary>
    internal float OpenSeaHeight
    {
        get
        {
            float h = FirstHeight * Mathf.Sqrt(birth / Front);
            float grow = Mathf.Clamp01((Front - birth) / 150f + 0.1f);
            float fade = Mathf.Clamp01((Range - Front) / (0.2f * Range));
            return h * grow * fade;
        }
    }

    /// <summary>Crest height in a direction, given as east and north from the blast.</summary>
    internal float HeightTowards(float east, float north)
    {
        double turn = Math.Atan2(north, east) / (2 * Math.PI);
        int i = (int)Math.Round((turn + 1) * Directions) % Directions;
        return OpenSeaHeight * strength[i] * Uneven[i];
    }

    /// <summary>The direction to look at the ground in next, as a point at the crest.</summary>
    internal int NextProbe(out float east, out float north)
    {
        int i = next;
        next = (next + 1) % Directions;
        float r = Mathf.Max(0f, Front - Behind[5] * Length);
        east = Cos[i] * r;
        north = Sin[i] * r;
        return i;
    }

    /// <summary>Takes in the height of the ground there. The wave gets weaker for every metre it runs over land, quickly where it would have to climb.</summary>
    internal void Ground(int direction, float ground)
    {
        float run = Front - checkedAt[direction];
        checkedAt[direction] = Front;
        if (ground <= 0f || run <= 0f) return;
        float height = OpenSeaHeight * strength[direction];
        strength[direction] *= Mathf.Exp(-run / (ground < height ? 300f : 40f));
        if (OpenSeaHeight * strength[direction] < Lowest * 0.5f) strength[direction] = 0f;
    }

    /// <summary>Writes the ring's points and normals; both arrays hold (Directions + 1) * Points.</summary>
    internal void Shape(Vector3[] points, Vector3[] normals)
    {
        float open = OpenSeaHeight;
        for (int i = 0, n = 0; i <= Directions; i++)
        {
            int d = i % Directions;
            // Neighbours are averaged so that an island doesn't cut a straight-edged slot into the wave.
            float share = 0.5f * strength[d] + 0.25f * (strength[(d + 1) % Directions] + strength[(d + Directions - 1) % Directions]);
            float height = open * share * Uneven[i];
            // Without a wave the ring stays under water.
            float sink = height < Lowest ? (Lowest - height) * 3f : 0f;
            float c = Cos[i], s = Sin[i];
            for (int p = 0; p < Points; p++, n++)
            {
                float r = Mathf.Max(1f, Front - Behind[p] * Length);
                points[n] = new Vector3(c * r, height * Rise[p] - sink - (p == 0 || p == Points - 1 ? 3f : 0f), s * r);
                int a = p == 0 ? 0 : p - 1, b = p == Points - 1 ? p : p + 1;
                float slope = height * (Rise[b] - Rise[a]) / ((Behind[b] - Behind[a]) * Length);
                float scale = 1f / Mathf.Sqrt(1f + slope * slope);
                normals[n] = new Vector3(c * slope * scale, scale, s * slope * scale);
            }
        }
    }
}
