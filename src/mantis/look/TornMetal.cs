using System;
using System.Numerics;

namespace Mantis.Look;

/// <summary>The picture of what one sees inside a broken end: bare frames and stringers under soot. It repeats.</summary>
internal static class TornMetal
{
    internal const int Size = 128;

    internal static Vector3[] Picture()
    {
        var picture = new Vector3[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                Vector3 colour = new Vector3(0.21f, 0.205f, 0.18f);
                float rib = Off(u * 3f), stringer = Off(v * 5f);
                if (rib < 0.07f) colour *= 1.7f;
                else if (rib < 0.11f) colour *= 0.35f;
                else if (stringer < 0.06f) colour *= 1.35f;
                float soot = 0f;
                for (int size = 4; size <= 32; size *= 2) soot += Cloud(u, v, size) * 2f / size;
                picture[y * Size + x] = colour * Math.Clamp(1.25f - 1.1f * soot, 0.12f, 1f);
            }
        return picture;
    }

    /// <summary>Random spots of this many to the side, smooth between them, that repeat with the picture.</summary>
    private static float Cloud(float u, float v, int size)
    {
        float x = u * size, y = v * size;
        int i = (int)x, j = (int)y;
        float One(int a, int b)
        {
            uint mixed = (uint)((a % size) * 73 + (b % size) * 191 + size * 977) * 2654435761u;
            return ((mixed ^ mixed >> 15) * 2246822519u >> 16) / 65535f;
        }
        float a = x - i, b = y - j;
        return (One(i, j) * (1f - a) + One(i + 1, j) * a) * (1f - b) + (One(i, j + 1) * (1f - a) + One(i + 1, j + 1) * a) * b;
    }

    /// <summary>How far from the nearest line.</summary>
    private static float Off(float x) => MathF.Abs(x - MathF.Floor(x) - 0.5f);
}
