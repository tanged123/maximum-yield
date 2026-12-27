using System;
using HarmonyLib;
using NuclearOption.Effects;
using UnityEngine.Rendering;

namespace FarHorizon.Forests;

/// <summary>Puts <see cref="FarTrees"/> in front of the game's tree drawing. If anything fails, the game draws that forest as before.</summary>
[HarmonyPatch(typeof(TreeRenderer))]
internal static class Patches
{
    private static Func<bool> on;

    internal static void Install(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        harmony.PatchAll(typeof(Patches));
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(TreeRenderer.UpdatePositions))]
    private static bool BeforeCull(TreeRenderer __instance, CommandBuffer cmd, DetailRenderer.RendererOffsets argHelper)
    {
        if (!on()) return true;
        try { return !FarTrees.Cull(__instance, cmd, argHelper); }
        catch (Exception e)
        {
            GiveBack(__instance, e);
            return true;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(TreeRenderer.Render))]
    private static void AfterRender(TreeRenderer __instance)
    {
        if (!on()) return;
        try { FarTrees.Draw(__instance); }
        catch (Exception e) { GiveBack(__instance, e); }
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnDestroy")]
    private static void AfterDestroy(TreeRenderer __instance) => FarTrees.Release(__instance);

    private static void GiveBack(TreeRenderer trees, Exception e)
    {
        Plugin.Log.LogWarning($"Far forests stopped for {trees.name}, the game draws it as before. {e}");
        FarTrees.Disable(trees);
    }
}
