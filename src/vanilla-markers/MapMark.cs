using System;

namespace VanillaMarkers;

/// <summary>
/// A symbol or outline made ready for the busy map, where roads and fields run behind it. The map tints a picture in the
/// colour of the side: what is white here takes that colour, and what is dark stays dark. Lists have a plain ground and
/// show the symbol without this.
/// </summary>
internal static class MapMark
{
    /// <summary>How many times larger than the game's marks these are, so that they can be told apart on the minimap.</summary>
    internal const float BoxSize = 1.75f, OutlineSize = 1.35f;

    private const float Dark = 12f, Edge = 0.05f, Corner = 0.14f, SymbolInBox = 0.75f, OutlineInCell = 0.86f, Halo = 0.06f;

    /// <summary>A filled box with a dark rim, and the symbol cut out of it in dark. All arrays are square, by rows.</summary>
    internal static void Box(byte[] symbol, int size, out byte[] shade, out byte[] alpha)
    {
        shade = new byte[size * size];
        alpha = new byte[size * size];
        float[] small = Shrink(symbol, size, SymbolInBox);
        for (int i = 0; i < shade.Length; i++)
        {
            float x = i % size + 0.5f, y = i / size + 0.5f;
            float side = Inside(x, y, size, Edge * size, (Corner - Edge) * size) * (1f - small[i]);
            shade[i] = ToByte(Dark + (255f - Dark) * side);
            alpha[i] = ToByte(255f * Inside(x, y, size, 0f, Corner * size));
        }
    }

    /// <summary>The outline of an aircraft with a dark rim around it.</summary>
    internal static void Rim(byte[] outline, int size, out byte[] shade, out byte[] alpha)
    {
        shade = new byte[size * size];
        alpha = new byte[size * size];
        float[] small = Shrink(outline, size, OutlineInCell), distance = Distance(small, size);
        for (int i = 0; i < shade.Length; i++)
        {
            float rim = Clamp(Halo * size + 0.5f - distance[i]);
            float all = small[i] + rim * (1f - small[i]);
            shade[i] = all <= 0f ? (byte)Dark : ToByte((255f * small[i] + Dark * rim * (1f - small[i])) / all);
            alpha[i] = ToByte(255f * all);
        }
    }

    /// <summary>1 inside a box with round corners that starts this far from the edge of the picture, 0 outside, with a soft edge.</summary>
    private static float Inside(float x, float y, int size, float margin, float corner)
    {
        float half = size / 2f, reach = half - margin - corner;
        float dx = Math.Max(Math.Abs(x - half) - reach, 0f), dy = Math.Max(Math.Abs(y - half) - reach, 0f);
        return Clamp(corner - (float)Math.Sqrt(dx * dx + dy * dy) + 0.5f);
    }

    /// <summary>The picture at a share of its size, in the middle, from 0 to 1.</summary>
    private static float[] Shrink(byte[] picture, int size, float share)
    {
        const int Samples = 3;
        var small = new float[size * size];
        float half = size / 2f;
        for (int i = 0; i < small.Length; i++)
        {
            float sum = 0f;
            for (int s = 0; s < Samples * Samples; s++)
            {
                float x = i % size + (s % Samples + 0.5f) / Samples, y = i / size + (s / Samples + 0.5f) / Samples;
                int fromX = (int)Math.Floor((x - half) / share + half), fromY = (int)Math.Floor((y - half) / share + half);
                if (fromX >= 0 && fromY >= 0 && fromX < size && fromY < size) sum += picture[fromY * size + fromX];
            }
            small[i] = sum / (255f * Samples * Samples);
        }
        return small;
    }

    /// <summary>Roughly how many points each point is away from the shape: one sweep down and one up.</summary>
    private static float[] Distance(float[] shape, int size)
    {
        const float Diagonal = 1.4142f;
        var distance = new float[shape.Length];
        for (int i = 0; i < shape.Length; i++) distance[i] = shape[i] >= 0.5f ? 0f : 2f * size;
        for (int sweep = 1; sweep >= -1; sweep -= 2)
        {
            for (int n = 0; n < shape.Length; n++)
            {
                int i = sweep > 0 ? n : shape.Length - 1 - n;
                Step(i, -sweep, 0, 1f);
                Step(i, 0, -sweep, 1f);
                Step(i, -sweep, -sweep, Diagonal);
                Step(i, sweep, -sweep, Diagonal);
            }
        }
        return distance;

        void Step(int i, int dx, int dy, float length)
        {
            int x = i % size + dx, y = i / size + dy;
            if (x >= 0 && y >= 0 && x < size && y < size) distance[i] = Math.Min(distance[i], distance[y * size + x] + length);
        }
    }

    private static float Clamp(float value) => Math.Max(0f, Math.Min(1f, value));

    private static byte ToByte(float value) => (byte)Math.Round(value);
}
