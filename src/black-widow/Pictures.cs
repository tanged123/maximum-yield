using System;
using System.Collections.Generic;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace BlackWidow;

/// <summary>The YF-23's own shape for the map and the damage display.</summary>
internal static class Pictures
{
    /// <summary>The level of detail that is drawn. The middle one is plenty.</summary>
    internal const int Level = 1;

    /// <summary>The aircraft's origin is a little above the middle of the damage display.</summary>
    private const float UnitsPerMetre = 12.4f, MiddleZ = 0.31f;

    internal static void Apply(AircraftDefinition definition, Kit kit, Transform templates) =>
        Outlines.Apply(definition, kit.Pieces.Where(entry => entry.Piece.Sheet != "light" && !entry.Piece.Holder.StartsWith("gear:", StringComparison.Ordinal))
            .SelectMany(entry => FromAbove(entry.Piece).Select(triangle => (entry.Piece.Part, triangle))).ToLookup(entry => entry.Part, entry => entry.triangle), "YF23", templates);

    /// <summary>A piece's triangles in units of the damage display, with the nose up.</summary>
    private static IEnumerable<Flat[]> FromAbove(Model.Piece piece)
    {
        Model.Shape shape = piece.Shapes[Level];
        Flat Point(int corner) => new Flat(shape.Corners[Model.Shape.Numbers * corner], shape.Corners[Model.Shape.Numbers * corner + 2] - MiddleZ) * UnitsPerMetre;
        for (int i = 0; i < shape.Triangles.Length; i += 3)
            yield return new[] { Point(shape.Triangles[i]), Point(shape.Triangles[i + 1]), Point(shape.Triangles[i + 2]) };
    }
}
