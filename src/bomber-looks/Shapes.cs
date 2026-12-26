using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BomberLooks;

/// <summary>
/// Adds our fittings to the mods' own parts. Each part keeps its faces and gets ours behind them in the same mesh, so how it
/// moves, breaks off and is painted stays the mod's, and nothing more has to be drawn.
/// </summary>
internal static class Shapes
{
    private static readonly Dictionary<string, Dictionary<string, Data.Addition>> additions = new Dictionary<string, Dictionary<string, Data.Addition>>();

    /// <summary>The finished meshes, which every aircraft of a kind shares. Left and right parts may start from the same mesh of the mod.</summary>
    private static readonly Dictionary<(Mesh, Data.Addition), Mesh> finished = new Dictionary<(Mesh, Data.Addition), Mesh>();
    private static bool stopped;

    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    [HarmonyPostfix]
    private static void AfterAwake(Aircraft __instance)
    {
        if (stopped) return;
        try
        {
            Look look = Look.Of(__instance);
            if (look == null) return;
            bool first = !additions.ContainsKey(look.Key);
            if (first) additions.Add(look.Key, Data.ReadAdditions(Data.Unpack(look.Shapes)).ToDictionary(a => a.Path));
            Transform root = __instance.transform;
            string[] left = additions[look.Key].Values.Where(a => !Change(a.Path.Length == 0 ? root : root.Find(a.Path), a)).Select(a => a.Path.Length == 0 ? root.name : a.Path).ToArray();
            if (look == Look.Praetor) NoseLeg(root);
            int all = additions[look.Key].Count;
            if (first) Plugin.Log.LogInfo($"{look.Files} shapes: {all - left.Length} of {all} parts changed" + (left.Length > 0 ? ", not " + string.Join(", ", left) : ""));
        }
        catch (Exception problem)
        {
            stopped = true;
            Plugin.Report("Shapes", problem);
        }
    }

    private static bool Change(Transform part, Data.Addition addition)
    {
        if (part == null || !part.TryGetComponent(out MeshFilter filter)) return false;
        Mesh old = filter.sharedMesh;
        // Another version of the mod may have changed the part, and our fittings would hang in the air.
        if (old == null || !old.isReadable || old.vertexCount != addition.Before || addition.Material >= old.subMeshCount) return false;
        if (!finished.TryGetValue((old, addition), out Mesh mesh)) finished.Add((old, addition), mesh = Join(old, addition));
        filter.sharedMesh = mesh;
        return true;
    }

    private static Mesh Join(Mesh old, Data.Addition addition)
    {
        List<Vector3> points = old.vertices.ToList(), normals = old.normals.ToList();
        List<Vector4> tangents = old.tangents.ToList();
        List<Vector2> places = old.uv.ToList();
        points.AddRange(addition.Points);
        normals.AddRange(addition.Normals);
        tangents.AddRange(addition.Normals.Select(Across));
        places.AddRange(addition.Places);

        int[] worn = old.GetTriangles(addition.Material);
        foreach ((Vector2 by, ushort[] faces) in addition.Moves)
            foreach (int corner in faces.SelectMany(face => new[] { face * 3, face * 3 + 1, face * 3 + 2 }))
            {
                // The faces beside it keep the old corner, so the moved one gets its own.
                int from = worn[corner];
                worn[corner] = points.Count;
                points.Add(points[from]);
                normals.Add(normals[from]);
                tangents.Add(tangents[from]);
                places.Add(places[from] + by);
            }

        var mesh = new Mesh { name = old.name + " (Bomber Looks)", subMeshCount = old.subMeshCount };
        if (points.Count > ushort.MaxValue) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, places);
        for (int m = 0; m < old.subMeshCount; m++)
            mesh.SetTriangles(m == addition.Material ? worn.Concat(addition.Faces.Select(i => i + addition.Before)).ToArray() : old.GetTriangles(m), m, false);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Our fittings lie on even spots of the paint sheet, so any direction along the surface will do for the relief.</summary>
    internal static Vector4 Across(Vector3 normal)
    {
        Vector3 along = Vector3.Cross(normal, Math.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        return new Vector4(along.x, along.y, along.z, 1f);
    }

    /// <summary>
    /// The Praetor's nose gear leg is the Centurion's, but wears the Praetor's hull paint, which puts random bits of panel
    /// on it. The wheel beside it has the right material.
    /// </summary>
    private static void NoseLeg(Transform root)
    {
        const string gear = "fuselage_F/cockpit/gearhinge_F/gear_F/";
        Transform leg = root.Find(gear + "gear_F_mesh"), wheel = root.Find(gear + "gear_unsprung_F/wheel_F/wheel_F_mesh");
        if (leg == null || wheel == null || !leg.TryGetComponent(out Renderer wrong) || !wheel.TryGetComponent(out Renderer right)) return;
        Material[] materials = wrong.sharedMaterials;
        if (materials.Length == 0 || materials[0] == null || !materials[0].name.StartsWith(Look.Praetor.Skin, StringComparison.Ordinal)) return;
        materials[0] = right.sharedMaterial;
        wrong.sharedMaterials = materials;
    }
}
