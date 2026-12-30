using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nightjar;

/// <summary>The flight deck's meshes and materials, made once and shared by all Nightjars.</summary>
internal sealed class Cabin
{
    internal (CabinData.Piece Piece, Mesh Mesh, Material Material)[] Pieces { get; }

    /// <summary>A dark glass whose picture shines, for the two small screens.</summary>
    internal Material Glass { get; }

    private readonly string folder;
    private readonly Shader shader;
    private readonly CabinData data;
    private readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

    internal Cabin(string folder)
    {
        this.folder = folder;
        shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("the game has no lit shader");
        data = CabinData.Read(new MemoryStream(PackedFile.Take(Path.Combine(folder, "deck.bin")), false));
        Material[] materials = data.Finishes.Select(Make).ToArray();
        Pieces = data.Pieces.Select((piece, i) => (piece, Meshes.Make(piece.Shape, $"XF-72 deck {piece.Group} {i}"), materials[piece.Finish])).ToArray();
        Glass = new Material(shader) { name = "XF-72 small screen" };
        Glass.SetColor("_BaseColor", Color.black);
        Glass.SetFloat("_Smoothness", .6f);
        Glass.SetColor("_EmissionColor", Color.white);
        Glass.EnableKeyword("_EMISSION");
        Screens.Prepare(PackedFile.Take(Path.Combine(folder, "plates.bin")));
    }

    /// <summary>The name of the picture on a piece.</summary>
    internal string PictureOf(CabinData.Piece piece) => data.Finishes[piece.Finish].Picture;

    /// <summary>Several materials can wear the same picture.</summary>
    private Texture2D Shared(string name, bool linear = false)
    {
        if (!pictures.TryGetValue(name, out Texture2D picture))
            pictures.Add(name, picture = WholePicture.Read(Path.Combine(folder, $"deck-{name}.bin"), "XF-72 deck " + name, linear));
        return picture;
    }

    /// <summary>The settings are those of Boscali Summer's NightjarCockpitFinish.</summary>
    private Material Make(CabinData.Finish finish)
    {
        var material = new Material(shader) { name = "XF-72 deck " + finish.Name };
        Color colour = new Color(finish.Colour[0], finish.Colour[1], finish.Colour[2]);
        material.SetColor("_BaseColor", colour.gamma);
        material.SetFloat("_Metallic", finish.Metal);
        material.SetFloat("_Smoothness", finish.Smooth);
        if (finish.Picture.Length > 0) material.SetTexture("_BaseMap", Shared(finish.Picture));
        switch (finish.Picture)
        {
            case "":
                Glow(colour * finish.Glow);
                break;
            case "vsi": case "height": case "bus":
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_EmissionMap", Shared(finish.Picture));
                Glow(Color.white * finish.Glow);
                break;
            case "faceplates":
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Metallic", .08f);
                material.SetFloat("_Smoothness", .45f);
                SmoothByPicture();
                material.SetTexture("_EmissionMap", Shared("faceplates-glow"));
                Glow(Color.white * .18f);
                break;
            case "glazing":
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Smoothness", .58f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormals" }) material.SetShaderPassEnabled(pass, false);
                break;
            default:
                material.SetFloat("_Cull", (float)CullMode.Off);
                SmoothByPicture();
                material.SetTexture("_BumpMap", Shared(finish.Picture + "-relief", true));
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
                break;
        }
        return material;

        // How smooth a spot is stands in the picture's alpha.
        void SmoothByPicture()
        {
            material.SetFloat("_SmoothnessTextureChannel", 1f);
            material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }

        void Glow(Color light)
        {
            if (light.maxColorComponent <= 0f) return;
            material.SetColor("_EmissionColor", light);
            material.EnableKeyword("_EMISSION");
        }
    }
}
