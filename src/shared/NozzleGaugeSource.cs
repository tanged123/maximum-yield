using System;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// The game's nozzle gauges look for their engine on the part that has the aircraft's own name. A copy of an aircraft has another name,
/// so they find nothing and fail at every frame. This gives them the engine of a copy. Aircraft that the gauge knows stay as they are.
/// </summary>
internal static class NozzleGaugeSource
{
    private static readonly AccessTools.FieldRef<NozzleGauge, INozzleGauge> Source = AccessTools.FieldRefAccess<NozzleGauge, INozzleGauge>("system");
    private static string ours;

    /// <param name="key">The copy's key in the game's list of units.</param>
    internal static void Apply(Harmony harmony, string key)
    {
        ours = key;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(NozzleGauge), nameof(NozzleGauge.Initialize)) ?? throw new MissingMethodException("NozzleGauge", "Initialize"),
            postfix: new HarmonyMethod(typeof(NozzleGaugeSource), nameof(AfterInitialize)));
    }

    internal static void AfterInitialize(NozzleGauge __instance, Aircraft aircraft)
    {
        if (Source(__instance) == null && aircraft.definition != null && aircraft.definition.jsonKey == ours)
            Source(__instance) = aircraft.GetComponentInChildren<INozzleGauge>(true);
    }
}
