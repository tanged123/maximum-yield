using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Flat = System.Numerics.Vector2;

namespace MaximumYield.Shared;

/// <summary>
/// An aircraft's own shape for the map and the damage display, drawn from its finished model so that they always match it. Every
/// region of the damage display is drawn from the part that it stands for.
/// </summary>
internal static class Outlines
{
    /// <summary>How wide and high the damage display is, in its own units. Triangles are in these, from the middle, with the nose up.</summary>
    internal const float Side = 270f;

    private static readonly AccessTools.FieldRef<StatusDisplay, Image> Background = AccessTools.FieldRefAccess<StatusDisplay, Image>("aircraftBackground");
    private static readonly AccessTools.FieldRef<StatusDisplay, List<PartStatusDisplay>> Regions = AccessTools.FieldRefAccess<StatusDisplay, List<PartStatusDisplay>>("statusDisplays");

    /// <param name="parts">The triangles of each part, by its name, with "$" for the aircraft itself.</param>
    /// <param name="name">For the names of the pictures, such as "YF23".</param>
    /// <param name="templates">Where the copy of the damage display may stay.</param>
    internal static void Apply(AircraftDefinition definition, ILookup<string, Flat[]> parts, string name, Transform templates)
    {
        Flat[][] all = parts.SelectMany(part => part).ToArray();
        definition.mapIcon = Whole(all, 256, "mapIcon_" + name, definition.mapIcon, 1f, 0f, 1f);

        GameObject display = UnityEngine.Object.Instantiate(definition.aircraftParameters.StatusDisplay, templates, false);
        display.name = "StatusDisplay_" + name;
        StatusDisplay status = display.GetComponent<StatusDisplay>();
        Image background = Background(status);
        background.sprite = Whole(all, 512, name + "_status", background.sprite, 1f, 1.5f, 0.25f);
        foreach (PartStatusDisplay region in Regions(status))
        {
            Image picture = region.partImage;
            bool isRoot = !parts.Contains(picture.name);
            Flat[][] shape = parts[isRoot ? "$" : picture.name].ToArray();
            // The game finds the part of a region by its name, and the aircraft's own part has the aircraft's.
            if (isRoot) picture.name = definition.unitPrefab.name;
            if (shape.Length == 0) throw new InvalidOperationException($"nothing to draw for {picture.name}");
            Fit(picture, shape, name);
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
    private static void Fit(Image picture, Flat[][] triangles, string name)
    {
        const float sharpness = 2f;
        Flat least = triangles.SelectMany(triangle => triangle).Aggregate(Flat.Min), most = triangles.SelectMany(triangle => triangle).Aggregate(Flat.Max);
        int width = Mathf.CeilToInt((most.X - least.X) * sharpness) + 2, height = Mathf.CeilToInt((most.Y - least.Y) * sharpness) + 2;
        var drawing = new Silhouette(width, height);
        Flat Place(Flat point) => (point - least) * sharpness + Flat.One;
        foreach (Flat[] triangle in triangles) drawing.Fill(Place(triangle[0]), Place(triangle[1]), Place(triangle[2]));
        picture.sprite = ToSprite(drawing, $"{name}_status_{picture.name}", null, 1f, 0f, 1f);
        RectTransform area = picture.rectTransform;
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0.5f, 0.5f);
        area.sizeDelta = new Vector2(width, height) / sharpness;
        area.localScale = Vector3.one;
        area.localRotation = Quaternion.identity;
        Flat corner = least - Flat.One / sharpness;
        area.anchoredPosition = new Vector2(corner.X, corner.Y) + area.sizeDelta / 2f;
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
