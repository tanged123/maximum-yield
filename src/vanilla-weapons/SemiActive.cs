using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VanillaWeapons;

/// <summary>
/// The game's semi-active missiles need the launching unit's radar to see the target: near enough, in line of sight and not
/// jammed. The Eroge pack adds rules for its own. The target must be the first one selected and inside the radar's cone, or
/// the missile doesn't launch and loses its target in flight. So a second target could never be shot at.
/// </summary>
internal static class SemiActive
{
    private const string Space = "ErogeWeaponPack.Wt42.";

    /// <summary>Replaced by the check, because reading a prefab's parts needs the running game.</summary>
    internal static System.Func<WeaponInfo, bool> IsSemiActive = info =>
        info && !info.gun && info.weaponPrefab && info.weaponPrefab.TryGetComponent(out SARHSeeker _);

    internal static void UseGameRules(Harmony harmony, Assembly mod)
    {
        MethodInfo track = AccessTools.DeclaredMethod(typeof(SARHSeeker), "GetTrackingStrength"),
            launch = AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.LaunchMount)),
            fire = AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.Fire));
        ModPatches.Remove(harmony, mod, (track, Space + "WtRadarTrack"), (launch, Space + "WtRadarRelease"), (fire, Space + "WtRadarRelease"));

        // The game only gives such missiles to units that have a radar and has no answer when it is missing. The rules above
        // covered that by the way, so it is kept.
        harmony.Patch(track, prefix: new HarmonyMethod(typeof(SemiActive), nameof(TrackOnlyWithRadar)));
        var needRadar = new HarmonyMethod(typeof(SemiActive), nameof(LaunchOnlyWithRadar));
        harmony.Patch(launch, prefix: needRadar);
        harmony.Patch(fire, prefix: needRadar);
    }

    /// <summary>The radar is gone once the wreck of the launching aircraft is.</summary>
    private static bool TrackOnlyWithRadar(Transform ___radarSourcePoint, ref float ___trackingStrength, ref float __result)
    {
        if (___radarSourcePoint) return true;
        ___trackingStrength = __result = 0f;
        return false;
    }

    private static bool LaunchOnlyWithRadar(WeaponStation __instance, Unit owner) =>
        !(owner is Aircraft aircraft) || !IsSemiActive(__instance.WeaponInfo) || (aircraft.radar is Radar radar && radar);
}
