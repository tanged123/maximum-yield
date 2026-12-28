using System;
using System.Collections.Generic;
using System.Linq;

namespace AceTiers
{
    /// <summary>
    /// The paint of a jet whose livery NO Aces High makes up. The mod picks a camouflage by chance, with no regard to the
    /// squadron's emblem, and paints its fin tips and bands in the bare team colour. This keeps the mod's camouflages, but only
    /// lets a squadron wear one that goes with its patch, and takes the other colours from the patch's threads. Uses nothing of Unity.
    /// </summary>
    internal sealed class JetColours
    {
        internal Thread Base, Belly, Accent, Accent2;
        internal Thread[] Camouflage = new Thread[0];

        /// <summary>How much of the squadron's hue is mixed into the darkest tone of a camouflage, and into all other plain paint.</summary>
        private const float Dark = 0.15f, Plain = 0.06f;
        /// <summary>The same for paint that the mod already meant to be in the squadron's colour. The thread's hue is the fainter one,
        /// and a whole jet in a bright colour looks like a toy, so it gets deeper as well.</summary>
        private const float Bold = 0.75f, Deeper = 0.25f;
        /// <summary>Paints whose hues are farther apart than this, in degrees, clash, unless one of them is nearly grey.</summary>
        private const float Clash = 60f;
        /// <summary>Two paints have to differ this much in lightness to be told apart from a distance.</summary>
        private const float Apart = 0.15f;

        /// <param name="quiet">The livery is meant to be hard to see, so its markings are, too.</param>
        /// <param name="camouflages">All camouflages of the mod.</param>
        /// <param name="seed">Picks one of them when the livery's own clashes with the patch. The same squadron always gets the same.</param>
        internal void Match(PatchThreads patch, bool quiet, IReadOnlyList<Thread[]> camouflages, int seed)
        {
            Thread hue = patch.Hue;
            bool bold = Camouflage.Any(Strong);
            if (Camouflage.Length > 0 && !bold && !Suits(Camouflage, hue))
            {
                Thread[][] others = camouflages.Where(c => c.Length >= Camouflage.Length && Suits(c, hue)).ToArray();
                if (others.Length > 0) Camouflage = others[(seed & int.MaxValue) % others.Length].Take(Camouflage.Length).ToArray();
            }
            Belly = Mixed(Belly, hue, Plain);
            Base = Mixed(Base, hue, Plain);
            if (Camouflage.Length > 0)
            {
                float darkest = Camouflage.Min(c => c.Light);
                Camouflage = Camouflage.Select(c => Mixed(c, hue, c.Light == darkest ? Dark : Plain)).ToArray();
                Base = Camouflage[0];
            }
            // Fins and bands say whose jet it is, so they are never without colour.
            Accent = Clear(Hues(patch), Base);
            Accent2 = Clear(new[] { patch.Letters, patch.Band }, Accent);
            if (!quiet) return;
            Accent = Accent.To(Base, 0.5f);
            Accent2 = Accent2.To(Base, 0.5f);
        }

        /// <summary>The squadron's colour as paint, the deep tones first: bright ones look like plastic on a large surface.</summary>
        internal static Thread[] Hues(PatchThreads patch) => new[] { 0.35f, 0.55f, 0.75f, 0.15f }.Select(part => patch.Hue.To(Black, part))
            .Concat(new[] { patch.Hue, patch.Hue.To(patch.Letters, 0.4f) }).ToArray();

        private static readonly Thread Black = new Thread(0.03f, 0.03f, 0.05f);

        /// <summary>Strong colours come only from the squadron's own. The mod's camouflages are all duller.</summary>
        private static bool Strong(Thread colour) => Colourfulness(colour) > 0.5f && Math.Max(colour.R, Math.Max(colour.G, colour.B)) > 0.5f;

        private static bool Suits(Thread[] camouflage, Thread hue)
        {
            float angle = Angle(hue);
            return camouflage.All(c =>
            {
                float between = Math.Abs(Angle(c) - angle);
                return Colourfulness(c) < 0.25f || Math.Min(between, 360f - between) <= Clash;
            });
        }

        private static Thread Mixed(Thread colour, Thread hue, float part)
        {
            float scale = colour.Light / Math.Max(0.05f, hue.Light);
            var full = new Thread(Math.Min(1f, hue.R * scale), Math.Min(1f, hue.G * scale), Math.Min(1f, hue.B * scale));
            return Strong(colour) ? colour.To(full, Bold).To(Black, Deeper) : colour.To(full, part);
        }

        /// <summary>From 0 for grey to 1 for a pure colour.</summary>
        private static float Colourfulness(Thread colour)
        {
            float most = Math.Max(colour.R, Math.Max(colour.G, colour.B)), least = Math.Min(colour.R, Math.Min(colour.G, colour.B));
            return (most - least) / Math.Max(0.01f, most);
        }

        /// <summary>The place on the colour wheel, in degrees.</summary>
        private static float Angle(Thread colour) =>
            (float)(Math.Atan2(Math.Sqrt(3) * (colour.G - colour.B), 2 * colour.R - colour.G - colour.B) * 180 / Math.PI);

