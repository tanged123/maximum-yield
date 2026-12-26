using System;
using System.Collections.Generic;
using System.Reflection;
using Akula941;
using HarmonyLib;
using Undertow.Platform;
using Undertow.Stores;
using UnityEngine;

namespace UndertowCompat;

/// <summary>
/// Lets each mod's underwater weapons sink the other's boats. Undertow counts damage in tens of points against the parts of
/// a ship, the Submarine Pack in the strength of a blast near its hull, so each hit is translated.
/// </summary>
internal static class Weapons
{
    /// <summary>
    /// Blast strength for each of Undertow's points. It makes the LT-324 torpedo (15 points) as strong as the pack's
    /// Mk 54 (380 to 440), and the DCB-200 depth charge (24 points) as strong as its PLAB-250 (650).
    /// </summary>
    internal const float BlastPerPoint = 27f;

    /// <summary>In metres, the reach of a torpedo's blast. The pack uses at least this much for every blast.</summary>
    private const float TorpedoBlast = 28f;

    /// <summary>Strength and reach of a nuclear depth bomb, the same as the pack's B57.</summary>
    private const float NuclearBlast = 45000f, NuclearReach = 380f;

    /// <summary>Undertow's weapons that look for submarines. Its missiles must not find a boat under water.</summary>
    internal static readonly HashSet<string> Hunters = new()
        { "LT-324", "LT-324G", "RDT-22", "AShM-300T", "HT-533", "DCB-200", "DCB-500", "DCB-1500", "DCB-C6", "DCB-N15" };

    private static Func<TorpedoRun, FactionHQ> sideOf;
    private static FieldInfo motion;
    private static MemberInfo position;
    private static AccessTools.FieldRef<int> waves;
    private static bool translating;

    internal static void Install(Harmony harmony)
    {
        Type run = typeof(TorpedoRun);
        sideOf = AccessTools.MethodDelegate<Func<TorpedoRun, FactionHQ>>(
            AccessTools.PropertyGetter(run, "ActiveSenderHq") ?? throw new MissingMemberException("TorpedoRun.ActiveSenderHq"));
        motion = AccessTools.DeclaredField(run, "motion") ?? throw new MissingFieldException("TorpedoRun.motion");
        position = (MemberInfo)AccessTools.DeclaredField(motion.FieldType, "Position") ?? AccessTools.DeclaredProperty(motion.FieldType, "Position")
            ?? throw new MissingMemberException("OrdnanceMotion.Position");
        waves = AccessTools.StaticFieldRefAccess<int>(
            AccessTools.DeclaredField(run, "DepthChargeWaves") ?? throw new MissingFieldException("TorpedoRun.DepthChargeWaves"));

        harmony.Patch(Patching.Method(run, "Eligible"), postfix: Patching.Own(typeof(Weapons), nameof(AfterEligible)));
        harmony.Patch(Patching.Method(run, "ArriveAt"),
            prefix: Patching.Own(typeof(Weapons), nameof(BeforeHit)), postfix: Patching.Own(typeof(Weapons), nameof(AfterHit)));
        harmony.Patch(Patching.Method(run, "DepthChargeFuseY"), postfix: Patching.Own(typeof(Weapons), nameof(AfterFuseSet)));
        harmony.Patch(Patching.Method(run, "DepthChargeProximity"), postfix: Patching.Own(typeof(Weapons), nameof(AfterProximity)));
        harmony.Patch(Patching.Method(run, "FinishDepthChargeWave"),
            prefix: Patching.Own(typeof(Weapons), nameof(BeforeWave)), postfix: Patching.Own(typeof(Weapons), nameof(AfterWave)));
        harmony.Patch(Patching.Method(typeof(SubDamage), nameof(SubDamage.ApplyUnderwaterBlast)),
            postfix: Patching.Own(typeof(Weapons), nameof(AfterPackBlast)));
    }

    internal static bool HuntsSubmarines(string model) => model != null && Hunters.Contains(model);

    private static bool IsPrey(TorpedoRun run, Unit unit)
    {
        if (!HuntsSubmarines(run.Model) || !Boats.IsBoat(unit) || unit.disabled || !unit.IsServer) return false;
        FactionHQ side = sideOf(run);
        return side != null && unit.NetworkHQ != null && unit.NetworkHQ != side;
    }

    private static void AfterEligible(TorpedoRun __instance, Unit unit, ref bool __result) => __result = __result || IsPrey(__instance, unit);

    // ---- torpedoes

    /// <param name="___scored">Set once the run has ended, after which nothing more happens.</param>
    private static void BeforeHit(TorpedoRun __instance, Unit target, bool ___scored, out bool __state) =>
        __state = !___scored && !__instance.Resolved && !IsDepthCharge(__instance.Model) && IsPrey(__instance, target);

    private static void AfterHit(TorpedoRun __instance, Vector3 at, Unit ___sender, bool __state)
    {
        if (__state) Blast(at, TorpedoBlast, TrackStoreCard.For(__instance.Model).HitPoints * BlastPerPoint, false, ___sender);
    }

