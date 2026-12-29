using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DroneOrders;

/// <summary>
/// The mod takes a carrier's drones out of the count of computer aircraft just before a side sends out another one.
/// NOWT and Equalizer read that count at the same moment, some of them earlier, so the mod's step goes first here.
/// Taking the same drones out twice does nothing.
/// </summary>
internal static class SideLimit
{
    private static Action<FactionHQ, List<Aircraft>> leaveOut;

    internal static void Install(Harmony harmony)
    {
        leaveOut = AccessTools.MethodDelegate<Action<FactionHQ, List<Aircraft>>>(Mothership.Method("SideLimitPatch", "Prefix"));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(FactionHQ), "DeployAIAircraft"),
            prefix: new HarmonyMethod(typeof(SideLimit), nameof(BeforeDeploy)) { priority = Priority.First + 100 });
    }

    private static void BeforeDeploy(FactionHQ __instance, List<Aircraft> ___activeAIAircraft) 
    {
        leaveOut(__instance, ___activeAIAircraft);
        ___activeAIAircraft.RemoveAll(Wingmen.IsComing);
    }
}
