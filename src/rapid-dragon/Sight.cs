using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>
    /// Cargo CCIP / CCRP Reticle shows where a falling crate lands, and with a target selected it may hold the fire key until the plane is
    /// over it. A pallet's missiles fly to targets far away, so that sight stays off while a pallet is next. Without the mod there is
    /// nothing to do.
    /// </summary>
    internal static class Sight
    {
        internal const string Guid = "community.nuclearoption.cargoreticle";

        private static MethodInfo hide;
        private static FieldInfo current;

        internal static void Patch(Harmony harmony, Type sight)
        {
            if (sight == null) return;
            MethodInfo tick = AccessTools.Method(sight, "Tick");
            hide = AccessTools.Method(sight, "HideAll");
            current = AccessTools.Field(sight, "current");
            if (tick == null || hide == null || current == null || !current.IsStatic || tick.GetParameters().Length == 0 || tick.GetParameters()[0].ParameterType != typeof(Aircraft))
            {
                Plugin.Log?.LogWarning("The cargo sight also shows for missile pallets, because its mod has changed.");
                return;
            }
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(Sight), nameof(BeforeTick)));
        }

        internal static bool BeforeTick(MonoBehaviour __instance, Aircraft __0)
        {
            if (__0 == null || __0.weaponManager == null || !Drop.Next(__0.weaponManager.currentWeaponStation, out _)) return true;
            // Without a current sight the mod lets the fire key through.
            if (ReferenceEquals(current.GetValue(null), __instance)) current.SetValue(null, null);
            hide.Invoke(__instance, null);
            return false;
        }
    }
}
