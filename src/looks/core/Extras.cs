using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks;

/// <summary>
/// Shapes that one version of an aircraft wears over the hull of the aircraft it was made from. They hang on the game's parts and break
/// off with them, or on one of the mod's own shapes, and move as that one does. A shape is named after its paint, then a bar, then what it is. The paint <see cref="Livery"/> is the aircraft's own skin,
/// and <see cref="Picture"/> one of our own.
/// </summary>
internal sealed class Extras
{
    internal const string Livery = "skin", Picture = "sheet";
    private const char Bar = '|';

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

    private readonly string aircraft;
    private readonly Dictionary<string, (Color Colour, float Smooth)> paints;
    private readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
    private readonly ModelFile shapes;
    private readonly On on;
    private readonly ShapeSheet sheet;

    /// <summary>What the shapes of a file hang on. On a part they are in the aircraft's axes, otherwise in those of what they hang on.</summary>
    internal enum On { Parts, Shapes, Joints }

    /// <param name="aircraft">For the names of what is made.</param>
    /// <param name="paints">The plain paints, and how smooth each is.</param>
    /// <param name="on">Parts of the game, shapes of the mod, or joints without a shape of their own.</param>
    /// <param name="sheet">The picture for the shapes that are painted with one.</param>
    internal Extras(string path, string aircraft, Dictionary<string, (Color Colour, float Smooth)> paints, On on = On.Parts, ShapeSheet sheet = null)
    {
        this.sheet = sheet;
        this.on = on;
        this.aircraft = aircraft;
        this.paints = paints;
        shapes = new ModelFile(path, aircraft);
    }

    internal IEnumerable<bool> Steps() => shapes.Steps();

    /// <summary>Reads what is left of the file, so that a damaged one is noticed before anything changes.</summary>
    internal void Finish() => _ = shapes.All;

    /// <param name="hull">A piece of the hull, for the skin. What wears our picture shines and gets damaged like it.</param>
    /// <returns>What is missing, or null.</returns>
    internal string Attach(Aircraft wearer, Renderer hull, List<Renderer> shown)
    {
        Transform root = wearer.transform;
        var parts = new Dictionary<string, Transform>(StringComparer.Ordinal);
        if (on == On.Joints) foreach (Transform one in wearer.GetComponentsInChildren<Transform>(true)) parts[one.name] = one;
        else if (on == On.Shapes) foreach (Renderer one in wearer.GetComponentsInChildren<Renderer>(true)) parts[one.name] = one.transform;
        else foreach (AeroPart part in wearer.GetComponentsInChildren<AeroPart>(true)) parts[part.transform == root ? "" : part.name] = part.transform;
        string missing = shapes.All.Select(shape => shape.Part).FirstOrDefault(part => !parts.ContainsKey(part));
        if (missing != null) return missing;
        foreach (Model shape in shapes.All)
        {
            var thing = new GameObject(shape.Name) { layer = hull.gameObject.layer };
            thing.transform.SetParent(on == On.Parts ? root : parts[shape.Part], false);
            thing.AddComponent<MeshFilter>().sharedMesh = shape.Mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            string paint = shape.Name.Substring(0, shape.Name.IndexOf(Bar));
            renderer.sharedMaterial = paint == Livery ? hull.sharedMaterial : paint == Picture ? sheet.On(hull) : Plain(paint);
            if (on == On.Parts) thing.transform.SetParent(parts[shape.Part], true);
            shown.Add(renderer);
        }
        // The game stops drawing these while one sits in the cockpit.
        outsides(wearer) = (outsides(wearer) ?? new Renderer[0]).Where(renderer => renderer != null).Concat(shown).ToArray();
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
