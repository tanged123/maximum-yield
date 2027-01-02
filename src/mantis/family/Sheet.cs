using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mantis.Family;

/// <summary>A surface as plain numbers: corners, and triangles for each material. Nothing here needs the game.</summary>
internal sealed class Sheet
{
    internal Vector3[] At, Normal;
    internal Vector4[] Tangent;
    internal Vector2[] Uv;
    internal int[][] Faces;

    /// <summary>The same surface with its corners elsewhere.</summary>
    /// <param name="stretch">How much longer things become along x at a corner, which its normal needs.</param>
    internal Sheet Moved(Func<Vector3, Vector3> place, Func<Vector3, float> stretch) => new Sheet
    {
        At = At.Select(place).ToArray(),
        Normal = Normal.Select((normal, i) => Vector3.Normalize(new Vector3(normal.X / stretch(At[i]), normal.Y, normal.Z))).ToArray(),
        Tangent = Tangent,
        Uv = Uv,
        Faces = Faces
    };

    /// <summary>The same surface seen from another frame, which may be turned or larger but not mirrored or stretched.</summary>
    internal Sheet Through(Matrix4x4 to)
    {
        if (to.IsIdentity) return this;
        return new Sheet
        {
            At = At.Select(at => Vector3.Transform(at, to)).ToArray(),
            Normal = Normal.Select(normal => Vector3.Normalize(Vector3.TransformNormal(normal, to))).ToArray(),
            Tangent = Tangent.Select(tangent => new Vector4(Vector3.Normalize(Vector3.TransformNormal(new Vector3(tangent.X, tangent.Y, tangent.Z), to)), tangent.W)).ToArray(),
            Uv = Uv,
            Faces = Faces
        };
    }

