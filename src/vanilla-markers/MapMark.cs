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
    internal const float SymbolSize = 2.2f, OutlineSize = 1.35f;

    /// <summary>Shares of the picture: the drawing, the dark rim around it, and what is added to each side of an aircraft's lines.</summary>
    private const float Drawing = 0.84f, Halo = 0.07f, Thicker = 0.018f;

    /// <summary>The dark rim and the line of the frame, the symbol in it, and how solid the plate is.</summary>
    private const float FrameRim = 0.03f, FrameLine = 0.065f, SymbolInFrame = 0.78f, Plate = 0.85f;

    /// <summary>The shade of the rim. The clear ground has it too: a smaller copy of the picture mixes neighbouring points,
    /// and a light ground would show as a bright fringe around the rim.</summary>
    private const float Dark = 12f;

    /// <summary>
    /// The outline of an aircraft with a dark rim around it. All arrays are square, by rows. Thin lines get wider, because rotor
    /// blades would be thinner than a point on the screen.
    /// </summary>
    internal static void Rim(byte[] drawing, int size, out byte[] shade, out byte[] alpha)
    {
        shade = new byte[size * size];
        alpha = new byte[size * size];
        float[] shape = Shrink(drawing, size, Drawing), distance = Distance(shape, size);
        float wider = Thicker * size;
        for (int i = 0; i < shade.Length; i++)
        {
            float inside = Math.Max(shape[i], Clamp(wider + 0.5f - distance[i]));
            float all = inside + Clamp(wider + Halo * size + 0.5f - distance[i]) * (1f - inside);
            shade[i] = all <= 0f ? (byte)Dark : ToByte(Dark + (255f - Dark) * inside / all);
            alpha[i] = ToByte(255f * all);
        }
    }

    /// <summary>
    /// The symbol on a dark plate with a thin frame, like the game's own marks on the HUD. The plate hides the roads and lines
    /// behind the symbol, and lets a little of the map through.
    /// </summary>
    internal static void Frame(byte[] symbol, int size, out byte[] shade, out byte[] alpha)
    {
        shade = new byte[size * size];
        alpha = new byte[size * size];
        float[] inner = Shrink(symbol, size, SymbolInFrame);
        for (int i = 0; i < shade.Length; i++)
        {
            float x = i % size + 0.5f, y = i / size + 0.5f;
            float edge = Math.Min(Math.Min(x, size - x), Math.Min(y, size - y)) / size;
            bool frame = edge >= FrameRim && edge < FrameRim + FrameLine;
            float light = frame ? 1f : inner[i];
            shade[i] = ToByte(Dark + (255f - Dark) * light);
            alpha[i] = ToByte(255f * Math.Max(light, edge < FrameRim ? 1f : Plate));
        }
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
