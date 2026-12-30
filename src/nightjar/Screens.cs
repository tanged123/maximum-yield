using System;
using System.Globalization;
using System.IO;

namespace Nightjar;

/// <summary>What the two small screens and the dials show at one moment. Metres, seconds, and shares from 0 to 1.</summary>
internal struct Reading
{
    internal float Mach, Height, Climb, Ground, LeftEngine, RightEngine, Fuel, Heat;
    internal bool Locked, Feet;
}

/// <summary>
/// Draws the two small screens: a plate that never changes, and the values on it. All cockpits share the drawing space, because a
/// player only sits in one at a time. Only numbers, so that it can be checked without the game.
/// </summary>
internal static class Screens
{
    internal const float FeetPerMetre = 3.28084f;

    private const string Signs = "0123456789.+-";
    private const int SignWide = 28, SignHigh = 42, WordWide = 204, WordHigh = 44;

    /// <summary>The graph's edges, its middle line, and how far a line may leave that.</summary>
    private const int GraphLeft = 126, GraphRight = 486, GraphMiddle = 256, GraphHalf = 44;

    /// <summary>How many seconds the graph shows, and the least climb that fills it (m).</summary>
    internal const int Seconds = 60;
    private const float LeastSpan = 200f;

    private static readonly Dot White = new Dot(231, 242, 239, 255), Cyan = new Dot(116, 225, 217, 255), Amber = new Dot(255, 182, 99, 255);

    /// <summary>One dot as the graphics card wants it.</summary>
    internal struct Dot
    {
        internal byte r, g, b, a;

        internal Dot(byte red, byte green, byte blue, byte alpha)
        {
            r = red;
            g = green;
            b = blue;
            a = alpha;
        }
    }

    internal sealed class Page
    {
        internal int Wide, High;

        /// <summary>From the lowest line up, as the graphics card wants it.</summary>
        internal Dot[] Dots;
    }

    private static Page metric, feet, engines, signs;
    private static Page flightNow, engineNow;

    internal static void Prepare(byte[] file)
    {
        using var reader = new BinaryReader(new MemoryStream(file, false));
        metric = Read(reader);
        feet = Read(reader);
        engines = Read(reader);
        signs = Read(reader);
        if (reader.BaseStream.Position != file.Length || signs.High != SignHigh + WordHigh || signs.Wide < 2 * WordWide) throw new InvalidDataException("these are not the screens of this version");
        flightNow = new Page { Wide = metric.Wide, High = metric.High, Dots = new Dot[metric.Dots.Length] };
        engineNow = new Page { Wide = engines.Wide, High = engines.High, Dots = new Dot[engines.Dots.Length] };
    }

    private static Page Read(BinaryReader reader)
    {
        var page = new Page { Wide = reader.ReadUInt16(), High = reader.ReadUInt16() };
        byte[] dots = reader.ReadBytes(page.Wide * page.High * 4);
        if (dots.Length != page.Wide * page.High * 4) throw new InvalidDataException("a screen is cut off");
        page.Dots = new Dot[dots.Length / 4];
        for (int i = 0; i < page.Dots.Length; i++) page.Dots[i] = new Dot(dots[4 * i], dots[4 * i + 1], dots[4 * i + 2], dots[4 * i + 3]);
        return page;
    }

    /// <param name="heights">The height at each of the last seconds, the newest last of those that are known.</param>
    internal static Page Flight(in Reading now, float[] heights, int known)
    {
        Page plate = now.Feet ? feet : metric, page = flightNow;
        Array.Copy(plate.Dots, page.Dots, page.Dots.Length);
        float unit = now.Feet ? FeetPerMetre : 1f;
        Write(page, 190, 38, now.Mach.ToString("0.00", CultureInfo.InvariantCulture));
        Write(page, 462, 38, Whole(now.Height * unit));
        // Feet per minute, in steps that can be read.
        float climb = now.Feet ? MathF.Round(now.Climb * unit * .6f) * 100f : now.Climb;
        Write(page, 190, 140, (climb >= .5f ? "+" : "") + Whole(climb));
        Write(page, 462, 140, Whole(Math.Max(0f, now.Ground) * unit));
        if (known < 2) return page;

        float newest = heights[known - 1], span = LeastSpan;
        for (int i = 0; i < known; i++) span = Math.Max(span, Math.Abs(heights[i] - newest));
        float step = (GraphRight - GraphLeft) / (float)Seconds;
        for (int i = 1; i < known; i++)
        {
            float right = GraphRight - (known - 1 - i) * step;
            Line(page, right - step, At(heights[i - 1]), right, At(heights[i]), 1f, Cyan);
        }
        return page;

        float At(float height) => GraphMiddle - (height - newest) / span * GraphHalf;
    }

