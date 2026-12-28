using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The F-4E draws sixteen textures of its cockpit and weapons pixel by pixel on every start, always the same ones:
    /// about 2 seconds, 250 MB of numbers on the way, and then most of them held uncompressed and twice. Here they are
    /// drawn on the first start only and kept compressed. Later starts put the kept ones where the mod looks for finished
    /// textures before it draws.
    /// </summary>
    internal static class DrawnOnce
    {
        // dB. The relief of the radar warner's case is fine grain all over and comes out lowest, at 32.6.
        private const double LeastQuality = 32;

        /// <summary>The methods that draw, and the fields of the same class where each leaves its textures.</summary>
        private static readonly Dictionary<string, string[]> Drawings = new Dictionary<string, string[]>
        {
            ["CreateUpgradedCockpitArchTextures"] = new[] { "F4UpgradedArchTex", "F4UpgradedArchNrm" },
            ["CreateRwrCaseTextures"] = new[] { "F4RwrCaseTex", "F4RwrCaseNrm" },
            ["CreateWarningAnnunciatorTextures"] = new[] { "F4WarnLensOffTex", "F4WarnLensEmitTex", "F4WarnLensNrmTex" },
            ["CreateWeaponSelectAnnunciatorTextures"] = new[] { "F4WpnLensOffTex", "F4WpnLensEmitTex", "F4WpnLensNrmTex" },
            ["GetOrCreateSuu23Textures"] = new[] { "CachedSuu23AlbedoTex", "CachedSuu23NormalTex" },
            ["GetOrCreateGpu5Textures"] = new[] { "CachedGpu5AlbedoTex", "CachedGpu5NormalTex" },
            ["GetOrCreateNapalmTextures"] = new[] { "CachedNapalmAlbedoTex", "CachedNapalmNormalTex" },
        };

        private static string prefix, folder;

        /// <summary>True while one of them is being drawn. Its textures stay readable until they are kept.</summary>
        public static bool Drawing { get; private set; }

        /// <param name="version">Changes with every version of the mod, which then draws everything once more.</param>
        public static void Install(Harmony harmony, Type loader, string cache, string version)
        {
            folder = cache;
            prefix = "f4e-" + version + "-";
            foreach (KeyValuePair<string, string[]> drawing in Drawings)
            {
                MethodInfo method = AccessTools.Method(loader, drawing.Key);
                if (method == null || Array.Exists(drawing.Value, name => AccessTools.Field(loader, name)?.FieldType != typeof(Texture2D)))
                {
                    Plugin.Log.LogWarning($"F-4E: {drawing.Key} isn't as expected, so its textures are drawn on every start.");
                    continue;
                }
                harmony.Patch(method, new HarmonyMethod(typeof(DrawnOnce), nameof(Before)), finalizer: new HarmonyMethod(typeof(DrawnOnce), nameof(After)));
            }
        }

        private static FieldInfo[] FieldsOf(MethodBase method) =>
            Array.ConvertAll(Drawings[method.Name], name => AccessTools.Field(method.DeclaringType, name));

        /// <summary>Puts the kept textures in place. The mod's method then finds them finished and hands them out.</summary>
        private static void Before(MethodBase __originalMethod, out bool __state)
        {
            __state = false;
            FieldInfo[] fields = FieldsOf(__originalMethod);
            if (Array.TrueForAll(fields, field => (Texture2D)field.GetValue(null))) return;
            var kept = new List<Texture2D>();
            try
            {
                foreach (FieldInfo field in fields)
                {
                    Texture2D texture = Read(field.Name);
                    if (!texture) break;
                    kept.Add(texture);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"F-4E: {__originalMethod.Name} draws its textures again: {e.Message}");
            }
            if (kept.Count == fields.Length)
            {
                for (int i = 0; i < fields.Length; i++) fields[i].SetValue(null, kept[i]);
                return;
            }
            kept.ForEach(UnityEngine.Object.Destroy);
            __state = Drawing = true;
        }

        private static void After(MethodBase __originalMethod, bool __state, Exception __exception)
        {
            if (!__state) return;
            Drawing = false;
            if (__exception != null) return;
            foreach (FieldInfo field in FieldsOf(__originalMethod))
            {
                var texture = (Texture2D)field.GetValue(null);
                if (!texture || !texture.isReadable) continue;
                try { Keep(field.Name, texture); }
                catch (Exception e) { Plugin.Log.LogWarning($"F-4E: {texture.name} is not kept: {e.Message}"); }
            }
        }

        private static string DescriptionOf(string name) => Path.Combine(folder, prefix + name + ".txt");

        private static void Keep(string name, Texture2D texture)
        {
            // Compressing leaves the texture without a second copy for scripts; nothing in the mod reads these.
            string about = string.Join("\n", texture.name, Number(texture.width), Number(texture.height), Number(texture.mipmapCount),
                texture.isDataSRGB ? "colour" : "numbers", texture.wrapMode.ToString(), texture.filterMode.ToString(), Number(texture.anisoLevel));
            if (TextureCache.Compress(texture, prefix + name, LeastQuality)) File.WriteAllText(DescriptionOf(name), about);
            else texture.Apply(false, true);
        }

        /// <summary>The kept texture, or null if there is none.</summary>
        private static Texture2D Read(string name)
        {
            string path = DescriptionOf(name);
            if (!File.Exists(path)) return null;
            string[] about = File.ReadAllText(path).Split('\n');
            if (about.Length != 8) return null;
            int mips = Number(about[3]);
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, mips > 1, about[4] != "colour")
            {
                name = about[0],
                wrapMode = (TextureWrapMode)Enum.Parse(typeof(TextureWrapMode), about[5]),
                filterMode = (FilterMode)Enum.Parse(typeof(FilterMode), about[6]),
                anisoLevel = Number(about[7]),
            };
            try
            {
                if (TextureCache.TryFill(texture, prefix + name, Number(about[1]), Number(about[2]), mips)) return texture;
            }
            catch (Exception)
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);
    }
}
