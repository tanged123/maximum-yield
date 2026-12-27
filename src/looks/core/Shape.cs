using UnityEngine;

namespace Looks;

/// <summary>The points and faces of one mesh, as our files hold them.</summary>
internal sealed class Shape
{
    internal Vector3[] Points, Normals;

    /// <summary>Where each point is on the sheet of paint.</summary>
    internal Vector2[] Places;

    /// <summary>The corners of the triangles, one list for each material.</summary>
    internal ushort[][] Corners;

    /// <summary>All points, then all normals, then all places. The corners follow in each file's own way.</summary>
    internal static Shape Read(Reader file, int count) => new Shape { Points = file.Many<Vector3>(count), Normals = file.Many<Vector3>(count), Places = file.Many<Vector2>(count) };

    /// <summary>The same, but point by point.</summary>
    internal static Shape ReadMixed(Reader file, int count)
    {
        var shape = new Shape { Points = new Vector3[count], Normals = new Vector3[count], Places = new Vector2[count] };
        Corner[] corners = file.Many<Corner>(count);
        for (int i = 0; i < count; i++) (shape.Points[i], shape.Normals[i], shape.Places[i]) = (corners[i].Point, corners[i].Normal, corners[i].Place);
        return shape;
    }

    private struct Corner
    {
#pragma warning disable 649 // Read from the file as a whole.
        internal Vector3 Point, Normal;
        internal Vector2 Place;
#pragma warning restore 649
    }

    /// <summary>Puts it into an empty mesh.</summary>
    internal Mesh Fill(Mesh mesh)
    {
        mesh.SetVertices(Points);
        mesh.SetNormals(Normals);
        mesh.SetUVs(0, Places);
        mesh.subMeshCount = Corners.Length;
        for (int material = 0; material < Corners.Length; material++) mesh.SetTriangles(Corners[material], material, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
