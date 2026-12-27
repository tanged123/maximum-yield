using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peregrine;

/// <summary>The FR-88's materials, made once and shared by all of them. Shaders and settings come from the Huntsman's own.</summary>
internal sealed class Paint
{
    private const string HuntsmanSkin = "M_NXS_Skin";

    private const string HullName = "FR-88 hull", PartsName = "FR-88 parts", FarName = "FR-88 far";

    /// <summary>What a livery changes. The game copies a material for each part that is hit and adds to its name, so names tell which is which.</summary>
    internal sealed class Coat
    {
        internal Material Hull, Parts, Far;

        internal Material InsteadOf(Material worn) => worn.name.StartsWith(HullName, StringComparison.Ordinal) ? Hull
            : worn.name.StartsWith(PartsName, StringComparison.Ordinal) ? Parts
            : worn.name.StartsWith(FarName, StringComparison.Ordinal) ? Far : null;
    }

    /// <summary>The red of the lit strips.</summary>
    private static readonly Color Accent = new Color(1f, .055f, .03f);

    /// <summary>The Huntsman's hull with our paint: white, with dark edges and red marks.</summary>
    internal Material Hull { get; }

    /// <summary>Our own shapes. They have a small picture of their own, laid out as seen from above.</summary>
    internal Material Parts { get; }

    /// <summary>The exhaust's heat tiles. Their gaps glow with the emission colour, which is black until Exhaust sets it.</summary>
    internal Material Tiles { get; }

    internal Material Strips { get; }

    internal Material Window { get; }

    /// <summary>The glowing rim of the exhaust's flaps.</summary>
    internal Material Rim { get; }

    /// <summary>Adds light to what is behind it.</summary>
    internal Material Flame { get; }

    /// <summary>For the Huntsman's plain grey shapes, which stand in for it far away.</summary>
    internal Material Far { get; }

    /// <summary>The seams between the screens around the seat.</summary>
    internal Material Seams { get; }

    internal Paint(string folder, Aircraft huntsman)
    {
        Dictionary<string, Material> own = huntsman.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
            .Where(material => material != null).GroupBy(material => material.name).ToDictionary(group => group.Key, group => group.First());
        Material Like(string name) => own.TryGetValue(name, out Material found) ? found : throw new InvalidOperationException($"the Huntsman has no {name} any more");
        Texture2D Read(string file, bool linear = false) => Picture(PackedFile.Take(Path.Combine(folder, file + ".bin")), "FR-88 " + file, linear);
        Texture2D white = Plain("white", 255, 255, 255, 255);

        Hull = Skin(Like(HuntsmanSkin), "hull", Read("hull"));
        // Our shapes have smooth surfaces, and the Huntsman's relief and shading are drawn for its own.
        Parts = Skin(Hull, "parts", Read("parts"));
        Parts.SetTexture("_Metallic", Read("gloss", true));
        Texture2D flat = Plain("flat", 255, 128, 255, 128);
        Parts.SetTexture("_Normal", flat);
        Parts.SetTexture("_NormalDmg", flat);
        Parts.SetTexture("_AO", white);

        // The Huntsman's cockpit panels use the same shader as its exhaust, with a glow that the exhaust lacks.
        Tiles = Named(new Material(Like("M_NX_Panels")), "tiles");
        Texture2D tiles = Read("tiles");
        Tiles.SetTexture("_BaseMap", tiles);
        Tiles.SetTexture("_MainTex", tiles);
        Tiles.SetColor("_BaseColor", Color.white);
        Tiles.SetTexture("_BumpMap", Read("tiles_relief", true));
        Tiles.SetTexture("_MetallicGlossMap", Plain("bare metal", 166, 166, 166, 102));
        Tiles.SetTexture("_OcclusionMap", white);
        Tiles.SetTexture("_EmissionMap", Read("tiles_glow"));
        Tiles.SetColor("_EmissionColor", Color.black);

        Strips = Named(new Material(Like("M_NX_Light_Formation")), "strips");
        Strips.SetColor("_BaseColor", Accent);
        Strips.SetColor("_EmissionColor", Accent.linear * 5f);
        Rim = Named(new Material(Strips), "rim");
        Rim.SetColor("_BaseColor", new Color(.30f, .17f, .075f).gamma);
        Rim.SetColor("_EmissionColor", Color.black);
        Window = Named(new Material(Like("M_NX_SensorGlass")), "window");
        Window.SetColor("_BaseColor", new Color(.06f, .008f, .008f).gamma);
        Window.SetFloat("_Metallic", .6f);
        Window.SetFloat("_Smoothness", .92f);
        Far = Named(new Material(Like("M_NX_Metal")), "far");
        Far.SetColor("_BaseColor", new Color(.62f, .64f, .66f).gamma);
        Far.SetFloat("_Metallic", 0f);
        Far.SetFloat("_Smoothness", .35f);
        Seams = Named(new Material(Far), "seams");
        Seams.SetColor("_BaseColor", new Color(.03f, .034f, .04f).gamma);
        Flame = Additive(Read("flame"));
    }

