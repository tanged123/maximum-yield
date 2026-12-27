using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Looks.Bombers;

/// <summary>
/// Adds our fittings to the mods' own parts. Each part keeps its faces and gets ours behind them in the same mesh, so how it
/// moves, breaks off and is painted stays the mod's, and nothing more has to be drawn.
/// </summary>
internal sealed class Fittings
{
    /// <summary>By the aircraft's key in the game's encyclopedia.</summary>
    private static readonly Dictionary<string, Fittings> all = new Dictionary<string, Fittings>();

    /// <summary>The finished meshes, which every aircraft of a kind shares. Left and right parts may start from the same mesh of the mod.</summary>
    private readonly Dictionary<(Mesh, Addition), Mesh> finished = new Dictionary<(Mesh, Addition), Mesh>();
    private readonly Look look;
    private readonly Part shapes;
    private readonly Action<Transform> also;
    private readonly Task<Addition[]> additions;
    private bool reported;

    /// <summary>Reads the file in the background.</summary>
    /// <param name="also">Something more to do to each aircraft, or null.</param>
    private Fittings(Look look, string file, Action<Transform> also)
    {
        this.look = look;
        this.also = also;
        shapes = new Part(look, "shapes");
        string path = look.At(file);
        additions = Task.Run(() => Addition.Read(Reader.Open(path)));
    }

    internal static void Install(Look look, string key, string file, Action<Transform> also)
    {
        if (all.Count == 0) Plugin.Shared.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(Fittings), nameof(AfterAwake)));
        all.Add(key, new Fittings(look, file, also));
    }

    /// <summary>
    /// Makes the meshes while a mission loads, one a step, so that the first aircraft of a kind doesn't hold up the game. They
    /// are made from the aircraft in the game's encyclopedia, whose meshes every aircraft of the kind shares.
    /// </summary>
    internal static IEnumerable<bool> Steps(string key)
    {
        Fittings ours = all[key];
        while (!ours.additions.IsCompleted) yield return false;
        AircraftDefinition aircraft = Encyclopedia.i.aircraft.FirstOrDefault(a => a != null && a.jsonKey == key);
        if (aircraft == null || aircraft.unitPrefab == null) yield break;
        foreach (Addition addition in ours.additions.GetAwaiter().GetResult())
            if (Fits(Place(aircraft.unitPrefab.transform, addition), addition, out MeshFilter filter))
            {
                ours.Finished(filter.sharedMesh, addition);
                yield return true;
            }
    }

    private static void AfterAwake(Aircraft __instance)
    {
        string key = __instance.definition == null ? null : __instance.definition.jsonKey;
        if (key != null && all.TryGetValue(key, out Fittings ours)) ours.shapes.Do(() => ours.Fit(__instance.transform));
    }

    private void Fit(Transform root)
    {
        Addition[] wanted = additions.GetAwaiter().GetResult();
        string[] left = wanted.Where(a => !Change(Place(root, a), a)).Select(a => a.Path.Length == 0 ? root.name : a.Path).ToArray();
        also?.Invoke(root);
        if (!reported) look.Say($"shapes: {wanted.Length - left.Length} of {wanted.Length} parts changed" + (left.Length > 0 ? ", not " + string.Join(", ", left) : ""));
        reported = true;
    }

    private static Transform Place(Transform root, Addition addition) => addition.Path.Length == 0 ? root : root.Find(addition.Path);

    private bool Change(Transform part, Addition addition)
    {
        if (!Fits(part, addition, out MeshFilter filter)) return false;
        filter.sharedMesh = Finished(filter.sharedMesh, addition);
        return true;
    }

    /// <summary>Another version of the mod may have changed the part, and our fittings would hang in the air.</summary>
    private static bool Fits(Transform part, Addition addition, out MeshFilter filter)
    {
        filter = null;
        if (part == null || !part.TryGetComponent(out filter)) return false;
        Mesh old = filter.sharedMesh;
        return old != null && old.isReadable && old.vertexCount == addition.Before && addition.Material < old.subMeshCount;
    }

    private Mesh Finished(Mesh old, Addition addition)
    {
        if (!finished.TryGetValue((old, addition), out Mesh mesh)) finished.Add((old, addition), mesh = Join(old, addition));
        return mesh;
    }

    private static Mesh Join(Mesh old, Addition addition)
    {
        List<Vector3> points = old.vertices.ToList(), normals = old.normals.ToList();
        List<Vector4> tangents = old.tangents.ToList();
        List<Vector2> places = old.uv.ToList();
        points.AddRange(addition.Shape.Points);
        normals.AddRange(addition.Shape.Normals);
        tangents.AddRange(addition.Shape.Normals.Select(Across));
        places.AddRange(addition.Shape.Places);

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

        var mesh = new Mesh { name = old.name + " (Looks)", subMeshCount = old.subMeshCount };
        if (points.Count > ushort.MaxValue) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, places);
        for (int m = 0; m < old.subMeshCount; m++)
            mesh.SetTriangles(m == addition.Material ? worn.Concat(addition.Shape.Corners[0].Select(i => i + addition.Before)).ToArray() : old.GetTriangles(m), m, false);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(false);
        return mesh;
    }

    /// <summary>Our fittings lie on even spots of the paint sheet, so any direction along the surface will do for the relief.</summary>
    private static Vector4 Across(Vector3 normal)
    {
        Vector3 along = Vector3.Cross(normal, Math.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        return new Vector4(along.x, along.y, along.z, 1f);
    }
}
