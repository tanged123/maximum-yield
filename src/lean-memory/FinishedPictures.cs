using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The Su-34 (2.0.0) carries its paint as JPEG and PNG files and lets the game unpack and compress each one, its
    /// other paint schemes while you fly: half a second in which the game stands still when a Su-34 first appears in one.
    /// This keeps the finished pictures, byte for byte what the mod makes, and reads those from then on.
    /// </summary>
    internal static unsafe class FinishedPictures
    {
        private const string PluginId = "su34.fullback";

        private const int PieceSize = 1 << 20; // so the script heap doesn't grow by a whole picture

        private static string folder;
        private static string keepAs; // where the picture being made goes

        public static void Install(Harmony harmony, string cache)
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginId, out PluginInfo info) || !info.Instance) return;
            Assembly assembly = info.Instance.GetType().Assembly;
            MethodInfo make = AccessTools.Method(assembly.GetType("Su34.Builder", true), "Tex", new[] { typeof(byte[]), typeof(bool), typeof(string), typeof(bool) })
                ?? throw new MissingMethodException("Su34.Builder", "Tex");
            // A new version of the mod may make its pictures in another way.
            folder = Path.Combine(cache, "su34-" + assembly.ManifestModule.ModuleVersionId.ToString("N"));
            harmony.Patch(make, new HarmonyMethod(typeof(FinishedPictures), nameof(Before)),
                transpiler: new HarmonyMethod(typeof(FinishedPictures), nameof(KeepWhenHandedOver)),
                finalizer: new HarmonyMethod(typeof(FinishedPictures), nameof(After)));
            Plugin.Log.LogInfo("Su-34: loads its finished pictures from the cache.");
        }

        private static bool Before(byte[] data, bool linear, string name, bool compress, ref Texture2D __result)
        {
            keepAs = null;
            if (!compress) return true;
            try
            {
                string path = Path.Combine(folder, KeyOf(data) + (linear ? "-linear" : "-colour") + ".tex");
                if (File.Exists(path))
                {
                    Texture2D texture = Read(path, linear);
                    if (texture)
                    {
                        texture.name = name;
                        __result = texture;
                        return false;
                    }
                }
                keepAs = path;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Su-34: {name} is made by the mod itself: {e.Message}");
            }
            return true;
        }

        private static void After() => keepAs = null;

        // The last step of the mod's method hands the picture to the graphics card; its bytes can't be read afterwards.
        private static IEnumerable<CodeInstruction> KeepWhenHandedOver(IEnumerable<CodeInstruction> code)
        {
            MethodInfo apply = AccessTools.Method(typeof(Texture2D), nameof(Texture2D.Apply), new[] { typeof(bool), typeof(bool) });
            int found = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.Calls(apply))
                {
                    step.opcode = System.Reflection.Emit.OpCodes.Call;
                    step.operand = AccessTools.Method(typeof(FinishedPictures), nameof(KeepAndApply));
                    found++;
                }
                yield return step;
            }
            if (found != 1) Plugin.Log.LogWarning($"Su-34: its pictures are not kept, as the mod hands them over {found} times instead of once.");
        }

        private static void KeepAndApply(Texture2D texture, bool updateMipmaps, bool makeNoLongerReadable)
        {
            if (keepAs != null && !updateMipmaps)
            {
                try { Write(keepAs, texture); }
                catch (Exception e) { Plugin.Log.LogWarning($"Su-34: {texture.name} is not kept, so it will be made again next time: {e.Message}"); }
            }
            texture.Apply(updateMipmaps, makeNoLongerReadable);
        }

        private static string KeyOf(byte[] data)
        {
            ulong one = 14695981039346656037, two = (ulong)data.LongLength * 0xC2B2AE3D27D4EB4F;
            int whole = data.Length / 8;
            fixed (byte* start = data)
                for (int i = 0; i < whole; i++) Mix(((ulong*)start)[i]);
            for (int i = whole * 8; i < data.Length; i++) Mix(data[i]);
            return one.ToString("x16") + two.ToString("x16");

            void Mix(ulong word)
            {
                one = (one ^ word) * 0x9E3779B97F4A7C15;
                one ^= one >> 32;
                two = (two + word) * 0xC2B2AE3D27D4EB4F;
                two ^= two >> 29;
            }
        }

        private static void Write(string path, Texture2D texture)
        {
            Directory.CreateDirectory(folder);
            var header = new PictureHeader
            {
                Width = texture.width, Height = texture.height, Mips = texture.mipmapCount, Format = (int)texture.format,
                Wrap = (int)texture.wrapMode, Filter = (int)texture.filterMode, Aniso = texture.anisoLevel,
            };
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            string unfinished = path + ".new"; // so a start that is cut off can't leave half a file behind
            using (FileStream file = File.Create(unfinished))
            {
                header.Write(file, pixels.Length);
                var from = (IntPtr)pixels.GetUnsafeReadOnlyPtr();
                var buffer = new byte[PieceSize];
                for (int at = 0; at < pixels.Length; at += PieceSize)
                {
                    int count = Math.Min(PieceSize, pixels.Length - at);
                    Marshal.Copy(from + at, buffer, 0, count);
                    file.Write(buffer, 0, count);
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(unfinished, path);
        }

        /// <summary>Null when the file isn't a whole picture.</summary>
        private static Texture2D Read(string path, bool linear)
        {
            using (FileStream file = File.OpenRead(path))
            {
                if (!PictureHeader.TryRead(file, out PictureHeader header, out int length)) return null;
                // Not filled with zeros first, because every byte is read from the file.
                var texture = new Texture2D(header.Width, header.Height, (TextureFormat)header.Format, header.Mips, linear, true);
                NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
                if (pixels.Length != length || !Fill((IntPtr)pixels.GetUnsafePtr(), length, file))
                {
                    UnityEngine.Object.Destroy(texture);
                    return null;
                }
                texture.wrapMode = (TextureWrapMode)header.Wrap;
                texture.filterMode = (FilterMode)header.Filter;
                texture.anisoLevel = header.Aniso;
                texture.Apply(false, true);
                return texture;
            }
        }

        private static bool Fill(IntPtr target, int length, Stream file)
        {
            var buffer = new byte[PieceSize];
            for (int at = 0; at < length;)
            {
                int count = file.Read(buffer, 0, Math.Min(PieceSize, length - at));
                if (count <= 0) return false;
                Marshal.Copy(buffer, 0, target + at, count);
                at += count;
            }
            return true;
        }
    }

    /// <summary>What a kept picture's file starts with: eight numbers and the length of the pixels.</summary>
    internal struct PictureHeader
    {
        private const int Magic = 0x31504D4C; // "LMP1"
        public const int Size = 36;

        public int Width, Height, Mips, Format, Wrap, Filter, Aniso;

        public void Write(Stream file, int length)
        {
            foreach (int value in new[] { Magic, Width, Height, Mips, Format, Wrap, Filter, Aniso, length }) file.Write(BitConverter.GetBytes(value), 0, 4);
        }

        /// <summary>False when the file isn't one of these or isn't complete.</summary>
        public static bool TryRead(Stream file, out PictureHeader header, out int length)
        {
            header = default;
            length = 0;
            var data = new byte[Size];
            if (file.Length < Size || file.Read(data, 0, Size) != Size || At(0) != Magic) return false;
            header = new PictureHeader { Width = At(1), Height = At(2), Mips = At(3), Format = At(4), Wrap = At(5), Filter = At(6), Aniso = At(7) };
            length = At(8);
            return header.Width > 0 && header.Height > 0 && header.Mips > 0 && file.Length == Size + (long)length;

            int At(int index) => BitConverter.ToInt32(data, index * 4);
        }
    }
}
