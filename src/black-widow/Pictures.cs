using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Flat = System.Numerics.Vector2;

namespace BlackWidow;

/// <summary>
/// The YF-23's own shape for the map and the damage display, drawn from the finished model so that they always match it. Every
/// region of the damage display is drawn from the part that it stands for.
/// </summary>
internal static class Pictures
{
    /// <summary>The level of detail that is drawn. The middle one is plenty.</summary>
    internal const int Level = 1;

    /// <summary>The damage display is 270 units wide and high, with the aircraft's origin a little above the middle.</summary>
    private const float Side = 270f, UnitsPerMetre = 12.4f, MiddleZ = 0.31f;

    private static readonly AccessTools.FieldRef<StatusDisplay, Image> Background = AccessTools.FieldRefAccess<StatusDisplay, Image>("aircraftBackground");
    private static readonly AccessTools.FieldRef<StatusDisplay, List<PartStatusDisplay>> Regions = AccessTools.FieldRefAccess<StatusDisplay, List<PartStatusDisplay>>("statusDisplays");

    internal static void Apply(AircraftDefinition definition, string rootName, Kit kit, Transform templates)
    {
        ILookup<string, Flat[]> parts = kit.Pieces.Where(entry => entry.Piece.Sheet != "light" && !entry.Piece.Holder.StartsWith("gear:", StringComparison.Ordinal))
            .SelectMany(entry => FromAbove(entry.Piece).Select(triangle => (entry.Piece.Part, triangle))).ToLookup(entry => entry.Part, entry => entry.triangle);
        Flat[][] all = parts.SelectMany(part => part).ToArray();

        definition.mapIcon = Whole(all, 256, "mapIcon_YF23", definition.mapIcon, 1f, 0f, 1f);

        GameObject display = UnityEngine.Object.Instantiate(definition.aircraftParameters.StatusDisplay, templates, false);
        display.name = "StatusDisplay_YF23";
        StatusDisplay status = display.GetComponent<StatusDisplay>();
        Image background = Background(status);
        background.sprite = Whole(all, 512, "YF23_status", background.sprite, 1f, 1.5f, 0.25f);
        foreach (PartStatusDisplay region in Regions(status))
        {
            Image picture = region.partImage;
            bool isRoot = !parts.Contains(picture.name);
            Flat[][] shape = parts[isRoot ? "$" : picture.name].ToArray();
            if (isRoot) picture.name = rootName;
            if (shape.Length == 0) throw new InvalidOperationException($"nothing to draw for {picture.name}");
            Fit(picture, shape);
        }
        definition.aircraftParameters.StatusDisplay = display;
    }

    /// <summary>The whole aircraft in a square picture.</summary>
    private static Sprite Whole(Flat[][] triangles, int size, string name, Sprite like, float edge, float edgeWidth, float inside)
    {
        var drawing = new Silhouette(size, size);
        float scale = size / Side;
        var middle = new Flat(size / 2f, size / 2f);
        foreach (Flat[] triangle in triangles) drawing.Fill(triangle[0] * scale + middle, triangle[1] * scale + middle, triangle[2] * scale + middle);
        return ToSprite(drawing, name, like, edge, edgeWidth, inside);
    }

    /// <summary>One region: a picture just as large as the part, laid where the part is.</summary>
    private static void Fit(Image picture, Flat[][] triangles)
    {
        const float sharpness = 2f;
        Flat least = triangles.SelectMany(triangle => triangle).Aggregate(Flat.Min), most = triangles.SelectMany(triangle => triangle).Aggregate(Flat.Max);
        int width = Mathf.CeilToInt((most.X - least.X) * sharpness) + 2, height = Mathf.CeilToInt((most.Y - least.Y) * sharpness) + 2;
        var drawing = new Silhouette(width, height);
        Flat Place(Flat point) => (point - least) * sharpness + Flat.One;
        foreach (Flat[] triangle in triangles) drawing.Fill(Place(triangle[0]), Place(triangle[1]), Place(triangle[2]));
        picture.sprite = ToSprite(drawing, "YF23_status_" + picture.name, null, 1f, 0f, 1f);
        RectTransform area = picture.rectTransform;
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0.5f, 0.5f);
        area.sizeDelta = new Vector2(width, height) / sharpness;
        area.localScale = Vector3.one;
        area.localRotation = Quaternion.identity;
        Flat corner = least - Flat.One / sharpness;
        area.anchoredPosition = new Vector2(corner.X, corner.Y) + area.sizeDelta / 2f;
    }

    /// <summary>A piece's triangles in units of the damage display, with the nose up.</summary>
    private static IEnumerable<Flat[]> FromAbove(Model.Piece piece)
    {
        Model.Shape shape = piece.Shapes[Level];
        Flat Point(int corner) => new Flat(shape.Corners[Model.Shape.Numbers * corner], shape.Corners[Model.Shape.Numbers * corner + 2] - MiddleZ) * UnitsPerMetre;
        for (int i = 0; i < shape.Triangles.Length; i += 3)
            yield return new[] { Point(shape.Triangles[i]), Point(shape.Triangles[i + 1]), Point(shape.Triangles[i + 2]) };
    }

    private static Sprite ToSprite(Silhouette shape, string name, Sprite like, float edge, float edgeWidth, float inside)
    {
        var picture = new Texture2D(shape.Width, shape.Height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        picture.SetPixelData(shape.Pixels(edge, edgeWidth, inside), 0);
        picture.Apply(false, true);
        Vector2 pivot = like != null ? like.pivot / like.rect.size : new Vector2(0.5f, 0.5f);
        // As large on the map as the game's own picture, whatever that one's sharpness.
        float sharpness = like != null ? like.pixelsPerUnit * shape.Width / like.rect.width : 100f;
        Sprite sprite = Sprite.Create(picture, new Rect(0f, 0f, shape.Width, shape.Height), pivot, sharpness, 0u, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }
}
