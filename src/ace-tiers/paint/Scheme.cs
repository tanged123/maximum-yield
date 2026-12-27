using System;
using System.Collections.Generic;
using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>The colours of a squadron and the drawing that is made with them.</summary>
    internal sealed class Scheme
    {
        internal Color Base, Belly, Accent, Accent2;
        internal Color[] Camouflage = Array.Empty<Color>();
        /// <summary>0 for a new or stealthy aircraft, 1 for one that has seen a lot.</summary>
        internal float Wear = 0.25f;
        /// <summary>How much one panel differs from the next, 1 is normal.</summary>
        internal float Panels = 1f;
        internal Func<Scheme, Spot, Jet, Color> Draw;

        internal Color At(Spot spot, Jet jet) => Draw(this, spot, jet);
    }

    /// <summary>The named squadrons' own schemes. The colours stand here because a scheme is drawn for them.</summary>
    internal static class Schemes
    {
        private static readonly Dictionary<string, Func<Scheme>> Named = new Dictionary<string, Func<Scheme>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Black Meridian"] = () => New(Meridian, 0.1f, 0.8f, "#1B1E2B", "#2A2F4E", "#8FA0FF", "#E8ECFF"),
            ["Jade Court"] = () => New(Scales, 0.1f, 0.8f, "#1E2D28", "#4D6B60", "#3FBF8F", "#C9A24A"),
            ["Lamplighters"] = () => New(Veteran, 1f, 1.6f, "#8C8468", "#C2BBA0", "#C99A3B", "#5C6B4B", "#39432F"),
            ["Harbour Watch"] = () => New(Naval, 0.6f, 1.2f, "#7C8B94", "#A9B5BA", "#D7352B", "#1F2F42"),
            ["Even Odds"] = () => New(Coin, 0.2f, 1f, "#23262C", "#E9E6DC", "#D9B65A", "#D9B65A"),
            ["Switchboard"] = () => New(Cables, 0.35f, 1f, "#59645F", "#38423F", "#E0A13A", "#C4502E"),
            ["Saint Elmo"] = () => New(Fire, 0.05f, 0.8f, "#E4EAF0", "#C3D0DB", "#3FA9F5", "#1B4FA8"),
            ["Cathedral"] = () => New(Glass, 0f, 0.8f, "#15181F", "#2A303B", "#9FD8E8", "#D9B45A"),
            ["Leviathan"] = () => New(Whale, 0.3f, 1f, "#22303D", "#C4CDD0", "#D98E3F", "#D98E3F"),
            ["Pale Riders"] = () => New(Bones, 0.35f, 1f, "#D2CBBB", "#242426", "#8E1F1F", "#8E1F1F"),
            ["MISTER X"] = () => New(Cross, 0.1f, 1f, "#17181B", "#26282C", "#BD5939", "#D9D4CA"),
            ["Grey Wolves"] = () => New(Claws, 0.3f, 1f, "#8A96A3", "#333D48", "#E6EDF3", "#E6EDF3"),
            ["Umbra Solis"] = () => New(Eclipse, 0.05f, 0.8f, "#17161A", "#242229", "#C9A84B", "#6E4A1C"),
            ["Vermilion Team"] = () => New(Feathers, 0.1f, 1f, "#C7321F", "#5E1512", "#E2432F", "#F2D9B0")
        };

        /// <summary>The squadron's own scheme, or null when it has none.</summary>
        internal static Scheme Of(string squadron) => squadron != null && Named.TryGetValue(squadron, out Func<Scheme> make) ? make() : null;

        private static Scheme New(Func<Scheme, Spot, Jet, Color> draw, float wear, float panels, string paint, string belly, string accent, string accent2, string third = null)
        {
            var scheme = new Scheme { Draw = draw, Wear = wear, Panels = panels, Base = Hex(paint), Belly = Hex(belly), Accent = Hex(accent), Accent2 = Hex(accent2) };
            if (third != null) scheme.Camouflage = new[] { scheme.Base, scheme.Accent2, Hex(third) };
            return scheme;
        }

        private static Color Hex(string text)
        {
            int value = Convert.ToInt32(text.Substring(1), 16);
            return new Color((value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
        }

        // ---- tools

        /// <summary>1 inside a shape, 0 outside, with an edge one pixel wide. Inside is where the distance is above 0.</summary>
        internal static float In(float distance, Jet jet) => Mathf.Clamp01(distance / jet.Pixel + 0.5f);

        /// <summary>1 on a line of this width whose middle is at distance 0.</summary>
        internal static float Line(float distance, float width, Jet jet) => In(width * 0.5f - Mathf.Abs(distance), jet);

        internal static Color Over(Color under, Color paint, float cover) => Color.Lerp(under, paint, cover);

        /// <summary>The underside, split off at the widest part of the body.</summary>
        internal static Color Countershade(Color top, Color belly, Spot spot) =>
            spot.BothSides || spot.Fin ? top : Color.Lerp(top, belly, Mathf.InverseLerp(-0.08f, -0.34f, spot.Normal.y));

        /// <summary>Metres across: height on fins, distance from the centre line elsewhere.</summary>
        private static float Cross(Spot spot) => spot.Fin ? spot.At.y : spot.Out;

        /// <summary>The largest crossing distance that still belongs to the body rather than the wings.</summary>
        private static float Body(Jet jet) => jet.HalfSpan * 0.2f;

        // ---- schemes

        /// <summary>Black Meridian: night blue with a globe's grid on the wings and dawn on every front edge.</summary>
        private static Color Meridian(Scheme s, Spot p, Jet jet)
        {
            Color c = Countershade(s.Base, s.Belly, p);
            if (p.Top && !p.Fin)
            {
                float pole = p.At.z - (jet.Max.z + jet.Length * 0.25f), ring = Mathf.Sqrt(p.Out * p.Out + pole * pole);
                float gap = jet.Length * 0.085f, fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.45f, p.Span));
                float grid = Line(Mathf.Repeat(ring, gap) - gap * 0.5f, 0.05f, jet);
                float turn = Mathf.Atan2(p.Out, -pole), step = 0.085f;
                grid = Mathf.Max(grid, Line((Mathf.Repeat(turn, step) - step * 0.5f) * ring, 0.05f, jet));
                c = Over(c, s.Accent, grid * fade * 0.55f);
            }
            float dawn = Mathf.Exp(-p.FromFront / 0.55f) * (p.Fin || p.Span > 0.16f ? 1f : 0f);
            c = Over(c, s.Accent, dawn * 0.75f);
            if (p.Fin || p.Span > 0.16f) c = Over(c, s.Accent2, In(0.09f - p.FromFront, jet));
            if (p.Fin)
            {
                c = Over(c, s.Accent, In((p.Height - 0.86f) * jet.Tall, jet));
                c = Over(c, s.Accent2, Line((p.Height - 0.86f) * jet.Tall, 0.06f, jet));
            }
            return c;
        }

        /// <summary>Jade Court: dragon scales that thin out toward the middle, with gold edging.</summary>
        private static Color Scales(Scheme s, Spot p, Jet jet)
        {
            Color c = Countershade(s.Base, s.Belly, p);
            if (!p.Top) return c;
            float size = 0.62f, x = Cross(p) / size, z = p.At.z / (size * 0.62f);
            // Rows overlap like tiles: the nearest arc whose centre lies ahead of the point wins.
            float edge = 1f, tone = 0f;
            for (int row = Mathf.FloorToInt(z); row <= Mathf.FloorToInt(z) + 2; row++)
            {
                float shift = (row & 1) * 0.5f;
                int column = Mathf.RoundToInt(x - shift);
                float dx = x - shift - column, dz = (z - row) * 0.62f;
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                if (r > 0.62f) continue;
                edge = 0.62f - r;
                tone = Noise.Hash(column, row, jet.Seed);
                break;
            }
            float reach = p.Fin ? Mathf.Lerp(0.35f, 1f, p.Height) : Mathf.Max(Mathf.InverseLerp(0.22f, 0.85f, p.Span), Mathf.InverseLerp(0.3f, 0.02f, p.Back));
            reach = Mathf.Clamp01(reach + (Noise.Hills(x * 0.4f, z * 0.3f, jet.Seed + 4) - 0.5f) * 0.4f);
            Color scale = Color.Lerp(s.Base, Color.Lerp(s.Belly, s.Accent, tone * 0.55f), Mathf.Lerp(0.15f, 1f, reach) * (0.55f + 0.45f * Mathf.Clamp01(edge * 2.4f)));
            c = Over(scale, s.Base, In(0.05f - edge * size, jet) * 0.9f);
            c = Over(c, s.Accent, Line(edge * size - 0.075f, 0.035f, jet) * reach * 0.8f);
            if (p.Fin || p.Span > 0.2f)
            {
                c = Over(c, s.Base, In(0.34f - p.FromFront, jet));
                c = Over(c, s.Accent2, Line(p.FromFront - 0.34f, 0.055f, jet));
            }
            if (p.Fin) c = Over(c, s.Accent2, In((p.Height - 0.9f) * jet.Tall, jet));
            return c;
        }

        /// <summary>Lamplighters: hard-edged camouflage from an older war, chipped edges and an ochre cap on the fin.</summary>
        private static Color Veteran(Scheme s, Spot p, Jet jet)
        {
            Color[] tones = s.Camouflage;
            Color c = p.Top ? Patches(tones, p, jet, 3.4f) : s.Belly;
            if (p.Fin)
            {
                float up = (p.Height - 0.72f) * jet.Tall * 0.45f;
                c = Over(c, s.Accent, In(up, jet));
                c = Over(c, Color.Lerp(tones[2], Color.black, 0.5f), Line(up, 0.07f, jet));
                c = Over(c, Color.Lerp(tones[2], Color.black, 0.5f), Line(up - 0.16f, 0.05f, jet));
            }
            float nose = (0.055f - p.Back) * jet.Length;
            c = Over(c, new Color(0.09f, 0.09f, 0.085f), In(nose, jet));
            float chips = 0.05f + 0.10f * Mathf.Max(0f, Noise.Rough(Cross(p) * 9f, p.At.z * 9f, jet.Seed + 50) - 0.45f) * 2f;
            if (p.Fin || p.Span > 0.2f) c = Over(c, new Color(0.62f, 0.62f, 0.6f), In(chips - 0.055f - p.FromFront, jet) * 0.85f);
            return c;
        }

        /// <summary>Harbour Watch: haze grey with a dark deck, a wake along the side and signal flags on the fin.</summary>
        private static Color Naval(Scheme s, Spot p, Jet jet)
        {
            Color navy = s.Accent2, white = new Color(0.9f, 0.91f, 0.9f);
            Color c = Countershade(s.Base, s.Belly, p);
            if (p.Top && !p.Fin)
            {
                float wave = Body(jet) * 1.05f + 0.22f * Mathf.Sin(p.At.z * 1.35f) + 0.1f * Mathf.Sin(p.At.z * 2.9f + 1f) - p.Out;
                wave = Mathf.Min(wave, (p.Back - 0.1f) * jet.Length * 0.5f);
                c = Over(c, white, In(wave + 0.09f, jet));
                c = Over(c, navy, In(wave, jet));
                float tip = (p.Span - 0.8f) * jet.HalfSpan;
                c = Over(c, white, In(tip + 0.12f, jet));
                c = Over(c, navy, In(tip, jet));
            }
            if (p.Fin)
            {
                Color[] flags = { s.Accent, white, new Color(0.14f, 0.32f, 0.62f), new Color(0.94f, 0.74f, 0.16f) };
                float top = (p.Height - 0.8f) * jet.Tall * 0.5f;
                int column = Mathf.FloorToInt(p.At.z / 0.36f), row = Mathf.FloorToInt(top / 0.3f);
                c = Over(c, flags[((column + row * 2) % 4 + 4) % 4], In(top, jet));
                c = Over(c, navy, Line(top, 0.08f, jet));
            }
            return c;
        }

        /// <summary>Even Odds: one side black and one side ivory, changed over on the outer wings, with gold between.</summary>
        private static Color Coin(Scheme s, Spot p, Jet jet)
        {
            float side = jet.SidesDiffer ? p.At.x : (p.Span - 0.3f) * jet.HalfSpan;
            if (p.Fin) side = jet.SidesDiffer ? p.At.x : 1f;
            float change = p.Fin ? (p.Height - 0.62f) * jet.Tall * 0.5f : (p.Span - 0.62f) * jet.HalfSpan - (p.At.z - jet.Min.z) * 0.12f + 0.8f;
            if (!p.Top) side = -side;
            float dark = In(side, jet), swap = In(change, jet);
            Color c = Color.Lerp(s.Belly, s.Base, Mathf.Lerp(dark, 1f - dark, swap));
            c = Over(c, s.Accent, Line(change, 0.09f, jet));
            if (!p.Fin) c = Over(c, s.Accent, Line(side, 0.1f, jet));
            return c;
        }

        /// <summary>Switchboard: cables that leave the spine and end in sockets on the wings.</summary>
        private static Color Cables(Scheme s, Spot p, Jet jet)
        {
            Color dark = Color.Lerp(s.Belly, Color.black, 0.35f);
            Color c = Countershade(s.Base, s.Belly, p);
            Color[] wires = { s.Accent, s.Accent2, new Color(0.35f, 0.7f, 0.78f), new Color(0.86f, 0.85f, 0.78f) };
            if (p.Top && !p.Fin)
            {
                float body = Body(jet), end = jet.HalfSpan;
                for (int i = 0; i < wires.Length; i++)
                {
                    float start = jet.Min.z + jet.Length * (0.66f - i * 0.055f), first = body * (0.7f + 0.22f * i), last = end * (0.92f - 0.13f * i);
                    float drop = jet.Length * (0.2f + 0.015f * i);
                    // Along the spine, then out over the wing at an angle, then straight to the socket.
                    var one = new Vector2(first, start);
                    var two = new Vector2(first, start - drop * 0.35f);
                    var three = new Vector2(first + drop * 0.65f, start - drop);
                    var four = new Vector2(Mathf.Max(last, three.x + 0.3f), start - drop - 0.2f * i);
                    var at = new Vector2(p.Out, p.At.z);
                    float d = Mathf.Min(Mathf.Min(Along(at, one, two), Along(at, two, three)), Along(at, three, four));
                    c = Over(c, dark, In(0.12f - d, jet));
                    c = Over(c, wires[i], In(0.07f - d, jet));
                    float socket = (at - four).magnitude;
                    c = Over(c, dark, In(0.32f - socket, jet));
                    c = Over(c, wires[i], In(0.25f - socket, jet));
                    c = Over(c, dark, In(0.12f - socket, jet));
                }
            }
            if (p.Fin)
            {
                float top = (p.Height - 0.68f) * jet.Tall * 0.5f;
                c = Over(c, s.Accent, In(top, jet));
                c = Over(c, dark, Line(top - 0.14f, 0.07f, jet));
            }
            float cap = (0.06f - p.Back) * jet.Length;
            return Over(c, dark, In(cap, jet));
        }

        private static float Along(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
            return (p - a - ab * t).magnitude;
        }

        /// <summary>Saint Elmo: cold flames that stream back from every front edge.</summary>
        private static Color Fire(Scheme s, Spot p, Jet jet)
        {
            Color c = Countershade(s.Base, s.Belly, p);
            if (!p.Fin && !p.Top) return c;
            float across = Cross(p), from = p.FromFront;
            bool body = !p.Fin && p.Out < Body(jet);
            if (body)
            {
                across = Mathf.Atan2(p.Normal.x, p.Normal.y) * 1.1f;
                from = p.Back * jet.Length;
            }
            float reach = body ? jet.Length * 0.2f : p.Fin ? 1.5f : 2.1f;
            float outer = Tongues(across, from, reach, 0.85f, jet.Seed), middle = Tongues(across, from, reach * 0.72f, 0.85f, jet.Seed), core = Tongues(across, from, reach * 0.4f, 0.85f, jet.Seed);
            c = Over(c, Color.Lerp(s.Accent, s.Belly, 0.55f), In(outer, jet));
            c = Over(c, s.Accent, In(middle, jet));
            return Over(c, s.Accent2, In(core, jet));
        }

        /// <summary>Metres to the tip of the flame at this place, below 0 behind it.</summary>
        private static float Tongues(float across, float from, float reach, float wide, int seed)
        {
            // The flames lean outward and lick from side to side on the way back.
            float x = (across - from * 0.18f + Mathf.Sin(from * 2.6f + across * 1.7f) * 0.13f) / wide;
            int which = Mathf.FloorToInt(x);
            float inside = Mathf.Abs(x - which - 0.5f) * 2f;
            float tall = 0.6f + 0.55f * Noise.Hash(which, 3, seed);
            return reach * (0.22f + tall * Mathf.Pow(1f - inside, 1.4f)) - from;
        }

        /// <summary>Cathedral: a stained glass window in black lead on the wings and fins.</summary>
        private static Color Glass(Scheme s, Spot p, Jet jet)
        {
            Color lead = s.Base, c = Countershade(s.Base, s.Belly, p);
            Color[] panes = { s.Accent, s.Accent2, Color.Lerp(s.Accent, new Color(0.06f, 0.16f, 0.42f), 0.75f), new Color(0.52f, 0.08f, 0.1f), Color.Lerp(s.Accent, new Color(0.06f, 0.16f, 0.42f), 0.35f) };
            if (!p.Top) return c;
            float window = p.Fin ? (p.Height - 0.12f) * jet.Tall * 0.5f : (p.Span - 0.3f) * jet.HalfSpan;
            window = Mathf.Min(window, Mathf.Min(p.FromFront, p.FromRear) - 0.3f);
            if (window < -0.2f) return c;
            float size = 1.05f, x = Cross(p) / size, z = p.At.z / (size * 1.5f);
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
            float near = 9f, next = 9f;
            int pane = 0;
            for (int u = i - 1; u <= i + 1; u++)
                for (int v = j - 1; v <= j + 1; v++)
                {
                    float dx = u + 0.15f + 0.7f * Noise.Hash(u, v, jet.Seed) - x, dz = v + 0.15f + 0.7f * Noise.Hash(u, v, jet.Seed + 1) - z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz * 2.25f);
                    if (d < near) { next = near; near = d; pane = (int)(Noise.Hash(u, v, jet.Seed + 2) * panes.Length); }
                    else if (d < next) next = d;
                }
            Color glass = Color.Lerp(panes[Mathf.Min(pane, panes.Length - 1)], lead, 0.18f + 0.3f * Mathf.Clamp01(near));
            float border = (next - near) * 0.5f * size;
            c = Over(c, s.Accent2, In(window + 0.14f, jet));
            c = Over(c, lead, In(window + 0.07f, jet));
            return Over(c, glass, In(Mathf.Min(window, border - 0.055f), jet));
        }

        /// <summary>Leviathan: a whale's dark back, pale grooved throat and old scars.</summary>
        private static Color Whale(Scheme s, Spot p, Jet jet)
        {
            Color c = s.Base;
            float tide = -p.Normal.y - 0.05f + 0.22f * Mathf.Sin(p.At.z * 0.9f) + 0.12f * Mathf.Sin(p.At.z * 2.3f + 2f);
            if (!p.BothSides && !p.Fin)
            {
                c = Over(c, Color.Lerp(s.Base, s.Belly, 0.45f), Mathf.Clamp01(tide * 12f + 2.4f));
                c = Over(c, s.Belly, Mathf.Clamp01(tide * 12f + 0.5f));
                if (!p.Top && p.Back < 0.45f && p.Out < Body(jet) * 1.3f)
                    c = Over(c, Color.Lerp(s.Belly, s.Base, 0.7f), Line(Mathf.Repeat(p.At.x, 0.34f) - 0.17f, 0.05f, jet) * Mathf.InverseLerp(0.45f, 0.35f, p.Back));
            }
            if (p.Top && !p.Fin)
                for (int i = 0; i < 9; i++)
                {
                    var from = new Vector2((Noise.Hash(i, 1, jet.Seed) * 1.5f - 0.75f) * jet.HalfSpan, jet.Min.z + (0.15f + 0.7f * Noise.Hash(i, 2, jet.Seed)) * jet.Length);
                    float turn = (Noise.Hash(i, 3, jet.Seed) - 0.5f) * 2.2f, length = 1.2f + 2.4f * Noise.Hash(i, 4, jet.Seed);
                    var way = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
                    for (int k = 0; k < 2; k++)
                    {
                        Vector2 start = from + new Vector2(way.y, -way.x) * (0.22f * k);
                        c = Over(c, Color.Lerp(s.Base, s.Belly, 0.6f), In(0.03f - Along(new Vector2(p.At.x, p.At.z), start, start + way * length * (1f - 0.25f * k)), jet));
                    }
                }
            if (p.Fin || p.Span > 0.86f)
            {
                float tip = p.Fin ? (p.Height - 0.78f) * jet.Tall * 0.5f : (p.Span - 0.88f) * jet.HalfSpan;
                c = Over(c, s.Belly, In(tip + 0.1f, jet));
                c = Over(c, s.Accent, In(tip, jet));
            }
            return c;
        }

        /// <summary>Pale Riders: bone, black ribs along the back and a torn black cloak behind.</summary>
        private static Color Bones(Scheme s, Spot p, Jet jet)
        {
            Color black = s.Belly, c = s.Base;
            float torn = (p.Back - 0.7f) * jet.Length + p.Out * 0.55f + Jagged(Cross(p) * (p.Fin ? 1.4f : 1f), jet.Seed) * 1.5f;
            if (p.Fin) torn = (p.Height - 0.2f) * jet.Tall * 0.6f + (Jagged(p.At.z * 1.3f, jet.Seed) - 0.5f) * 0.8f;
            if (p.Top && !p.Fin && p.Back > 0.3f)
            {
                // A row of vertebrae along the spine and thin ribs that curve back from it to a point.
                float gap = jet.Length * 0.05f, reach = Body(jet) * 1.75f, spine = Mathf.Max(0.2f, Body(jet) * 0.16f);
                float rib = p.At.z + p.Out * 0.5f + p.Out * p.Out * 0.09f;
                float thick = gap * 0.13f * Mathf.Sqrt(Mathf.Clamp01(1f - p.Out / reach));
                float inside = Mathf.Min(thick - Mathf.Abs(Mathf.Repeat(rib, gap) - gap * 0.5f), p.Out - spine * 1.6f);
                float bone = Mathf.Min(spine * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(p.At.z / gap * Mathf.PI))) - p.Out, Mathf.Abs(Mathf.Repeat(p.At.z, gap) - gap * 0.5f) - 0.03f);
                c = Over(c, black, Mathf.Max(In(inside, jet), In(bone, jet)) * In((p.Back - 0.32f) * jet.Length, jet));
            }
            c = Over(c, s.Accent, In(torn + 0.16f, jet));
            c = Over(c, black, In(torn, jet));
            float nose = (0.05f - p.Back) * jet.Length;
            return Over(c, black, In(nose, jet));
        }

        /// <summary>Long uneven teeth, 0 to 1.</summary>
        private static float Jagged(float x, int seed)
        {
            float value = 0f, share = 0.62f;
            for (int octave = 0; octave < 3; octave++)
            {
                int i = Mathf.FloorToInt(x);
                float t = x - i, peak = 0.3f + 0.4f * Noise.Hash(i, 60 + octave, seed);
                value += share * (t < peak ? t / peak : (1f - t) / (1f - peak)) * (0.5f + 0.5f * Noise.Hash(i, 70 + octave, seed));
                x *= 2.7f;
                share *= 0.4f;
            }
            return value;
        }

        /// <summary>MISTER X: black, crossed out in rust.</summary>
        private static Color Cross(Scheme s, Spot p, Jet jet)
        {
            Color c = Countershade(s.Base, s.Belly, p);
            float middle = jet.Min.z + jet.Length * 0.4f, slope = 0.75f, wide = jet.HalfSpan * 0.17f;
            float off = Mathf.Abs(Mathf.Abs(p.At.z - middle) - p.Out * slope) / Mathf.Sqrt(1f + slope * slope);
            if (!p.Fin)
            {
                c = Over(c, s.Accent2, In(wide * 0.5f + 0.13f - off, jet));
                c = Over(c, s.Base, In(wide * 0.5f + 0.06f - off, jet));
                c = Over(c, s.Accent, In(wide * 0.5f - off, jet));
            }
            else
            {
                float top = (p.Height - 0.6f) * jet.Tall * 0.5f;
                c = Over(c, s.Accent, In(top, jet));
                c = Over(c, s.Accent2, Line(top, 0.07f, jet));
            }
            return c;
        }

        /// <summary>Grey Wolves: a dark furred back and claw marks across the wings.</summary>
        private static Color Claws(Scheme s, Spot p, Jet jet)
        {
            Color fur = s.Belly, under = Color.Lerp(s.Base, Color.white, 0.25f), c = Countershade(s.Base, under, p);
            if (p.Top && !p.Fin)
            {
                float edge = Body(jet) * 1.1f + (Jagged(p.At.z * 0.85f - p.Out * 0.9f, jet.Seed) - 0.3f) * 1.5f - p.Out;
                c = Over(c, Color.Lerp(s.Base, fur, 0.5f), In(edge + 0.42f, jet));
                c = Over(c, fur, In(edge, jet));
                for (int i = 0; i < 4; i++)
                {
                    float centre = jet.Min.z + jet.Length * (0.44f - 0.065f * i), t = (p.Span - 0.36f - 0.02f * i) / 0.5f;
                    if (t <= 0f || t >= 1f) continue;
                    float bend = p.At.z - centre + p.Out * 0.42f + 0.5f * t * t;
                    float thick = 0.34f * Mathf.Pow(t, 0.35f) * Mathf.Pow(1f - t, 0.8f);
                    c = Over(c, fur, In(thick + 0.07f - Mathf.Abs(bend), jet));
                    c = Over(c, s.Accent, In(thick - Mathf.Abs(bend), jet));
                }
            }
            if (p.Fin)
            {
                float edge = (p.Height - 0.42f) * jet.Tall * 0.5f + (Jagged(p.At.z * 1.5f, jet.Seed) - 0.4f) * 0.7f;
                c = Over(c, Color.Lerp(s.Base, fur, 0.5f), In(edge + 0.25f, jet));
                c = Over(c, fur, In(edge, jet));
                c = Over(c, s.Accent, In((p.Height - 0.93f) * jet.Tall * 0.5f, jet));
            }
            return c;
        }

        /// <summary>Umbra Solis: a black sun with a golden corona across the back.</summary>
        private static Color Eclipse(Scheme s, Spot p, Jet jet)
        {
            Color c = Countershade(s.Base, s.Belly, p);
            if (p.Fin)
            {
                float top = (p.Height - 0.7f) * jet.Tall * 0.5f + (Jagged(p.At.z * 1.8f, jet.Seed) - 0.5f) * 0.4f;
                return Over(c, s.Accent, In(top, jet));
            }
            if (!p.Top) return c;
            float dz = p.At.z - (jet.Min.z + jet.Length * 0.42f), r = Mathf.Sqrt(p.Out * p.Out + dz * dz), sun = Mathf.Min(jet.HalfSpan * 0.42f, jet.Length * 0.2f);
            float turn = Mathf.Atan2(dz, p.Out) / Mathf.PI * 11f + Mathf.Sin(r * 2.1f) * 0.22f;
            float ray = sun * (1.1f + 1.1f * Mathf.Pow(1f - Mathf.Abs(Mathf.Repeat(turn, 1f) - 0.5f) * 2f, 1.5f) * (0.5f + 0.5f * Noise.Hash(Mathf.FloorToInt(turn), 5, jet.Seed))) - r;
            c = Over(c, s.Accent2, In(ray + 0.08f, jet));
            c = Over(c, s.Accent, In(ray, jet));
            return Over(c, s.Base, In(sun - r, jet));
        }

        /// <summary>Vermilion Team: rows of long feathers from the front edge to the back.</summary>
        private static Color Feathers(Scheme s, Spot p, Jet jet)
        {
            Color deep = s.Belly, c = Countershade(s.Base, deep, p);
            if (!p.Top || (!p.Fin && p.Out < Body(jet) * 0.8f)) return c;
            float wide = 0.52f, x = Cross(p) / wide;
            float[] rows = { 0.95f, 2.0f, 3.4f, 5.2f, 7.5f };
            for (int i = rows.Length - 1; i >= 0; i--)
            {
                float shift = x + i * 0.5f;
                int which = Mathf.FloorToInt(shift);
                float side = Mathf.Abs(shift - which - 0.5f) * 2f;
                float tip = rows[i] + 0.18f * Noise.Hash(which, i, jet.Seed) - 0.62f * side * side - p.FromFront;
                Color blade = Color.Lerp(s.Base, i % 2 == 0 ? s.Accent2 : deep, 0.16f + 0.1f * Noise.Hash(which, i + 9, jet.Seed));
                c = Over(c, Color.Lerp(deep, Color.black, 0.45f), In(tip + 0.07f, jet));
                c = Over(c, s.Accent2, In(tip, jet));
                c = Over(c, blade, In(tip - 0.2f, jet));
                c = Over(c, Color.Lerp(deep, s.Base, 0.35f), Line(side * wide * 0.5f, 0.03f, jet) * In(tip, jet));
            }
            if (p.Fin) c = Over(c, new Color(0.93f, 0.92f, 0.9f), In((p.Height - 0.94f) * jet.Tall * 0.5f, jet));
            return c;
        }

        /// <summary>Three tones in large rounded patches with crisp edges.</summary>
        internal static Color Patches(Color[] tones, Spot p, Jet jet, float scale)
        {
            float x = (p.Fin ? p.At.y * 1.2f + p.At.x : p.At.x) / scale, z = p.At.z / scale;
            float warpX = x + 0.55f * (Noise.Hills(x * 1.7f, z * 1.7f, jet.Seed + 2) - 0.5f), warpZ = z + 0.55f * (Noise.Hills(x * 1.7f, z * 1.7f, jet.Seed + 3) - 0.5f);
            // The hills rise about one unit per patch, so this turns their height into metres from the edge.
            float one = (Noise.Hills(warpX * 1.15f, warpZ, jet.Seed) - 0.56f) * scale * 0.6f, two = (Noise.Hills(warpX * 1.3f + 9f, warpZ * 1.1f, jet.Seed + 1) - 0.52f) * scale * 0.6f;
            Color c = Over(tones[0], tones[1 % tones.Length], In(one, jet));
            return Over(c, tones[2 % tones.Length], In(two, jet));
        }
    }
}
