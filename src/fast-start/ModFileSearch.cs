using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// BepInEx looks for plugins in every folder below BepInEx/plugins, and some mods search the same way for packs. Below
    /// Overwatch's folder lie about 165,000 recordings: the first search after Windows has started waits 1.6 to 2.4 seconds
    /// for the disk to list them all. These searches now leave that folder out and find the same files in the same order.
    /// </summary>
    internal static class ModFileSearch
    {
        /// <summary>What is searched for below the plugins folder, and never lies among the recordings.</summary>
        private static readonly string[] Patterns = { "*.dll", "*.nobp", "*.fs20paint" };
        private const int Files = 1; // of .NET's internal SearchTarget

        private static string root;

        public static void Install(Harmony harmony)
        {
            root = Trimmed(Paths.PluginPath);
            // Every way to list files ends in this method. The public ones are so short that they may be compiled into
            // their callers, where a patch wouldn't reach them.
            var search = AccessTools.Method(typeof(Directory), "InternalEnumeratePaths")
                ?? throw new MissingMethodException("Directory.InternalEnumeratePaths");
            harmony.Patch(search, prefix: Patcher.Method(typeof(ModFileSearch), nameof(BeforeSearch)));
        }

        /// <summary>Overwatch's recordings: tens of thousands of files, and among the few DLLs beside them no plugin.</summary>
        internal static bool HoldsRecordings(string folderName) => folderName.StartsWith("bank-", StringComparison.OrdinalIgnoreCase);

        private static bool BeforeSearch(string path, string searchPattern, int searchTarget, EnumerationOptions options, ref IEnumerable<string> __result)
        {
            if (searchTarget != Files || options == null || !options.RecurseSubdirectories || path == null
                || !Patterns.Contains(searchPattern, StringComparer.OrdinalIgnoreCase) || !IsRoot(path)) return true;
            __result = Search(path, searchPattern, options);
            return false;
        }

        private static bool IsRoot(string path)
        {
            try { return string.Equals(Trimmed(Path.GetFullPath(path)), root, StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; } // the search itself will say what is wrong with it
        }

        private static string Trimmed(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        /// <summary>Goes through the folders level by level, as .NET does. BepInEx loads plugins in the order they are found.</summary>
        internal static IEnumerable<string> Search(string path, string pattern, EnumerationOptions options)
        {
            var oneFolder = new EnumerationOptions
            {
                AttributesToSkip = options.AttributesToSkip,
                BufferSize = options.BufferSize,
                IgnoreInaccessible = options.IgnoreInaccessible,
                MatchCasing = options.MatchCasing,
                MatchType = options.MatchType,
                ReturnSpecialDirectories = options.ReturnSpecialDirectories,
            };
            var folders = new Queue<string>();
            folders.Enqueue(path);
            while (folders.Count > 0)
            {
                string folder = folders.Dequeue();
                foreach (string file in Directory.EnumerateFiles(folder, pattern, oneFolder)) yield return file;
                foreach (string inner in Directory.EnumerateDirectories(folder, "*", oneFolder))
                    if (!HoldsRecordings(Path.GetFileName(inner))) folders.Enqueue(inner);
            }
        }
    }
}