    internal static Page Engines(in Reading now)
    {
        Page page = engineNow;
        Array.Copy(engines.Dots, page.Dots, page.Dots.Length);
        foreach ((int middle, float part) in new[] { (97, now.LeftEngine), (409, now.RightEngine) })
        {
            float turn = (-135f + 270f * Share(part)) * MathF.PI / 180f;
            Line(page, middle, 114f, middle + 58f * MathF.Sin(turn), 114f - 58f * MathF.Cos(turn), 2.2f, White);
            Write(page, middle + 34, 187, Whole(100f * Math.Clamp(part, 0f, 9f)));
        }
        Fill(page, 200, 274, (int)(192f * Share(now.Fuel)), 24, now.Fuel < .15f ? Amber : Cyan);
        Write(page, 472, 265, Whole(100f * now.Fuel));
        Stamp(page, now.Locked ? WordWide : 0, SignHigh, WordWide, WordHigh, 286, 352, now.Locked ? Amber : Cyan);
        Fill(page, 200, 450, (int)(286f * Share(now.Heat)), 24, now.Heat > .78f ? Amber : Cyan);
        return page;
    }

    private static float Share(float value) => Math.Clamp(value, 0f, 1f);

    private static string Whole(float value) => ((int)MathF.Round(value)).ToString(CultureInfo.InvariantCulture);

    /// <summary>Writes a value that ends at this edge.</summary>
    private static void Write(Page page, int right, int top, string value)
    {
        int left = right - value.Length * SignWide;
        for (int i = 0; i < value.Length; i++)
        {
            int sign = Signs.IndexOf(value[i]);
            if (sign >= 0) Stamp(page, sign * SignWide, 0, SignWide, SignHigh, left + i * SignWide, top, White);
        }
    }

    /// <summary>Puts a piece of the sheet of signs on the page, in this colour. Places count from the top left.</summary>
    private static void Stamp(Page page, int fromX, int fromY, int wide, int high, int left, int top, Dot ink)
    {
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
                Blend(page, left + x, top + y, ink, signs.Dots[(signs.High - 1 - fromY - y) * signs.Wide + fromX + x].a);
    }

    private static void Fill(Page page, int left, int top, int wide, int high, Dot ink)
    {
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
                Blend(page, left + x, top + y, ink, 255);
    }

    private static void Line(Page page, float x0, float y0, float x1, float y1, float half, Dot ink)
    {
        float dx = x1 - x0, dy = y1 - y0, length = Math.Max(dx * dx + dy * dy, 1e-6f);
        int left = (int)(Math.Min(x0, x1) - half - 1f), right = (int)(Math.Max(x0, x1) + half + 2f);
        int top = (int)(Math.Min(y0, y1) - half - 1f), bottom = (int)(Math.Max(y0, y1) + half + 2f);
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                float t = Share(((x - x0) * dx + (y - y0) * dy) / length), ex = x - x0 - t * dx, ey = y - y0 - t * dy;
                Blend(page, x, y, ink, (int)(255f * Share(half + .5f - MathF.Sqrt(ex * ex + ey * ey))));
            }
    }

    private static void Blend(Page page, int x, int y, Dot ink, int share)
    {
        if (share <= 0 || x < 0 || y < 0 || x >= page.Wide || y >= page.High) return;
        ref Dot dot = ref page.Dots[(page.High - 1 - y) * page.Wide + x];
        dot = new Dot(Mix(dot.r, ink.r), Mix(dot.g, ink.g), Mix(dot.b, ink.b), 255);

        byte Mix(byte from, byte to) => (byte)(from + (to - from) * share / 255);
    }

    /// <summary>
    /// How far the needles of <see cref="Instruments.Needles"/> turn, in degrees, seen from behind the dial. The climb dial goes to
    /// 100 m/s either way, the height dial to 65,000 ft, and the voltmeter to 32 V.
    /// </summary>
    internal static float Turn(int needle, in Reading now)
    {
        float share = needle == 1 ? now.Height * FeetPerMetre / 65000f : (Math.Max(now.LeftEngine, now.RightEngine) > .3f ? 28f : 24f) / 32f;
        return needle == 0 ? -1.35f * Math.Clamp(now.Climb, -100f, 100f) : 135f - 270f * Share(share);
    }
}
