using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// Puts a pause between salvos of small missiles, shown like any reload. The weapon can't use the game's own fire interval:
/// with one, the game launches it like a rack of missiles, one per launcher, and there is only one launcher.
/// </summary>
internal static class BurstMissiles
{
    internal const float Pause = 20f;

    internal static readonly AccessTools.FieldRef<Weapon, float> LastFired = AccessTools.FieldRefAccess<Weapon, float>("lastFired");
    internal static readonly AccessTools.FieldRef<Weapon, WeaponStation> Station = AccessTools.FieldRefAccess<Weapon, WeaponStation>("weaponStation");
    private static Type launcher;
    private static MethodInfo fire;

    internal static string Find(Assembly mod)
    {
        launcher = mod.GetType("PWMk1.Weapons.BMLWeapon");
        fire = launcher == null ? null : AccessTools.DeclaredMethod(launcher, "Fire");
        if (fire == null) return "no BMLWeapon.Fire";
        return launcher.GetMethod("GetReloadProgress", AccessTools.allDeclared) != null ? "BMLWeapon has its own reload" : null;
    }

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(fire, prefix: new HarmonyMethod(typeof(BurstMissiles), nameof(BeforeFire)), postfix: new HarmonyMethod(typeof(BurstMissiles), nameof(AfterFire)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Weapon), nameof(Weapon.GetReloadProgress)),
            postfix: new HarmonyMethod(typeof(BurstMissiles), nameof(AfterReloadProgress)));
    }

    private static bool BeforeFire(Weapon __instance, out int __state)
    {
        __state = __instance.ammo;
        return Left(LastFired(__instance), Time.timeSinceLevelLoad) <= 0f;
    }

    private static void AfterFire(Weapon __instance, WeaponStation __3, int __state)
    {
        if (__instance.ammo >= __state || __3 == null) return;
        Station(__instance) = __3;
        __3.Reloading = true;
        __3.Updated();
    }

    /// <summary>1 right after a salvo, 0 when the next one can go. The station asks while its reloading mark is set.</summary>
    private static void AfterReloadProgress(Weapon __instance, ref float __result)
    {
        if (!launcher.IsInstanceOfType(__instance)) return;
        __result = Left(LastFired(__instance), Time.timeSinceLevelLoad) / Pause;
    }

    /// <summary>Seconds until the next salvo. A launcher that never fired has the time 0.</summary>
    internal static float Left(float lastFired, float now) => lastFired <= 0f ? 0f : Mathf.Clamp(lastFired + Pause - now, 0f, Pause);
}
