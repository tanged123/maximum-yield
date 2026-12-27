using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModelLooks;

/// <summary>
/// Hands every object that shows one of the old models the new one. A model is known by its name, its number of points and its
/// size, so one that changed in a mod's next version is left alone. Colliders, pivots and part names stay as they are.
/// </summary>
internal static class Dresser
{
    /// <summary>Only the material of the game's ships has this. It shows damage by itself, so it goes before a mesh's other materials.</summary>
    private const string ShipDamage = "_BaseColorDamage";

    /// <summary>Returns a line for the log.</summary>
    internal static string Dress(LooksFile file)
    {
        ILookup<(string, int), LooksFile.Model> models = file.Models.ToLookup(model => (model.Name, model.OldPoints));
        var meshes = new Dictionary<LooksFile.Model, Mesh>();
        var materials = new Dictionary<(Material, int), Material>();
        var pictures = new Texture2D[file.Pictures.Length];
        int places = 0;
        foreach (MeshFilter filter in Resources.FindObjectsOfTypeAll<MeshFilter>())
        {
            Mesh old = filter.sharedMesh;
            if (old == null) continue;
            LooksFile.Model model = models[(old.name, old.vertexCount)].FirstOrDefault(m => m.Fits(old.bounds.size));
            if (model == null || !filter.TryGetComponent(out MeshRenderer renderer)) continue;
            if (!meshes.TryGetValue(model, out Mesh mesh)) meshes[model] = mesh = model.Build();
            filter.sharedMesh = mesh;
            places++;
            if (model.Sheet < 0) continue;
            Material worn = renderer.sharedMaterials.FirstOrDefault(m => m != null && m.HasProperty(ShipDamage)) ?? renderer.sharedMaterial;
            if (!materials.TryGetValue((worn, model.Sheet), out Material material)) materials[(worn, model.Sheet)] = material = Paint(worn, file, model.Sheet, pictures);
            renderer.sharedMaterials = new[] { material };
        }
        return $"{file.Name}: {meshes.Count} of {file.Models.Length} new models in {places} places";
    }

    /// <summary>A copy of the old material with our pictures. It keeps its tint, which is how the mods darken their wrecks.</summary>
    private static Material Paint(Material old, LooksFile file, int sheet, Texture2D[] pictures)
    {
        LooksFile.Sheet wanted = file.Sheets[sheet];
        Texture2D Picture(int number) => pictures[number] != null ? pictures[number] : pictures[number] = file.Pictures[number].Upload($"Model Looks {file.Name} {number}");
        var material = new Material(old) { name = old.name + " (Model Looks)", hideFlags = HideFlags.DontUnloadUnusedAsset };
        // In every kind of paint the mask holds metal in red and gloss in alpha.
        if (material.HasProperty(ShipDamage)) PaintAsShip(material, Picture(wanted.Colour), Picture(wanted.Mask), Picture(wanted.Relief));
        else if (material.HasProperty("_Basecolor")) PaintAsAircraft(material, Picture(wanted.Colour), Picture(wanted.Mask), Picture(wanted.Relief));
        else PaintPlain(material, Picture(wanted.Colour), Picture(wanted.Mask), Picture(wanted.Relief));
        return material;
    }

    /// <summary>The usual material of Unity.</summary>
    private static void PaintPlain(Material material, Texture2D colour, Texture2D mask, Texture2D relief)
    {
        // The B-52J's weapons have Unity's standard grey where a picture is missing. It would darken ours.
        if (material.GetTexture("_BaseMap") == null && material.GetColor("_BaseColor") == new Color(.5f, .5f, .5f)) material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", colour);
        material.SetTexture("_MainTex", colour);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_OcclusionMap", mask);                     // shade is in green
        material.SetFloat("_OcclusionStrength", 1f);
        material.EnableKeyword("_OCCLUSIONMAP");
        material.SetTexture("_BumpMap", relief);
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
        material.DisableKeyword("_EMISSION");
    }

    /// <summary>The game's aircraft skin, which some mods use for weapons too. Its picture of shade stays: the mods' is plain white.</summary>
    private static void PaintAsAircraft(Material material, Texture2D colour, Texture2D mask, Texture2D relief)
    {
        foreach (string slot in new[] { "_Basecolor", "_BasecolorDmg", "_Livery" }) material.SetTexture(slot, colour);
        foreach (string slot in new[] { "_Normal", "_NormalDmg" }) material.SetTexture(slot, relief);
        material.SetTexture("_Metallic", mask);
    }

    /// <summary>The game's ship plating. Its pictures of damage stay.</summary>
    private static void PaintAsShip(Material material, Texture2D colour, Texture2D mask, Texture2D relief)
    {
        material.SetTexture("_BaseColor", colour);
        material.SetTexture("_MetallicRoughness", mask);
        material.SetTexture("_Normal", relief);
        // Where this is white, the mesh's own colours go over the paint. Ours has none.
        material.SetTexture("_PaintMask", Texture2D.blackTexture);
        // Holes and scorch marks repeat with the paint. One of our sheets covers a whole turret, where the game's covers a few metres.
        material.SetVector("_DamageTiling", new Vector4(3f, 3f, 0f, 0f));
    }
}
