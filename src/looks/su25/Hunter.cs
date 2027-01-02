using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks.Su25;

/// <summary>
/// What sets the Su-39 apart from the Su-25: a humped spine, a blunt nose with the sight's window, a radar pod and the jammer's fairing.
/// They lie over the Su-25's own hull, hang on the game's parts and break off with them.
/// </summary>
internal static class Hunter
{
    /// <summary>The aircraft that our plugin Plane Variants makes from the Su-25.</summary>
    internal const string Key = "MY_Su39";

    /// <summary>How the name of a shape begins that wears the livery. The others are named after their paint.</summary>
    private const string Livery = "skin";

    internal static readonly string[] Files = { "su39.bin" };

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

    /// <summary>The plain paints, and how smooth each is.</summary>
    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["dark"] = (new Color(.35f, .38f, .40f), .4f), ["radome"] = (new Color(.73f, .75f, .76f), .45f), ["glass"] = (new Color(.14f, .24f, .22f), .94f)
    };

    private static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
    private static ModelFile shapes;

    internal static bool Is(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Key;

    internal static void Install(Look look) => shapes = new ModelFile(look.At(Files[0]), "Su-39");

    internal static IEnumerable<bool> Steps() => shapes.Steps();

    internal static string Attach(Aircraft aircraft)
    {
        Transform root = aircraft.transform;
        Dictionary<string, AeroPart> parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "" : part.name, StringComparer.Ordinal);
        string missing = shapes.All.Select(shape => shape.Part).FirstOrDefault(part => !parts.ContainsKey(part));
        if (missing != null) return $"{missing} is missing, so it looks like a Su-25";
        // The hull is in pieces if Breakup has run, and whole otherwise.
        MeshRenderer hull = aircraft.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(renderer => renderer.name == "Fuselage" || renderer.name.StartsWith("Fuselage" + Breakup.Cut, StringComparison.Ordinal));
        if (hull == null) return "the hull is missing, so it looks like a Su-25";

        var shown = new List<Renderer>();
        foreach (Model shape in shapes.All)
        {
            var thing = new GameObject(shape.Name) { layer = hull.gameObject.layer };
            thing.transform.SetParent(root, false);
            thing.AddComponent<MeshFilter>().sharedMesh = shape.Mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            string paint = shape.Name.Substring(0, shape.Name.IndexOf(Breakup.Cut));
            renderer.sharedMaterial = paint == Livery ? hull.sharedMaterial : Plain(paint);
            thing.transform.SetParent(parts[shape.Part].transform, true);
            shown.Add(renderer);
        }
        // The game stops drawing these while one sits in the cockpit.
        outsides(aircraft) = outsides(aircraft).Where(renderer => renderer != null).Concat(shown).ToArray();
        return $"{shown.Count} on top of the Su-25's";
    }

    private static Material Plain(string paint)
    {
        if (made.TryGetValue(paint, out Material material) && material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        (Color colour, float smooth) = paints[paint];
        material = new Material(shader) { name = "Looks Su-39 " + paint, enableInstancing = true };
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Smoothness", smooth);
        return made[paint] = material;
    }
}
