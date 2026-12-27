using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Threading;
using BepInEx;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// Some mods check files of hundreds of megabytes with SHA-256 at every start, some the same file twice, and the J-20
    /// reads one of 283 MB into memory whole for it. Here the large files that were checked at the last start are checked
    /// on another thread early on, and each file only once. A mod that asks gets the finished answer, or waits for it.
    /// Every file is still read and checked at each start; one that has changed in between is checked again.
    /// </summary>
    internal static class FileHashes
    {
        internal const long SmallestFile = 16 << 20;
        private const int BufferSize = 1 << 20;

        private sealed class Entry
        {
            public long Size;
            public DateTime Written;
            public byte[] Hash;
            public Exception Problem;
            public bool Done;
        }

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> asked = new List<string>();
        private static string listPath;

        /// <summary>Needs NativeSha256 to be installed.</summary>
        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(HashAlgorithm), nameof(HashAlgorithm.ComputeHash), new[] { typeof(Stream) }),
                prefix: Patcher.Method(typeof(FileHashes), nameof(BeforeComputeHash)));
            AppDomain.CurrentDomain.AssemblyLoad += (sender, e) => PatchJ20(e.LoadedAssembly);
            Begin(Path.Combine(Paths.CachePath, "FastStart", "checked-files.txt"));
        }

        internal static void Begin(string list)
        {
            listPath = list;
            if (!File.Exists(list)) return;
            string[] files = File.ReadAllLines(list);
            new Thread(() =>
            {
                foreach (string file in files)
                {
                    try { Of(file); }
                    catch (Exception) { } // the mod that asks for it will find out by itself
                }
            }) { IsBackground = true, Name = "Fast Start file checks" }.Start();
        }

        /// <summary>The SHA-256 of a file as it is now. The first to ask works it out; others wait for that.</summary>
        internal static byte[] Of(string path)
        {
            var file = new FileInfo(Path.GetFullPath(path));
            Entry entry;
            lock (entries)
            {
                if (entries.TryGetValue(file.FullName, out entry) && entry.Size == file.Length && entry.Written == file.LastWriteTimeUtc)
                {
                    while (!entry.Done) Monitor.Wait(entries);
                    if (entry.Problem == null) return (byte[])entry.Hash.Clone();
                }
                entry = new Entry { Size = file.Length, Written = file.LastWriteTimeUtc };
                entries[file.FullName] = entry;
            }
            try
            {
                entry.Hash = Read(file.FullName);
                return (byte[])entry.Hash.Clone();
            }
            catch (Exception e)
            {
                entry.Problem = e;
                throw;
            }
            finally
            {
                lock (entries)
                {
                    entry.Done = true;
                    Monitor.PulseAll(entries);
                }
            }
        }

        private static byte[] Read(string path)
        {
            // Others may write, rename or delete the file meanwhile, as if this weren't reading it.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
            using var sha = new NativeSha256();
            var buffer = new byte[BufferSize];
            for (int got; (got = file.Read(buffer, 0, buffer.Length)) > 0;) sha.TransformBlock(buffer, 0, got, null, 0);
            sha.TransformFinalBlock(buffer, 0, 0);
            return sha.Hash;
        }

        /// <summary>A mod checks a file it has opened.</summary>
        private static bool BeforeComputeHash(HashAlgorithm __instance, Stream __0, ref byte[] __result)
        {
            if (!(__instance is NativeSha256 sha) || !(__0 is FileStream file)) return true;
            try
            {
                if (!file.CanSeek || file.Position != 0 || file.Length < SmallestFile) return true;
                byte[] hash = Ask(file.Name);
                file.Seek(0, SeekOrigin.End); // where reading it would have ended
                __result = sha.Finish(hash);
                return false;
            }
            catch (Exception)
            {
                if (file.CanSeek) file.Position = 0;
                return true;
            }
        }

        /// <summary>For a mod: also notes the file, so that the next start checks it early.</summary>
        private static byte[] Ask(string path)
        {
            byte[] hash = Of(path);
            string full = Path.GetFullPath(path);
            lock (asked)
            {
                if (asked.Contains(full, StringComparer.OrdinalIgnoreCase)) return hash;
                asked.Add(full);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(listPath));
                    File.WriteAllLines(listPath, asked);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            return hash;
        }

        private static void PatchJ20(Assembly mod)
        {
            if (mod.IsDynamic || mod.GetName().Name != "Reasonix.J20.AeroControl") return;
            Patcher.Install("the J-20's file check", () =>
            {
                MethodInfo check = mod.GetType("Reasonix.J20.AeroControl.NativeBorrowedPylonRegistry029", true)
                    .GetMethod("EnsureHooks", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                var own = new Harmony("tanged123.faststart.filehashes");
                own.Patch(check, transpiler: Patcher.Method(typeof(FileHashes), nameof(WithoutReadingWhole)));
                if (!replaced) Patcher.Log.LogWarning("the J-20's file check: not sped up, its code has changed.");
            });
        }

        private static bool replaced;

        /// <summary>
        /// ComputeHash(File.ReadAllBytes(path)) becomes HashOf(path). Code of any other shape is left as it is; this
        /// never throws, because a transpiler that does would break every later patch of the method.
        /// </summary>
        internal static IEnumerable<CodeInstruction> WithoutReadingWhole(IEnumerable<CodeInstruction> code)
        {
            MethodInfo read = AccessTools.Method(typeof(File), nameof(File.ReadAllBytes));
            MethodInfo compute = AccessTools.Method(typeof(HashAlgorithm), nameof(HashAlgorithm.ComputeHash), new[] { typeof(byte[]) });
            var list = code.ToList();
            replaced = false;
            for (int i = 0; i + 1 < list.Count; i++)
            {
                if (!Equals(list[i].operand, read) || !Equals(list[i + 1].operand, compute)) continue;
                list[i].opcode = OpCodes.Nop;
                list[i].operand = null;
                list[i + 1].opcode = OpCodes.Call;
                list[i + 1].operand = AccessTools.Method(typeof(FileHashes), nameof(HashOf));
                replaced = true;
            }
            return list;
        }

        public static byte[] HashOf(HashAlgorithm sha, string path) =>
            sha is NativeSha256 ? Ask(path) : sha.ComputeHash(File.ReadAllBytes(path));
    }
}
