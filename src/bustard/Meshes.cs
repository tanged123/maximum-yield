using System.Linq;
using UnityEngine;

namespace Bustard;

/// <summary>Turns the model's numbers into the game's meshes, once. All Bustards share them.</summary>
internal static class Meshes
{
    internal static Mesh[] Make(Model.Piece piece) => piece.Shapes.Select((shape, level) => Make(shape, $"UC-48 {piece.Part} {piece.Holder} {level}")).ToArray();

    private static Mesh Make(Model.Shape shape, string name)
    {
        int count = shape.Count;
        Vector3[] places = new Vector3[count], normals = new Vector3[count];
        var uv = new Vector2[count];
        var tangents = new Vector4[count];
        float[] n = shape.Corners;
        for (int i = 0, k = 0; i < count; i++, k += Model.Shape.Numbers)
        {
            places[i] = new Vector3(n[k], n[k + 1], n[k + 2]);
            normals[i] = new Vector3(n[k + 3], n[k + 4], n[k + 5]);
            uv[i] = new Vector2(n[k + 6], n[k + 7]);
            tangents[i] = new Vector4(n[k + 8], n[k + 9], n[k + 10], n[k + 11]);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(places);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTangents(tangents);
        mesh.SetTriangles(shape.Triangles, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    /// <summary>What is left of a blade that broke off this far from its hub: whatever lies further out is pulled in to there.</summary>
    internal static Mesh Cut(Model.Shape shape, Vector3 hub, Vector3 outwards, float at, string name)
    {
        var left = new Model.Shape { Corners = (float[])shape.Corners.Clone(), Triangles = shape.Triangles };
        for (int k = 0; k < left.Corners.Length; k += Model.Shape.Numbers)
        {
            float over = Vector3.Dot(new Vector3(left.Corners[k], left.Corners[k + 1], left.Corners[k + 2]) - hub, outwards) - at;
            if (over <= 0f) continue;
            for (int axis = 0; axis < 3; axis++) left.Corners[k + axis] -= over * outwards[axis];
        }
        return Make(left, name);
    }

    /// <summary>A closed shape for shots and crashes, in the axes of the part that wears it.</summary>
    internal static Mesh Make(Model.Solid solid, Transform aircraft, Transform part)
    {
        var points = new Vector3[solid.Points.Length / 3];
        for (int i = 0; i < points.Length; i++)
            points[i] = part.InverseTransformPoint(aircraft.TransformPoint(new Vector3(solid.Points[3 * i], solid.Points[3 * i + 1], solid.Points[3 * i + 2])));
        var mesh = new Mesh { name = "UC-48 solid " + solid.Part };
        mesh.SetVertices(points);
        mesh.SetTriangles(solid.Triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
