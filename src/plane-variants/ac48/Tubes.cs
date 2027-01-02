using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlaneVariants.Ac48;

/// <summary>Round pieces of a gun, made here, so that no picture or model of anyone else is needed.</summary>
internal static class Tubes
{
    internal static readonly Color Steel = new Color(0.20f, 0.205f, 0.21f), Black = new Color(0.10f, 0.105f, 0.11f), Bore = new Color(0.012f, 0.012f, 0.012f);

    private const int Sides = 16;

    private static readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>();

    /// <summary>A tube along the z axis of what it hangs on, closed at both ends.</summary>
    /// <param name="scale">1 over the scale of what it hangs on, so that the sizes are metres.</param>
    internal static Transform Hang(Transform on, int layer, Color colour, string name, float scale, (float Z, float Radius) from, (float Z, float Radius) to)
    {
        Transform piece = Show(on, layer, colour, Shape(name, from, to));
        piece.localScale = Vector3.one * scale;
        return piece;
    }

    /// <summary>A smooth round body around the z axis of what it hangs on, open at both ends.</summary>
    /// <param name="profile">From back to front: how far ahead, and the radius.</param>
    internal static void Turn(Transform on, int layer, Color colour, string name, Vector2[] profile) => Show(on, layer, colour, Body(name, profile));

    /// <summary>An upright plate that faces left and right.</summary>
    /// <param name="corners">Seen from the side, in turn: how far ahead, and how high. It must bulge outward everywhere.</param>
    internal static void Cheek(Transform on, int layer, Color colour, float x, float thick, params Vector2[] corners) => Show(on, layer, colour, Plate("cheek", x - thick / 2f, x + thick / 2f, corners));

    private static Transform Show(Transform on, int layer, Color colour, Mesh shape)
    {
        var piece = new GameObject(shape.name) { layer = layer };
        piece.transform.SetParent(on, false);
        piece.AddComponent<MeshFilter>().sharedMesh = shape;
        piece.AddComponent<MeshRenderer>().sharedMaterial = Paint(colour);
        return piece.transform;
    }

    internal static Mesh Body(string name, Vector2[] profile)
    {
        const int around = Sides * 2;
        var points = new List<Vector3>();
        var facing = new List<Vector3>();
        var faces = new List<int>();
        for (int k = 0; k < profile.Length; k++)
        {
            Vector2 before = profile[Mathf.Max(k - 1, 0)], after = profile[Mathf.Min(k + 1, profile.Length - 1)];
            for (int i = 0; i < around; i++)
            {
                float angle = 2f * Mathf.PI * i / around;
                var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                points.Add(outward * profile[k].y + Vector3.forward * profile[k].x);
                facing.Add((outward * (after.x - before.x) + Vector3.forward * (before.y - after.y)).normalized);
                if (k == 0) continue;
                int a = (k - 1) * around + i, b = (k - 1) * around + (i + 1) % around;
                faces.AddRange(new[] { a, b, a + around, b, b + around, a + around });
            }
        }
        return Made(name, points, facing, faces);
    }

    internal static Mesh Plate(string name, float left, float right, Vector2[] corners)
    {
        var points = new List<Vector3>();
        var facing = new List<Vector3>();
        var faces = new List<int>();
        Vector3 At(float x, int i) => new Vector3(x, corners[i % corners.Length].y, corners[i % corners.Length].x);
        Vector3 middle = Vector3.zero;
        for (int i = 0; i < corners.Length; i++) middle += (At(left, i) + At(right, i)) / (2f * corners.Length);
        void Face(params Vector3[] shape)
        {
            Vector3 outward = Vector3.Cross(shape[1] - shape[0], shape[2] - shape[0]).normalized; // clockwise, seen from there
            bool wrong = Vector3.Dot(outward, shape[0] - middle) < 0f;
            int first = points.Count;
            foreach (Vector3 corner in shape)
            {
                points.Add(corner);
                facing.Add(wrong ? -outward : outward);
            }
            for (int i = 1; i + 1 < shape.Length; i++) faces.AddRange(wrong ? new[] { first, first + i + 1, first + i } : new[] { first, first + i, first + i + 1 });
        }
        var sides = new[] { new Vector3[corners.Length], new Vector3[corners.Length] };
        for (int i = 0; i < corners.Length; i++)
        {
            Face(At(left, i), At(right, i), At(right, i + 1), At(left, i + 1));
            (sides[0][i], sides[1][i]) = (At(left, i), At(right, i));
        }
        foreach (Vector3[] side in sides) Face(side);
        return Made(name, points, facing, faces);
    }

    private static Mesh Made(string name, List<Vector3> points, List<Vector3> facing, List<int> faces)
    {
        var mesh = new Mesh { name = name, vertices = points.ToArray(), normals = facing.ToArray(), triangles = faces.ToArray() };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>The wall, then the two lids, which have corners of their own because they look another way.</summary>
    internal static Mesh Shape(string name, (float Z, float Radius) from, (float Z, float Radius) to)
    {
        var points = new Vector3[Sides * 4];
        var facing = new Vector3[Sides * 4];
        var faces = new List<int>();
        for (int i = 0; i < Sides; i++)
        {
            float angle = 2f * Mathf.PI * i / Sides;
            var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            points[i] = points[i + 2 * Sides] = outward * from.Radius + Vector3.forward * from.Z;
            points[i + Sides] = points[i + 3 * Sides] = outward * to.Radius + Vector3.forward * to.Z;
            facing[i] = facing[i + Sides] = outward;
            facing[i + 2 * Sides] = Vector3.back;
            facing[i + 3 * Sides] = Vector3.forward;
            int next = (i + 1) % Sides;
            faces.AddRange(new[] { i, next, i + Sides, next, next + Sides, i + Sides }); // seen from outside, clockwise
            if (i == 0 || next == 0) continue;
            faces.AddRange(new[] { 2 * Sides, 2 * Sides + next, 2 * Sides + i, 3 * Sides, 3 * Sides + i, 3 * Sides + next });
        }
        var mesh = new Mesh { name = name, vertices = points, normals = facing, triangles = faces.ToArray() };
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material Paint(Color colour)
    {
        if (paints.TryGetValue(colour, out Material known) && known != null) return known;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        var paint = new Material(shader) { name = "Plane Variants gun", enableInstancing = true };
        paint.SetColor("_BaseColor", colour);
        paint.SetFloat("_Smoothness", 0.35f);
        return paints[colour] = paint;
    }
}
