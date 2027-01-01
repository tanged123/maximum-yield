using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace LeanMemory
{
    /// <summary>
    /// Replaces the contents of an uncompressed texture with a BC7 version a quarter the size, in the same texture
    /// object, so everything that already points at it keeps working. The compressed version is kept in
    /// BepInEx/cache/LeanMemory: compressing happens once, later starts read the file.
    /// </summary>
    internal static unsafe class TextureCache
    {
        private const int Magic = 0x32544D4C; // "LMT2"
        private const int OldMagic = 0x31544D4C; // "LMT1", up to 1.14.0: black isn't quite black
        private const int HeaderSize = 16;

        private static string folder;
        private static int mendedCount;

        /// <summary>For the log: how many kept pictures this start mended, or nothing.</summary>
        public static string Mended => mendedCount == 0 ? "" : ", true black restored in " + mendedCount + " of them";

        public static void Start(string cacheFolder) => folder = cacheFolder;

        public static string KeyOf(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                var text = new StringBuilder(32);
                for (int i = 0; i < 16; i++) text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }

        /// <summary>A key for the pixels of a readable texture's largest versions.</summary>
        public static string KeyOf(Texture2D texture, int mips)
        {
            TryLayout(texture.format, out PixelLayout layout);
            long length = PixelBytes(texture.width, texture.height, mips, layout.Size);
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            ulong one = 14695981039346656037, two = 1099511628211 ^ (ulong)texture.width << 32 ^ (ulong)texture.format ^ (texture.isDataSRGB ? 1UL << 20 : 0);
            var words = (ulong*)pixels.GetUnsafeReadOnlyPtr();
            for (long i = 0; i < length / 8; i++)
            {
                one = (one ^ words[i]) * 0x9E3779B97F4A7C15;
                one ^= one >> 32;
                two = (two + words[i]) * 0xC2B2AE3D27D4EB4F;
                two ^= two >> 29;
            }
            return one.ToString("x16") + two.ToString("x16");
        }

        public static bool CanCompress(Texture2D texture) => texture.isReadable && TryLayout(texture.format, out _)
            && (texture.mipmapCount == 1 || texture.mipmapCount == FullChain(texture.width, texture.height));

        /// <summary>Fills a readable texture from the kept version. False, with the texture untouched, when there is none.</summary>
        public static bool TryFill(Texture2D texture, string key, int width, int height, int mips)
        {
            string path = PathOf(key);
            if (!File.Exists(path)) return false;
            long size = Bc7Encoder.SizeOf(width, height, mips);
            bool old;
            using (FileStream file = File.OpenRead(path))
            {
                var header = new byte[HeaderSize];
                if (file.Length != HeaderSize + size || file.Read(header, 0, HeaderSize) != HeaderSize) return false;
                int magic = BitConverter.ToInt32(header, 0);
                old = magic == OldMagic;
                if (magic != Magic && !old || BitConverter.ToInt32(header, 4) != width
                    || BitConverter.ToInt32(header, 8) != height || BitConverter.ToInt32(header, 12) != mips) return false;

                byte* target = Reinitialise(texture, width, height, mips, size);
                var buffer = new byte[1 << 20]; // in pieces, so the script heap doesn't grow by the whole texture
                for (long at = 0; at < size;)
                {
                    int read = file.Read(buffer, 0, (int)Math.Min(buffer.Length, size - at));
                    if (read <= 0) throw new EndOfStreamException(path);
                    Marshal.Copy(buffer, 0, (IntPtr)(target + at), read);
                    at += read;
                }
            }
            if (old) Renew(key, width, height, mips, (byte*)texture.GetRawTextureData<byte>().GetUnsafePtr(), size);
            texture.Apply(false, true);
            return true;
        }

        /// <summary>Mends the black of a file from before 1.14.1, once. It is written anew only if something in it changed.</summary>
        private static void Renew(string key, int width, int height, int mips, byte* data, long size)
        {
            if (Bc7Encoder.MendBlack(data, size))
            {
                mendedCount++;
                Save(key, width, height, mips, data, size);
                return;
            }
            try
            {
                using (FileStream file = File.OpenWrite(PathOf(key))) file.Write(BitConverter.GetBytes(Magic), 0, 4);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // it is only looked through again
        }

        /// <summary>Whether an earlier start found that this picture comes out further from the source than the given number of dB.</summary>
        public static bool IsRefused(string key, double leastQuality)
        {
            string path = PathOf(key) + ".refused";
            return File.Exists(path) && double.TryParse(File.ReadAllText(path).Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double quality)
                && quality < leastQuality;
        }

        /// <summary>
        /// Compresses a readable, uncompressed texture and keeps the result. False, with the texture untouched, when it
        /// can't, or when the result is further from the source than the given number of dB.
        /// </summary>
        public static bool Compress(Texture2D texture, string key, double leastQuality = 0)
        {
            if (!TryLayout(texture.format, out PixelLayout layout)) return false;
            int width = texture.width, height = texture.height, mips = texture.mipmapCount;
            if (mips != 1 && mips != FullChain(width, height)) return false;
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            if (pixels.Length != PixelBytes(width, height, mips, layout.Size)) return false;

            long size = Bc7Encoder.SizeOf(width, height, mips);
            IntPtr packed = Marshal.AllocHGlobal((IntPtr)size);
            try
            {
                double quality = Bc7Encoder.EncodeChain((byte*)pixels.GetUnsafeReadOnlyPtr(), (byte*)packed, width, height, mips, layout);
                if (quality < leastQuality)
                {
                    Refuse(key, quality);
                    return false;
                }
                Save(key, width, height, mips, (byte*)packed, size);
                byte* target = Reinitialise(texture, width, height, mips, size);
                UnsafeUtility.MemCpy(target, (void*)packed, size);
            }
            finally
            {
                Marshal.FreeHGlobal(packed);
            }
            texture.Apply(false, true);
            return true;
        }

        public static int FullChain(int width, int height)
        {
            int levels = 1;
            for (int side = Math.Max(width, height); side > 1; side >>= 1) levels++;
            return levels;
        }

        /// <summary>
        /// The slow part of <see cref="Compress"/>, for any thread: compresses pixels that the caller has copied and
        /// keeps the result, or notes that it is further from the source than the given number of dB.
        /// </summary>
        public static void CompressCopy(IntPtr pixels, PixelLayout layout, int width, int height, int mips, string key, double leastQuality, int workers)
        {
            long size = Bc7Encoder.SizeOf(width, height, mips);
            IntPtr packed = Marshal.AllocHGlobal((IntPtr)size);
            try
            {
                double quality = Bc7Encoder.EncodeChain((byte*)pixels, (byte*)packed, width, height, mips, layout, workers);
                if (quality < leastQuality) Refuse(key, quality);
                else Save(key, width, height, mips, (byte*)packed, size);
            }
            finally
            {
                Marshal.FreeHGlobal(packed);
            }
        }

        public static bool TryLayout(TextureFormat format, out PixelLayout layout)
        {
            switch (format)
            {
                case TextureFormat.RGB24: layout = PixelLayout.Rgb; return true;
                case TextureFormat.RGBA32: layout = PixelLayout.Rgba; return true;
                case TextureFormat.ARGB32: layout = PixelLayout.Argb; return true;
                case TextureFormat.BGRA32: layout = PixelLayout.Bgra; return true;
                default: layout = default; return false;
            }
        }

        public static long PixelBytes(int width, int height, int mips, int pixelSize)
        {
            long total = 0;
            for (int m = 0; m < mips; m++) total += (long)Math.Max(1, width >> m) * Math.Max(1, height >> m) * pixelSize;
            return total;
        }

        private static byte* Reinitialise(Texture2D texture, int width, int height, int mips, long size)
        {
            GraphicsFormat format = texture.isDataSRGB ? GraphicsFormat.RGBA_BC7_SRGB : GraphicsFormat.RGBA_BC7_UNorm;
            if (!texture.Reinitialize(width, height, format, mips > 1)) throw new InvalidOperationException("the texture could not change format");
            NativeArray<byte> target = texture.GetRawTextureData<byte>();
            if (target.Length != size) throw new InvalidOperationException("unexpected texture size " + target.Length + ", not " + size);
            return (byte*)target.GetUnsafePtr();
        }

        // Written under another name first, so a start that is cut off can't leave half a file behind.
        private static void Save(string key, int width, int height, int mips, byte* data, long size)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = PathOf(key), unfinished = path + ".new";
                using (FileStream file = File.Create(unfinished))
                {
                    foreach (int value in new[] { Magic, width, height, mips }) file.Write(BitConverter.GetBytes(value), 0, 4);
                    var buffer = new byte[1 << 20];
                    for (long at = 0; at < size; at += buffer.Length)
                    {
                        int count = (int)Math.Min(buffer.Length, size - at);
                        Marshal.Copy((IntPtr)(data + at), buffer, 0, count);
                        file.Write(buffer, 0, count);
                    }
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(unfinished, path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning("Could not keep a compressed texture, so it will be compressed again next time: " + e.Message);
            }
        }

        private static void Refuse(string key, double quality)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(PathOf(key) + ".refused", quality.ToString("F1", CultureInfo.InvariantCulture) + " dB");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // it is only tried again
        }

        private static string PathOf(string key) => Path.Combine(folder, key + ".bc7");
    }
}
