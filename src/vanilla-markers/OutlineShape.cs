using System;

namespace VanillaMarkers;

/// <summary>Turns a picture of any size, on a clear or a black ground, into one shape of a fixed size. Works without Unity.</summary>
internal static class OutlineShape
{
    /// <summary>The longest side takes this share of the picture, as in the symbols.</summary>
    private const float Fill = 60f / 64f;

    /// <summary>The black ground of some pictures isn't quite black. Anything up to this is clear, and from Full on it is solid.</summary>
    private const float Dark = 48f, Full = 204f;

    /// <summary>Some pictures have a barely visible haze around the drawing. A clear ground is clear up to this.</summary>
    private const float Haze = 32f;

    /// <summary>
    /// Takes RGBA bytes and returns how solid each point of the new square picture is, or null if nothing is drawn.
    /// </summary>
    internal static byte[] Fit(byte[] rgba, int width, int height, int size)
    {
        float[] solid = Solid(rgba, width, height);
        if (!Edges(solid, width, height, out int left, out int right, out int bottom, out int top)) return null;

        int wide = right - left + 1, high = top - bottom + 1;
        float longest = Math.Max(wide, high), step = longest / (size * Fill);
        float middleX = (left + right + 1) / 2f, middleY = (bottom + top + 1) / 2f;
        var made = new byte[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float share = Average(solid, width, height, middleX + (x + 0.5f - size / 2f) * step, middleY + (y + 0.5f - size / 2f) * step, step);
                made[y * size + x] = (byte)Math.Round(share * 255f);
            }
        return made;
    }

    /// <summary>The drawing's longest side as a share of the picture's longest side, or 0 if nothing is drawn.</summary>
    internal static float Length(byte[] rgba, int width, int height) =>
        Edges(Solid(rgba, width, height), width, height, out int left, out int right, out int bottom, out int top)
            ? Math.Max(right - left + 1, top - bottom + 1) / (float)Math.Max(width, height) : 0f;

    private static bool Edges(float[] solid, int width, int height, out int left, out int right, out int bottom, out int top)
    {
        left = width; right = -1; bottom = height; top = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (solid[y * width + x] > 0.5f)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    bottom = Math.Min(bottom, y); top = Math.Max(top, y);
                }
        return right >= 0;
    }

    private static float[] Solid(byte[] rgba, int width, int height)
    {
        int last = width * height - 1;
        bool onBlack = Alpha(rgba, 0) && Alpha(rgba, width - 1) && Alpha(rgba, last - width + 1) && Alpha(rgba, last);
        var solid = new float[width * height];
        for (int i = 0; i < solid.Length; i++)
        {
            int p = i * 4;
            float light = Math.Max(rgba[p], Math.Max(rgba[p + 1], rgba[p + 2])) * rgba[p + 3] / 255f;
            solid[i] = onBlack ? Math.Min(1f, Math.Max(0f, (light - Dark) / (Full - Dark))) : Math.Max(0f, (rgba[p + 3] - Haze) / (255f - Haze));
        }
        return solid;
    }

    private static bool Alpha(byte[] rgba, int point) => rgba[point * 4 + 3] >= 128;

    /// <summary>The mean over a square of the old picture as wide as one new point, or between points if that is narrower.</summary>
    private static float Average(float[] solid, int width, int height, float x, float y, float step)
    {
        int samples = Math.Max(1, (int)Math.Ceiling(step));
        float sum = 0f;
        for (int j = 0; j < samples; j++)
            for (int i = 0; i < samples; i++)
                sum += Between(solid, width, height, x + ((i + 0.5f) / samples - 0.5f) * step, y + ((j + 0.5f) / samples - 0.5f) * step);
        return sum / (samples * samples);
    }

    private static float Between(float[] solid, int width, int height, float x, float y)
    {
        x -= 0.5f; y -= 0.5f;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        float right = x - x0, up = y - y0;
        return (At(x0, y0) * (1 - right) + At(x0 + 1, y0) * right) * (1 - up) + (At(x0, y0 + 1) * (1 - right) + At(x0 + 1, y0 + 1) * right) * up;

        float At(int px, int py) => px < 0 || py < 0 || px >= width || py >= height ? 0f : solid[py * width + px];
    }
}
