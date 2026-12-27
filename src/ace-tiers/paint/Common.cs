using System;
using System.Reflection;
using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>
    /// The styles that NO Aces High rolls for squadrons without a scheme of their own. The mod's choice of pattern, trim
    /// and colours stays. It is drawn with soft edges, tones that stay apart, and a thin line round the trim.
    /// </summary>
    internal sealed class Common
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private readonly string pattern, shape;
        private readonly bool countershade, split, finColour, finBands, rudder, wingtips, noseBand, noseCone, spine, chevrons, antiGlare, tailBand, sideStripe;
        private readonly Color accent, accent2, dark, line;
        private readonly Color[] tones;
        private readonly float scale, hand;

        /// <summary>Share of the length where a band round the nose fits between the numbers.</summary>
        internal float BandAt = 0.86f;

        internal Common(object style)
        {
            bool Has(string name) => Read<bool>(style, name);
            pattern = Read<object>(style, "Camo").ToString();
            shape = Read<object>(style, "Large").ToString();
            countershade = Has("Countershade");
            split = Has("TwoToneSplit");
            finColour = Has("FinColour");
            finBands = Has("FinBands");
            rudder = Has("Rudder");
            wingtips = Has("Wingtips");
            noseBand = Has("NoseBand");
            noseCone = Has("NoseCone");
            spine = Has("Spine");
            chevrons = Has("Chevrons");
            antiGlare = Has("AntiGlare");
            tailBand = Has("TailBand");
            sideStripe = Has("SideStripe");
            accent = Read<Color>(style, "Accent");
            accent2 = Read<Color>(style, "Accent2");
            if (accent2 == default) accent2 = accent;
            dark = Read<Color>(style, "Dark");
            tones = Apart(Read<Color[]>(style, "CamoColours"));
            scale = Mathf.Max(1.2f, Read<float>(style, "CamoScale"));
            hand = Has("OtherHand") ? 1f : -1f;
            line = accent.grayscale > 0.5f ? new Color(0.09f, 0.1f, 0.12f) : new Color(0.88f, 0.88f, 0.86f);
        }

        internal static Scheme Of(object style, float bandAt)
        {
            var common = new Common(style) { BandAt = bandAt };
            return new Scheme { Base = Read<Color>(style, "Base"), Belly = Read<Color>(style, "Belly"), Accent = common.accent, Accent2 = common.accent2, Draw = common.Draw, Wear = Read<bool>(style, "Bold") ? 0.15f : 0.4f };
        }

        /// <summary>The mod makes the third tone from the other two, which often leaves it too close to them to be seen.</summary>
        private static Color[] Apart(Color[] colours)
        {
            if (colours == null || colours.Length < 3) return colours ?? Array.Empty<Color>();
            var apart = (Color[])colours.Clone();
            for (int i = 1; i < apart.Length; i++)
                for (int j = 0; j < i; j++)
                    if (Mathf.Abs(apart[i].grayscale - apart[j].grayscale) < 0.07f && Difference(apart[i], apart[j]) < 0.16f)
                        apart[i] = Color.Lerp(apart[i], apart[i].grayscale > 0.32f ? Color.black : Color.white, apart[i].grayscale > 0.32f ? 0.32f : 0.2f);
            return apart;
        }

        private static float Difference(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private Color Draw(Scheme s, Spot p, Jet jet)
        {
            Color c = tones.Length == 0 ? s.Base : Camouflage(p, jet);
            if (countershade) c = Schemes.Countershade(c, s.Belly, p);
            if (split && !p.BothSides)
            {
                float side = p.At.y - (jet.Middle + 0.25f * jet.Tall + (p.Back - 0.5f) * 0.35f * jet.Tall);
                float under = Mathf.Max(Mathf.Min(-side, (0.5f - p.Normal.y) * 0.5f), (-0.2f - p.Normal.y) * 0.5f);
                c = Edged(c, s.Belly, under, jet, 0.06f);
            }
            c = Large(c, s, p, jet);
            if (!p.Fin)
            {
                if (spine) c = Edged(c, accent, Mathf.Min(Mathf.Max(0.18f, jet.HalfSpan * 0.035f) - p.Out, Mathf.Min((p.Normal.y - 0.45f) * 0.4f, (0.35f - Mathf.Abs(p.Back - 0.5f)) * jet.Length)), jet, 0.05f);
                if (chevrons && p.Normal.y > 0.3f && p.Span > 0.12f && p.Back > 0.25f)
                {
                    float gap = jet.Length * 0.24f, at = Mathf.Repeat(p.At.z - jet.Min.z + p.Out * 0.9f, gap) - gap * 0.5f;
                    c = Schemes.Over(c, accent2, Schemes.Line(at, jet.Length * 0.035f, jet));
                }
                if (wingtips) c = Edged(c, accent, (p.Span - 0.86f) * jet.HalfSpan, jet, 0.07f);
                bool body = p.Span < 0.32f;
                if (noseBand && body) c = Edged(c, accent, jet.Length * 0.018f - Mathf.Abs(1f - p.Back - BandAt) * jet.Length, jet, 0.05f);
                if ((tailBand || !jet.HasFins && (finColour || finBands || rudder)) && body) c = Edged(c, accent, jet.Length * 0.02f - Mathf.Abs(p.Back - 0.87f) * jet.Length, jet, 0.05f);
                if (sideStripe && !p.Wing && Mathf.Abs(p.Normal.x) > 0.35f)
                    c = Edged(c, accent, Mathf.Min(Mathf.Min(jet.Tall * 0.028f, 0.16f) - Mathf.Abs(p.At.y - jet.Middle + jet.Tall * 0.04f), (0.42f - Mathf.Abs(p.Back - 0.5f)) * jet.Length), jet, 0.035f);
                if (noseCone) c = Edged(c, accent2, (0.06f - p.Back) * jet.Length, jet, 0.05f);
                if (antiGlare && p.Normal.y > 0.45f)
                    c = Schemes.Over(c, dark, Schemes.In(Mathf.Min(jet.HalfSpan * 0.06f - p.Out, (0.075f - Mathf.Abs(p.Back - 0.145f)) * jet.Length), jet));
                return c;
            }
            if (finColour) c = Edged(c, accent, (p.Height - 0.06f) * jet.Tall * 0.5f, jet, 0.05f);
            if (rudder) c = Edged(c, accent, Mathf.Min(0.9f - p.FromRear, (p.Height - 0.12f) * jet.Tall * 0.5f), jet, 0.05f);
            if (finBands)
            {
                float top = (p.Height - 0.78f) * jet.Tall * 0.5f;
                c = Schemes.Over(c, accent, Schemes.In(top, jet));
                c = Schemes.Over(c, accent2, Schemes.Line(top + 0.17f, 0.1f, jet));
                c = Schemes.Over(c, accent2, Schemes.Line(top + 0.36f, 0.06f, jet));
            }
            return c;
        }

        private Color Large(Color c, Scheme s, Spot p, Jet jet)
        {
            float z = p.At.z - jet.Min.z;
            switch (shape)
            {
                case "Underside": return p.BothSides ? c : Schemes.Over(c, s.Belly, Schemes.In((-0.12f - p.Normal.y) * 0.4f, jet));
                case "Spearhead": return Edged(c, accent, jet.Length * 0.06f - Mathf.Abs(z + p.Out * 0.85f - jet.Length * 0.62f), jet, 0.12f);
                case "Vanguard": return Edged(c, accent, z + p.Out * 0.35f + (p.At.y - jet.Middle) * 0.4f - jet.Length * 0.66f, jet, 0.14f);
                case "OneWing" when jet.SidesDiffer: return p.Fin ? c : Edged(c, accent, p.At.x * hand - jet.HalfSpan * 0.22f, jet, 0.14f);
                case "Diagonal" when jet.SidesDiffer: return Edged(c, accent, jet.Length * 0.46f - p.At.x * hand * 0.9f - z, jet, 0.14f);
                // The mod gives these two a spearhead where one wing can't differ from the other.
                case "OneWing": case "Diagonal": goto case "Spearhead";
                case "Sweep":
                    float back = p.Back;
                    return Edged(c, accent, Mathf.Min(jet.Min.y + jet.Tall * (0.12f + 1.05f * back * back) + p.Out * 0.12f - p.At.y, (p.Back - 0.07f) * jet.Length), jet, 0.09f);
                default: return c;
            }
        }

        /// <summary>Paint with a thin contrasting line round it.</summary>
        private Color Edged(Color under, Color paint, float inside, Jet jet, float width) =>
            Schemes.Over(Schemes.Over(under, line, Schemes.In(inside + width, jet)), paint, Schemes.In(inside, jet));

        private Color Camouflage(Spot p, Jet jet)
        {
            float x = p.Fin ? p.At.y * 1.1f + p.At.x : p.At.x, z = p.At.z;
            switch (pattern)
            {
                case "Splinter": return Splinter(x, z, jet);
                case "Digital":
                    const float Block = 0.17f;
                    x = Mathf.Floor(x / Block) * Block;
                    z = Mathf.Floor(z / Block) * Block;
                    float one = Noise.Rough(x / scale * 1.4f, z / scale, jet.Seed), two = Noise.Rough(x / scale * 1.4f + 31f, z / scale, jet.Seed + 1);
                    return one > 0.56f ? tones[1 % tones.Length] : two > 0.57f ? tones[2 % tones.Length] : tones[0];
                case "Stripes":
                    float stripe = (z + Mathf.Abs(x) * 0.5f + (Noise.Hills(x * 0.8f, z * 0.8f, jet.Seed) - 0.5f) * 1.6f) / (scale * 0.45f);
                    int which = Mathf.FloorToInt(stripe);
                    return Schemes.Over(tones[0], tones[1 + (which & 1) * (tones.Length > 2 ? 1 : 0)], Schemes.In((0.24f - Mathf.Abs(stripe - which - 0.5f)) * scale * 0.45f, jet));
                case "Panels":
                    return tones[Mathf.Min(tones.Length - 1, (int)(Noise.Hash(Mathf.FloorToInt(x / 1.3f + 0.5f), Mathf.FloorToInt(z / 1.8f), jet.Seed) * tones.Length))];
                default: return Schemes.Patches(tones, p, jet, scale);
            }
        }

        /// <summary>Long shards between straight cuts. Every shard differs from the ones it touches.</summary>
        private Color Splinter(float x, float z, Jet jet)
        {
            // Two families of cuts cross each other. Counting one step or two for a cut, by three tones, never meets the same tone.
            int first = Shard(z + x * 0.55f, scale * 1.15f, 11, jet.Seed, out float a, out int overA);
            int second = Shard(z * 0.35f - x, scale * 0.95f, 12, jet.Seed, out float b, out int overB);
            int step = tones.Length > 2 ? 2 : 1;
            Color c = Tone(first + second * step);
            c = Color.Lerp(c, Tone(first + overA + second * step), Mathf.Clamp01(0.5f - a / jet.Pixel));
            return Color.Lerp(c, Tone(first + (second + overB) * step), Mathf.Clamp01(0.5f - b / jet.Pixel));
        }

        private Color Tone(int index) => tones[(index % tones.Length + tones.Length) % tones.Length];

        /// <summary>Which strip between uneven parallel cuts, the metres to the nearest cut and the step across it.</summary>
        private static int Shard(float at, float wide, int family, int seed, out float edge, out int across)
        {
            float Cut(int n) => (n + 0.55f * Noise.Hash(n, family, seed)) * wide;
            int i = Mathf.FloorToInt(at / wide);
            if (at < Cut(i)) i--;
            float low = at - Cut(i), high = Cut(i + 1) - at;
            across = low < high ? -1 : 1;
            edge = Mathf.Min(low, high) * 0.85f;
            return i;
        }

        private static T Read<T>(object style, string name)
        {
            FieldInfo field = style.GetType().GetField(name, Any) ?? throw new MissingFieldException(style.GetType().Name, name);
            return (T)field.GetValue(style);
        }
    }
}
