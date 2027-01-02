using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Mantis.Family;

namespace Mantis.Look;

/// <summary>
/// The Mantis's flaps, doors and hatches have one colour and no place on a picture. This gives them one, seen from above and from below, so that a
/// livery's camouflage runs on over them. The painting tools use the same numbers.
/// </summary>
internal static class PaintMap
{
    /// <summary>One side of the picture is this long on the aircraft. The upper half of the picture shows its underside, the lower half its top.</summary>
    internal const float Metres = 25.6f, Front = 6.2f, Back = Front - Metres / 2f;

    /// <summary>A face that looks down more than this belongs to the underside.</summary>
    private const float Down = -0.3f;

    internal static Vector2 Place(Vector3 at, bool under) => new Vector2(0.5f + at.X / Metres, Math.Clamp((at.Z - Back) / Metres, 0.001f, 0.499f) + (under ? 0.5f : 0f));

    /// <summary>Gives the faces of one material a place as seen from below. They get corners of their own.</summary>
    internal static Sheet Under(Sheet whole, int part)
    {
        int old = whole.At.Length;
        int[] its = whole.Faces[part].Distinct().ToArray();
        Dictionary<int, int> to = its.Select((from, i) => (from, old + i)).ToDictionary(pair => pair.from, pair => pair.Item2);
        T[] More<T>(T[] all) => all.Concat(its.Select(i => all[i])).ToArray();
        return new Sheet
        {
            At = More(whole.At), Normal = More(whole.Normal), Tangent = More(whole.Tangent), Uv = whole.Uv.Concat(its.Select(i => Place(whole.At[i], true))).ToArray(),
            Faces = whole.Faces.Select((faces, i) => i == part ? faces.Select(corner => to[corner]).ToArray() : faces).ToArray()
        };
    }

    /// <param name="onAircraft">From the piece's own frame to the aircraft's. It may mirror.</param>
    internal static Sheet Onto(Sheet piece, Matrix4x4 onAircraft)
    {
        float hand = onAircraft.GetDeterminant() < 0f ? -1f : 1f;
        Vector3[] at = piece.At.Select(one => Vector3.Transform(one, onAircraft)).ToArray();
        var source = new List<int>();
        var place = new List<Vector2>();
        var corners = new Dictionary<(int, bool), int>();
        int Corner(int i, bool under)
        {
            if (corners.TryGetValue((i, under), out int known)) return known;
            source.Add(i);
            place.Add(Place(at[i], under));
            return corners[(i, under)] = source.Count - 1;
        }
        int[][] faces = piece.Faces.Select(part =>
        {
            var its = new int[part.Length];
            for (int i = 0; i < part.Length; i += 3)
            {
                Vector3 facing = Vector3.Cross(at[part[i + 1]] - at[part[i]], at[part[i + 2]] - at[part[i]]) * hand;
                bool under = facing.Y < Down * facing.Length();
                for (int k = 0; k < 3; k++) its[i + k] = Corner(part[i + k], under);
            }
            return its;
        }).ToArray();
        return new Sheet
        {
            At = source.Select(i => piece.At[i]).ToArray(), Normal = source.Select(i => piece.Normal[i]).ToArray(), Tangent = source.Select(i => piece.Tangent[i]).ToArray(),
            Uv = place.ToArray(), Faces = faces
        };
    }
}
