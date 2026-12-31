using System;
using System.Collections.Generic;

namespace Nightjar;

/// <summary>
/// The fire inside an exhaust: thin layers one behind the other, each as large as the exhaust is there, with its flat top and round
/// lower corners. The KR-67's fire is made of such layers too, in the shape of its own nozzle, and its picture fits each layer once.
/// In metres, with the exhaust's middle at x = 0. Only numbers, so that it can be checked without the game.
/// </summary>
internal static class FireShape
{
    /// <summary>The exhaust from the opening inwards: place along the aircraft, top and bottom.</summary>
    internal static readonly (float Z, float Top, float Bottom)[] Exhaust = { (-6.4f, -.055f, -.39f), (-6f, -.11f, -.41f), (-5.5f, -.19f, -.42f) };

    /// <summary>Half the width at the top. The sides lean in by a tenth towards the bottom.</summary>
    internal const float HalfWidth = .715f;

    private const float Lean = .1f, Radius = .2f, Gap = .012f, First = -5.5f, Last = -6.35f;
    private const int Layers = 12, Arc = 5;

    internal static Model.Shape Make()
    {
        var corners = new List<float>();
        var triangles = new List<ushort>();
        for (int layer = 0; layer < Layers; layer++)
        {
            float z = First + (Last - First) * layer / (Layers - 1);
            (float top, float bottom) = At(z);
            top -= Gap;
            bottom += Gap;
            List<(float X, float Y)> edge = Edge(HalfWidth - Gap, top, bottom);
            float middle = (top + bottom) / 2f, half = (top - bottom) / 2f;
            var centre = (ushort)(corners.Count / Model.Shape.Numbers);
            Add(corners, 0f, middle, z, .5f, .5f);
            foreach ((float x, float y) in edge)
            {
                // The picture's edge follows the exhaust's edge.
                float across = x / HalfWidth, up = (y - middle) / half, most = Math.Max(Math.Abs(across), Math.Abs(up));
                Add(corners, x, y, z, .5f + .47f * across / most, .5f + .47f * up / most);
            }
            for (int i = 0; i < edge.Count; i++)
            {
                triangles.Add(centre);
                triangles.Add((ushort)(centre + 1 + i));
                triangles.Add((ushort)(centre + 1 + (i + 1) % edge.Count));
            }
        }
        return new Model.Shape { Corners = corners.ToArray(), Triangles = triangles.ToArray() };
    }

    /// <summary>Top and bottom of the exhaust here.</summary>
    internal static (float Top, float Bottom) At(float z)
    {
        int i = z < Exhaust[1].Z ? 0 : 1;
        float t = (z - Exhaust[i].Z) / (Exhaust[i + 1].Z - Exhaust[i].Z);
        return (Exhaust[i].Top + (Exhaust[i + 1].Top - Exhaust[i].Top) * t, Exhaust[i].Bottom + (Exhaust[i + 1].Bottom - Exhaust[i].Bottom) * t);
    }

    /// <summary>Clockwise for someone who looks into the exhaust from behind, where x points right: the side that the game draws.</summary>
    private static List<(float X, float Y)> Edge(float wide, float top, float bottom)
    {
        float low = wide * (1f - Lean), round = Math.Min(Radius, (top - bottom) * .8f);
        var right = new List<(float X, float Y)> { (wide, top) };
        for (int i = 0; i <= Arc; i++)
        {
            double turn = Math.PI / 2 * i / Arc;
            float y = bottom + round * (1f - (float)Math.Sin(turn));
            float side = low + (wide - low) * (y - bottom) / (top - bottom);
            right.Add((side - round * (1f - (float)Math.Cos(turn)), y));
        }
        var all = new List<(float X, float Y)> { (0f, top) };
        all.AddRange(right);
        all.Add((0f, bottom));
        for (int i = right.Count - 1; i >= 0; i--) all.Add((-right[i].X, right[i].Y));
        return all;
    }

    private static void Add(List<float> corners, float x, float y, float z, float u, float v) =>
        corners.AddRange(new[] { x, y, z, 0f, 0f, -1f, u, v, 1f, 0f, 0f, -1f });
}
