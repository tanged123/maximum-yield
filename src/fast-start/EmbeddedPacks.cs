using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// Some mods carry their models inside their DLL as large gzip files and unpack them while the game waits; the
    /// submarine pack's take 1.3 seconds. Here every large one is unpacked on another thread as soon as its mod is
    /// loaded. When the mod then opens it, it gets the same data in a gzip file that isn't compressed, which reads at
    /// the speed of copying. The unpacked copies are kept outside the C# memory, which never shrinks again, and are
    /// given back as soon as they were read.
    /// </summary>
    internal static class EmbeddedPacks
    {
        internal const int SmallestPack = 1 << 20;
        private const int HeaderSize = 10, TrailerSize = 8, BlockSize = 65535, BlockHeader = 5;
        private static readonly TimeSpan KeepUnread = TimeSpan.FromMinutes(5);

        private enum State { Waiting, Working, Ready, Gone }

        private sealed class Pack
        {
            public Assembly Mod;
            public string Name;
            public State State;
            public IntPtr Data;
            public long Size;
        }

        /// <summary>By the last eight bytes of the gzip file: the checksum and size of what is in it.</summary>
        private static readonly Dictionary<ulong, Pack> packs = new Dictionary<ulong, Pack>();
        private static readonly Queue<Pack> queue = new Queue<Pack>();
        private static Thread worker;
        private static Timer cleaner;

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Constructor(typeof(GZipStream), new[] { typeof(Stream), typeof(CompressionMode) }),
                prefix: Patcher.Method(typeof(EmbeddedPacks), nameof(Open)));
            AppDomain.CurrentDomain.AssemblyLoad += (sender, e) => Find(e.LoadedAssembly);
        }

        private static void Find(Assembly mod)
        {
            if (mod.IsDynamic) return;
            try
            {
                foreach (string name in mod.GetManifestResourceNames())
                {
                    if (!name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) continue;
                    using Stream packed = mod.GetManifestResourceStream(name);
                    if (packed == null || !TryIdentify(packed, out ulong id)) continue;
                    var pack = new Pack { Mod = mod, Name = name };
                    lock (packs)
                    {
                        if (packs.ContainsKey(id)) continue;
                        packs.Add(id, pack);
                        queue.Enqueue(pack);
                        if (worker != null) continue;
                        worker = new Thread(Work) { IsBackground = true, Name = "Fast Start unpacking" };
                        worker.Start();
                    }
                }
            }
            catch (Exception e) { Patcher.Log.LogWarning($"{mod.GetName().Name}: its packs are not unpacked early. {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>Whether this is a large gzip file that hasn't been read from yet. Leaves it at its start.</summary>
        private static bool TryIdentify(Stream packed, out ulong id)
        {
            id = 0;
            if (!packed.CanSeek || packed.Position != 0 || packed.Length < SmallestPack) return false;
            try
            {
                if (packed.ReadByte() != 0x1f || packed.ReadByte() != 0x8b) return false;
                packed.Seek(-TrailerSize, SeekOrigin.End);
                for (int i = 0; i < TrailerSize; i++) id |= (ulong)(byte)packed.ReadByte() << (8 * i);
                return true;
            }
            finally { packed.Position = 0; }
        }

        private static void Work()
        {
            while (true)
            {
                Pack pack;
                lock (packs)
                {
                    if (queue.Count == 0)
                    {
                        worker = null;
                        return;
                    }
                    pack = queue.Dequeue();
                    if (pack.State != State.Waiting) continue;
                    pack.State = State.Working;
                }
                try { Unpack(pack); }
                catch (Exception e)
                {
                    // The mod unpacks it by itself.
                    Free(pack);
                    Patcher.Log.LogWarning($"{pack.Name}: not unpacked early. {e.GetType().Name}: {e.Message}");
                }
                lock (packs)
                {
                    pack.State = pack.Data == IntPtr.Zero ? State.Gone : State.Ready;
                    Monitor.PulseAll(packs);
                    if (cleaner == null) cleaner = new Timer(_ => ForgetUnread(), null, KeepUnread, Timeout.InfiniteTimeSpan);
                }
            }
        }

        /// <summary>Writes the same gzip file with its contents stored instead of compressed.</summary>
        private static void Unpack(Pack pack)
        {
            using Stream packed = pack.Mod.GetManifestResourceStream(pack.Name);
            var trailer = new byte[TrailerSize];
            packed.Seek(-TrailerSize, SeekOrigin.End);
            packed.Read(trailer, 0, TrailerSize);
            packed.Position = 0;
            long contents = BitConverter.ToUInt32(trailer, 4), blocks = Math.Max(1, (contents + BlockSize - 1) / BlockSize);
            pack.Size = HeaderSize + blocks * BlockHeader + contents + TrailerSize;
            pack.Data = Marshal.AllocHGlobal(new IntPtr(pack.Size));

            long at = 0;
            void Write(byte[] bytes, int count)
            {
                if (at + count > pack.Size) throw new InvalidDataException("more in it than it says");
                Marshal.Copy(bytes, 0, new IntPtr(pack.Data.ToInt64() + at), count);
                at += count;
            }
            Write(new byte[HeaderSize] { 0x1f, 0x8b, 8, 0, 0, 0, 0, 0, 0, 0xff }, HeaderSize);
            // The other constructor, so that this doesn't ask for the very pack it is making.
            using var unpacked = new GZipStream(packed, CompressionMode.Decompress, true);
            var block = new byte[BlockHeader + BlockSize];
            for (long left = contents, i = 0; i < blocks; i++)
            {
                int size = (int)Math.Min(BlockSize, left);
                for (int read = 0; read < size;)
                {
                    int got = unpacked.Read(block, BlockHeader + read, size - read);
                    if (got == 0) throw new InvalidDataException("less in it than it says");
                    read += got;
                }
                left -= size;
                block[0] = (byte)(i == blocks - 1 ? 1 : 0);
                block[1] = (byte)size;
                block[2] = (byte)(size >> 8);
                block[3] = (byte)~size;
                block[4] = (byte)(~size >> 8);
                Write(block, BlockHeader + size);
            }
            if (unpacked.Read(block, 0, 1) != 0) throw new InvalidDataException("more in it than it says");
            Write(trailer, TrailerSize);
        }

        /// <summary>A mod opens a gzip file: hands it the unpacked one if there is one.</summary>
        private static void Open(ref Stream __0, CompressionMode __1)
        {
            if (__1 != CompressionMode.Decompress || __0 == null || !TryIdentify(__0, out ulong id)) return;
            lock (packs)
            {
                if (!packs.TryGetValue(id, out Pack pack)) return;
                while (pack.State == State.Working) Monitor.Wait(packs);
                if (pack.State == State.Ready) __0 = new Unpacked(pack, __0);
                pack.State = State.Gone; // a pack that hasn't had its turn yet is faster read by the mod itself
            }
        }

        private static void ForgetUnread()
        {
            lock (packs)
                foreach (Pack pack in packs.Values)
                {
                    if (pack.State != State.Ready) continue;
                    pack.State = State.Gone;
                    Free(pack);
                }
        }

        private static void Free(Pack pack)
        {
            Marshal.FreeHGlobal(pack.Data);
            pack.Data = IntPtr.Zero;
        }

        /// <summary>The unpacked file. Closing it gives its memory back and closes the mod's own stream.</summary>
        private sealed unsafe class Unpacked : UnmanagedMemoryStream
        {
            private readonly Stream original;
            private Pack pack;

            public Unpacked(Pack pack, Stream original) : base((byte*)pack.Data, pack.Size)
            {
                this.pack = pack;
                this.original = original;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) original.Dispose();
                Pack done = Interlocked.Exchange(ref pack, null);
                if (done != null) Free(done);
            }

            ~Unpacked() => Dispose(false);
        }
    }
}
