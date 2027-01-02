using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Looks.Variants;

/// <summary>An outline seen from above that bulges outward everywhere.</summary>
internal sealed class Opening
{
    /// <summary>One side: across * x + along * z is at most limit inside.</summary>
    private readonly (float Across, float Along, float Limit)[] sides;

    internal int Sides => sides.Length;

    internal Opening(params (float X, float Z)[] corners)
    {
        float x = corners.Average(one => one.X), z = corners.Average(one => one.Z);
        sides = new (float, float, float)[corners.Length];
        for (int i = 0; i < corners.Length; i++)
        {
            (float X, float Z) a = corners[i], b = corners[(i + 1) % corners.Length];
            Vector2 outwards = new Vector2(-(b.Z - a.Z), b.X - a.X).normalized;
            if (outwards.x * (a.X - x) + outwards.y * (a.Z - z) < 0f) outwards = -outwards;
            sides[i] = (outwards.x, outwards.y, outwards.x * a.X + outwards.y * a.Z);
        }
    }

    /// <summary>How far a point lies outside of one side, in metres. Less than nothing is inside.</summary>
    internal float Outside(int side, Vector3 at) => sides[side].Across * at.x + sides[side].Along * at.z - sides[side].Limit;
}

/// <summary>A copy of a mesh's points that can have openings cut into its upper side. New points on the cut get all that the mesh has for the points beside them.</summary>
internal sealed class CutMesh
{
    /// <summary>What lies higher than this is the back.</summary>
    private const float Back = .35f;

    private readonly List<Vector3> points, normals;
    private readonly List<Vector4> tangents;
    private readonly List<Vector2> places;
    private readonly List<Color> colours;
    private readonly List<BoneWeight> weights;

    internal CutMesh(Mesh mesh, Vector3[] moved)
    {
        points = moved.ToList();
        normals = mesh.normals.ToList();
        tangents = mesh.tangents.ToList();
        places = mesh.uv.ToList();
        colours = mesh.colors.ToList();
        weights = mesh.boneWeights.ToList();
    }

    internal IReadOnlyList<Vector3> Points => points;

    /// <summary>Takes out of the faces what lies in the openings. Returns false if nothing does.</summary>
    internal bool Open(ref int[] faces, Opening[] openings)
    {
        var left = new List<int>(faces.Length);
        bool opened = false;
        for (int i = 0; i + 2 < faces.Length; i += 3)
        {
            var shapes = new List<int[]> { new[] { faces[i], faces[i + 1], faces[i + 2] } };
            if (shapes[0].All(one => points[one].y > Back))
                foreach (Opening opening in openings) opened |= Cut(ref shapes, opening);
            // Each is flat and bulges outward, so a fan of triangles fills it.
            foreach (int[] shape in shapes)
                for (int k = 1; k + 1 < shape.Length; k++) left.AddRange(new[] { shape[0], shape[k], shape[k + 1] });
        }
        if (opened) faces = left.ToArray();
        return opened;
    }

    private bool Cut(ref List<int[]> shapes, Opening opening)
    {
        var left = new List<int[]>();
        bool opened = false;
        foreach (int[] shape in shapes)
        {
            // One that lies beyond a single side doesn't reach in, and stays as it is.
            if (Enumerable.Range(0, opening.Sides).Any(side => shape.All(one => opening.Outside(side, points[one]) >= 0f)))
            {
                left.Add(shape);
                continue;
            }
            int before = points.Count;
            var outside = new List<int[]>();
            int[] rest = shape;
            for (int side = 0; side < opening.Sides && rest.Length > 2; side++)
            {
                (int[] inner, int[] outer) = Split(rest, opening, side);
                if (outer.Length > 2) outside.Add(outer);
                rest = inner;
            }
            if (rest.Length > 2)
            {
                opened = true;
                left.AddRange(outside);
                continue;
            }
            // It only passes by a corner.
            left.Add(shape);
            Forget(before);
        }
        shapes = left;
        return opened;
    }

    private (int[] Inner, int[] Outer) Split(int[] shape, Opening opening, int side)
    {
        List<int> inner = new List<int>(), outer = new List<int>();
        for (int i = 0; i < shape.Length; i++)
        {
            int a = shape[i], b = shape[(i + 1) % shape.Length];
            float from = opening.Outside(side, points[a]), to = opening.Outside(side, points[b]);
            (from <= 0f ? inner : outer).Add(a);
            if (from <= 0f == to <= 0f) continue;
            int middle = Between(a, b, from / (from - to));
            inner.Add(middle);
            outer.Add(middle);
        }
        return (inner.ToArray(), outer.ToArray());
    }

    /// <summary>Adds a point on an edge.</summary>
    private int Between(int a, int b, float part)
    {
        points.Add(Vector3.LerpUnclamped(points[a], points[b], part));
        if (normals.Count > 0) normals.Add(Vector3.LerpUnclamped(normals[a], normals[b], part).normalized);
        if (tangents.Count > 0)
        {
            Vector3 along = Vector3.LerpUnclamped(tangents[a], tangents[b], part).normalized;
            tangents.Add(new Vector4(along.x, along.y, along.z, tangents[a].w));
        }
        if (places.Count > 0) places.Add(Vector2.LerpUnclamped(places[a], places[b], part));
        if (colours.Count > 0) colours.Add(Color.LerpUnclamped(colours[a], colours[b], part));
        if (weights.Count > 0) weights.Add(weights[part < .5f ? a : b]);
        return points.Count - 1;
    }

    private void Forget(int from)
    {
        Drop(points, from);
        Drop(normals, from);
        Drop(tangents, from);
        Drop(places, from);
        Drop(colours, from);
        Drop(weights, from);
    }

    private static void Drop<T>(List<T> all, int from)
    {
        if (all.Count > from) all.RemoveRange(from, all.Count - from);
    }

    /// <summary>Gives a mesh these points, which are more than it has. Its faces come after that.</summary>
    internal void Fill(Mesh mesh)
    {
        Matrix4x4[] rest = mesh.bindposes;
        mesh.Clear(true);
        if (points.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(points);
        if (normals.Count > 0) mesh.SetNormals(normals);
        if (tangents.Count > 0) mesh.SetTangents(tangents);
        if (places.Count > 0) mesh.SetUVs(0, places);
        if (colours.Count > 0) mesh.SetColors(colours);
        if (weights.Count > 0) mesh.boneWeights = weights.ToArray();
        if (rest.Length > 0) mesh.bindposes = rest;
    }
}
