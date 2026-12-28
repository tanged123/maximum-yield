using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace AceTiers
{
    internal enum PatchShape { Circle, Sun, Octagon, Square, Shield, Arch }
    internal enum PatchDevice { Diamond, Star, Bars, Dots, Crescent, Chevron }

    /// <summary>A thread's colour, each part from 0 to 1.</summary>
    internal readonly struct Thread
    {
        internal readonly float R, G, B;
        internal Thread(float r, float g, float b) { R = r; G = g; B = b; }
        internal Thread To(Thread other, float part) => new Thread(R + (other.R - R) * part, G + (other.G - G) * part, B + (other.B - B) * part);
        internal float Light => 0.3f * R + 0.59f * G + 0.11f * B;
    }

    /// <summary>The threads of one patch.</summary>
    internal sealed class PatchThreads
    {
        /// <summary>Behind the figure, and behind the name.</summary>
        internal Thread Cloth, Band;
        /// <summary>The figure, its shaded side and its second colour.</summary>
        internal Thread Figure, Shade, Second;
        internal Thread Border, Edge, Letters;
        /// <summary>The squadron's colour itself, as thread.</summary>
        internal Thread Hue;

        /// <summary>The colours of one of NO Aces High's four schemes, a little faded, as thread is.</summary>
        internal static PatchThreads For(Thread colour, string scheme)
        {
            var black = new Thread(0.03f, 0.03f, 0.05f);
            var cream = new Thread(0.92f, 0.89f, 0.80f);
            float grey = colour.Light, strongest = Math.Max(0.05f, Math.Max(colour.R, Math.Max(colour.G, colour.B)));
            Thread faded = colour.To(new Thread(grey, grey, grey), 0.2f);
            // Near-black squadron colours would vanish on a dark cloth.
            float lift = Math.Max(1f, 0.72f / strongest);
            var bright = new Thread(Math.Min(0.92f, faded.R * lift), Math.Min(0.92f, faded.G * lift), Math.Min(0.92f, faded.B * lift));
            var threads = new PatchThreads
            {
                Band = bright.To(black, 0.82f), Edge = bright.To(black, 0.94f), Letters = cream, Border = bright, Hue = bright,
                Figure = cream, Shade = cream.To(bright.To(black, 0.35f), 0.5f), Second = bright
            };
            switch (scheme)
            {
                case "colourOnDark":
                    threads.Cloth = new Thread(0.13f, 0.14f, 0.17f).To(bright, 0.05f);
                    threads.Figure = bright;
                    threads.Shade = bright.To(black, 0.42f);
                    threads.Second = cream;
                    break;
                case "darkOnLight":
                    threads.Cloth = cream.To(black, 0.08f);
                    threads.Figure = bright.To(black, 0.78f);
                    threads.Shade = bright.To(black, 0.5f);
                    threads.Second = bright.To(black, 0.1f);
                    break;
                case "lightOnDark":
                    threads.Cloth = bright.To(black, 0.7f);
                    break;
                default: // lightOnColour
                    threads.Cloth = bright.To(black, 0.3f);
                    threads.Second = bright.To(black, 0.8f);
                    threads.Border = cream.To(bright, 0.12f);
                    break;
            }
            return threads;
        }
    }

    /// <summary>The capital letters of the font on our emblems, as pictures of distances. Made by emblems/letters.py.</summary>
    internal sealed class PatchLetters
    {
        // The same numbers as in emblems/letters.py.
        internal const int Margin = 8, Above = 28, Capital = 64;
        private const int Rows = Above + Capital + 40;
        private readonly Dictionary<char, (int Wide, int Step, byte[] Pixels)> letters = new Dictionary<char, (int, int, byte[])>();

        private PatchLetters(BinaryReader file, int count)
        {
            for (; count > 0; count--)
            {
                char letter = (char)file.ReadUInt16();
                int wide = file.ReadByte(), step = file.ReadByte();
                letters[letter] = (wide, step, file.ReadBytes(wide * Rows));
            }
        }

        /// <summary>All fonts of the file. They have the same letters.</summary>
        internal static PatchLetters[] Read(Stream packed)
        {
            using (var file = new BinaryReader(new GZipStream(packed, CompressionMode.Decompress)))
            {
                var fonts = new PatchLetters[file.ReadByte()];
                int count = file.ReadByte();
                for (int i = 0; i < fonts.Length; i++) fonts[i] = new PatchLetters(file, count);
                return fonts;
            }
        }

        /// <summary>The font of a squadron: always the same one for a name, on every PC.</summary>
        internal static PatchLetters For(string name, PatchLetters[] fonts)
        {
            uint mix = 2166136261;
            foreach (char sign in name ?? "") mix = unchecked((mix ^ sign) * 16777619);
            return fonts[(mix ^ mix >> 15) % (uint)fonts.Length];
        }

        /// <summary>The name as it can be sewn: capitals without accents. Signs that the font lacks become spaces.</summary>
        internal string Sewable(string name)
        {
            var text = new System.Text.StringBuilder();
            foreach (char sign in (name ?? "").ToUpperInvariant().Normalize(System.Text.NormalizationForm.FormD))
            {
                if (char.GetUnicodeCategory(sign) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (letters.ContainsKey(sign)) text.Append(sign);
                else if (text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' ');
            }
            return text.ToString().Trim();
        }

        private int Step(char letter) => letter == ' ' ? letters['N'].Step / 2 : letters[letter].Step;

        /// <summary>One line of text as a picture of distances, with the margin all round.</summary>
        internal Line Set(string text, int spacing)
        {
            int at = 0, wide = 2 * Margin;
            foreach (char letter in text)
            {
                wide = Math.Max(wide, at + (letter == ' ' ? 0 : letters[letter].Wide)); // A tail can reach past the next letter's start.
                at += Step(letter) + spacing;
            }
            var line = new Line(wide, Rows);
            at = 0;
            foreach (char letter in text)
            {
                if (letter != ' ')
                {
                    var (width, _, pixels) = letters[letter];
                    for (int y = 0; y < Rows; y++)
                        for (int x = 0; x < width && at + x < line.Wide; x++)
                            line.Pixels[y * line.Wide + at + x] = Math.Max(line.Pixels[y * line.Wide + at + x], pixels[y * width + x]);
                }
                at += Step(letter) + spacing;
            }
            return line;
        }

        internal sealed class Line
        {
            internal readonly int Wide, Rows;
            internal readonly byte[] Pixels;
            internal Line(int wide, int rows) { Wide = wide; Rows = rows; Pixels = new byte[wide * rows]; }

            /// <summary>Distance to the letters' outline at a point, negative inside. Beyond the margin it is just "far".</summary>
            internal float Distance(float x, float y)
            {
                x -= 0.5f; y -= 0.5f;
                int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
                if (left < 0 || top < 0 || left + 1 >= Wide || top + 1 >= Rows) return Margin;
                float right = x - left, down = y - top;
                int at = top * Wide + left;
                float upper = Pixels[at] + (Pixels[at + 1] - Pixels[at]) * right, lower = Pixels[at + Wide] + (Pixels[at + Wide + 1] - Pixels[at + Wide]) * right;
                return (128f - upper - (lower - upper) * down) / 16f;
            }
        }
    }
}
