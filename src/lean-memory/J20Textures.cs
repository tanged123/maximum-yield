using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The J-20's damage and wear textures are saved with a second copy for scripts, which nothing reads, and most of
    /// them without compression: 1.4 GB in all. This drops the second copies and compresses the uncompressed ones.
    /// </summary>
    internal static class J20Textures
    {
        private static readonly Regex Names = new Regex(
            @"^((Canard|Canopy|Fin|Hull|Leading|MainBayDoor|MainGearDoor|NoseGearDoor|Nozzle|Service|SideBayDoor|TrailingInner|TrailingOuter)_[LR]_(Damage|NormalDmg)|D25_J20\w*_Native\w+)$");

        public static void Shrink()
        {
            int count = 0;
            long saved = 0;
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (!texture.isReadable || !Names.IsMatch(texture.name)) continue;
                long before = texture.GetRawTextureData<byte>().Length;
                try
                {
                    bool wasUncompressed = texture.format == TextureFormat.RGBA32;
                    // Smoothness sits apart from colour in the metallic map, which this BC7 encoder is not made for.
                    bool compress = wasUncompressed && !texture.name.EndsWith("MetallicSmoothness") && texture.width >= 1024;
                    if (compress && Compress(texture)) saved += before * 2 - before / 4;
                    else
                    {
                        texture.Apply(false, true);
                        saved += before;
                    }
                    count++;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning(texture.name + " stays as it was: " + e.Message);
                }
            }
            if (count > 0) Plugin.Log.LogInfo("J-20: " + count + " textures made smaller, " + (saved >> 20) + " MB less.");
        }

        private static bool Compress(Texture2D texture)
        {
            int width = texture.width, height = texture.height, mips = texture.mipmapCount;
            // The smaller versions are made from the full picture, so they tell pictures apart at a fraction of the work.
            var pixels = texture.GetRawTextureData<byte>();
            int skip = Math.Min(pixels.Length - 1, width * height * 4 + width * height);
            string key = "j20-" + TextureCache.KeyOf(pixels.GetSubArray(skip, pixels.Length - skip).ToArray());
            return TextureCache.TryFill(texture, key, width, height, mips) || TextureCache.Compress(texture, key);
        }
    }
}