        /// <summary>The first of these paints that stands out from the ground, or else the one that does most.</summary>
        internal static Thread Clear(IEnumerable<Thread> paints, Thread ground, float apart = Apart)
        {
            Thread[] all = paints.ToArray();
            foreach (Thread paint in all)
                if (Math.Abs(paint.Light - ground.Light) >= apart) return paint;
            return all.OrderByDescending(paint => Math.Abs(paint.Light - ground.Light)).First();
        }
    }

    /// <summary>
    /// The squadron's figure as it is painted on a jet: without the patch's cloth, border and name, in paint that stands out from
    /// what is under it, a little faded and chipped.
    /// </summary>
    internal static class Marking
    {
        private const float Faded = 0.1f, Chipped = 0.2f;

        /// <summary>
        /// The colours of the figure, its second colour and the line round it. One of the first two is always the squadron's, unless
        /// the ground already is. The line keeps the figure whole where it crosses two tones of a camouflage or a painted rudder.
        /// </summary>
        internal static (Thread Figure, Thread Second, Thread Line) On(Thread ground, PatchThreads patch)
        {
            var light = patch.Letters;
            var dark = patch.Band;
            Thread[] hues = JetColours.Hues(patch);
            // On light paint the figure is in the squadron's colour with light parts, on dark paint or on that colour the other way round.
            bool dim = ground.Light < 0.42f;
            Thread figure = dim ? light : JetColours.Clear(new[] { 0.35f, 0.55f, 0.7f }.Select(part => patch.Hue.To(dark, part)), ground, 0.25f);
            Thread second = dim ? hues.OrderByDescending(hue => Math.Min(0.2f, Math.Abs(hue.Light - light.Light)) + Math.Min(0.2f, Math.Abs(hue.Light - ground.Light))).First() : light;
            return (figure.To(ground, Faded), second.To(ground, Faded), dim ? dark : light.To(ground, Faded));
        }

        /// <param name="figure">How much of each pixel the figure covers, from 0 to 1; second the same for its second colour.</param>
        /// <returns>Red, green, blue and alpha for every pixel, in the order of the figure's.</returns>
        internal static byte[] Paint(float[] figure, float[] second, int size, Thread ground, PatchThreads patch)
        {
            var (main, other, line) = On(ground, patch);
            float[] around = Spread(figure, second, size, size / 85);
            var pixels = new byte[figure.Length * 4];
            for (int i = 0; i < figure.Length; i++)
            {
                float cover = Math.Min(1f, figure[i] + second[i]);
                Thread paint = main.To(other, second[i] / Math.Max(0.001f, figure[i] + second[i]));
                paint = line.To(paint, cover);
                cover = Math.Max(cover, around[i]);
                float x = i % size * 512f / size, y = i / size * 512f / size;
                // Paint chips off in small flakes, more in some places than in others.
                if (Noise(x / 5f, y / 5f) * 0.6f + Noise(x / 60f, y / 60f) * 0.4f > 1f - Chipped) cover = 0f;
                float worn = 1f - 0.08f * Noise(x / 24f, y / 24f);
                pixels[i * 4] = Byte(paint.R * worn);
                pixels[i * 4 + 1] = Byte(paint.G * worn);
                pixels[i * 4 + 2] = Byte(paint.B * worn);
                pixels[i * 4 + 3] = Byte(cover);
            }
            return pixels;
        }

        /// <summary>The figure's cover, grown by this many pixels all round.</summary>
        private static float[] Spread(float[] figure, float[] second, int size, int far)
        {
            var grown = new float[figure.Length];
            for (int i = 0; i < figure.Length; i++)
            {
                float cover = Math.Min(1f, figure[i] + second[i]);
                if (cover <= 0f) continue;
                int across = i % size, down = i / size;
                for (int y = Math.Max(0, down - far - 1); y <= Math.Min(size - 1, down + far + 1); y++)
                    for (int x = Math.Max(0, across - far - 1); x <= Math.Min(size - 1, across + far + 1); x++)
                    {
                        float reach = far + 1 - (float)Math.Sqrt((x - across) * (x - across) + (y - down) * (y - down));
                        if (reach > 0f) grown[y * size + x] = Math.Max(grown[y * size + x], cover * Math.Min(1f, reach));
                    }
            }
            return grown;
        }

        private static byte Byte(float part) => (byte)(Math.Max(0f, Math.Min(1f, part)) * 255f + 0.5f);

        private static float Noise(float x, float y)
        {
            int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
            float right = x - left, down = y - top;
            right *= right * (3f - 2f * right);
            down *= down * (3f - 2f * down);
            float upper = Dice(left, top) + (Dice(left + 1, top) - Dice(left, top)) * right;
            float lower = Dice(left, top + 1) + (Dice(left + 1, top + 1) - Dice(left, top + 1)) * right;
            return upper + (lower - upper) * down;
        }

        private static float Dice(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }
}
