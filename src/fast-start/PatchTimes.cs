using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// How long Harmony spends rebuilding patched methods while the plugins load. A method is built again for every
    /// mod that patches it, so this shows what could be saved by building each once.
    /// </summary>
    internal static class PatchTimes
    {
        private static readonly Stopwatch Clock = new Stopwatch();
        private static readonly Dictionary<MethodBase, int> Built = new Dictionary<MethodBase, int>();
        private static int depth;

        public static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions"), "UpdateWrapper"),
                prefix: new HarmonyMethod(AccessTools.Method(typeof(PatchTimes), nameof(Before)), Priority.Last), finalizer: Patcher.Method(typeof(PatchTimes), nameof(After)));

        private static void Before(MethodBase original, bool __runOriginal, out bool __state)
        {
            __state = __runOriginal; // False when BuildOnce puts the build off.
            if (!__state) return;
            lock (Built)
            {
                Built.TryGetValue(original, out int times);
                Built[original] = times + 1;
                if (depth++ == 0) Clock.Start();
            }
        }

        private static void After(bool __state)
        {
            if (!__state) return;
            lock (Built)
                if (--depth == 0) Clock.Stop();
        }

        /// <summary>Called when all plugins have loaded.</summary>
        public static void Report()
        {
            lock (Built)
                Patcher.Log.LogInfo($"Patching took {Clock.Elapsed.TotalSeconds:F1} s so far: {Built.Values.Sum()} builds of {Built.Count} methods. Most often: " +
                    string.Join(", ", Built.OrderByDescending(b => b.Value).Take(6).Select(b => $"{b.Key.DeclaringType?.Name}.{b.Key.Name} {b.Value}")) + ".");
        }
    }
}
