using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Flat = System.Numerics.Vector2;

namespace F15Eagle
{
    /// <summary>
    /// The aircraft's own shape for the map, the damage display and the stores page, drawn from the finished model so that they
    /// always match it. The scales are those of the F-15EX's pictures, whose damage regions are kept.
    /// </summary>
    internal static class Pictures
    {
        private static readonly AccessTools.FieldRef<StatusDisplay, Image> Background = AccessTools.FieldRefAccess<StatusDisplay, Image>("aircraftBackground");
        private static readonly AccessTools.FieldRef<StatusDisplay, List<PartStatusDisplay>> Regions = AccessTools.FieldRefAccess<StatusDisplay, List<PartStatusDisplay>>("statusDisplays");

        /// <summary>For the stores pages, by aircraft.</summary>
        internal static Dictionary<string, Sprite> FrontViews { get; } = new Dictionary<string, Sprite>();

        internal static void Apply(AircraftDefinition definition, Variant variant, Kit kit, Transform templates)
        {
            var above = new Silhouette(512, 512);
            var map = new Silhouette(256, 256);
            var front = new Silhouette(512, 256);
            foreach (Vector3[] triangle in Skin(variant, kit))
            {
                Draw(above, triangle, point => new Flat(256f + 23.4f * point.x, 483.5f - 23.4f * (11.33f - point.z)));
                Draw(map, triangle, point => new Flat(128f + 11.7f * point.x, 241.75f - 11.7f * (11.33f - point.z)));
                Draw(front, triangle, point => new Flat(256f + 35.4f * point.x, 214f - 35.4f * (3.53f - point.y)));
            }
            FrontViews[variant.Key] = ToSprite(front, variant.Key + "_FrontView", null, 1f, 1.5f, 0.12f);
            definition.mapIcon = ToSprite(map, "mapIcon_" + variant.Key, definition.mapIcon, 1f, 0f, 1f);

            GameObject display = UnityEngine.Object.Instantiate(definition.aircraftParameters.StatusDisplay, templates, false);
            display.name = "StatusDisplay_" + variant.Key;
            StatusDisplay status = display.GetComponent<StatusDisplay>();
            Image background = Background(status);
            background.sprite = ToSprite(above, variant.Key + "_DamageOutline", background.sprite, 1f, 1.5f, 0.25f);
            foreach (PartStatusDisplay region in Regions(status).ToArray())
            {
                if (region?.partImage == null) continue;
                if (region.partImage.name == Eagle.ExKey) region.partImage.name = variant.Key;
                if (!Airframe.Surplus(variant).Contains(region.partImage.name)) continue;
                region.partImage.gameObject.SetActive(false);
                Regions(status).Remove(region);
            }
            definition.aircraftParameters.StatusDisplay = display;
        }

        private static void Draw(Silhouette picture, Vector3[] triangle, Func<Vector3, Flat> place) =>
            picture.Fill(place(triangle[0]), place(triangle[1]), place(triangle[2]));

        /// <summary>Every triangle of the outer skin, without wheels, pods and cockpit. The middle level of detail is plenty.</summary>
        private static IEnumerable<Vector3[]> Skin(Variant variant, Kit kit)
        {
            foreach ((Model.Piece piece, _) in kit.Pieces)
            {
                bool body = piece.Pivot == null || piece.Pivot.StartsWith("Pivot_", StringComparison.Ordinal);
                if (piece.Sheet != "skin" || !body || !Airframe.Wears(variant, piece)) continue;
                Model.Shape shape = piece.Shapes[1];
                Vector3 Point(int corner) => new Vector3(shape.Points[3 * corner], shape.Points[3 * corner + 1], shape.Points[3 * corner + 2]);
                for (int i = 0; i < shape.Triangles.Length; i += 3)
                    yield return new[] { Point(shape.Triangles[i]), Point(shape.Triangles[i + 1]), Point(shape.Triangles[i + 2]) };
            }
        }

        private static Sprite ToSprite(Silhouette shape, string name, Sprite like, float edge, float edgeWidth, float inside)
        {
            var picture = new Texture2D(shape.Width, shape.Height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            picture.SetPixelData(shape.Pixels(edge, edgeWidth, inside), 0);
            picture.Apply(false, true);
            Vector2 pivot = like != null ? like.pivot / like.rect.size : new Vector2(0.5f, 0.5f);
            Sprite sprite = Sprite.Create(picture, new Rect(0f, 0f, shape.Width, shape.Height), pivot, like != null ? like.pixelsPerUnit : 100f, 0u, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
