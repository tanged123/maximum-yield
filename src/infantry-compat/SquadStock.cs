using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// A cargo bay takes vehicles out of the side's stock, and no mission of the game's own has squads in stock. The load of troops
/// that <see cref="TroopChoice"/> takes off the list needed no stock. So the ordinary squad needs none either, except where
/// squads are bought: in Theater Command's matches. The base needs a vehicle depot, as for all cargo of this kind.
/// </summary>
internal static class SquadStock
{
    /// <summary>What the list shows as left: as many units as a bay can hold.</summary>
    private const int Plenty = 64;

    private static Func<bool> bought;

    internal static void Fill(Harmony harmony)
    {
        harmony.Patch(Patching.Method(typeof(FactionHQ), nameof(FactionHQ.GetVehicleSupplyRemaining)), postfix: Patching.Own(typeof(SquadStock), nameof(Remaining)));
        harmony.Patch(Patching.Method(typeof(FactionHQ), nameof(FactionHQ.CanWithdrawVehicles)), postfix: Patching.Own(typeof(SquadStock), nameof(CanWithdraw)));
        harmony.Patch(Patching.Method(typeof(FactionHQ), nameof(FactionHQ.CanReserveVehicles)), Patching.Own(typeof(SquadStock), nameof(CanReserve)));
    }

    private static bool IsFree(VehicleDefinition unit) => unit != null && unit.jsonKey == TroopLoad.SquadKey && !AreBought();

    /// <summary>Asked for the first time in a hangar, long after every plugin has started.</summary>
    private static bool AreBought()
    {
        if (bought == null)
        {
            MethodInfo commanded = AccessTools.PropertyGetter(AccessTools.TypeByName("GroundControlRts.CommanderFeatureGate"), "AdvancedFeaturesEnabled");
            bought = commanded != null ? (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), commanded) : () => false;
        }
        return bought();
    }

    private static void Remaining(VehicleDefinition def, ref int __result)
    {
        if (IsFree(def)) __result = Math.Max(__result, Plenty);
    }

    private static void CanWithdraw(VehicleDefinition def, ref bool __result) => __result = __result || IsFree(def);

    /// <summary>Reserves none, so that nothing is taken out of a stock that isn't there.</summary>
    private static bool CanReserve(VehicleDefinition def, out FactionHQ.RuntimeSupply newPending, ref bool __result)
    {
        newPending = default;
        if (!IsFree(def)) return true;
        __result = true;
        return false;
    }
}
