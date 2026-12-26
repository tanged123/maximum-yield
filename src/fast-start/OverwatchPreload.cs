using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// Overwatch reads a list of 130,000 recordings on the game's main thread, which stops the first frame
    /// for many seconds. The same method runs here on another thread as soon as Overwatch is loaded, and
    /// Overwatch's own call then only waits for whatever is left.
    /// </summary>
    internal static class OverwatchPreload
    {
        private static Harmony harmony;
        private static Thread worker;
        private static string root;
        private static bool loaded, used;

        public static void Install(Harmony h)
        {
            harmony = h;
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs e)
        {
            Assembly overwatch = e.LoadedAssembly;
            if (overwatch.GetName().Name != "Overwatch") return;
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            try { Start(overwatch); }
            catch (Exception ex) { Patcher.Log.LogWarning($"Overwatch recordings: not read early. {ex.GetType().Name}: {ex.Message}"); }
        }

        private static void Start(Assembly overwatch)
        {
            Type library = overwatch.GetTypes().FirstOrDefault(t => t.Name == "RecordedRadioLibrary");
            MethodInfo load = library == null ? null : AccessTools.DeclaredMethod(library, "Load", new[] { typeof(string) });
            if (load == null) return;
            root = Directory.GetDirectories(Path.GetDirectoryName(overwatch.Location), "bank-*")
                .Select(bank => Path.Combine(bank, "RecordedRadio"))
                .FirstOrDefault(dir => File.Exists(Path.Combine(dir, "catalog.jsonl")));
            if (root == null) return;

            harmony.Patch(load, prefix: Patcher.Method(typeof(OverwatchPreload), nameof(Prefix)));
            worker = new Thread(() =>
            {
                try { load.Invoke(null, new object[] { root }); loaded = true; }
                catch (Exception e)
                {
                    // Overwatch's own call runs instead.
                    Patcher.Log.LogWarning($"Overwatch recordings: not read early. {(e.InnerException ?? e).GetType().Name}: {(e.InnerException ?? e).Message}");
                }
            }) { IsBackground = true, Name = "Overwatch recordings" };
            worker.Start();
        }

        private static bool Prefix(string __0)
        {
            if (Thread.CurrentThread == worker) return true;
            if (used || !string.Equals(Path.GetFullPath(__0), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase)) return true;
            used = true;
            worker.Join();
            return !loaded;
        }
    }
}
