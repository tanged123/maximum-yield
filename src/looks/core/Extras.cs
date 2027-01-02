using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks;

/// <summary>
/// Shapes that one version of an aircraft wears over the hull of the aircraft it was made from. They hang on the game's parts and break
/// off with them. A shape is named after its paint, then a bar, then what it is. The paint <see cref="Livery"/> is the aircraft's own skin.
/// </summary>
internal sealed class Extras
{
    internal const string Livery = "skin";
    private const char Bar = '|';

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

    private readonly string aircraft;
    private readonly Dictionary<string, (Color Colour, float Smooth)> paints;
    private readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
    private readonly ModelFile shapes;

    /// <param name="aircraft">For the names of what is made.</param>
    /// <param name="paints">The plain paints, and how smooth each is.</param>
    internal Extras(string path, string aircraft, Dictionary<string, (Color Colour, float Smooth)> paints)
    {
        this.aircraft = aircraft;
        this.paints = paints;
        shapes = new ModelFile(path, aircraft);
    }

    internal IEnumerable<bool> Steps() => shapes.Steps();

    /// <param name="hull">A piece of the hull, for the skin.</param>
    /// <returns>What is missing, or null.</returns>
    internal string Attach(Aircraft wearer, MeshRenderer hull, List<Renderer> shown)
    {
        Transform root = wearer.transform;
        var parts = new Dictionary<string, AeroPart>(StringComparer.Ordinal);
        foreach (AeroPart part in wearer.GetComponentsInChildren<AeroPart>(true)) parts[part.transform == root ? "" : part.name] = part;
        string missing = shapes.All.Select(shape => shape.Part).FirstOrDefault(part => !parts.ContainsKey(part));
        if (missing != null) return missing;
        foreach (Model shape in shapes.All)
        {
            var thing = new GameObject(shape.Name) { layer = hull.gameObject.layer };
            thing.transform.SetParent(root, false);
            thing.AddComponent<MeshFilter>().sharedMesh = shape.Mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            string paint = shape.Name.Substring(0, shape.Name.IndexOf(Bar));
            renderer.sharedMaterial = paint == Livery ? hull.sharedMaterial : Plain(paint);
            thing.transform.SetParent(parts[shape.Part].transform, true);
            shown.Add(renderer);
        }
        // The game stops drawing these while one sits in the cockpit.
        outsides(wearer) = outsides(wearer).Where(renderer => renderer != null).Concat(shown).ToArray();
        return null;
    }

    private Material Plain(string paint)
    {
        if (made.TryGetValue(paint, out Material material) && material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        (Color colour, float smooth) = paints[paint];
        material = new Material(shader) { name = $"Looks {aircraft} {paint}", enableInstancing = true };
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Smoothness", smooth);
        return made[paint] = material;
    }
}
