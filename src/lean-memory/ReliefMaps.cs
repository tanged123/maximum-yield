using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The four HD aircraft of Cosmetic Enhancement load an 8192 relief map each (85 MB). They already know how to start
    /// at the half-size level that every such file carries, but only do so on graphics cards with little memory. Here
    /// their relief maps always take that way, and their paint never because of this. No file changes.
    /// </summary>
    internal static class ReliefMaps
    {
        /// <summary>Each plugin, and the method of its class Skins that loads a picture by name.</summary>
        private static readonly Dictionary<string, string> Loaders = new Dictionary<string, string>
        {
            { "local.nuclearoption.vortexhd", "Start" },
            { "local.nuclearoption.chicanehd", "Begin" },
            { "local.nuclearoption.brawlerhd", "Start" },
            { "local.nuclearoption.vagranthd", "Start" },
        };

        private static readonly MethodInfo Asked = AccessTools.PropertyGetter(typeof(SystemInfo), nameof(SystemInfo.graphicsMemorySize));

        public static void Install(Harmony harmony)
        {
            foreach (KeyValuePair<string, string> loader in Loaders)
            {
                if (!Chainloader.PluginInfos.TryGetValue(loader.Key, out PluginInfo plugin) || !plugin.Instance) continue;
                try { Patch(harmony, plugin.Instance.GetType().Assembly, loader.Value); }
                catch (Exception e) { Plugin.Log.LogWarning(plugin.Metadata.Name + " keeps its full-size relief map. " + e); }
            }
        }

        /// <summary>Lets the loader tell a relief map from other pictures. Another version's loader is left as it is.</summary>
        public static void Patch(Harmony harmony, Assembly assembly, string name)
        {
            MethodInfo loader = AccessTools.Method(assembly.GetType("Skins", true), name, new[] { typeof(string) });
            if (loader == null || !loader.IsStatic) throw new MissingMethodException("Skins", name);
            changed = 0;
            harmony.Patch(loader, transpiler: new HarmonyMethod(typeof(ReliefMaps), nameof(AskWithName)));
            if (changed != 1) throw new InvalidOperationException($"It asks for the graphics memory {changed} times instead of once.");
        }

        private static int changed;

        // Must not throw: a transpiler that does stays listed and breaks every later patch of the same method.
        private static IEnumerable<CodeInstruction> AskWithName(IEnumerable<CodeInstruction> codes)
        {
            foreach (CodeInstruction code in codes)
            {
                if (!code.Calls(Asked)) { yield return code; continue; }
                changed++;
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code).MoveBlocksFrom(code);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ReliefMaps), nameof(GraphicsMemory)));
            }
        }

        /// <summary>What the loader is told: nothing to spare for a relief map, the truth for any other picture.</summary>
        public static int GraphicsMemory(string picture) => IsRelief(picture) ? 0 : SystemInfo.graphicsMemorySize;

        public static bool IsRelief(string picture) => picture.EndsWith("_n", StringComparison.Ordinal);
    }
}
