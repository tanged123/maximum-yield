using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MaximumYield.Shared.Deck;

/// <summary>A cockpit's meshes and materials, made once from the files next to the plugin and shared by all aircraft of the kind.</summary>
internal sealed class DeckKit
{
    internal DeckData Data { get; }

    internal Mesh[] Meshes { get; }

    /// <summary>For each finish. Screens have none, because each aircraft's own material goes there.</summary>
    internal Material[] Materials { get; }

    private readonly string folder, aircraft;
    private readonly Shader shader;
    private readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

    /// <param name="name">The aircraft's name, for the names of what is made here.</param>
    /// <param name="canopy">The game's material for the inside of a canopy, if the cockpit has one.</param>
    internal DeckKit(string plugin, string name, Material canopy = null)
    {
        folder = plugin;
        aircraft = name;
        shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("the game has no lit shader");
        Data = DeckData.Read(new MemoryStream(PackedFile.Take(Path.Combine(folder, "deck.bin")), false));
        Meshes = Data.Pieces.Select((piece, i) => Make(piece.Shape, $"{name} cockpit {i}")).ToArray();
        // The numbers are on the graphics card now.
        foreach (DeckData.Piece piece in Data.Pieces) piece.Shape = null;
        Materials = Data.Finishes.Select(finish => finish.Look switch
        {
            DeckData.Look.Screen => null,
            DeckData.Look.Canopy => canopy != null ? canopy : throw new InvalidOperationException("the game has no glass for the inside of the canopy"),
            _ => Make(finish)
        }).ToArray();
    }

    private static Mesh Make(DeckData.Shape shape, string name)
    {
        int count = shape.Count;
        Vector3[] places = new Vector3[count], normals = new Vector3[count];
        var uv = new Vector2[count];
        var tangents = new Vector4[count];
        float[] n = shape.Corners;
        for (int i = 0, k = 0; i < count; i++, k += DeckData.Shape.Numbers)
        {
            places[i] = new Vector3(n[k], n[k + 1], n[k + 2]);
            normals[i] = new Vector3(n[k + 3], n[k + 4], n[k + 5]);
            uv[i] = new Vector2(n[k + 6], n[k + 7]);
            tangents[i] = new Vector4(n[k + 8], n[k + 9], n[k + 10], n[k + 11]);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(places);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTangents(tangents);
        mesh.SetTriangles(shape.Triangles, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    /// <summary>Several materials can wear the same picture.</summary>
    private Texture2D Picture(string name, bool linear)
    {
        if (!pictures.TryGetValue(name, out Texture2D picture))
            pictures.Add(name, picture = WholePicture.Read(Path.Combine(folder, $"deck-{name}.bin"), $"{aircraft} cockpit {name}", linear));
        return picture;
    }

    private Material Make(DeckData.Finish finish)
    {
        var material = new Material(shader) { name = $"{aircraft} cockpit {finish.Name}" };
        Color tint = new Color(finish.Tint[0], finish.Tint[1], finish.Tint[2]).gamma;
        tint.a = finish.Tint[3];
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_Metallic", finish.Metal);
        material.SetFloat("_Smoothness", finish.Smooth);
        if (finish.Colour.Length > 0) material.SetTexture("_BaseMap", Picture(finish.Colour, false));
        if (finish.Gloss.Length > 0)
        {
            material.SetTexture("_MetallicGlossMap", Picture(finish.Gloss, true));
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (finish.Relief.Length > 0)
        {
            material.SetTexture("_BumpMap", Picture(finish.Relief, true));
            material.EnableKeyword("_NORMALMAP");
        }
        var light = new Color(finish.Light[0], finish.Light[1], finish.Light[2]);
        if (light.maxColorComponent > 0f)
        {
            if (finish.Glow.Length > 0) material.SetTexture("_EmissionMap", Picture(finish.Glow, false));
            material.SetColor("_EmissionColor", light);
            material.EnableKeyword("_EMISSION");
        }
        if (finish.Look != DeckData.Look.Solid) material.SetFloat("_Cull", (float)CullMode.Off);
        if (finish.Look != DeckData.Look.Glass) return material;
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormals" }) material.SetShaderPassEnabled(pass, false);
        return material;
    }
}
