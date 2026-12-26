using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// Harmony builds a patched method anew for every mod that patches it, dozens of times for the popular ones.
    /// While the plugins load, a further prefix or postfix on a game method that is already built is only noted,
    /// and each such method is built once more when the last plugin has loaded, before any of the game runs.
    /// <para>
    /// Harmony reports a faulty patch when it builds the method, and mods count on getting that error. So a patch
    /// waits only if it is plain enough to be sure that it fits; anything else is built at once, as always.
    /// </para>
    /// </summary>
    internal static class BuildOnce
    {
        private const string GameAssembly = "Assembly-CSharp";

        /// <summary>A method's patches as of its last build, with those that wait since then.</summary>
        private sealed class State
        {
            public Patch[] Prefixes, Postfixes, Transpilers, Finalizers, Manipulators;
            public MethodInfo Replacement;
            public PatchInfo Info;
            public readonly List<MethodInfo> Waiting = new List<MethodInfo>();
        }

        private static readonly Dictionary<MethodBase, State> States = new Dictionary<MethodBase, State>();
        private static volatile bool collecting;
        private static int saved;
        private static MethodInfo updateWrapper, addReplacement;

        public static void Install(Harmony harmony)
        {
            updateWrapper = AccessTools.Method(typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions"), "UpdateWrapper")
                ?? throw new MissingMethodException("PatchFunctions.UpdateWrapper");
            addReplacement = AccessTools.Method(typeof(HarmonyLib.Public.Patching.PatchManager), "AddReplacementOriginal")
                ?? throw new MissingMethodException("PatchManager.AddReplacementOriginal");
            harmony.Patch(updateWrapper, prefix: Patcher.Method(typeof(BuildOnce), nameof(Before)), postfix: Patcher.Method(typeof(BuildOnce), nameof(After)));
            collecting = true;
        }

        private static bool Before(MethodBase original, PatchInfo patchInfo, ref MethodInfo __result)
        {
            if (!collecting) return true;
            lock (States)
            {
                if (!States.TryGetValue(original, out State state)) return true;
                if (CanWait(original, patchInfo, state, out List<MethodInfo> added))
                {
                    state.Waiting.AddRange(added);
                    state.Prefixes = patchInfo.prefixes;
                    state.Postfixes = patchInfo.postfixes;
                    __result = state.Replacement;
                    saved++;
                    return false;
                }
                // Built now, with everything that waited. Noted again only if that succeeds.
                States.Remove(original);
                return true;
            }
        }

        private static void After(MethodBase original, PatchInfo patchInfo, MethodInfo __result, bool __runOriginal)
        {
            if (!collecting || !__runOriginal || __result == null || original.DeclaringType?.Assembly.GetName().Name != GameAssembly) return;
            lock (States)
                States[original] = new State
                {
                    Prefixes = patchInfo.prefixes, Postfixes = patchInfo.postfixes, Transpilers = patchInfo.transpilers,
                    Finalizers = patchInfo.finalizers, Manipulators = patchInfo.ilmanipulators, Replacement = __result, Info = patchInfo
                };
        }

        /// <summary>Builds the methods with waiting patches. Called when all plugins have loaded.</summary>
        public static void Finish()
        {
            if (!collecting) return;
            collecting = false;
            var clock = Stopwatch.StartNew();
            List<KeyValuePair<MethodBase, State>> waiting;
            lock (States)
            {
                waiting = States.Where(s => s.Value.Waiting.Count > 0).ToList();
                States.Clear();
            }
            foreach (KeyValuePair<MethodBase, State> method in waiting) Build(method.Key, method.Value);
            Patcher.Log.LogInfo($"Built {waiting.Count} patched methods once more in {clock.Elapsed.TotalSeconds:F1} s, instead of {saved} times while the mods loaded.");
        }

        /// <summary>
        /// Builds one method. Should that fail after all, the patches that waited are left out one by one, newest first,
        /// until it works, so that one faulty patch can't take the others with it.
        /// </summary>
        private static void Build(MethodBase original, State state)
        {
            for (int next = state.Waiting.Count - 1; ; next--)
            {
                try
                {
                    object replacement = updateWrapper.Invoke(null, new object[] { original, state.Info });
                    addReplacement.Invoke(null, new[] { original, replacement });
                    return;
                }
                catch (TargetInvocationException e)
                {
                    string name = $"{original.DeclaringType?.Name}.{original.Name}";
                    if (next < 0)
                    {
                        Patcher.Log.LogError($"{name} could not be built: {e.InnerException}");
                        return;
                    }
                    MethodInfo patch = state.Waiting[next];
                    state.Info.RemovePatch(patch);
                    Patcher.Log.LogError($"{name}: left out the patch {patch.DeclaringType?.FullName}.{patch.Name}. {e.InnerException?.Message}");
                }
            }
        }

        /// <summary>True if the only change since the last build is new prefixes and postfixes that are sure to fit.</summary>
        private static bool CanWait(MethodBase original, PatchInfo now, State built, out List<MethodInfo> added)
        {
            added = new List<MethodInfo>();
            if (!Same(now.transpilers, built.Transpilers) || !Same(now.finalizers, built.Finalizers) || !Same(now.ilmanipulators, built.Manipulators)
                || !OnlyAdded(now.prefixes, built.Prefixes, added)) return false;
            int prefixes = added.Count;
            if (!OnlyAdded(now.postfixes, built.Postfixes, added)) return false;
            try
            {
                for (int i = 0; i < added.Count; i++)
                    if (!Fits(original, added[i], isPrefix: i < prefixes)) return false;
            }
            catch (Exception) { return false; } // For example a type of a missing mod: Harmony's own error is the right one.
            return true;
        }

        private static bool Same(Patch[] now, Patch[] before) => now.Length == before.Length && OnlyAdded(now, before, null);

        private static bool OnlyAdded(Patch[] now, Patch[] before, List<MethodInfo> added)
        {
            if (now.Length < before.Length) return false;
            for (int i = 0; i < before.Length; i++)
                if (now[i] != before[i]) return false;
            for (int i = before.Length; i < now.Length; i++)
            {
                if (now[i].debug) return false;
                added.Add(now[i].PatchMethod);
            }
            return true;
        }

        /// <summary>
        /// The plain cases of the rules in Harmony's EmitCallParameter: every parameter is one of the original's, a field
        /// or one of Harmony's own names, with exactly the matching type. Less common forms count as not fitting.
        /// </summary>
        private static bool Fits(MethodBase original, MethodInfo patch, bool isPrefix)
        {
            if (!patch.IsStatic || patch.DeclaringType == null || patch.ContainsGenericParameters) return false;
            if (patch.ReturnType != typeof(void) && !(isPrefix && patch.ReturnType == typeof(bool))) return false;
            if (patch.IsDefined(typeof(HarmonyArgument), true) || patch.DeclaringType.IsDefined(typeof(HarmonyArgument), true)) return false;
            ParameterInfo[] originals = original.GetParameters();
            foreach (ParameterInfo parameter in patch.GetParameters())
            {
                if (parameter.IsDefined(typeof(HarmonyArgument), true)) return false;
                Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType;
                string name = parameter.Name;
                bool fits;
                if (name == "__instance") fits = !original.IsStatic && !parameter.ParameterType.IsByRef && !original.DeclaringType.IsValueType && type.IsAssignableFrom(original.DeclaringType);
                else if (name == "__originalMethod") fits = !parameter.ParameterType.IsByRef && type == typeof(MethodBase);
                else if (name == "__runOriginal") fits = type == typeof(bool);
                else if (name == "__state") fits = true;
                else if (name == "__result") fits = original is MethodInfo method && method.ReturnType != typeof(void) && type == method.ReturnType;
                else if (name.StartsWith("___", StringComparison.Ordinal))
                    fits = !original.IsStatic && AccessTools.Field(original.DeclaringType, name.Substring(3)) is FieldInfo field && type == field.FieldType;
                else
                {
                    ParameterInfo match = originals.FirstOrDefault(o => o.Name == name);
                    fits = match != null && type == (match.ParameterType.IsByRef ? match.ParameterType.GetElementType() : match.ParameterType);
                }
                if (!fits) return false;
            }
            return true;
        }
    }
}
