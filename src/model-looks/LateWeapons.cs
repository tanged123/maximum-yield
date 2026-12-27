using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ModelLooks;

/// <summary>
/// Some mods don't come through Blueprinter: each builds its weapons in code, while the game fills its lists of units or right after.
/// New models for those go in after the last of them.
/// </summary>
internal static class LateWeapons
{
    internal const string ErogeNavalId = "com.eroge.navalcollection";

    private static readonly List<Action> armed = new List<Action>();

    /// <summary>Calls back each time the game has filled its lists and the mods have added their weapons. The callback must not throw.</summary>
    internal static void Follow(Harmony harmony, Action callback)
    {
        if (armed.Count == 0)
        {
            MethodInfo filled = AccessTools.Method(AccessTools.TypeByName("Encyclopedia"), "AfterLoad", Type.EmptyTypes) ?? throw new MissingMethodException("Encyclopedia.AfterLoad");
            string[] mods = { Superplanes.WyvernId, Superplanes.NosferatuId, Superplanes.AdlerId, Superplanes.MorganId, ErogeNavalId };
            harmony.Patch(filled, postfix: new HarmonyMethod(typeof(LateWeapons), nameof(ListsFilled)) { priority = Priority.Last, after = mods });
        }
        armed.Add(callback);
    }

    private static void ListsFilled()
    {
        foreach (Action callback in armed) callback();
    }
}
