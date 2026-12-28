using System;
using System.Collections.Generic;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace Lawin;

/// <summary>The Lawin's own shape for the map and the damage display.</summary>
internal static class Pictures
{
    /// <summary>The level of detail that is drawn. The middle one is plenty.</summary>
    private const int Level = 1;

    /// <summary>Makes its length of 15.5 m fill the damage display. The middle of it is 1.4 m ahead of its origin.</summary>
    private const float UnitsPerMetre = 16.7f, MiddleZ = 1.4f;

    internal static void Apply(AircraftDefinition definition, Model model, Transform templates)
    {
        (string Part, Flat[] Triangle)[] seen = model.Pieces.Where(piece => piece.Sheet == Model.Sheet.Skin && !Moves(piece.Holder))
            .SelectMany(piece => FromAbove(piece.Shapes[Level].Corners, Model.Shape.Numbers, piece.Shapes[Level].Triangles).Select(triangle => (piece.Part, triangle))).ToArray();
        // Some of the T/A-30's parts have nothing of their own to show here. Only shots know them, so their closed shapes are drawn.
        var parts = new HashSet<string>(seen.Select(entry => entry.Part));
        IEnumerable<(string Part, Flat[] Triangle)> unseen = model.Solids.Where(solid => !parts.Contains(solid.Part))
            .SelectMany(solid => FromAbove(solid.Points, 3, solid.Triangles).Select(triangle => (solid.Part, triangle)));
        Outlines.Apply(definition, seen.Concat(unseen).ToLookup(entry => entry.Part, entry => entry.Triangle), "FS9B", templates);
    }

    /// <summary>Legs and doors would blur the outline.</summary>
    private static bool Moves(string holder) => new[] { "gear", "bay_", "leg_", "foot_", "wheel" }.Any(kind => holder.StartsWith(kind, StringComparison.Ordinal));

    /// <summary>Triangles in units of the damage display, with the nose up.</summary>
    private static IEnumerable<Flat[]> FromAbove(float[] corners, int numbers, ushort[] triangles)
    {
        Flat Point(int corner) => new Flat(corners[numbers * corner], corners[numbers * corner + 2] - MiddleZ) * UnitsPerMetre;
        for (int i = 0; i < triangles.Length; i += 3) yield return new[] { Point(triangles[i]), Point(triangles[i + 1]), Point(triangles[i + 2]) };
    }
}