    // ---- depth charges

    private static bool IsDepthCharge(string model) => model.StartsWith("DCB-", StringComparison.Ordinal);

    /// <summary>A depth charge without a set depth goes off as deep as the boat below it.</summary>
    private static void AfterFuseSet(TorpedoRun __instance, DepthChargeSpec spec, Vector3 here, float ___explicitTriggerDepthM, ref float __result)
    {
        if (___explicitTriggerDepthM > 0f) return;
        float nearest = spec.OuterRadiusM;
        foreach (SubDamage boat in SubDamage.All)
        {
            if (!TryFindPrey(__instance, boat, out Vector3 at)) continue;
            float distance = Flat(at, here);
            if (distance >= nearest) continue;
            nearest = distance;
            __result = Mathf.Clamp(at.y, -spec.MaxDepthM, -8f);
        }
    }

    private static void AfterProximity(TorpedoRun __instance, DepthChargeSpec spec, Vector3 here, ref bool __result)
    {
        if (__result) return;
        foreach (SubDamage boat in SubDamage.All)
            if (TryFindPrey(__instance, boat, out Vector3 at) && DepthChargeShock.ShouldTriggerProximity(spec, -here.y, -at.y, Flat(at, here)))
                __result = true;
    }

    private static bool TryFindPrey(TorpedoRun run, SubDamage boat, out Vector3 at)
    {
        at = default;
        if (boat == null || !boat.TryGetComponent(out Aircraft unit) || !IsPrey(run, unit)) return false;
        at = unit.GlobalPosition().AsVector3();
        return true;
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static void BeforeWave(out int __state) => __state = waves();

    /// <summary>Undertow counts a wave when it really goes off, not when the charge falls on land.</summary>
    private static void AfterWave(TorpedoRun __instance, Vector3? contactLocal, Unit ___sender, int __state)
    {
        if (waves() == __state) return;
        Vector3 at = contactLocal ?? new GlobalPosition(PositionOf(__instance)).ToLocalPosition();
        string model = __instance.Model;
        if (model == DepthChargeShock.NuclearDepthBombModel) Blast(at, NuclearReach, NuclearBlast, true, ___sender);
        else Blast(at, DepthChargeShock.SpecFor(model).OuterRadiusM, TrackStoreCard.For(model).HitPoints * BlastPerPoint, false, ___sender);
    }

    private static Vector3 PositionOf(TorpedoRun run)
    {
        object flight = motion.GetValue(run);
        return (Vector3)(position is FieldInfo field ? field.GetValue(flight) : ((PropertyInfo)position).GetValue(flight));
    }

    private static void Blast(Vector3 at, float reach, float strength, bool nuclear, Unit dealer)
    {
        translating = true;
        try
        {
            SubDamage.ApplyUnderwaterBlast(at, reach, strength, nuclear, dealer);
        }
        finally
        {
            translating = false;
        }
    }

    // ---- the pack's weapons against Undertow's boats

    private static void AfterPackBlast(Vector3 worldPos, float radius, float yield, bool isNuclear, Unit dealer)
    {
        if (translating || SubmarineRegistry.All.Count == 0) return;
        float reach = Mathf.Max(radius, isNuclear ? NuclearReach : TorpedoBlast);
        // A copy, because a boat that sinks leaves the list.
        foreach (SubmarinePlatform boat in new List<SubmarinePlatform>(SubmarineRegistry.All))
        {
            if (boat == null || boat.Ship == null || boat.Ship.disabled || !boat.Ship.IsServer) continue;
            UnitPart part = NearestPart(boat.Ship, worldPos, out float distance);
            float points = Points(yield, distance, reach);
            if (part == null || points < 1f) continue;
            DepthProtection.BeginUnderwaterWeapon();
            try
            {
                part.TakeDamage(0f, 0f, 1f, 0f, points, dealer != null ? dealer.persistentID : PersistentID.None);
            }
            finally
            {
                DepthProtection.EndUnderwaterWeapon();
            }
        }
    }

    /// <summary>Undertow's damage points for one of the pack's blasts, which fades with the square of the distance.</summary>
    internal static float Points(float yield, float distance, float reach)
    {
        float left = Mathf.Clamp01(1f - distance / reach);
        return yield / BlastPerPoint * left * left;
    }

    private static UnitPart NearestPart(Ship ship, Vector3 at, out float distance)
    {
        distance = float.PositiveInfinity;
        UnitPart nearest = null;
        foreach (Collider hull in ship.GetComponentsInChildren<Collider>(false))
        {
            if (hull.isTrigger) continue;
            float away = Vector3.Distance(hull.bounds.ClosestPoint(at), at);
            if (away >= distance) continue;
            var part = hull.GetComponentInParent<UnitPart>();
            if (part == null || part.IsDetached() || part.hitPoints <= 0f) continue;
            distance = away;
            nearest = part;
        }
        return nearest;
    }
}
