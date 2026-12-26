using System.Collections.Generic;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// A texture that scripts may read is held twice, once for them and once for the graphics card. These large ones are
    /// marked that way although nothing reads them: checked in the code of the mods that carry them (AFV8 0.1.7 with its
    /// GLCM-75 and cargo retro kit). Their second copy goes, and those that are not compressed yet are compressed.
    /// </summary>
    internal static class SecondCopies
    {
        /// <summary>From the packs that Blueprinter loads.</summary>
        private static readonly HashSet<string> InPacks = new HashSet<string> { "GLCM75-launcher-basecolor", "map-0", "map-3", "metal-smooth-2" };

        /// <summary>Drawn by a script, which then hands them to the graphics card without giving up its own copy.</summary>
        private static readonly HashSet<string> Drawn = new HashSet<string> { "GLCM75 dark graphite body albedo", "GLCM75 matte coating metal smoothness" };

        public static bool IsDrawn(Texture2D texture) => Drawn.Contains(texture.name);

        /// <summary>Run once, when the packs are loaded and before anything uses them.</summary>
        public static void Release()
        {
            int released = 0;
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (!texture.isReadable || !InPacks.Contains(texture.name)) continue;
                if (texture.width < 2048) continue; // another mod's picture of the same name
                // Handing over a readable texture passes ImageLoads, which compresses the ones it can.
                texture.Apply(false, true);
                released++;
            }
            Plugin.Log.LogInfo($"{released} large textures no longer held twice.");
        }
    }
}
