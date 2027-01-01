using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace MacmillanCompat;

/// <summary>
/// Takes Alt+R off the Su-47. Its mod opens the refuelling hatch with it by hand, which no other aircraft of the pack has, and there
/// is no setting for the key. The hatch still opens by itself behind a tanker.
/// </summary>
internal static class ReceiverKey
{
    private const string ModGuid = "local.su47.berkut";

    internal static void Remove(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(ModGuid, out var mod) || mod.Instance == null) return;
        try
        {
            MethodInfo? pressed = Find(mod.Instance.GetType().Assembly);
            if (pressed == null)
            {
                Plugin.Log.LogWarning("The Su-47 reads its refuelling key in another way, so Alt+R still opens its hatch.");
                return;
            }
            harmony.Patch(pressed, new HarmonyMethod(typeof(ReceiverKey), nameof(Never)));
            Plugin.Log.LogInfo("The Su-47's refuelling hatch opens by itself only.");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Alt+R still opens the Su-47's refuelling hatch: {e}");
        }
    }

    /// <summary>The mod's check whether the key was pressed, or null if this version has none like it.</summary>
    internal static MethodInfo? Find(Assembly mod)
    {
        MethodInfo? pressed = mod.GetType("Su47.Su47Receiver")?.GetMethod("IsTogglePressed", BindingFlags.Static | BindingFlags.NonPublic);
        return pressed != null && pressed.ReturnType == typeof(bool) && pressed.GetParameters().Length == 0 ? pressed : null;
    }

    private static bool Never(ref bool __result)
    {
        __result = false;
        return false;
    }
}
