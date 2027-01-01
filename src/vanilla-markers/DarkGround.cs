using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace VanillaMarkers;

/// <summary>
/// Makes the ground of the game's own HUD markers truly black. The HUD adds a marker's picture to the view, so black stays invisible.
/// The pictures are compressed and their ground is up to 8 of 255 instead of 0, which shows as a faint square on a dark night.
/// </summary>
internal static class DarkGround
{
    /// <summary>The brightest ground, of 255. A marker's own lines are far brighter.</summary>
    private const int Ground = 12;

    private static readonly HashSet<Texture> done = new HashSet<Texture>();

    /// <summary>Cleans each picture once, in place, so that whoever holds it already shows the clean one. Returns how many were cleaned.</summary>
    internal static int Clean(IEnumerable<Sprite> markers, Action<string> warn)
    {
        int cleaned = 0;
        foreach (Texture2D picture in markers.Where(sprite => sprite != null).Select(sprite => sprite.texture).Where(texture => texture != null).Distinct())
        {
            // Only these have no clear ground of their own and can take a new picture in the same form.
            if (!done.Add(picture) || picture.format != TextureFormat.DXT1) continue;
            try { if (Clean(picture)) cleaned++; }
            catch (Exception e) { warn($"The marker {picture.name} keeps its faint square: {e.Message}"); }
        }
        return cleaned;
    }

    /// <summary>Returns how many pixels were ground but not black.</summary>
    internal static int Blacken(Color32[] pixels)
    {
        int changed = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int brightest = Math.Max(pixels[i].r, Math.Max(pixels[i].g, pixels[i].b));
            if (brightest == 0 || brightest > Ground) continue;
            pixels[i] = new Color32(0, 0, 0, 255);
            changed++;
        }
        return changed;
    }

    private static bool Clean(Texture2D picture)
    {
        if ((SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0) throw new NotSupportedException("the graphics card can't copy pictures");
        bool linear = !picture.isDataSRGB;
        RenderTexture before = RenderTexture.active;
        RenderTexture whole = RenderTexture.GetTemporary(picture.width, picture.height, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(picture, whole);
            RenderTexture.active = whole;
            copy = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, picture.mipmapCount > 1, linear);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0, false);
            Color32[] pixels = copy.GetPixels32();
            if (Blacken(pixels) == 0) return false;
            copy.SetPixels32(pixels);
            copy.Apply(true);
            copy.Compress(true);
            copy.Apply(false);
            if (copy.graphicsFormat != picture.graphicsFormat || copy.mipmapCount != picture.mipmapCount)
                throw new NotSupportedException($"{copy.graphicsFormat} with {copy.mipmapCount} sizes doesn't fit {picture.graphicsFormat} with {picture.mipmapCount}");
            Graphics.CopyTexture(copy, picture);
            return true;
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(whole);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }
}
