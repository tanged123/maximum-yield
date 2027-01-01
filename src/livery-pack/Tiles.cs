using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiveryPack;

/// <summary>
/// Cuts a livery file into the pictures of a mod that uses several. Aircraft in the same paint share them, because each takes up
/// to 22 MB of graphics memory.
/// </summary>
internal sealed class Tiles
{
    private const int Smallest = 512;

    private sealed class Cutting
    {
        internal RenderTexture Picture;
        internal int Users;
    }

    private static readonly Dictionary<(Texture2D Sheet, int Tile), Cutting> cut = new Dictionary<(Texture2D, int), Cutting>();

    private readonly int columns, rows, size;

    /// <param name="size">Width and height of one picture.</param>
    internal Tiles(int columns, int rows, int size)
    {
        this.columns = columns;
        this.rows = rows;
        this.size = size;
    }

    /// <summary>
    /// Drawn and not copied: a copy of a part of a picture comes out wrong, without an error, if the game's texture quality
    /// setting has left out the picture's largest size.
    /// </summary>
    /// <param name="tile">Counted from the top left, row by row.</param>
    /// <param name="made">What this aircraft has to give back with <see cref="LetGo"/>. It counts as one user.</param>
    /// <param name="shrink">How often to halve a picture that needs less detail.</param>
    internal RenderTexture Cut(Texture2D sheet, int tile, List<UnityEngine.Object> made, int shrink = 0)
    {
        if (!cut.TryGetValue((sheet, tile), out Cutting one) || one.Picture == null) cut[(sheet, tile)] = one = new Cutting { Picture = Draw(sheet, tile, shrink) };
        if (!made.Contains(one.Picture))
        {
            made.Add(one.Picture);
            one.Users++;
        }
        return one.Picture;
    }

    /// <returns>False if the thing isn't one of these pictures.</returns>
    internal static bool LetGo(UnityEngine.Object thing)
    {
        foreach (KeyValuePair<(Texture2D, int), Cutting> one in cut)
        {
            if (!ReferenceEquals(one.Value.Picture, thing)) continue;
            if (--one.Value.Users > 0) return true;
            cut.Remove(one.Key);
            UnityEngine.Object.Destroy(thing);
            return true;
        }
        return false;
    }

    private RenderTexture Draw(Texture2D sheet, int tile, int shrink)
    {
        int side = Mathf.Max(size >> Mathf.Max(shrink, sheet.activeMipmapLimit), Smallest);
        var picture = new RenderTexture(side, side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = $"{sheet.name} {tile}", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        if (tile == 0) Plugin.Log.LogInfo($"{sheet.name}: the game's texture quality leaves out {sheet.activeMipmapLimit} of its largest sizes.");
        RenderTexture before = RenderTexture.active;
        // Of the whole sheet, from 0 to 1. Pictures count from the bottom.
        Graphics.Blit(sheet, picture, new Vector2(1f / columns, 1f / rows), new Vector2((float)(tile % columns) / columns, (float)(rows - 1 - tile / columns) / rows));
        RenderTexture.active = before;
        return picture;
    }
}
