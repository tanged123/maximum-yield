using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The FS-20 Vortex Family paints over three small spots of every livery. For that it copies the whole picture into three arrays:
    /// 805 MB for one of 8192 x 8192, which the runtime keeps until the game closes. This does the same sums on the picture itself.
    /// The mod also keeps every picture it has made. This lets go of those whose livery is gone, because nothing can find them again.
    /// </summary>
    internal static unsafe class VortexPaint
    {
        private const string PluginId = "fs20vortexfamily", Prefix = "FS20 CTOL paint ";

        private static readonly HashSet<int> Known = new HashSet<int>();

        private static Dictionary<int, Texture2D> textures;
        private static Dictionary<int, Material> materials;
        private static Func<Texture2D, bool> isPrepared;
        private static Action<string> report;
        private static int[][] regions;
        private static bool warned;

        public static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginId, out PluginInfo info) || !info.Instance) return;
            Assembly mod = info.Instance.GetType().Assembly;
            Type paint = TypeIn(mod, "Fs20ExteriorPaint");
            textures = (Dictionary<int, Texture2D>)FieldIn(paint, "textures").GetValue(null);
            materials = (Dictionary<int, Material>)FieldIn(paint, "materials").GetValue(null);
            regions = (int[][])FieldIn(TypeIn(mod, "Fs20PaintPixels"), "Regions").GetValue(null);
            isPrepared = AccessTools.MethodDelegate<Func<Texture2D, bool>>(MethodIn(TypeIn(mod, "Fs20PreparedLiveries"), "OwnsTexture"));
            report = AccessTools.MethodDelegate<Action<string>>(MethodIn(TypeIn(mod, "VortexConventionalPlugin"), "ReportAssetState"));
            harmony.Patch(MethodIn(paint, "Clean"), new HarmonyMethod(typeof(VortexPaint), nameof(Before)));
        }

        private static Type TypeIn(Assembly mod, string name) => AccessTools.GetTypesFromAssembly(mod).FirstOrDefault(type => type.Name == name) ?? throw new TypeLoadException(name);
        private static FieldInfo FieldIn(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
        private static MethodInfo MethodIn(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);

        private static bool Before(Texture2D source, ref Texture2D __result)
        {
            try
            {
                if (isPrepared(source) || source.width < 64 || source.height < 64 || source.name.StartsWith(Prefix, StringComparison.Ordinal)) __result = source;
                else if (textures.TryGetValue(source.GetInstanceID(), out Texture2D made) && made) __result = made;
                else __result = Make(source);
                return false;
            }
            catch (Exception problem)
            {
                if (!warned) Plugin.Log.LogWarning("The FS-20 cleans its paint in its own way: " + problem);
                warned = true;
                return true;
            }
        }

        private static Texture2D Make(Texture2D source)
        {
            int width = source.width, height = source.height;
            RenderTexture active = RenderTexture.active, drawn = null;
            bool write = GL.sRGBWrite;
            Texture2D made = null;
            try
            {
                drawn = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, drawn);
                RenderTexture.active = drawn;
                made = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true, linear: false)
                {
                    name = Prefix + source.name, wrapMode = source.wrapMode, filterMode = source.filterMode, anisoLevel = source.anisoLevel, mipMapBias = source.mipMapBias,
                };
                made.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, recalculateMipMaps: false);
                // The full picture comes first, the smaller ones after it.
                int changed = Clean((byte*)made.GetRawTextureData<byte>().GetUnsafePtr(), width, height, regions);
                made.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                textures[source.GetInstanceID()] = made;
                report("FS20 CTOL stencil atlas: " + source.name + " " + width + "x" + height + ", changed pixels=" + changed + ".");
                return made;
            }
            catch
            {
                if (made) UnityEngine.Object.Destroy(made);
                throw;
            }
            finally
            {
                RenderTexture.active = active;
                GL.sRGBWrite = write;
                if (drawn) RenderTexture.ReleaseTemporary(drawn);
            }
        }

        /// <summary>
        /// Fills each region from the pixels around it, as the mod does. Those are never changed themselves, so no copy is needed.
        /// Returns how many pixels have another colour now.
        /// </summary>
        internal static int Clean(byte* pixels, int width, int height, int[][] regions)
        {
            int changed = 0;
            foreach (int[] region in regions)
            {
                int left = Math.Max(1, region[0] * width / 2048), right = Math.Min(width - 2, (region[2] * width + 2047) / 2048);
                int top = Math.Max(1, region[1] * height / 2048), bottom = Math.Min(height - 2, (region[3] * height + 2047) / 2048);
                for (int y = top; y < bottom; y++)
                    for (int x = left; x < right; x++)
                    {
                        float across = ((float)(x - left) + 1f) / ((float)(right - left) + 1f);
                        float down = ((float)(y - top) + 1f) / ((float)(bottom - top) + 1f);
                        byte* pixel = At(pixels, width, height, x, y);
                        bool other = false;
                        for (int c = 0; c < 4; c++)
                        {
                            float vertical = (float)At(pixels, width, height, x, top - 1)[c] * (1f - down) + (float)At(pixels, width, height, x, bottom)[c] * down;
                            float horizontal = (float)At(pixels, width, height, left - 1, y)[c] * (1f - across) + (float)At(pixels, width, height, right, y)[c] * across;
                            float above = (float)At(pixels, width, height, left - 1, top - 1)[c] * (1f - across) + (float)At(pixels, width, height, right, top - 1)[c] * across;
                            float below = (float)At(pixels, width, height, left - 1, bottom)[c] * (1f - across) + (float)At(pixels, width, height, right, bottom)[c] * across;
                            byte value = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(vertical + horizontal - above * (1f - down) - below * down)));
                            other |= c < 3 && pixel[c] != value;
                            pixel[c] = value;
                        }
                        if (other) changed++;
                    }
            }
            return changed;
        }

        private static byte* At(byte* pixels, int width, int height, int x, int y) => pixels + ((long)(height - 1 - y) * width + x) * 4;

        public static void Remember()
        {
            Known.Clear();
            if (textures == null) return;
            Known.UnionWith(textures.Keys);
            Known.UnionWith(materials.Keys);
        }

        /// <summary>Forgets what was made in the encyclopedia, and what was made from something that is gone. Returns how many pictures that were.</summary>
        public static int LetGo()
        {
            if (textures == null) return 0;
            Drop(materials);
            return Drop(textures);
        }

        private static int Drop<T>(Dictionary<int, T> made)
        {
#pragma warning disable CS0618 // the mod keeps these numbers as well
            int[] leaving = made.Keys.Where(source => !Known.Contains(source) || !Resources.InstanceIDIsValid(source)).ToArray();
#pragma warning restore CS0618
            foreach (int source in leaving) made.Remove(source);
            return leaving.Length;
        }
    }
}
