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
            Material worn = renderer.sharedMaterial;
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
        Texture2D colour = Picture(wanted.Colour), mask = Picture(wanted.Mask);
        var material = new Material(old) { name = old.name + " (Model Looks)", hideFlags = HideFlags.DontUnloadUnusedAsset };
        material.SetTexture("_BaseMap", colour);
        material.SetTexture("_MainTex", colour);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_OcclusionMap", mask);                     // the shader reads metal from red, shade from green, gloss from alpha
        material.SetFloat("_OcclusionStrength", 1f);
        material.EnableKeyword("_OCCLUSIONMAP");
        material.SetTexture("_BumpMap", Picture(wanted.Relief));
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
        material.DisableKeyword("_EMISSION");
        return material;
    }
}
