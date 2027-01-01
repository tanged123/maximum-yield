using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Chaff;

/// <summary>
/// The computer's pilots turn side-on to a radar missile and switch the ECM on for its last seconds. With chaff aboard they
/// release it at the same time.
/// </summary>
internal static class Computer
{
    private static readonly ConditionalWeakTable<CountermeasureManager, List<ChaffEjector>> Aboard = new();

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(Methods.Of(typeof(CountermeasureManager), nameof(CountermeasureManager.RegisterCountermeasure)),
            postfix: new HarmonyMethod(typeof(Computer), nameof(Registered)));
        harmony.Patch(Methods.Of(typeof(CountermeasureManager), nameof(CountermeasureManager.DeployCountermeasure)),
            postfix: new HarmonyMethod(typeof(Computer), nameof(Deployed)));
    }

    private static void Registered(CountermeasureManager __instance, Countermeasure countermeasure)
    {
        if (countermeasure is ChaffEjector chaff) Aboard.GetOrCreateValue(__instance).Add(chaff);
    }

    private static void Deployed(CountermeasureManager __instance, Aircraft aircraft)
    {
        if (!Aboard.TryGetValue(__instance, out List<ChaffEjector> dispensers) || aircraft.Player != null) return;
        if (!__instance.TryGetActiveCountermeasure(out Countermeasure active) || active is not RadarJammer) return;
        foreach (ChaffEjector chaff in dispensers)
        {
            if (chaff == null || chaff.ammo <= 0) continue; // null: a pod that was shot off
            chaff.Fire(); // keeps to its own interval
            aircraft.RequestRearm();
        }
    }
}
