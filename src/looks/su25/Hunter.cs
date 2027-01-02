using System;
using System.Collections.Generic;
using System.Linq;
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

    internal static readonly string[] Files = { "su39.bin" };

    /// <summary>The plain paints, and how smooth each is.</summary>
    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["dark"] = (new Color(.35f, .38f, .40f), .4f), ["radome"] = (new Color(.73f, .75f, .76f), .45f), ["glass"] = (new Color(.14f, .24f, .22f), .94f)
    };

    private static Extras shapes;

    internal static bool Is(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Key;

    internal static void Install(Look look) => shapes = new Extras(look.At(Files[0]), "Su-39", paints);

    internal static IEnumerable<bool> Steps() => shapes.Steps();

    internal static string Attach(Aircraft aircraft)
    {
        // The hull is in pieces if Breakup has run, and whole otherwise.
        MeshRenderer hull = aircraft.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(renderer => renderer.name == "Fuselage" || renderer.name.StartsWith("Fuselage" + Breakup.Cut, StringComparison.Ordinal));
        if (hull == null) return "the hull is missing, so it looks like a Su-25";
        var shown = new List<Renderer>();
        string missing = shapes.Attach(aircraft, hull, shown);
        return missing != null ? $"{missing} is missing, so it looks like a Su-25" : $"{shown.Count} on top of the Su-25's";
    }
}
