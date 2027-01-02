using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Flat = System.Numerics.Vector3;

namespace Mantis.Family;

/// <summary>The Mantis's model in the game: reads its one large surface, and puts changed ones and new ones in place.</summary>
internal static class Skins
{
    internal static Vector3 Real(Flat at) => new Vector3(at.X, at.Y, at.Z);

    internal static Quaternion Real(System.Numerics.Quaternion turn) => new Quaternion(turn.X, turn.Y, turn.Z, turn.W);

    /// <summary>The hull with both wings. Everything else of the model is small separate pieces.</summary>
    internal static MeshFilter Body(Transform prefab)
    {
        Transform body = prefab.Find("V23 Visuals/Body");
        MeshFilter shape = body == null ? null : body.GetComponent<MeshFilter>();
        if (shape == null || shape.sharedMesh == null || !shape.sharedMesh.isReadable) throw new InvalidOperationException("the Mantis's hull isn't where it was");
        return shape;
    }

    internal static Sheet Read(Mesh mesh)
    {
        int count = mesh.vertexCount;
        Vector3[] at = mesh.vertices, normal = mesh.normals;
        Vector4[] tangent = mesh.tangents;
        Vector2[] uv = mesh.uv;
        if (normal.Length != count) throw new InvalidOperationException("the hull has no normals");
        return new Sheet
        {
            At = at.Select(one => new Flat(one.x, one.y, one.z)).ToArray(),
            Normal = normal.Select(one => new Flat(one.x, one.y, one.z)).ToArray(),
            Tangent = Enumerable.Range(0, count).Select(i => i < tangent.Length ? new System.Numerics.Vector4(tangent[i].x, tangent[i].y, tangent[i].z, tangent[i].w) : new System.Numerics.Vector4(0f, 0f, 1f, 1f)).ToArray(),
            Uv = Enumerable.Range(0, count).Select(i => i < uv.Length ? new System.Numerics.Vector2(uv[i].x, uv[i].y) : default).ToArray(),
            Faces = Enumerable.Range(0, mesh.subMeshCount).Select(mesh.GetTriangles).ToArray()
        };
    }

    /// <param name="readable">For one that will be cut later.</param>
    internal static Mesh Make(Sheet sheet, string name, bool readable = false)
    {
        var mesh = new Mesh { name = name, indexFormat = sheet.At.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(sheet.At.Select(Real).ToArray());
        mesh.SetNormals(sheet.Normal.Select(Real).ToArray());
        mesh.SetTangents(sheet.Tangent.Select(one => new Vector4(one.X, one.Y, one.Z, one.W)).ToArray());
        mesh.SetUVs(0, sheet.Uv.Select(one => new Vector2(one.X, one.Y)).ToArray());
        mesh.subMeshCount = sheet.Faces.Length;
        for (int i = 0; i < sheet.Faces.Length; i++) mesh.SetTriangles(sheet.Faces[i], i, false);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(!readable);
        return mesh;
    }

    /// <summary>A new piece that stands in the same frame as its parent.</summary>
    internal static GameObject Piece(string name, Transform parent, Mesh mesh, Material[] materials)
    {
        var piece = new GameObject(name) { layer = parent.gameObject.layer };
        piece.transform.SetParent(parent, false);
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return piece;
    }

    /// <summary>One of the model's own materials, by its name.</summary>
    internal static Material Paint(Transform prefab, string name) =>
        prefab.GetComponentsInChildren<MeshRenderer>(true).SelectMany(one => one.sharedMaterials).FirstOrDefault(one => one != null && one.name == name)
        ?? throw new InvalidOperationException($"the Mantis has no material {name}");

    /// <summary>A piece of the model that is drawn.</summary>
    internal static MeshRenderer Named(Transform prefab, string name) =>
        Pieces(prefab).Select(one => one.Piece).FirstOrDefault(piece => piece.name == name) ?? throw new InvalidOperationException($"the Mantis has no {name}");

    /// <summary>The same transformation in the other library, which multiplies from the other side.</summary>
    internal static System.Numerics.Matrix4x4 Flat(Matrix4x4 m) => new System.Numerics.Matrix4x4(
        m.m00, m.m10, m.m20, 0f, m.m01, m.m11, m.m21, 0f, m.m02, m.m12, m.m22, 0f, m.m03, m.m13, m.m23, 1f);

    /// <summary>The model's small pieces that are drawn, with the middle of each, seen from the aircraft.</summary>
    internal static IEnumerable<(MeshRenderer Piece, Vector3 Middle)> Pieces(Transform prefab)
    {
        foreach (MeshRenderer piece in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            Mesh mesh = piece.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (!piece.enabled || mesh == null || !IsOn(piece.transform, prefab)) continue;
            yield return (piece, prefab.InverseTransformPoint(piece.transform.TransformPoint(mesh.bounds.center)));
        }
    }

    /// <summary>Whether it is switched on apart from the shelf that the whole template lies on.</summary>
    private static bool IsOn(Transform piece, Transform prefab)
    {
        for (; piece != null && piece != prefab; piece = piece.parent)
            if (!piece.gameObject.activeSelf) return false;
        return true;
    }

    internal static bool IsUnder(Transform piece, string name)
    {
        for (; piece != null; piece = piece.parent)
            if (piece.name == name) return true;
        return false;
    }

    internal static bool IsIn(Transform piece, ICollection<Transform> any)
    {
        for (; piece != null; piece = piece.parent)
            if (any.Contains(piece)) return true;
        return false;
    }

    /// <summary>The nearest parent of this name below the aircraft itself, or null.</summary>
    internal static Transform Above(Transform piece, string name, Transform prefab)
    {
        for (; piece != null && piece != prefab; piece = piece.parent)
            if (piece.name == name) return piece;
        return null;
    }

    /// <summary>Takes pieces out of the scene whose names contain one of these.</summary>
    internal static void Hide(Transform prefab, params string[] names)
    {
        foreach (string name in names)
        {
            MeshRenderer[] found = prefab.GetComponentsInChildren<MeshRenderer>(true).Where(piece => piece.name.Contains(name)).ToArray();
            if (found.Length == 0) throw new InvalidOperationException($"the Mantis has no {name}");
            foreach (MeshRenderer piece in found) piece.enabled = false;
        }
    }
}
