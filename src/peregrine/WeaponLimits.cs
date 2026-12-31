using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// What keeps the FR-88's weapons in bounds: only a few micromissiles go at the same target at a time. Only the player or computer who flies the aircraft is held back. What the
/// other players' games are told has already happened.
/// </summary>
internal static class WeaponLimits
{
    internal static void Apply(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.LaunchMount)), prefix: new HarmonyMethod(typeof(WeaponLimits), nameof(BeforeLaunch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedMissile), nameof(MountedMissile.Fire)), prefix: new HarmonyMethod(typeof(WeaponLimits), nameof(BeforeFire)));
    }

    private static bool BeforeLaunch(WeaponStation __instance, Unit owner, Unit target)
    {
        return owner == null || !owner.LocalSim || __instance.WeaponInfo != Micromissiles.Info || !owner.TryGetComponent(out MicroRack rack)
            || rack.Salvo.Allow(target != null ? (int)target.persistentID.Id : 0, Time.timeSinceLevelLoad);
    }

    private static void BeforeFire(MountedMissile __instance, Unit owner)
    {
        if (__instance.info == Micromissiles.Info && owner != null && owner.TryGetComponent(out MicroRack rack)) rack.Fired(__instance);
    }
}
