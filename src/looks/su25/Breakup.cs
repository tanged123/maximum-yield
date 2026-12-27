using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks.Su25;

/// <summary>
/// In the mod, everything one sees hangs on the middle of the aircraft, so a wing that the game breaks off stays in place. This hangs
/// each visible part on the game's part it belongs to, and draws the hull, wings, engines and fin as pieces that model/cut.py cut
/// along jagged lines. The game does the rest: strength, damage and flight stay as they are.
/// </summary>
internal static class Breakup
{
    /// <summary>A piece is named after the shape it was cut from: "Fuselage|tail". The inside of a part is named after the parts that hide it: "Inside|wing1_L,wing3_L".</summary>
    internal const char Cut = '|';
    internal const string Inside = "Inside", Whole = "-";

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static Material torn;
    private static Look look;

    internal static readonly string[] Files = { "torn.bin" };

    internal static void Install(Look owner) => look = owner;

    internal static string Attach(Aircraft aircraft)
    {
        Transform root = aircraft.transform, outside = root.Find(Shapes.Outside);
        if (outside == null) return "the mod's outside is missing, nothing changed";
        Dictionary<string, AeroPart> parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "" : part.name, StringComparer.Ordinal);
        Dictionary<string, MeshRenderer> old = outside.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(renderer => renderer.name, StringComparer.Ordinal);
        Model[] pieces = Shapes.All.Where(model => model.Part != Whole).ToArray();
        // Everything is looked up before anything changes, so that a new version of the mod keeps its own look instead of half of ours.
        string missing = pieces.Select(piece => piece.Part).Concat(old.Keys.Select(Skin.PlaceOf)).FirstOrDefault(part => !parts.ContainsKey(part))
            ?? pieces.Where(piece => piece.Skin).Select(piece => Source(piece.Name)).FirstOrDefault(name => !old.ContainsKey(name));
        if (missing != null) return $"{missing} is missing, nothing changed";

        var made = new List<Renderer>();
        var insides = new List<(string[] hidden, GameObject shape)>();
        foreach (Model model in pieces)
        {
            MeshRenderer like = old[model.Skin ? Source(model.Name) : "Fuselage"];
            var shape = new GameObject(model.Name) { layer = like.gameObject.layer };
            shape.transform.SetParent(root, false);
            shape.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            MeshRenderer renderer = shape.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = model.Skin ? like.sharedMaterial : Torn();
            shape.transform.SetParent(parts[model.Part].transform, true);
            made.Add(renderer);
            if (model.Skin) continue;
            shape.SetActive(false);
            insides.Add((Hiding(model.Name).Append(model.Part).ToArray(), shape));
        }
        foreach (string name in pieces.Where(piece => piece.Skin).Select(piece => Source(piece.Name)).Distinct().ToArray())
        {
            UnityEngine.Object.DestroyImmediate(old[name].gameObject);
            old.Remove(name);
        }
        foreach (MeshRenderer renderer in old.Values) renderer.transform.SetParent(parts[Skin.PlaceOf(renderer.name)].transform, true);

        // The game stops drawing these while one sits in the cockpit.
        outsides(aircraft) = outsides(aircraft).Where(renderer => renderer != null).Concat(made).ToArray();
        foreach (string name in insides.SelectMany(inside => inside.hidden).Distinct())
        {
            GameObject[] seen = insides.Where(inside => inside.hidden.Contains(name)).Select(inside => inside.shape).ToArray();
            parts[name].OnDetach += _ => Show(seen);
        }
        return $"{made.Count - insides.Count} pieces and {old.Count} whole shapes come off with the game's parts";
    }

    internal static string Source(string piece) => piece.Substring(0, piece.IndexOf(Cut));

    internal static string[] Hiding(string inside) => inside.Substring(inside.IndexOf(Cut) + 1).Split(',');

    /// <summary>A part has come off, so one can look into it and into what it left behind. Until then the insides cost nothing.</summary>
    private static void Show(GameObject[] insides)
    {
        foreach (GameObject inside in insides)
            if (inside != null) inside.SetActive(true);
    }

    /// <summary>The insides' metal. Made while the mission loads, or by the first aircraft.</summary>
    internal static Material Torn()
    {
        if (torn != null) return torn;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        torn = new Material(shader) { name = "Looks Su-25 torn metal" };
        torn.SetTexture("_BaseMap", Sheet.Read(Reader.Open(look.At(Files[0])), linear: false).Upload("Su-25 torn metal", TextureWrapMode.Repeat, sharpness: 8));
        // The same kind of this shader as the landing gear's, which the game is sure to have.
        torn.SetTexture("_MetallicGlossMap", Skin.Single(new Color32(40, 0, 0, 60)));
        torn.SetFloat("_Metallic", 1f);
        torn.SetFloat("_Smoothness", 1f);
        torn.SetTexture("_BumpMap", Skin.Single(Skin.Flat));
        torn.EnableKeyword("_METALLICSPECGLOSSMAP");
        torn.EnableKeyword("_NORMALMAP");
        return torn;
    }
}
