using UnityEngine;

namespace Peregrine;

/// <summary>Turns our numbers into the game's meshes.</summary>
internal static class Meshes
{
    /// <summary>A shape in the aircraft's axes, or relative to a point there.</summary>
    internal static Mesh Make(Shapes.Piece piece, Vector3 origin = default)
    {
        Mesh mesh = Empty("FR-88 " + piece.Part, piece.Corners, origin, false);
        mesh.SetTriangles(piece.Triangles, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    /// <summary>Loose triangles. For the left side they are mirrored, and turned round so that they still face outwards.</summary>
    internal static Mesh Make(string name, float[] corners, bool mirrored)
    {
        Mesh mesh = Empty(name, corners, Vector3.zero, mirrored);
        var order = new int[corners.Length / Shapes.Numbers];
        for (int i = 0; i < order.Length; i++) order[i] = mirrored && i % 3 != 0 ? i + (i % 3 == 1 ? 1 : -1) : i;
        mesh.SetTriangles(order, 0);
        // These wear the tiles, which have a relief.
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh Empty(string name, float[] numbers, Vector3 origin, bool mirrored)
    {
        int count = numbers.Length / Shapes.Numbers;
        Vector3[] places = new Vector3[count], normals = new Vector3[count];
        var picture = new Vector2[count];
        var tangents = new Vector4[count];
        float side = mirrored ? -1f : 1f;
        for (int i = 0, k = 0; i < count; i++, k += Shapes.Numbers)
        {
            places[i] = new Vector3(numbers[k] * side, numbers[k + 1], numbers[k + 2]) - origin;
            normals[i] = new Vector3(numbers[k + 3] * side, numbers[k + 4], numbers[k + 5]);
            picture[i] = new Vector2(numbers[k + 6], numbers[k + 7]);
            // Our own skin has no relief, so any direction along the surface will do.
            Vector3 along = Vector3.Cross(normals[i], Mathf.Abs(normals[i].y) < .9f ? Vector3.up : Vector3.forward).normalized;
            tangents[i] = new Vector4(along.x, along.y, along.z, -1f);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(places);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, picture);
        mesh.SetTangents(tangents);
        return mesh;
    }

    /// <summary>
    /// The Huntsman's shape with its inlets and exhausts enlarged, or null where nothing moves.
    /// </summary>
    internal static Mesh Warped(Mesh mesh, Matrix4x4 toAircraft)
    {
        Vector3[] places = mesh.vertices;
        bool near = false;
        for (int i = 0; i < places.Length && !near; i++)
        {
            Vector3 place = toAircraft.MultiplyPoint3x4(places[i]);
            near = Warp.Near(place.x, place.z);
        }
        if (!near) return null;

        Vector3[] normals = mesh.normals;
        Matrix4x4 back = toAircraft.inverse;
        bool moved = false;
        for (int i = 0; i < places.Length; i++)
        {
            Vector3 place = toAircraft.MultiplyPoint3x4(places[i]);
            double x = place.x, y = place.y, z = place.z;
            Warp.Move(ref x, ref y, ref z);
            var after = new Vector3((float)x, (float)y, (float)z);
            if ((after - place).sqrMagnitude < 1e-10f) continue;
            moved = true;
            places[i] = back.MultiplyPoint3x4(after);
            if (normals.Length == 0) continue;
            Vector3 normal = toAircraft.MultiplyVector(normals[i]);
            double nx = normal.x, ny = normal.y, nz = normal.z;
            Warp.Turn(place.x, place.y, place.z, ref nx, ref ny, ref nz);
            normals[i] = back.MultiplyVector(new Vector3((float)nx, (float)ny, (float)nz)).normalized;
        }
        if (!moved) return null;
        Mesh warped = Object.Instantiate(mesh);
        warped.name = mesh.name + " FR-88";
        warped.vertices = places;
        if (normals.Length > 0) warped.normals = normals;
        warped.RecalculateBounds();
        warped.UploadMeshData(true);
        return warped;
    }
}
