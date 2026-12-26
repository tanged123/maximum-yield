using System.Collections.Generic;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>A small mesh put together from turned parts, rods and boxes. Every edge between two of its faces is a hard one.</summary>
internal sealed class Shape
{
    internal readonly List<Vector3> Points = new(), Normals = new();
    internal readonly List<int> Triangles = new();

    /// <summary>
    /// A part turned on a lathe around the line from <paramref name="from"/> towards <paramref name="to"/>. The profile is
    /// pairs of distance along the line and radius, in metres. Its ends are closed.
    /// </summary>
    internal Shape Turned(Vector3 from, Vector3 to, int sides, params float[] profile)
    {
        Vector3 along = (to - from).normalized;
        Vector3 across = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, third = Vector3.Cross(along, across);
        Vector3 Around(int side)
        {
            float angle = 2f * Mathf.PI * side / sides;
            return across * Mathf.Cos(angle) + third * Mathf.Sin(angle);
        }
        void Ring(float place0, float radius0, float place1, float radius1)
        {
            var slope = new Vector2(place1 - place0, radius1 - radius0).normalized;
            int first = Points.Count;
            for (int side = 0; side <= sides; side++)
            {
                Vector3 outwards = Around(side), normal = (outwards * slope.x - along * slope.y).normalized;
                Point(from + along * place0 + outwards * radius0, normal);
                Point(from + along * place1 + outwards * radius1, normal);
                if (side > 0) Face(first + 2 * side - 2, first + 2 * side - 1, first + 2 * side + 1, first + 2 * side);
            }
        }
        int last = profile.Length - 2;
        Ring(profile[0], 0f, profile[0], profile[1]);
        for (int i = 0; i < last; i += 2) Ring(profile[i], profile[i + 1], profile[i + 2], profile[i + 3]);
        Ring(profile[last], profile[last + 1], profile[last], 0f);
        return this;
    }

    internal Shape Rod(Vector3 from, Vector3 to, float radius, int sides = 10) => Turned(from, to, sides, 0f, radius, (to - from).magnitude, radius);

    /// <summary>A plate with a flat outline, given as corners in order around it, and a thickness to both sides.</summary>
    internal Shape Plate(Vector3 thickness, params Vector3[] outline)
    {
        Vector3 middle = Vector3.zero;
        foreach (Vector3 corner in outline) middle += corner / outline.Length;
        foreach (Vector3 side in new[] { thickness, -thickness })
        {
            int first = Points.Count;
            foreach (Vector3 corner in outline) Point(corner + side, side.normalized);
            for (int i = 1; i < outline.Length - 1; i++) Face(first, first + i, first + i + 1);
        }
        for (int i = 0; i < outline.Length; i++)
        {
            Vector3 a = outline[i], b = outline[(i + 1) % outline.Length], normal = Vector3.Cross(b - a, thickness).normalized;
            if (Vector3.Dot(normal, (a + b) / 2f - middle) < 0f) normal = -normal;
            int first = Points.Count;
            foreach (Vector3 point in new[] { a - thickness, b - thickness, b + thickness, a + thickness }) Point(point, normal);
            Face(first, first + 1, first + 2, first + 3);
        }
        return this;
    }

    internal Shape Box(Vector3 middle, float x, float y, float z) => Plate(new Vector3(0f, 0f, z / 2f),
        middle + new Vector3(-x / 2f, -y / 2f, 0f), middle + new Vector3(x / 2f, -y / 2f, 0f), middle + new Vector3(x / 2f, y / 2f, 0f), middle + new Vector3(-x / 2f, y / 2f, 0f));

    internal Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(Points);
        mesh.SetNormals(Normals);
        mesh.SetUVs(0, new Vector2[Points.Count]);
        mesh.SetTriangles(Triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Point(Vector3 place, Vector3 normal)
    {
        Points.Add(place);
        Normals.Add(normal);
    }

    /// <summary>Adds a face of three or four corners, turned so that the side its normals point to is the visible one.</summary>
    private void Face(params int[] corners)
    {
        for (int i = 1; i < corners.Length - 1; i++)
        {
            int a = corners[0], b = corners[i], c = corners[i + 1];
            Vector3 facing = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
            if (facing.sqrMagnitude < 1e-14f) continue; // the middle of a closed end
            Triangles.AddRange(Vector3.Dot(facing, Normals[a] + Normals[b] + Normals[c]) > 0f ? new[] { a, b, c } : new[] { a, c, b });
        }
    }
}
