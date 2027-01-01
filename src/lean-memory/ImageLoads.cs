using System;
using HarmonyLib;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// Several mods carry their paint as PNG or JPEG files and let the game unpack them: an 8192 x 8192 picture then
    /// takes 256 to 341 MB. Others put their paint together from the game's own. This keeps both kinds compressed. Only
    /// pictures that the mod itself marks as not needed for scripts are touched, and one that would lose too much stays
    /// as it is.
    /// </summary>
    internal static class ImageLoads
    {
        private const int SmallestArea = 512 * 512;
        private const int LargeArea = 1024 * 1024;
        // dB. Paint and metal maps come out at 44 and more. Normal maps reach 33 to 43: up close, the edges of bullet
        // holes and small panels look slightly rougher.
        private const double LeastQuality = 33;
        // Many smaller pictures are gauges, outlines and lettering, where a loss shows sooner.
        private const double LeastQualitySmall = 40;

        private static int count;
        private static long savedBytes;
        private static bool passing; // our own call of Apply

        public static void Install(Harmony harmony)
        {
            harmony.Patch(
                AccessTools.Method(typeof(ImageConversion), nameof(ImageConversion.LoadImage), new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(ImageLoads), nameof(Before)),
                postfix: new HarmonyMethod(typeof(ImageLoads), nameof(After)));
            harmony.Patch(
                AccessTools.Method(typeof(Texture2D), nameof(Texture2D.Apply), new[] { typeof(bool), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(ImageLoads), nameof(BeforeApply)));
        }

        public static string Summary => count + " large pictures kept compressed, " + (savedBytes >> 20) + " MB less" + TextureCache.Mended;

        private static bool Before(Texture2D tex, byte[] data, ref bool markNonReadable, ref bool __result, out string __state)
        {
            __state = null;
            try
            {
                if (!markNonReadable || !tex || !tex.isReadable) return true;
                if (!ImageHeader.TryReadSize(data, out int width, out int height)) return true;
                if (!Suits(width, height)) return true;

                double least = LeastFor(width, height);
                width = Whole(width);
                height = Whole(height);
                int mips = tex.mipmapCount > 1 ? TextureCache.FullChain(width, height) : 1;
                string key = TextureCache.KeyOf(data) + "-" + mips;
                if (TextureCache.TryFill(tex, key, width, height, mips))
                {
                    Count(width, height, mips);
                    __result = true;
                    return false;
                }
                if (TextureCache.IsRefused(key, least)) return true;
                // Not kept yet: load it so that its pixels can be read, and compress it afterwards.
                __state = key;
                markNonReadable = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("A picture loads uncompressed: " + e.Message);
            }
            return true;
        }

        private static void After(Texture2D tex, bool __result, string __state)
        {
            if (__state == null || !__result) return;
            try
            {
                double least = LeastFor(tex.width, tex.height);
                Stretch.ToWholeBlocks(tex);
                if (InFlight.Take(tex, __state, least)) return;
                if (TextureCache.Compress(tex, __state, least)) Count(tex.width, tex.height, tex.mipmapCount);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("A picture stays uncompressed: " + e.Message);
            }
            // The mod asked for a texture without a second copy for scripts.
            if (!tex.isReadable) return;
            DropCopy(tex);
        }

        /// <summary>Hands a texture to the graphics card as it is and lets go of the copy for scripts.</summary>
        internal static void DropCopy(Texture2D tex)
        {
            passing = true;
            try { tex.Apply(false, true); }
            finally { passing = false; }
        }

        /// <summary>A script has filled a texture and says that it won't look at the pixels again.</summary>
        private static bool BeforeApply(Texture2D __instance, bool updateMipmaps, ref bool makeNoLongerReadable)
        {
            if (DrawnOnce.Drawing)
            {
                makeNoLongerReadable = false;
                return true;
            }
            if (!makeNoLongerReadable && !passing && __instance.width >= 2048 && SecondCopies.IsDrawn(__instance)) makeNoLongerReadable = true;
            if (!makeNoLongerReadable || passing || (long)__instance.width * __instance.height < LargeArea // small ones are often made anew for each aircraft
                || Whole(__instance.width) != __instance.width || Whole(__instance.height) != __instance.height) return true;
            try
            {
                if (!TextureCache.CanCompress(__instance)) return true;
                int width = __instance.width, height = __instance.height, mips = __instance.mipmapCount;
                // The smaller versions are made from the full picture, unless the script has made them itself.
                string key = "made-" + TextureCache.KeyOf(__instance, updateMipmaps ? 1 : mips) + "-" + mips;
                if (!TextureCache.TryFill(__instance, key, width, height, mips))
                {
                    if (TextureCache.IsRefused(key, LeastQuality)) return true;
                    if (updateMipmaps && mips > 1)
                    {
                        passing = true;
                        try { __instance.Apply(true, false); }
                        finally { passing = false; }
                    }
                    if (!TextureCache.Compress(__instance, key, LeastQuality)) return true;
                }
                Count(width, height, mips);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning(__instance.name + " stays uncompressed: " + e.Message);
                return true;
            }
        }

        private static bool Suits(int width, int height) => (long)width * height >= SmallestArea;

        private static double LeastFor(int width, int height) => (long)width * height >= LargeArea ? LeastQuality : LeastQualitySmall;

        /// <summary>Compressed textures are made of blocks of 4 x 4 pixels. The next size up that fits.</summary>
        internal static int Whole(int side) => (side + 3) / 4 * 4;

        internal static void Count(int width, int height, int mips)
        {
            count++;
            // The graphics card has no 3-byte format, so an unpacked picture takes 4 bytes a pixel there.
            savedBytes += Bc7Encoder.SizeOf(width, height, mips) * 3;
        }
    }
}
