using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using BepInEx;
using Mono.Cecil;

namespace FastStart
{
    /// <summary>
    /// The first time after a while that a mod's file is opened, Windows has to fetch it from the disk, and a virus
    /// scanner may check it first. BepInEx and mods open the files one after another, and the FS-41 opens every one of
    /// them while the game waits: 16 seconds in one start, 0.1 in most. Here several threads open them all as early as
    /// possible, so that those waits overlap. Nothing is kept: only Windows remembers that it has seen the files.
    /// </summary>
    internal static class ColdFiles
    {
        private const int Threads = 6;

        private static Queue<string> files;
        private static Stopwatch clock;
        private static int count, running;

        public static void Begin()
        {
            clock = Stopwatch.StartNew();
            running = Threads;
            // Finding the files can be slow as well, so the first thread does that and then starts the others.
            Run(() =>
            {
                files = LargestFirst(Paths.PluginPath);
                count = files.Count;
                for (int i = 1; i < Threads; i++) Run(OpenAll);
                OpenAll();
            });
        }

        private static void Run(ThreadStart work) =>
            new Thread(work) { IsBackground = true, Name = "Fast Start file opening" }.Start();

        /// <summary>The plugins' DLLs. The largest take longest, so they go first.</summary>
        internal static Queue<string> LargestFirst(string folder)
        {
            var found = new List<FileInfo>();
            try { Find(new DirectoryInfo(folder), found); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return new Queue<string>(found.OrderByDescending(f => f.Length).Select(f => f.FullName));
        }

        private static void Find(DirectoryInfo folder, List<FileInfo> found)
        {
            found.AddRange(folder.GetFiles("*.dll"));
            foreach (DirectoryInfo inner in folder.GetDirectories())
            {
                // Overwatch's recordings: tens of thousands of files and no DLL.
                if (!inner.Name.StartsWith("bank-", StringComparison.OrdinalIgnoreCase)) Find(inner, found);
            }
        }

        private static void OpenAll()
        {
            while (true)
            {
                string file;
                lock (files)
                {
                    if (files.Count == 0) break;
                    file = files.Dequeue();
                }
                Open(file);
            }
            if (Interlocked.Decrement(ref running) == 0)
                Patcher.Log.LogInfo($"Opened {count} plugin files in the background in {clock.Elapsed.TotalSeconds:0.0} s.");
        }

        /// <summary>Reads the parts that BepInEx and the FS-41 read: the list of what is in the file, not its content.</summary>
        internal static bool Open(string file)
        {
            try
            {
                using (ModuleDefinition module = ModuleDefinition.ReadModule(file)) return module.Resources.Count >= 0;
            }
            catch (Exception)
            {
                // Not a .NET file, or one that is in use. Whoever needs it opens it as before.
                return false;
            }
        }
    }
}
