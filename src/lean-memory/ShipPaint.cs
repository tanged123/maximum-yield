using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// Baanish Industries' two ships carry finished DXT pictures of up to 8192 x 6144. Their relief and gloss are read from the
    /// half-size level on, which every picture carries with it; the paint keeps its size. None of it passes through an array on
    /// the way, because the memory of the runtime is never given back.
    /// </summary>
    internal static class ShipPaint
    {
        private const string Mod = "dev.baanish.industries";

        private static readonly string[] Ships = { "ArsenalHull", "BoatHull" };

        public static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo plugin) || !plugin.Instance) return;
            Patch(harmony, plugin.Instance.GetType().Assembly);
            Plugin.Log.LogInfo("Baanish Industries' ships load their relief at half size.");
        }

        public static void Patch(Harmony harmony, Assembly assembly)
        {
            var loaders = new List<MethodInfo>();
            foreach (string ship in Ships)
            {
                Type type = assembly.GetType("Baanish.Industries." + ship, true);
                MethodInfo loader = AccessTools.DeclaredMethod(type, "Map", new[] { typeof(string), typeof(bool) });
                if (loader == null || !loader.IsStatic || loader.ReturnType != typeof(Texture2D)) throw new MissingMethodException(ship, "Map");
                loaders.Add(loader);
            }
            foreach (MethodInfo loader in loaders) harmony.Patch(loader, prefix: new HarmonyMethod(typeof(ShipPaint), nameof(Load)));
        }

        private static bool Load(MethodBase __originalMethod, object[] __args, ref Texture2D __result)
        {
            var name = (string)__args[0];
            Texture2D texture = null;
            try
            {
                using Stream file = __originalMethod.DeclaringType.Assembly.GetManifestResourceStream(name);
                using var data = new BinaryReader(new DeflateStream(file, CompressionMode.Decompress));
                int width = data.ReadUInt16(), height = data.ReadUInt16();
                var format = (TextureFormat)data.ReadUInt16();
                if (IsHalved(name))
                {
                    Skip(data, LevelSize(width, height, format));
                    width /= 2;
                    height /= 2;
                }
                texture = new Texture2D(width, height, format, true, (bool)__args[1]) { name = name, anisoLevel = 8 };
                Fill(data, texture.GetRawTextureData<byte>());
                texture.Apply(false, true);
                __result = texture;
                return false;
            }
            catch (Exception e)
            {
                if (texture) UnityEngine.Object.Destroy(texture);
                Plugin.Log.LogWarning(name + " is loaded at full size. " + e);
                return true;
            }
        }

        public static bool IsHalved(string name) =>
            name.EndsWith("-normal.dxt", StringComparison.Ordinal) || name.EndsWith("-finish.dxt", StringComparison.Ordinal);

        /// <summary>The bytes of a picture without its smaller levels. DXT keeps blocks of 4 x 4 pixels.</summary>
        public static int LevelSize(int width, int height, TextureFormat format)
        {
            int block = format == TextureFormat.DXT1 ? 8 : format == TextureFormat.DXT5 ? 16 : throw new NotSupportedException("a picture in the format " + format);
            return (width + 3) / 4 * ((height + 3) / 4) * block;
        }

        private static void Skip(BinaryReader data, int count)
        {
            var part = new byte[1 << 16];
            while (count > 0) count -= Read(data, part, count);
        }

        private static void Fill(BinaryReader data, NativeArray<byte> target)
        {
            var part = new byte[1 << 16];
            for (int done = 0; done < target.Length;)
            {
                int read = Read(data, part, target.Length - done);
                NativeArray<byte>.Copy(part, 0, target, done, read);
                done += read;
            }
        }

        private static int Read(BinaryReader data, byte[] part, int wanted)
        {
            int read = data.Read(part, 0, Math.Min(part.Length, wanted));
            return read > 0 ? read : throw new EndOfStreamException();
        }
    }
}
