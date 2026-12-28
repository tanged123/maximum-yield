using System;
using System.Collections.Generic;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;
using UnityEngine.UI;
using Flat = System.Numerics.Vector2;

namespace Bustard;

/// <summary>The Bustard's own shape for the map and the damage display.</summary>
internal static class Pictures
{
    /// <summary>The level of detail that is drawn. The middle one is plenty.</summary>
    private const int Level = 1;

    /// <summary>Makes its span of 17.1 m fill the damage display. The middle of its length is 1.5 m behind its origin.</summary>
    private const float UnitsPerMetre = 15f, MiddleZ = -1.5f;

    internal static void Apply(AircraftDefinition definition, Model model, Transform templates)
    {
        NameRegions(definition, templates);
        (string Part, Flat[] Triangle)[] seen = model.Pieces.Where(piece => piece.Sheet == Model.Sheet.Skin && !Moves(piece.Holder))
            .SelectMany(piece => FromAbove(piece.Shapes[Level].Corners, Model.Shape.Numbers, piece.Shapes[Level].Triangles).Select(triangle => (piece.Part, triangle))).ToArray();
        // Some of the CI-22's parts have nothing of their own to show here. Only shots know them, so their closed shapes are drawn.
        var parts = new HashSet<string>(seen.Select(entry => entry.Part));
        IEnumerable<(string Part, Flat[] Triangle)> unseen = model.Solids.Where(solid => !parts.Contains(solid.Part))
            .SelectMany(solid => FromAbove(solid.Points, 3, solid.Triangles).Select(triangle => (solid.Part, triangle)));
        Outlines.Apply(definition, seen.Concat(unseen).ToLookup(entry => entry.Part, entry => entry.Triangle), "UC48", templates);
    }

    /// <summary>
    /// The CI-22's damage display has one propeller, and calls one fin by a name that no part has. A copy gets a region for each
    /// propeller, and the fin's right name.
    /// </summary>
    private static void NameRegions(AircraftDefinition definition, Transform templates)
    {
        GameObject display = UnityEngine.Object.Instantiate(definition.aircraftParameters.StatusDisplay, templates, false);
        var regions = (List<PartStatusDisplay>)Handling.Field(typeof(StatusDisplay), "statusDisplays").GetValue(display.GetComponent<StatusDisplay>());
        PartStatusDisplay right = regions.Find(region => region.partImage.name == "propHub") ?? throw new InvalidOperationException("the CI-22's damage display has no propeller");
        Image copy = UnityEngine.Object.Instantiate(right.partImage.gameObject, right.partImage.transform.parent, false).GetComponent<Image>();
        right.partImage.name = "propHub_R";
        copy.name = "propHub_L";
        regions.Add(new PartStatusDisplay { partImage = copy, redStatusThreshold = right.redStatusThreshold });
        foreach (PartStatusDisplay region in regions)
            if (region.partImage.name == "vstab1R") region.partImage.name = "vstab1_R";
        definition.aircraftParameters.StatusDisplay = display;
    }

    /// <summary>Legs, doors and blades would blur the outline.</summary>
    private static bool Moves(string holder) => new[] { "leg_", "wheel", "blade_", "fan_", "folded_", "door_" }.Any(kind => holder.StartsWith(kind, StringComparison.Ordinal));

    /// <summary>Triangles in units of the damage display, with the nose up.</summary>
    private static IEnumerable<Flat[]> FromAbove(float[] corners, int numbers, ushort[] triangles)
    {
        Flat Point(int corner) => new Flat(corners[numbers * corner], corners[numbers * corner + 2] - MiddleZ) * UnitsPerMetre;
        for (int i = 0; i < triangles.Length; i += 3) yield return new[] { Point(triangles[i]), Point(triangles[i + 1]), Point(triangles[i + 2]) };
    }
}
