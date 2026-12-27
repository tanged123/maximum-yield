using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace VanillaMarkers;

/// <summary>
/// The pictures behind <see cref="MapSymbols"/>, and the aircraft outlines in the same form: white on a clear ground, all
/// of one size. The game, NOWT and the RTS mode all show a unit's map picture, so one change covers every list and map.
/// </summary>
internal static class MapPictures
{
    /// <summary>One cell of symbols/symbols.png, and the size of a cleaned outline.</summary>
    private const int Cell = 128;

    private static readonly Dictionary<string, Sprite> symbols = new Dictionary<string, Sprite>();
    /// <summary>What each outline became. One that couldn't be read is its own result, so it isn't tried again.</summary>
    private static readonly Dictionary<Sprite, Outline> outlines = new Dictionary<Sprite, Outline>();
    private static readonly HashSet<Sprite> ours = new HashSet<Sprite>();

    /// <summary>What the map shows in place of each of our pictures.</summary>
    private static readonly Dictionary<Sprite, Mark> marks = new Dictionary<Sprite, Mark>();

    /// <summary>A symbol or an aircraft's outline with a dark rim.</summary>
    internal readonly struct Mark
    {
        internal readonly Sprite Sprite;
        /// <summary>A symbol stands upright at one size. An outline turns with its aircraft.</summary>
        internal readonly bool IsSymbol;
        internal Mark(Sprite sprite, bool isSymbol) { Sprite = sprite; IsSymbol = isSymbol; }
    }

    internal readonly struct Outline
    {
        internal readonly Sprite Sprite;
        /// <summary>How much smaller the drawing now is on the map, to be made up for by the unit's size there.</summary>
        internal readonly float Scale;
        internal Outline(Sprite sprite, float scale) { Sprite = sprite; Scale = scale; }
    }

    // Replaced by the check, which runs without Unity.
    internal static Func<Sprite, Outline> Clean = Read;

    internal static bool Ready => symbols.Count > 0;

    internal static bool IsOurs(Sprite sprite) => sprite != null && ours.Contains(sprite);

    internal static Sprite Symbol(string name) => symbols.TryGetValue(name, out Sprite sprite) ? sprite : null;

    internal static void Add(string name, Sprite sprite)
    {
        symbols[name] = sprite;
        ours.Add(sprite);
    }

    /// <summary>Off, the maps show the same pictures as the lists.</summary>
    internal static bool WithMarks = true;

    internal static bool TryMark(Sprite sprite, out Mark mark)
    {
        mark = default;
        return sprite != null && marks.TryGetValue(sprite, out mark);
    }

    internal static void AddMark(Sprite sprite, Mark mark) => marks[sprite] = mark;

    internal static Outline OutlineOf(Sprite sprite)
    {
        if (outlines.TryGetValue(sprite, out Outline known)) return known;
        Outline made;
        try { made = Clean(sprite); }
        catch (Exception) { made = new Outline(sprite, 1f); }
        ours.Add(made.Sprite);
        return outlines[sprite] = made;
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
            Sprite symbol = ToSprite(White, alpha, "mapSymbol_" + names[i]);
            Add(names[i], symbol);
            if (!WithMarks) continue;
            MapMark.Rim(alpha, Cell, thicken: false, out byte[] shade, out byte[] rimmed);
            AddMark(symbol, new Mark(ToSprite(shade, rimmed, "mapMark_" + names[i]), isSymbol: true));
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
    private static Outline Read(Sprite sprite)
    {
        Texture2D texture = sprite.texture;
        Rect part = sprite.textureRect;
        int width = Mathf.RoundToInt(part.width), height = Mathf.RoundToInt(part.height);
        RenderTexture before = RenderTexture.active;
        RenderTexture whole = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(texture, whole);
            RenderTexture.active = whole;
            copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(part.x, part.y, width, height), 0, 0, false);
            byte[] alpha = OutlineShape.Fit(copy.GetRawTextureData(), width, height, Cell, out float scale);
            if (alpha == null) return new Outline(sprite, 1f);
            Sprite clean = ToSprite(White, alpha, sprite.name);
            if (WithMarks)
            {
                MapMark.Rim(alpha, Cell, thicken: true, out byte[] shade, out byte[] rimmed);
                AddMark(clean, new Mark(ToSprite(shade, rimmed, sprite.name + "_map"), isSymbol: false));
            }
            return new Outline(clean, scale);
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
