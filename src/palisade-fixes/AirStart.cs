using System;
using HarmonyLib;

namespace PalisadeFixes;

/// <summary>
/// The test range's map has no runway that is wide enough for the AC-91: its wheels are 51 m apart, and the widest is 45 m. With
/// NOWT's "Air start" picked no runway is needed, so then every airbase of your side offers it. Everywhere else the mod's own rule stays.
/// </summary>
internal static class AirStart
{
    private static Func<bool> picked;

    internal static void Install(Harmony harmony)
    {
        Type start = AccessTools.TypeByName("NOWT.UI.AirStart");
        if (start == null) return;
        picked = AccessTools.MethodDelegate<Func<bool>>(AccessTools.PropertyGetter(start, "On") ?? throw new MissingMemberException("NOWT.UI.AirStart", "On"));
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(AirStart), name);
        var (operational, eligible, launch, advisory) = (Mod.Method("Runways", "Operational"), Mod.Method("Runways", "Eligible"), Mod.Method("Runways", "Launch"), Mod.Method("Runways", "Advisory"));
        harmony.Patch(operational, postfix: Ours(nameof(AfterOperational)));
        harmony.Patch(eligible, prefix: Ours(nameof(BeforeEligible)));
        harmony.Patch(launch, prefix: Ours(nameof(BeforeLaunch)));
        harmony.Patch(advisory, prefix: Ours(nameof(BeforeAdvisory)));
    }

    /// <summary>Whether the airbase lists it.</summary>
    private static void AfterOperational(Airbase b, ref bool __result)
    {
        if (!__result && b != null && !b.disabled && !b.AttachedAirbase && b.CurrentHQ != null && picked()) __result = true;
    }

    /// <summary>Whether it may leave. The arguments are the airbase, the aircraft and the answer.</summary>
    private static bool BeforeEligible(AircraftDefinition __1, ref bool __2)
    {
        if (__1 == null || __1.jsonKey != Mod.Key || !picked()) return true;
        __2 = true;
        return false;
    }

    /// <summary>The mod puts it on a runway itself. True: it lets NOWT start it in the air.</summary>
    private static bool BeforeLaunch(ref bool __result)
    {
        if (!picked()) return true;
        __result = true;
        return false;
    }

    /// <summary>No note about the runway, and no lock on the button.</summary>
    private static bool BeforeAdvisory() => !picked();
}
