using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using NuclearOption;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// A picture that is seen for the first time ever during a mission, such as another paint scheme, used to be
    /// compressed on the spot while the game stood still: 0.15 seconds for 2048 x 2048, four times that for 4096.
    /// During a mission it is now shown unpacked at once, compressed beside the game, and swapped when that is done.
    /// </summary>
    internal static unsafe class InFlight
    {
        private const int Workers = 2; // the game needs the other processors

        private sealed class Job
        {
            public Texture2D Texture;
            public string Key;
            public double LeastQuality;
            public PixelLayout Layout;
            public int Width, Height, Mips;
            public IntPtr Pixels;
            public Exception Error;
            public volatile bool Done;
        }

        private static readonly Queue<Job> Jobs = new Queue<Job>(); // one at a time, in order

        /// <summary>False outside missions, and for a picture that can't be compressed.</summary>
        public static bool Take(Texture2D texture, string key, double leastQuality)
        {
            if (GameManager.gameState != GameState.SinglePlayer && GameManager.gameState != GameState.Multiplayer) return false;
            if (!TextureCache.CanCompress(texture) || !TextureCache.TryLayout(texture.format, out PixelLayout layout)) return false;
            var job = new Job
            {
                Texture = texture, Key = key, LeastQuality = leastQuality, Layout = layout,
                Width = texture.width, Height = texture.height, Mips = texture.mipmapCount,
            };
            NativeArray<byte> pixels = texture.GetRawTextureData<byte>();
            if (pixels.Length != TextureCache.PixelBytes(job.Width, job.Height, job.Mips, layout.Size)) return false;
            // A copy, because the texture may be gone before the work is done.
            job.Pixels = Marshal.AllocHGlobal(pixels.Length);
            UnsafeUtility.MemCpy((void*)job.Pixels, pixels.GetUnsafeReadOnlyPtr(), pixels.Length);
            Jobs.Enqueue(job);
            return true;
        }

        /// <summary>Works through the pictures. Runs on the main thread, which has to do the swapping.</summary>
        public static IEnumerator Run()
        {
            while (true)
            {
                yield return null;
                if (Jobs.Count == 0) continue;
                Job job = Jobs.Dequeue();
                new Thread(() => Compress(job)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "LeanMemory picture" }.Start();
                while (!job.Done) yield return null;
                Swap(job);
            }
        }

        private static void Compress(Job job)
        {
            try { TextureCache.CompressCopy(job.Pixels, job.Layout, job.Width, job.Height, job.Mips, job.Key, job.LeastQuality, Workers); }
            catch (Exception e) { job.Error = e; }
            finally
            {
                Marshal.FreeHGlobal(job.Pixels);
                job.Done = true;
            }
        }

        private static void Swap(Job job)
        {
            if (!job.Texture || !job.Texture.isReadable) return; // gone, or the mod has let go of its pixels itself
            try
            {
                if (job.Error != null) throw job.Error;
                if (TextureCache.TryFill(job.Texture, job.Key, job.Width, job.Height, job.Mips))
                {
                    ImageLoads.Count(job.Width, job.Height, job.Mips);
                    return;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning(job.Texture.name + " stays uncompressed: " + e.Message);
            }
            if (job.Texture.isReadable) ImageLoads.DropCopy(job.Texture);
        }
    }
}
