using System.Collections.Generic;
using UnityEngine;

namespace Peregrine;

/// <summary>Turns our numbers into the game's meshes.</summary>
internal static class Meshes
{
    /// <summary>Places in the picture of our own shapes: plain hull, and the dark grey behind doors (model/paint.py).</summary>
    private static readonly Vector2 HullWhite = new Vector2(3f / 12f, -3.2f / 24f + .5f), Lining = new Vector2(8.5f / 12f, 2.6f / 24f + .5f);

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

    /// <summary>A piece of a sweeping wing. Its one blend shape goes through all the stages, with the weight as the sweep in percent.</summary>
    internal static Mesh Bending(WingShapes.Piece piece, float[] stages, bool mirrored)
    {
        Mesh mesh = Empty("FR-88 sweeping " + piece.Part, piece.Corners, Vector3.zero, mirrored);
        var order = new int[piece.Triangles.Length];
        for (int i = 0; i < order.Length; i++) order[i] = piece.Triangles[mirrored && i % 3 != 0 ? i + (i % 3 == 1 ? 1 : -1) : i];
        mesh.SetTriangles(order, 0);
        // The hull has a relief.
        if (piece.OfHull) mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (piece.Bending.Length == 0) return mesh;

        Vector3[] places = new Vector3[mesh.vertexCount], normals = new Vector3[mesh.vertexCount];
        float side = mirrored ? -1f : 1f;
        for (int stage = 0; stage < stages.Length; stage++)
        {
            float[] bend = piece.Bends[stage];
            for (int i = 0, k = 0; i < piece.Bending.Length; i++, k += WingShapes.Changes)
            {
                places[piece.Bending[i]] = new Vector3(bend[k] * side, bend[k + 1], bend[k + 2]);
                normals[piece.Bending[i]] = new Vector3(bend[k + 3] * side, bend[k + 4], bend[k + 5]);
            }
            mesh.AddBlendShapeFrame("sweep", stages[stage] * 100f, places, normals, null);
        }
        return mesh;
    }

    /// <summary>
    /// The canopy's glass as a painted cover, all in the hull's white, and closed from inside as well. Only the triangles that face
    /// outwards are used, because the glass also has every one of them turned inwards, in the same place.
    /// </summary>
    internal static Mesh Cover(Mesh glass)
    {
        Vector3[] places = glass.vertices, normals = glass.normals;
        int count = places.Length;
        int[] triangles = Outwards(places, glass.triangles, glass.bounds.center);
        var numbers = new float[count * 2 * Shapes.Numbers];
        for (int i = 0; i < count * 2; i++)
        {
            Vector3 place = places[i % count], normal = i < count ? normals[i] : -normals[i - count];
            Vector2 picture = i < count ? HullWhite : Lining;
            new[] { place.x, place.y, place.z, normal.x, normal.y, normal.z, picture.x, picture.y }.CopyTo(numbers, i * Shapes.Numbers);
        }
        var order = new int[triangles.Length * 2];
        for (int i = 0; i < triangles.Length; i++)
        {
            order[i] = triangles[i];
            order[triangles.Length + i] = count + triangles[i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1];
        }
        Mesh cover = Empty("FR-88 cover", numbers, Vector3.zero, false);
        cover.SetTriangles(order, 0);
        cover.RecalculateBounds();
        cover.UploadMeshData(true);
        return cover;
    }

    /// <summary>The triangles of a bulging surface that face away from its middle.</summary>
    private static int[] Outwards(Vector3[] places, int[] triangles, Vector3 middle)
    {
        var kept = new List<int>(triangles.Length);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = places[triangles[i]], b = places[triangles[i + 1]], c = places[triangles[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - middle) > 0f) kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
        }
        return kept.ToArray();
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
