using System;
using System.Reflection;
using HarmonyLib;

namespace PoeingLooks;

/// <summary>
/// Lets the player take the E-9's radome and jammers off. The mod puts its standard loadout back each time the game fits the
/// aircraft, whatever was chosen. Now it only does so when there is no complete loadout to fit.
/// </summary>
internal static class Loadouts
{
    internal static void Install(Harmony harmony, Assembly poeing)
    {
        MethodInfo reset = AccessTools.DeclaredMethod(poeing.GetType("PoeingPack.Eagle", true), "FitStandardRadar", new[] { typeof(Aircraft) })
            ?? throw new MissingMemberException("Eagle.FitStandardRadar is missing");
        harmony.Patch(reset, prefix: new HarmonyMethod(typeof(Loadouts), nameof(NeedsStandard)));
    }

    /// <summary>A chosen loadout has an entry for every station, also for an empty one. __0 is the aircraft.</summary>
    /// <returns>Whether the mod should go on and put its standard loadout on.</returns>
    private static bool NeedsStandard(Aircraft __0) =>
        __0 == null || __0.weaponManager == null || __0.loadout?.mounts.Count != __0.weaponManager.hardpointSets.Length;
}
