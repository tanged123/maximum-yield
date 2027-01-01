using System.Collections.Generic;
using UnityEngine;

namespace AerialFleetFixes;

/// <summary>
/// Where the Aigaion's launch hall is, where its lamps shine, and how its walls and floor are cut out of the hull. Plain geometry in the ship's
/// metres, so that it can be checked outside the game.
/// </summary>
internal static class Hall
{
    /// <summary>The inside of the hall, from the open stern side to the ramp at the bow.</summary>
    internal const float HalfWidth = 33.5f, Floor = -9.5f, Ceiling = 12.6f, Aft = -92f, Bow = 62f;

    /// <summary>The lamps: one pair in each row, just below the lowest ceiling beams.</summary>
    internal const float LampX = 15f, LampY = 9f;
    internal static readonly float[] Rows = { -70f, -32f, 6f, 44f };

    /// <summary>A lamp ends before the floor of the next row but one, so no more than four shine on a bay: the game draws no more on one object.</summary>
    internal const float Range = 42f;

    internal const int Bays = 5;

    /// <summary>A bay reaches from one row of lamps to the next.</summary>
    internal static float Start(int bay) => bay == 0 ? Aft : Rows[bay - 1];
    internal static float End(int bay) => bay == Bays - 1 ? Bow : Rows[bay];

    internal struct Corner
    {
        internal Vector3 Position, Normal;
        internal Vector2 Uv;

        internal static Corner Between(Corner a, Corner b, float t) => new Corner
        {
            Position = a.Position + (b.Position - a.Position) * t,
            Normal = a.Normal + (b.Normal - a.Normal) * t,
            Uv = a.Uv + (b.Uv - a.Uv) * t,
        };
    }

    /// <summary>Three corners in a row are one triangle.</summary>
    internal sealed class Parts
    {
        internal readonly List<Corner>[] Bay = new List<Corner>[Bays];
        internal readonly List<Corner> Rest = new List<Corner>();
        /// <summary>The triangles, by their first index, that stay as they are.</summary>
        internal readonly List<int> Untouched = new List<int>();
        internal bool Any;
    }

    /// <summary>Shares the triangles of a mesh out among the bays. What lies outside the hall stays with the hull.</summary>
    internal static Parts Cut(Vector3[] positions, Vector3[] normals, Vector2[] uvs, int[] triangles)
    {
        var parts = new Parts();
        for (int bay = 0; bay < Bays; bay++) parts.Bay[bay] = new List<Corner>();
        var inside = new List<Corner>();
        var outside = new List<Corner>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var whole = new List<Corner>(3);
            for (int k = 0; k < 3; k++)
            {
                int index = triangles[i + k];
                whole.Add(new Corner { Position = positions[index], Normal = normals[index], Uv = uvs[index] });
            }
            bool any = false;
            outside.Clear();
            List<Corner> left = Before(whole, Aft, true), right = Before(whole, Bow, false);
            Fan(left, outside);
            Fan(right, outside);
            for (int bay = 0; bay < Bays; bay++)
            {
                List<Corner> piece = Before(Before(whole, Start(bay), false), End(bay), true);
                if (piece.Count < 3) continue;
                bool fits = piece.TrueForAll(corner => Mathf.Abs(corner.Position.x) <= HalfWidth && corner.Position.y >= Floor && corner.Position.y <= Ceiling);
                inside.Clear();
                Fan(piece, inside);
                (fits ? parts.Bay[bay] : outside).AddRange(inside);
                any |= fits;
            }
            if (any) parts.Rest.AddRange(outside);
            else parts.Untouched.Add(i);
            parts.Any |= any;
        }
        return parts;
    }

    /// <summary>The part of a flat shape before, or behind, a line across the ship.</summary>
    private static List<Corner> Before(List<Corner> shape, float z, bool before)
    {
        var result = new List<Corner>(shape.Count + 1);
        for (int i = 0; i < shape.Count; i++)
        {
            Corner a = shape[i], b = shape[(i + 1) % shape.Count];
            float da = before ? z - a.Position.z : a.Position.z - z, db = before ? z - b.Position.z : b.Position.z - z;
            if (da >= 0f) result.Add(a);
            if (da > 0f && db < 0f || da < 0f && db > 0f) result.Add(Corner.Between(a, b, da / (da - db)));
        }
        return result;
    }

    private static void Fan(List<Corner> shape, List<Corner> triangles)
    {
        for (int i = 2; i < shape.Count; i++)
        {
            // A shape that only touches the line has no area.
            if (Vector3.Cross(shape[i - 1].Position - shape[0].Position, shape[i].Position - shape[0].Position).sqrMagnitude < 1e-10f) continue;
            triangles.Add(shape[0]);
            triangles.Add(shape[i - 1]);
            triangles.Add(shape[i]);
        }
    }
}
