using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ShipDamage;

/// <summary>
/// The naval mod divides each hull section into compartments of 100 hit points. A ship sinks when enough sections are at
/// zero, but a compartment passes on 16 to 55% of its own hit points and little of what is left over. One hit could
/// therefore take 82 points off a section at most, and about 16 once that compartment was gone, however big the warhead.
/// This passes on a share of the damage that the compartment could not absorb.
/// </summary>
internal static class HeavyHits
{
    /// <summary>Damage up to this size, such as shells and small missiles, never carries through.</summary>
    internal const float Threshold = 60f;

    private static AccessTools.FieldRef<object, object> frameOf;
    private static AccessTools.FieldRef<object, float> damageScaleOf;
    private static FastInvokeHandler transmit;

    internal static void Install(Harmony harmony, Assembly naval)
    {
        Type cell = naval.GetType("Teton.Runtime.FleetHullCell", throwOnError: true);
        Type frame = naval.GetType("Teton.Runtime.HullFrame", throwOnError: true);
        frameOf = AccessTools.FieldRefAccess<object, object>(Reflect.Field(cell, "Frame"));
        damageScaleOf = AccessTools.FieldRefAccess<object, float>(Reflect.Field(cell, "damageScale"));
        transmit = MethodInvoker.GetHandler(
            AccessTools.DeclaredMethod(frame, "Transmit", new[] { typeof(float) })
            ?? throw new MissingMethodException("HullFrame.Transmit"));
        harmony.Patch(
            AccessTools.DeclaredMethod(cell, "ApplyDamage") ?? throw new MissingMethodException("FleetHullCell.ApplyDamage"),
            prefix: new HarmonyMethod(typeof(HeavyHits), nameof(BeforeDamage)),
            postfix: new HarmonyMethod(typeof(HeavyHits), nameof(AfterDamage)));
    }

    // Worked out beforehand, because the mod's method changes both the compartment and its own arguments.
    private static void BeforeDamage(UnitPart __instance, float __0, float __1, float __2, float __3, out float __state) =>
        __state = CarriedThrough((__0 + __1 + __2 + __3) * damageScaleOf(__instance), __instance.hitPoints, Settings.CarryThrough);

    private static void AfterDamage(UnitPart __instance, float __state)
    {
        // The mod ignores hits on a compartment that has broken off.
        if (__state <= 0f || __instance.IsDetached()) return;
        HitCount.Add(__instance.parentUnit);
        transmit(frameOf(__instance), new object[] { __state });
    }

    internal static float CarriedThrough(float damage, float compartmentHitPoints, float share) =>
        Math.Max(0f, damage - Math.Max(compartmentHitPoints, Threshold)) * share;

    /// <summary>
    /// Counts the heavy explosions that hurt a ship and writes the total to the log when it sinks, so that a flight's
    /// log shows how tough each ship really was.
    /// </summary>
    private sealed class HitCount
    {
        /// <summary>One missile hurts several sections, twice each, within this many seconds.</summary>
        private const float SameExplosion = 0.5f;

        private static readonly ConditionalWeakTable<Unit, HitCount> Ships = new ConditionalWeakTable<Unit, HitCount>();

        private int explosions;
        private float last = float.NegativeInfinity;

        internal static void Add(Unit ship)
        {
            if (ship.disabled) return;
            if (!Ships.TryGetValue(ship, out HitCount count))
            {
                Ships.Add(ship, count = new HitCount());
                ship.onDisableUnit += Report;
            }
            if (Time.timeSinceLevelLoad - count.last > SameExplosion) count.explosions++;
            count.last = Time.timeSinceLevelLoad;
        }

        private static void Report(Unit ship)
        {
            ship.onDisableUnit -= Report;
            if (Ships.TryGetValue(ship, out HitCount count))
                Plugin.Log?.LogInfo($"{ship.definition?.jsonKey} lost after about {count.explosions} heavy hits.");
        }
    }
}