    private static Material Skin(Material like, string name, Texture2D colour)
    {
        Material skin = Named(new Material(like), name);
        // A damaged part shows the same picture, with the shader's own holes and soot over it.
        foreach (string slot in new[] { "_Basecolor", "_BasecolorDmg", "_Livery" })
        {
            if (!skin.HasProperty(slot)) throw new InvalidOperationException($"the game's aircraft skin has no {slot} any more");
            skin.SetTexture(slot, colour);
        }
        skin.SetFloat("_HitPoints", 100f);
        return skin;
    }

    private static Material Additive(Texture2D picture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? throw new InvalidOperationException("the game has no shader for the flame");
        Material flame = Named(new Material(shader), "flame");
        flame.SetTexture("_BaseMap", picture);
        // The transparent version that ships with the game.
        flame.SetFloat("_Surface", 1f);
        flame.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        flame.SetFloat("_DstBlend", (float)BlendMode.One);
        flame.SetFloat("_ZWrite", 0f);
        flame.SetFloat("_Cull", (float)CullMode.Off);
        flame.SetOverrideTag("RenderType", "Transparent");
        flame.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster" }) flame.SetShaderPassEnabled(pass, false);
        flame.renderQueue = (int)RenderQueue.Transparent;
        return flame;
    }

    private static Material Named(Material material, string name)
    {
        material.name = "FR-88 " + name;
        return material;
    }

    private static Texture2D Plain(string name, byte red, byte green, byte blue, byte alpha)
    {
        var picture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "FR-88 " + name };
        picture.SetPixels32(new[] { new Color32(red, green, blue, alpha) });
        picture.Apply(false, true);
        return picture;
    }

    private static Texture2D Picture(byte[] data, string name, bool linear)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false));
        TextureFormat format = reader.ReadByte() == 7 ? TextureFormat.BC7 : TextureFormat.DXT5;
        int size = reader.ReadUInt16();
        var picture = new Texture2D(size, size, format, true, linear) { name = name, anisoLevel = 8, filterMode = FilterMode.Trilinear };
        picture.LoadRawTextureData(reader.ReadBytes(reader.ReadInt32()));
        picture.Apply(false, true);
        return picture;
    }

    /// <summary>The mark on the map: the FR-88's outline from above, as large as the one it replaces.</summary>
    internal static Sprite Icon(string folder, Sprite like)
    {
        Texture2D picture = Picture(PackedFile.Take(Path.Combine(folder, "icon.bin")), "mapIcon_FR88", false);
        Vector2 pivot = like != null ? like.pivot / like.rect.size : new Vector2(.5f, .5f);
        float perUnit = like != null ? like.pixelsPerUnit * picture.width / like.rect.width : 100f;
        return Sprite.Create(picture, new Rect(0f, 0f, picture.width, picture.height), pivot, perUnit);
    }

    internal Coat Standard => new Coat { Hull = Hull, Parts = Parts, Far = Far };

    /// <summary>The same surfaces in other colours.</summary>
    internal Coat Repainted(string name, byte[] hull, byte[] parts, Color far)
    {
        var coat = new Coat
        {
            Hull = Skin(Hull, "hull " + name, Picture(hull, HullName + " " + name, false)),
            Parts = Skin(Parts, "parts " + name, Picture(parts, PartsName + " " + name, false)),
            Far = Named(new Material(Far), "far " + name)
        };
        coat.Far.SetColor("_BaseColor", far);
        return coat;
    }
}
