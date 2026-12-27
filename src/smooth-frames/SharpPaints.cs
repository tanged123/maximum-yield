using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// The sharper Brawler, Vagrant and Chicane read each paint of up to 8192 x 8192 in the background, but first make an empty
    /// texture for it, whose up to 85 MB Unity fills while the game waits. As every byte is then read from the file, this
    /// asks Unity to leave the new texture unfilled.
    /// </summary>
    internal static class SharpPaints
    {
        private static readonly (string Id, string Method)[] Mods =
        {
            ("local.nuclearoption.brawlerhd", "Start"), ("local.nuclearoption.vagranthd", "Start"), ("local.nuclearoption.chicanehd", "Begin"),
        };

        public static void Install(Harmony harmony)
        {
            foreach ((string id, string method) in Mods)
            {
                if (!Chainloader.PluginInfos.TryGetValue(id, out PluginInfo info) || !info.Instance) continue;
                Type skins = info.Instance.GetType().Assembly.GetType("Skins", true);
                MethodInfo start = AccessTools.Method(skins, method, new[] { typeof(string) }) ?? throw new MissingMethodException(id, "Skins." + method);
                Plugin.Rewrite(harmony, start, typeof(SharpPaints), nameof(LeaveUnfilled));
                Targets.Others.Add(start); // the rest of the time goes into handing the paint over
                Plugin.Log.LogInfo(info.Metadata.Name + ": its paints are no longer filled before they are read.");
            }
        }

        private static IEnumerable<CodeInstruction> LeaveUnfilled(IEnumerable<CodeInstruction> code)
        {
            ConstructorInfo filled = AccessTools.Constructor(typeof(Texture2D), new[] { typeof(int), typeof(int), typeof(TextureFormat), typeof(int), typeof(bool) });
            List<CodeInstruction> steps = code.ToList();
            CodeInstruction make = steps.Single(s => s.opcode == OpCodes.Newobj && Equals(s.operand, filled));
            make.opcode = OpCodes.Call;
            make.operand = AccessTools.Method(typeof(SharpPaints), nameof(Make));
            return steps;
        }

        private static Texture2D Make(int width, int height, TextureFormat format, int mips, bool linear)
            => new Texture2D(width, height, format, mips, linear, createUninitialized: true);
    }
}