    /// <summary>
    /// Cuts it in two along the plane where a point's share along <paramref name="towards"/> is <paramref name="distance"/>, and closes both
    /// ends. The ends are drawn from their middle, which is right for a wing's cross-section.
    /// </summary>
    /// <param name="end">The material of the closed ends. It may be one more than there are.</param>
    /// <param name="torn">How jagged the line is, in metres. One then looks a little into the ends as well.</param>
    internal (Sheet Near, Sheet Far) Cut(Vector3 towards, float distance, int end, float torn = 0f)
    {
        float[] over = At.Select(at => Vector3.Dot(at, towards) - distance + (torn > 0f ? torn * Ragged(at, towards) : 0f)).ToArray();
        int materials = Math.Max(Faces.Length, end + 1);
        Half near = new Half(this, materials), far = new Half(this, materials);
        var edge = new List<(Vector3 From, Vector3 To)>();
        for (int material = 0; material < Faces.Length; material++)
        {
            int[] faces = Faces[material];
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                bool overA = over[a] > 0f, overB = over[b] > 0f, overC = over[c] > 0f;
                if (overA == overB && overB == overC)
                {
                    (overA ? far : near).Add(material, a, b, c);
                    continue;
                }
                // Turned so that the corner alone on its side comes first.
                (int Alone, int Second, int Third) corner = overA != overB && overA != overC ? (a, b, c) : overB != overA && overB != overC ? (b, c, a) : (c, a, b);
                float second = over[corner.Alone] / (over[corner.Alone] - over[corner.Second]), third = over[corner.Alone] / (over[corner.Alone] - over[corner.Third]);
                Half one = over[corner.Alone] > 0f ? far : near, two = one == far ? near : far;
                one.Faces[material].AddRange(new[] { one.Corner(corner.Alone), one.Between(corner.Alone, corner.Second, second), one.Between(corner.Alone, corner.Third, third) });
                two.Faces[material].AddRange(new[] { two.Between(corner.Alone, corner.Second, second), two.Corner(corner.Second), two.Corner(corner.Third) });
                two.Faces[material].AddRange(new[] { two.Between(corner.Alone, corner.Second, second), two.Corner(corner.Third), two.Between(corner.Alone, corner.Third, third) });
                edge.Add((Vector3.Lerp(At[corner.Alone], At[corner.Second], second), Vector3.Lerp(At[corner.Alone], At[corner.Third], third)));
            }
        }
        near.Close(edge, towards, end, torn * 2f);
        far.Close(edge, -towards, end, torn * 2f);
        return (near.Done(), far.Done());
    }

    /// <summary>A jagged line between -1 and 1, the same wherever two pieces share a place.</summary>
    private static float Ragged(Vector3 at, Vector3 towards)
    {
        float along = MathF.Abs(towards.X) > MathF.Abs(towards.Z) ? at.Z : at.X, across = at.Y;
        return 0.65f * Noise(along / 0.27f, across / 0.27f) + 0.35f * Noise(along / 0.09f + 40f, across / 0.09f);
    }

    /// <summary>Smooth from one point of a grid to the next.</summary>
    private static float Noise(float a, float b)
    {
        float i = MathF.Floor(a), j = MathF.Floor(b), u = a - i, v = b - j;
        float One(float x, float y)
        {
            float mixed = MathF.Abs(MathF.Sin(x * 127.1f + y * 311.7f) * 43758.55f);
            return (mixed - MathF.Floor(mixed)) * 2f - 1f;
        }
        return (One(i, j) * (1f - u) + One(i + 1f, j) * u) * (1f - v) + (One(i, j + 1f) * (1f - u) + One(i + 1f, j + 1f) * u) * v;
    }

    /// <summary>
    /// The same surface with far fewer corners, to be seen from afar: of all corners within a cell of this size that look the same way, one
    /// stands for the rest.
    /// </summary>
    internal Sheet Coarser(float cell)
    {
        var first = new Dictionary<(int, int, int, int), int>();
        var kept = new List<int>();
        int[] to = new int[At.Length];
        for (int i = 0; i < At.Length; i++)
        {
            Vector3 at = At[i] / cell, normal = Normal[i];
            int facing = MathF.Abs(normal.Y) >= MathF.Abs(normal.X) && MathF.Abs(normal.Y) >= MathF.Abs(normal.Z) ? normal.Y > 0f ? 0 : 1
                : MathF.Abs(normal.X) >= MathF.Abs(normal.Z) ? normal.X > 0f ? 2 : 3 : normal.Z > 0f ? 4 : 5;
            var key = ((int)MathF.Round(at.X), (int)MathF.Round(at.Y), (int)MathF.Round(at.Z), facing);
            if (!first.TryGetValue(key, out to[i]))
            {
                first[key] = to[i] = kept.Count;
                kept.Add(i);
            }
        }
        int[] Left(int[] faces) => Enumerable.Range(0, faces.Length / 3).Select(i => (A: to[faces[3 * i]], B: to[faces[3 * i + 1]], C: to[faces[3 * i + 2]]))
            .Where(face => face.A != face.B && face.B != face.C && face.C != face.A).Distinct().SelectMany(face => new[] { face.A, face.B, face.C }).ToArray();
        return new Sheet
        {
            At = kept.Select(i => At[i]).ToArray(), Normal = kept.Select(i => Normal[i]).ToArray(), Tangent = kept.Select(i => Tangent[i]).ToArray(),
            Uv = kept.Select(i => Uv[i]).ToArray(), Faces = Faces.Select(Left).ToArray()
        };
    }

    /// <summary>A smooth dome, such as a radar's, half a stretched ball.</summary>
    /// <param name="centre">The middle of its rim.</param>
    /// <param name="high">How far it stands out, up if positive and down if negative.</param>
    internal static Sheet Dome(Vector3 centre, float halfWidth, float high, float front, float back)
    {
        const int Around = 48, Up = 12;
        var at = new List<Vector3>();
        var normal = new List<Vector3>();
        for (int ring = 0; ring <= Up; ring++)
            for (int step = 0; step <= Around; step++)
            {
                float lift = MathF.PI / 2f * ring / Up, turn = 2f * MathF.PI * step / Around;
                float x = MathF.Cos(lift) * MathF.Cos(turn), y = MathF.Sin(lift), z = MathF.Cos(lift) * MathF.Sin(turn), length = z > 0f ? front : back;
                at.Add(centre + new Vector3(x * halfWidth, y * high, z * length));
                normal.Add(Vector3.Normalize(new Vector3(x / halfWidth, y / high, z / length)));
            }
        var faces = new List<int>();
        for (int ring = 0; ring < Up; ring++)
            for (int step = 0; step < Around; step++)
            {
                int low = ring * (Around + 1) + step, over = low + Around + 1;
                foreach ((int a, int b, int c) in new[] { (low, over, low + 1), (low + 1, over, over + 1) })
                {
                    Vector3 facing = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
                    if (facing.LengthSquared() < 1e-12f) continue; // at the top
                    bool right = Vector3.Dot(facing, normal[a] + normal[b] + normal[c]) > 0f;
                    faces.AddRange(right ? new[] { a, b, c } : new[] { a, c, b });
                }
            }
        return new Sheet
        {
            At = at.ToArray(),
            Normal = normal.ToArray(),
            Tangent = at.Select(_ => new Vector4(0f, 0f, 1f, 1f)).ToArray(),
            Uv = at.Select(point => new Vector2(point.X, point.Z)).ToArray(),
            Faces = new[] { faces.ToArray() }
        };
    }

    private sealed class Half
    {
        internal readonly List<int>[] Faces;
        private readonly Sheet from;
        private readonly Dictionary<(int, int), int> corners = new Dictionary<(int, int), int>();
        private readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
        private readonly List<Vector4> tangent = new List<Vector4>();
        private readonly List<Vector2> uv = new List<Vector2>();

        internal Half(Sheet whole, int materials)
        {
            from = whole;
            Faces = Enumerable.Range(0, materials).Select(_ => new List<int>()).ToArray();
        }

        internal void Add(int material, int a, int b, int c) => Faces[material].AddRange(new[] { Corner(a), Corner(b), Corner(c) });

        internal int Corner(int old) => corners.TryGetValue((old, old), out int known) ? known
            : corners[(old, old)] = New(from.At[old], from.Normal[old], from.Tangent[old], from.Uv[old]);

        internal int Between(int a, int b, float share)
        {
            if (corners.TryGetValue((a, b), out int known)) return known;
            Vector4 along = Vector4.Lerp(from.Tangent[a], from.Tangent[b], share);
            along.W = from.Tangent[a].W;
            return corners[(a, b)] = New(Vector3.Lerp(from.At[a], from.At[b], share), Vector3.Normalize(Vector3.Lerp(from.Normal[a], from.Normal[b], share)), along,
                Vector2.Lerp(from.Uv[a], from.Uv[b], share));
        }

        internal void Close(List<(Vector3 From, Vector3 To)> edge, Vector3 facing, int material, float deep)
        {
            if (edge.Count == 0) return;
            Vector3 middle = Vector3.Zero;
            foreach ((Vector3 start, Vector3 stop) in edge) middle += (start + stop) / (2f * edge.Count);
            middle -= facing * deep;
            bool side = MathF.Abs(facing.X) > MathF.Abs(facing.Z);
            int Flat(Vector3 point) => New(point, facing, side ? new Vector4(0f, 0f, 1f, 1f) : new Vector4(1f, 0f, 0f, 1f), new Vector2(side ? point.Z : point.X, point.Y));
            int centre = Flat(middle);
            foreach ((Vector3 start, Vector3 stop) in edge)
            {
                int a = Flat(start), b = Flat(stop);
                bool right = Vector3.Dot(Vector3.Cross(start - middle, stop - middle), facing) > 0f;
                Faces[material].AddRange(right ? new[] { centre, a, b } : new[] { centre, b, a });
            }
        }

        private int New(Vector3 place, Vector3 facing, Vector4 along, Vector2 picture)
        {
            at.Add(place);
            normal.Add(facing);
            tangent.Add(along);
            uv.Add(picture);
            return at.Count - 1;
        }

        internal Sheet Done() => new Sheet { At = at.ToArray(), Normal = normal.ToArray(), Tangent = tangent.ToArray(), Uv = uv.ToArray(), Faces = Faces.Select(list => list.ToArray()).ToArray() };
    }
}
