using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// The F-16XL (1.0.9) reads its relief and damage pictures again the first time it appears in another paint scheme,
    /// although its first paint already holds them. This hands out those, which saves the reading and the second copy.
    /// </summary>
    internal static class SharedPaint
    {
        private const string PluginId = "local.f16xl.strikeviper";

        private static readonly string[] Slots = { "_Basecolor", "_Normal", "_Metallic", "_AO", "_BasecolorDmg", "_NormalDmg" };

        private static AccessTools.FieldRef<Material> firstPaint;

        public static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginId, out PluginInfo info) || !info.Instance) return;
            Type liveries = info.Instance.GetType().Assembly.GetType("F16XL.F16XLLiveries", true);
            FieldInfo field = AccessTools.Field(liveries, "baseAirframe") ?? throw new MissingFieldException("F16XLLiveries", "baseAirframe");
            MethodInfo read = AccessTools.Method(liveries, "ReadFromZip") ?? throw new MissingMethodException("F16XLLiveries", "ReadFromZip");
            firstPaint = AccessTools.StaticFieldRefAccess<Material>(field);
            harmony.Patch(read, new HarmonyMethod(typeof(SharedPaint), nameof(Before)));
        }

        // The mod names each texture after its file.
        private static bool Before(string entryName, bool linear, ref Texture2D __result)
        {
            Material paint = firstPaint();
            if (!paint || string.IsNullOrEmpty(entryName)) return true;
            foreach (string slot in Slots)
            {
                if (!paint.HasProperty(slot) || !(paint.GetTexture(slot) is Texture2D texture) || !texture) continue;
                if (!string.Equals(texture.name, entryName, StringComparison.OrdinalIgnoreCase) || texture.isDataSRGB == linear) continue;
                __result = texture;
                return false;
            }
            return true;
        }
    }
}
