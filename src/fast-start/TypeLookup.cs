using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// AccessTools.TypeByName lists every type of every loaded assembly on each call, twice when the type
    /// is missing. With this many mods that is a large share of a second, and mods call it dozens of times.
    /// Here each assembly is asked for the name instead, and short names come from an index built once.
    /// The result is the same type the original finds.
    /// </summary>
    internal static class TypeLookup
    {
        private static readonly ManualLogSource Harmonyx = Logger.CreateLogSource("HarmonyX"); // whose warning it is
        private static readonly object Gate = new object();
        private static readonly ConditionalWeakTable<Assembly, Dictionary<string, Type>> ShortNames =
            new ConditionalWeakTable<Assembly, Dictionary<string, Type>>();

        public static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(AccessTools), nameof(AccessTools.TypeByName)),
                prefix: Patcher.Method(typeof(TypeLookup), nameof(Prefix)));

        private static bool Prefix(string name, ref Type __result)
        {
            // Names in the type-name syntax (generic arguments, arrays, an assembly) are left to the original.
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { ',', '[', ']', '*', '&', '\\' }) >= 0) return true;
            try { __result = Find(name); }
            catch (Exception) { return true; }
            if (__result == null) Harmonyx.LogWarning("AccessTools.TypeByName: Could not find type named " + name);
            return false;
        }

        internal static Type Find(string name)
        {
            Type type = typeof(object).Assembly.GetType(name, false);
            if (type != null) return type;

            Assembly[] assemblies = AccessTools.AllAssemblies().ToArray();
            foreach (Assembly assembly in assemblies)
            {
                type = IsDynamic(assembly)
                    ? AccessTools.GetTypesFromAssembly(assembly).FirstOrDefault(t => t.FullName == name)
                    : assembly.GetType(name, false);
                if (type != null) return type;
            }

            if (name.IndexOf('.') >= 0 || name.IndexOf('+') >= 0) return null; // no short name has these
            lock (Gate)
                foreach (Assembly assembly in assemblies)
                    if (Index(assembly).TryGetValue(name, out type)) return type;
            return null;
        }

        private static Dictionary<string, Type> Index(Assembly assembly)
        {
            if (ShortNames.TryGetValue(assembly, out var index)) return index;
            index = new Dictionary<string, Type>();
            bool complete = !IsDynamic(assembly);
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
                complete = false; // a missing dependency may load later
            }
            foreach (Type t in types)
                if (!index.ContainsKey(t.Name)) index.Add(t.Name, t);
            if (complete) ShortNames.Add(assembly, index);
            return index;
        }

        private static bool IsDynamic(Assembly assembly) => assembly.IsDynamic;
    }
}
