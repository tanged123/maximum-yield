using AceCombatReloads;
using AceCombatReloads.Game;
using HarmonyLib;
using UnityEngine;

namespace DroneReloads;

/// <summary>
/// Sets how many spare drones Ace Combat Reloads gives and how long each takes. By itself it gives a weapon it doesn't
/// know the values of the stock weapon nearest in weight, and the Q-4D's rack says 90 kg, so it got those of a small bomb.
/// Only used when Ace Combat Reloads is installed.
/// </summary>
internal static class SpareDrones
{
    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponRules), nameof(WeaponRules.For)),
            postfix: new HarmonyMethod(typeof(SpareDrones), nameof(AfterFor)));

    internal static void AfterFor(WeaponStation station, Settings s, ref StationParams __result)
    {
        // Weapons that Ace Combat Reloads never reloads, such as nuclear ones, stay that way.
        if (!DroneRack.HoldsDrones(station) || WeaponRules.Classify(station, s) != Category.Ordnance) return;
        if (DroneRack.HasOwnReloads(station))
        {
            __result.Reserve = 0;
            __result.Category = Category.None;
            return;
        }

        WeaponInfo info = station.WeaponInfo;
        if (s.IsNoReload(info.weaponName, info.shortName) || s.TryGetOverride(info.weaponName, info.shortName, out _, out _)) return;

        __result.Reserve = Mathf.RoundToInt(Plugin.Spares.Value * s.ReserveMultiplier.Value);
        __result.ReloadTime = Mathf.Max(0.1f, Plugin.SecondsPerDrone.Value * s.ReloadTimeMultiplier.Value);
        __result.Category = __result.Reserve > 0 ? Category.Ordnance : Category.None;
    }
}
