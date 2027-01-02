using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlaneVariants.Ac48;

/// <summary>Round pieces of a gun, made here, so that no picture or model of anyone else is needed.</summary>
internal static class Tubes
{
    internal static readonly Color Steel = new Color(0.20f, 0.205f, 0.21f), Black = new Color(0.10f, 0.105f, 0.11f);

    private const int Sides = 16;

    private static readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>();

    /// <summary>A tube along the z axis of what it hangs on, closed at both ends.</summary>
    /// <param name="scale">1 over the scale of what it hangs on, so that the sizes are metres.</param>
    internal static void Hang(Transform on, int layer, Color colour, string name, float scale, (float Z, float Radius) from, (float Z, float Radius) to)
    {
        var piece = new GameObject(name) { layer = layer };
        piece.transform.SetParent(on, false);
        piece.transform.localScale = Vector3.one * scale;
        piece.AddComponent<MeshFilter>().sharedMesh = Shape(name, from, to);
        piece.AddComponent<MeshRenderer>().sharedMaterial = Paint(colour);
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
