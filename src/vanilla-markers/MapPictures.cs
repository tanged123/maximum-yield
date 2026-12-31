using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace VanillaMarkers;

/// <summary>
/// The pictures behind <see cref="MapSymbols"/>, and the aircraft outlines in the same form: white on a clear ground, all
/// of one size. NOWT and the RTS mode show a unit's map picture in
/// their lists, so one change covers them all. The maps show the game's own picture, see <see cref="Markers.TryMap"/>.
/// </summary>
internal static class MapPictures
{
    /// <summary>One cell of symbols/symbols.png, and the size of a cleaned outline.</summary>
    private const int Cell = 128;

    private static readonly Dictionary<string, Sprite> symbols = new Dictionary<string, Sprite>();
    /// <summary>What each outline became. One that couldn't be read is its own result, so it isn't tried again.</summary>
    private static readonly Dictionary<Sprite, Sprite> outlines = new Dictionary<Sprite, Sprite>();
    private static readonly HashSet<Sprite> ours = new HashSet<Sprite>();

    // Replaced by the check, which runs without Unity.
    internal static Func<Sprite, Sprite> Clean = Read;
    internal static Func<Sprite, float> LengthOf = Measure;
    internal static Func<UnitDefinition, Sprite> OfModel = FromModel;

    internal static bool Ready => symbols.Count > 0;

    internal static bool IsOurs(Sprite sprite) => sprite != null && ours.Contains(sprite);

    internal static Sprite Symbol(string name) => symbols.TryGetValue(name, out Sprite sprite) ? sprite : null;

    internal static void Add(string name, Sprite sprite)
    {
        symbols[name] = sprite;
        ours.Add(sprite);
    }

    internal static Sprite OutlineOf(Sprite sprite)
    {
        if (outlines.TryGetValue(sprite, out Sprite known)) return known;
        Sprite made;
        try { made = Clean(sprite); }
        catch (Exception) { made = sprite; }
        ours.Add(made);
        return outlines[sprite] = made;
    }

    /// <summary>The unit's own model from above, or null if it has nothing to draw.</summary>
    internal static Sprite Model(UnitDefinition unit)
    {
        Sprite made = OfModel(unit);
        if (made != null) ours.Add(made);
        return made;
    }

    /// <summary>Cuts the sheet that is built into the plugin.</summary>
    internal static void Load()
    {
        string[] names = NamesIn(Resource("symbols.txt"));
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(sheet, Resource("symbols.png"))) throw new InvalidDataException("symbols.png can't be read");
        for (int i = 0; i < names.Length; i++)
        {
            // The sheet starts at the top, a texture at the bottom.
            int x = i % (sheet.width / Cell) * Cell, y = sheet.height - (i / (sheet.width / Cell) + 1) * Cell;
            var alpha = new byte[Cell * Cell];
            Color[] cell = sheet.GetPixels(x, y, Cell, Cell);
            for (int p = 0; p < alpha.Length; p++) alpha[p] = (byte)Mathf.RoundToInt(cell[p].a * 255f);
            Add(names[i], ToSprite(White, alpha, "mapSymbol_" + names[i]));
        }
        UnityEngine.Object.Destroy(sheet);
    }

    private static string[] NamesIn(byte[] text) =>
        System.Text.Encoding.UTF8.GetString(text).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

    private static byte[] Resource(string name)
    {
        Assembly self = typeof(MapPictures).Assembly;
        using Stream stream = self.GetManifestResourceStream(self.GetManifestResourceNames().First(n => n.EndsWith(name, StringComparison.Ordinal)));
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>Copies a mod's or the game's picture back from the graphics card and puts it in the shared form.</summary>
    private static Sprite Read(Sprite sprite)
    {
        byte[] alpha = OutlineShape.Fit(Pixels(sprite, out int width, out int height), width, height, Cell);
        return alpha == null ? sprite : ToSprite(White, alpha, sprite.name);
    }

    private static Sprite FromModel(UnitDefinition unit)
    {
        byte[] alpha = ModelShape.Draw(unit, out int size) is byte[] drawn ? OutlineShape.Fit(drawn, size, size, Cell) : null;
        return alpha == null ? null : ToSprite(White, alpha, "mapIcon_" + unit.jsonKey);
    }

    private static float Measure(Sprite sprite) => OutlineShape.Length(Pixels(sprite, out int width, out int height), width, height);

    private static byte[] Pixels(Sprite sprite, out int width, out int height)
    {
        Texture2D texture = sprite.texture;
        Rect part = sprite.textureRect;
        width = Mathf.RoundToInt(part.width); height = Mathf.RoundToInt(part.height);
        RenderTexture before = RenderTexture.active;
        RenderTexture whole = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(texture, whole);
            RenderTexture.active = whole;
            copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(part.x, part.y, width, height), 0, 0, false);
            return copy.GetRawTextureData();
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(whole);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    /// <summary>The shade of a picture that is all white.</summary>
    private static readonly byte[] White = Enumerable.Repeat((byte)255, Cell * Cell).ToArray();

    private static Sprite ToSprite(byte[] shade, byte[] alpha, string name)
    {
        var pixels = new Color32[alpha.Length];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(shade[i], shade[i], shade[i], alpha[i]);
        var texture = new Texture2D(Cell, Cell, TextureFormat.RGBA32, true)
        {
            name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            mipMapBias = -0.5f, // stays crisp when it is drawn small
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, Cell, Cell), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
