using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks.Variants;

/// <summary>The hull of a variant: a file of meshes, each of which takes the place of one of the mod's, by its name and its number of points.</summary>
internal sealed class ReshapedHull
{
    private readonly Dictionary<(string Name, int Points), Mesh> meshes = new Dictionary<(string, int), Mesh>();
    private readonly Task<Queue<Reshaped>> reading;

    internal ReshapedHull(string path) => reading = Task.Run(() => Reshaped.Read(Reader.Open(path)));

    internal IEnumerable<bool> Steps()
    {
        while (!reading.IsCompleted) yield return false;
        while (MakeNext()) yield return true;
    }

    private bool MakeNext()
    {
        Queue<Reshaped> left = reading.GetAwaiter().GetResult();
        if (left.Count == 0) return false;
        Reshaped next = left.Dequeue();
        meshes.Add((next.Name, next.Before), next.Build());
        return true;
    }

    /// <summary>The pieces of an aircraft that we have another shape for. All or nothing: half of a new hull would have gaps.</summary>
    /// <param name="missing">How many aren't there, or null.</param>
    internal (MeshFilter Filter, Mesh Ours)[] Find(Aircraft aircraft, out string missing)
    {
        while (MakeNext()) { }
        var found = aircraft.GetComponentsInChildren<MeshFilter>(true).Where(one => one.sharedMesh != null)
            .Select(one => (Filter: one, Ours: meshes.TryGetValue((one.sharedMesh.name, one.sharedMesh.vertexCount), out Mesh ours) ? ours : null)).Where(one => one.Ours != null).ToArray();
        int fitting = found.Select(one => one.Ours).Distinct().Count();
        missing = fitting < meshes.Count ? $"{meshes.Count - fitting} of {meshes.Count} pieces" : null;
        return found;
    }
}

/// <summary>One of a mod's meshes in another shape. The mod's own can't be read while the game runs, so the file has all of it.</summary>
internal sealed class Reshaped
{
    private Vector3[] points, normals;
    private Vector4[] tangents;
    private Vector2[] places;
    private Color32[] colours;
    private ushort[][] corners;
    private bool open;

    internal string Name { get; private set; }

    /// <summary>How many points the mod's mesh has, which tells it from others and from later versions. Ours may have more.</summary>
    internal int Before { get; private set; }

    internal static Queue<Reshaped> Read(Reader file)
    {
        var all = new Queue<Reshaped>();
        for (int left = file.Short(); left > 0; left--)
        {
            var one = new Reshaped { Name = file.Text() };
            one.Before = file.Short();
            one.open = file.Byte() != 0;
            bool coloured = file.Byte() != 0;
            int count = file.Short();
            one.points = file.Many<Vector3>(count);
            one.normals = file.Many<Vector3>(count);
            one.tangents = file.Many<Vector4>(count);
            one.places = file.Many<Vector2>(count);
            one.colours = coloured ? file.Many<Color32>(count) : null;
            one.corners = new ushort[file.Byte()][];
            for (int i = 0; i < one.corners.Length; i++) one.corners[i] = file.Corners();
            all.Enqueue(one);
        }
        file.End();
        return all;
    }

    internal Mesh Build()
    {
        var mesh = new Mesh { name = Name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, places);
        if (colours != null) mesh.SetColors(colours);
        mesh.subMeshCount = corners.Length;
        for (int i = 0; i < corners.Length; i++) mesh.SetTriangles(corners[i], i, false);
        mesh.RecalculateBounds();
        if (!open) mesh.UploadMeshData(true);
        return mesh;
    }
}
