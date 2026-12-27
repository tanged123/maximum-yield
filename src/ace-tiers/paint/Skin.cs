using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>One point of the skin, in metres and as shares of the aircraft.</summary>
    internal struct Spot
    {
        /// <summary>Right, up, forward from the aircraft's middle.</summary>
        internal Vector3 At;
        internal Vector3 Normal;
        /// <summary>Metres from the centre line.</summary>
        internal float Out;
        /// <summary>0 at the nose, 1 at the tail.</summary>
        internal float Back;
        /// <summary>0 at the centre line, 1 at the wingtip.</summary>
        internal float Span;
        /// <summary>0 at the foot of the fin, 1 at its top. Only on fins.</summary>
        internal float Height;
        /// <summary>Metres behind the front edge and ahead of the rear edge of the wing, fin or body.</summary>
        internal float FromFront, FromRear;
        internal bool Fin, Wing, Top;
        /// <summary>The same piece of texture is used above and below.</summary>
        internal bool BothSides;
    }

    /// <summary>What a scheme may know about the aircraft it is painted on.</summary>
    internal sealed class Jet
    {
        internal Vector3 Min, Max;
        internal float Length, HalfSpan, Tall, Middle;
        /// <summary>Metres that one pixel covers, about. Edges are blended over this distance.</summary>
        internal float Pixel;
        internal int Seed;
        /// <summary>Left and right have their own texture, so they can look different.</summary>
        internal bool SidesDiffer;
        internal bool HasFins;
    }

    /// <summary>
    /// Paints a generated livery in place of NO Aces High's LiveryPaint.Paint: the same input and the same kind of
    /// result, with schemes that follow the aircraft's edges, soft-edged shapes and only the thin marks of its own relief.
    /// </summary>
    internal sealed class Skin
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int StripRows = 128;
        private const byte SharedTopBottom = 2;
        private const byte Fin = 1, Wing = 2;

        private readonly MethodInfo strip, dilate;
        private readonly FieldInfo covered, position, normal, region, shared, rows;
        private readonly FieldInfo bounds, triangles, regions;
        private readonly FieldInfo a, b, c;

        /// <exception cref="MissingMemberException">NO Aces High has changed.</exception>
        internal Skin(Assembly mod)
        {
            Type map = Find(mod, "LiveryMap"), surface = Find(mod, "LiverySurface");
            Type triangle = map.GetNestedType("Tri", Any) ?? throw new MissingMemberException("LiveryMap", "Tri");
            strip = Method(map, "Strip");
            dilate = Method(map, "Dilate");
            covered = Field(map, "Covered");
            position = Field(map, "Position");
            normal = Field(map, "Normal");
            region = Field(map, "Region");
            shared = Field(map, "Shared");
            rows = Field(map, "Rows");
            bounds = Field(surface, "Bounds");
            triangles = Field(surface, "Skin");
            regions = Field(surface, "Regions");
            a = Field(triangle, "A");
            b = Field(triangle, "B");
            c = Field(triangle, "C");
        }

        internal Color32[] Paint(object surface, byte[] detail, int size, Scheme scheme, int seed, float finLow, float finHigh, bool sidesDiffer)
        {
            var box = (Bounds)bounds.GetValue(surface);
            var jet = new Jet
            {
                Min = box.min, Max = box.max, Seed = seed, SidesDiffer = sidesDiffer, HasFins = finHigh > finLow,
                Length = Mathf.Max(box.size.z, 1f), Tall = Mathf.Max(box.size.y, 0.5f), Middle = box.center.y,
                HalfSpan = Mathf.Max(0.5f, Mathf.Max(Mathf.Abs(box.min.x), Mathf.Abs(box.max.x)))
            };
            // Unwrapped aircraft fill about half of their texture; both sides of the wings and body come to about this much skin.
            jet.Pixel = Mathf.Clamp(Mathf.Sqrt(jet.Length * jet.HalfSpan * 5f) / size, 0.004f, 0.05f);
            Outlines(surface, jet, out Planform above, out Planform side);

            float[] relief = detail == null ? null : Relief.Thin(detail, size);
            var pixels = new Color32[size * size];
            var painted = new bool[size * size];
            Parallel.For(0, (size + StripRows - 1) / StripRows, new ParallelOptions { MaxDegreeOfParallelism = 3 }, () => (object)null, (part, state, map) =>
            {
                int first = part * StripRows;
                map = strip.Invoke(null, new[] { surface, size, first, Math.Min(StripRows, size - first), map });
                var has = (bool[])covered.GetValue(map);
                var at = (Vector3[])position.GetValue(map);
                var facing = (Vector3[])normal.GetValue(map);
                var where = (byte[])region.GetValue(map);
                var uses = (byte[])shared.GetValue(map);
                int count = (int)rows.GetValue(map) * size;
                for (int i = 0; i < count; i++)
                {
                    int pixel = first * size + i;
                    if (!has[i])
                    {
                        pixels[pixel] = scheme.Base;
                        continue;
                    }
                    painted[pixel] = true;
                    Vector3 p = at[i], n = facing[i];
                    var spot = new Spot
                    {
                        At = p, Normal = n, Out = Mathf.Abs(p.x), Back = (jet.Max.z - p.z) / jet.Length, Span = Mathf.Abs(p.x) / jet.HalfSpan,
                        Fin = where[i] == Fin, Wing = where[i] == Wing, BothSides = (uses[i] & SharedTopBottom) != 0
                    };
                    spot.Top = spot.BothSides || n.y > -0.15f;
                    Planform outline = spot.Fin ? side : above;
                    float crossing = spot.Fin ? p.y : spot.Out;
                    spot.FromFront = outline.FromFront(crossing, p.z);
                    spot.FromRear = outline.FromRear(crossing, p.z);
                    if (spot.Fin) spot.Height = Mathf.InverseLerp(finLow, finHigh, p.y);
                    pixels[pixel] = Finish(scheme.At(spot, jet), scheme, spot, jet, relief == null ? 0f : relief[pixel]);
                }
                return map;
            }, map => { });
            dilate.Invoke(null, new object[] { pixels, painted, size, 3 });
            return pixels;
        }

        /// <summary>Slightly different panels, wear along the airflow and the aircraft's own seams.</summary>
        private static Color32 Finish(Color colour, Scheme scheme, Spot spot, Jet jet, float relief)
        {
            float cross = spot.Fin ? spot.At.y : spot.At.x;
            float panel = Noise.Hash(Mathf.FloorToInt(cross / 1.15f + 40f), Mathf.FloorToInt(spot.At.z / 1.9f + 40f), jet.Seed + (spot.Top ? 0 : 7)) - 0.5f;
            float light = 1f + panel * 0.05f * scheme.Panels;
            if (scheme.Wear > 0f)
            {
                // Long in the direction of the airflow and short across it.
                float streak = Noise.Rough(cross * 2.6f, spot.At.z * 0.32f, jet.Seed + 20) - 0.5f;
                float blotch = Noise.Rough(cross * 0.7f, spot.At.z * 0.7f, jet.Seed + 30) - 0.5f;
                light += (streak * 0.22f + blotch * 0.16f) * scheme.Wear;
            }
            // Seams are cut into dark paint as well, but on black a darker line can't be seen, so there they are lighter.
            float strength = colour.grayscale > 0.12f ? relief * 0.9f : -relief * 0.8f;
            light = Mathf.Clamp(light + strength, 0.55f, 1.5f);
            float lift = colour.grayscale > 0.12f ? 0f : Mathf.Max(0f, strength) * 0.12f;
            return new Color(Mathf.Clamp01(colour.r * light + lift), Mathf.Clamp01(colour.g * light + lift), Mathf.Clamp01(colour.b * light + lift), 1f);
        }

        private void Outlines(object surface, Jet jet, out Planform above, out Planform side)
        {
            above = new Planform(0f, jet.HalfSpan, jet.Min.z, jet.Max.z);
            side = new Planform(jet.Min.y, jet.Max.y, jet.Min.z, jet.Max.z);
            var all = (IList)triangles.GetValue(surface);
            var where = (byte[])regions.GetValue(surface);
            for (int i = 0; i < all.Count; i++)
            {
                object triangle = all[i];
                var one = (Vector3)a.GetValue(triangle);
                var two = (Vector3)b.GetValue(triangle);
                var three = (Vector3)c.GetValue(triangle);
                if (where[i] == Fin) side.Add(new Vector2(one.y, one.z), new Vector2(two.y, two.z), new Vector2(three.y, three.z));
                else above.Add(new Vector2(Mathf.Abs(one.x), one.z), new Vector2(Mathf.Abs(two.x), two.z), new Vector2(Mathf.Abs(three.x), three.z));
            }
            above.Finish();
            side.Finish();
        }

        private static Type Find(Assembly mod, string name) => mod.GetType("NOAcesHigh." + name, true);
        private static FieldInfo Field(Type type, string name) => type.GetField(name, Any) ?? throw new MissingFieldException(type.Name, name);
        private static MethodInfo Method(Type type, string name) => type.GetMethod(name, Any) ?? throw new MissingMethodException(type.Name, name);
    }
}
