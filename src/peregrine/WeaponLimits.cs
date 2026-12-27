using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// What keeps the FR-88's weapons in bounds: none of them fires while the scramjets burn or before it has slowed down again, and only
/// a few micromissiles go at the same target at a time. Only the player or computer who flies the aircraft is held back. What the
/// other players' games are told has already happened.
/// </summary>
internal static class WeaponLimits
{
    internal static void Apply(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.LaunchMount)), prefix: new HarmonyMethod(typeof(WeaponLimits), nameof(BeforeLaunch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.SafetyIsOn)), postfix: new HarmonyMethod(typeof(WeaponLimits), nameof(AfterSafety)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedMissile), nameof(MountedMissile.Fire)), prefix: new HarmonyMethod(typeof(WeaponLimits), nameof(BeforeFire)));
    }

    private static bool BeforeLaunch(WeaponStation __instance, Unit owner, Unit target)
    {
        if (owner == null || !owner.LocalSim || !owner.TryGetComponent(out Scramjet scramjet)) return true;
        if (scramjet.WeaponsLocked) return false;
        return __instance.WeaponInfo != Micromissiles.Info || !owner.TryGetComponent(out MicroRack rack)
            || rack.Salvo.Allow(target != null ? (int)target.persistentID.Id : 0, Time.timeSinceLevelLoad);
    }

    /// <summary>The game then shows the weapon as not ready, as it does with the landing gear out.</summary>
    private static void AfterSafety(Aircraft aircraft, ref bool __result)
    {
        if (!__result && aircraft != null && aircraft.TryGetComponent(out Scramjet scramjet)) __result = scramjet.WeaponsLocked;
    }

    private static void BeforeFire(MountedMissile __instance, Unit owner)
    {
        if (__instance.info == Micromissiles.Info && owner != null && owner.TryGetComponent(out MicroRack rack)) rack.Fired(__instance);
    }
}
