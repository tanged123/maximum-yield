using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The mod takes a carrier's drones out of the count of computer aircraft just before a side sends out another one.
/// NOWT and Equalizer read that count at the same moment, some of them earlier, so the mod's step goes first here.
/// Taking the same drones out twice does nothing. The wingmen of the computer's own fighters and
/// of aces stay in the count.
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
        foreach (Component flight in Tactics.Flights.Where(flight => flight != null && Carried.IsLeftOut(Fleet.Mother(flight))).Concat(Carriers(__instance)))
            foreach (object drone in Fleet.Out(flight)) ___activeAIAircraft.Remove(Fleet.Craft(drone));
        List<Aircraft> counted = ___activeAIAircraft.FindAll(drone => Wingmen.IsGift(drone) || Aces.Is(drone));
        leaveOut(__instance, ___activeAIAircraft);
        ___activeAIAircraft.RemoveAll(Wingmen.IsComing);
        foreach (Aircraft drone in counted)
            if (!___activeAIAircraft.Contains(drone)) ___activeAIAircraft.Add(drone);
    }

    /// <summary>The mod lets the drones of the first two go uncounted. A fighter with wingmen must not take the place of a carrier there.</summary>
    private static List<Component> Carriers(FactionHQ side) => Tactics.Flights.Where(flight => flight != null && Fleet.Deck(flight) != null
        && Fleet.Mother(flight) is Aircraft carrier && carrier != null && !Carried.IsLeftOut(carrier) && !carrier.disabled && carrier.Player == null && carrier.NetworkHQ == side).Take(2).ToList();
}
