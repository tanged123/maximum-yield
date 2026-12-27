using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// Better decisions for the crews of the pack's own submarines (SubAIController): they hear ships, pick targets worth a
/// missile, look out for aircraft before they surface, notice depth bombs, and know what to do about a leak.
/// </summary>
internal static class Crews
{
    /// <summary>The longest range, in metres, at which the pack asks for a target to fire at. Further out it's only looking for a course.</summary>
    internal const float StrikeRange = 28000f;

    /// <summary>The price, in millions, from which something on land is worth coming up for.</summary>
    internal const float WorthSurfacing = 15f;

    /// <summary>An enemy aircraft this close, in metres, keeps a crew from surfacing to fire.</summary>
    private const float AircraftDanger = 9000f;

    /// <summary>A ship that nobody has seen for this many seconds has moved on, so no missile is fired at it.</summary>
    private const float ShipContactAge = 60f;

    private static FieldInfo boatField, sideField, damageField;
    private static MethodInfo setSubmerged, setThrottle, stateGetter;
    private static Func<object, float> floodLevel, floodRate;
    private static MethodInfo breachCount, deckDepth, cooldown;
    private static Type depthBomb;
    private static object evading;
    private static readonly List<Missile> depthBombs = new List<Missile>();

    /// <summary>Returns what is missing in the pack, or null when everything was found. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        Type boat = mod.GetType("Akula941.SubController"), crew = mod.GetType("Akula941.SubAIController");
        Type damage = mod.GetType("Akula941.SubDamage"), state = mod.GetType("Akula941.SubAIState");
        depthBomb = mod.GetType("Akula941.AswDepthBomb");
        if (boat == null || crew == null || damage == null || state == null || depthBomb == null) return "no submarine classes";

        boatField = AccessTools.DeclaredField(crew, "sub");
        sideField = AccessTools.DeclaredField(crew, "hq");
        damageField = AccessTools.DeclaredField(boat, "damage");
        FieldInfo level = AccessTools.DeclaredField(damage, "floodLevel"), rate = AccessTools.DeclaredField(damage, "floodRate");
        breachCount = AccessTools.PropertyGetter(damage, "BreachCount");
        deckDepth = AccessTools.PropertyGetter(boat, "DeckDepth");
        stateGetter = AccessTools.PropertyGetter(crew, "State");
        setSubmerged = AccessTools.PropertySetter(crew, "WantSubmerged");
        setThrottle = AccessTools.PropertySetter(crew, "DesiredThrottle");
        cooldown = AccessTools.DeclaredMethod(crew, "CooldownMultiplier", new[] { typeof(Unit) });
        if (boatField?.FieldType != boat || sideField?.FieldType != typeof(FactionHQ) || damageField?.FieldType != damage) return "other crew fields";
        if (level?.FieldType != typeof(float) || rate?.FieldType != typeof(float) || breachCount == null || deckDepth == null) return "other damage fields";
        if (stateGetter == null || setSubmerged == null || setThrottle == null || cooldown == null) return "other crew orders";
        if (!Enum.IsDefined(state, "Evade")) return "no SubAIState.Evade";
        floodLevel = damageOf => (float)level.GetValue(damageOf);
        floodRate = damageOf => (float)rate.GetValue(damageOf);
        evading = Enum.Parse(state, "Evade");

        MethodInfo command = AccessTools.DeclaredMethod(crew, "Bind", new[] { boat, typeof(FactionHQ), typeof(GlobalPosition) });
        MethodInfo think = AccessTools.DeclaredMethod(crew, "Think", Type.EmptyTypes);
        MethodInfo target = AccessTools.DeclaredMethod(crew, "FindBestMissileTarget", new[] { typeof(Vector3), typeof(float), typeof(float) });
        MethodInfo threat = AccessTools.DeclaredMethod(crew, "FindNearestIncomingThreat", new[] { typeof(Vector3), typeof(float) });
        MethodInfo fire = AccessTools.DeclaredMethod(crew, "TryFireStation", new[] { typeof(bool), typeof(Unit) });
        MethodInfo bomb = AccessTools.DeclaredMethod(depthBomb, "Start", Type.EmptyTypes);
        if (command == null || think == null || target == null || threat == null || fire == null || bomb == null) return "other crew methods";

        harmony.Patch(command, postfix: Patch(nameof(AfterCommand)));
        harmony.Patch(think, prefix: Patch(nameof(BeforeThink)), postfix: Patch(nameof(WriteReport)), finalizer: Patch(nameof(AfterThink)));
        harmony.Patch(target, prefix: Patch(nameof(ChooseMissileTarget)));
        harmony.Patch(threat, postfix: Patch(nameof(AfterThreat)));
        harmony.Patch(fire, postfix: Patch(nameof(AfterFire)));
        harmony.Patch(bomb, postfix: Patch(nameof(AfterDepthBomb)));
        return null;
    }

    private static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(Crews), name);

    // ---- Hearing -----------------------------------------------------------------------------------------------------

    /// <summary>Every crew gets sonar, on the boats that the pack sends out as well as on a mission's.</summary>
    private static void AfterCommand(MonoBehaviour __instance)
    {
        if (__instance.GetComponent<Ears>() == null) __instance.gameObject.AddComponent<Ears>();
        if (__instance.GetComponent<DamageControl>() == null) __instance.gameObject.AddComponent<DamageControl>();
        if (__instance.GetComponent<Report>() == null) __instance.gameObject.AddComponent<Report>();
    }

    // ---- Leaks -------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A leak never closes, and with one the pack's crew does nothing but run away. So once it has had time to get away,
    /// the crew decides as if the hull was whole, by not seeing the damage while it thinks.
    /// </summary>
    private static void BeforeThink(MonoBehaviour __instance, out object __state)
    {
        __state = null;
        object boat = boatField.GetValue(__instance);
        object damage = boat == null ? null : damageField.GetValue(boat);
        if (damage as UnityEngine.Object == null || !__instance.TryGetComponent(out DamageControl control)) return;
        control.Look((int)breachCount.Invoke(damage, null), Time.time);
        if (!control.HasRunFrom(Time.time)) return;
        __state = damage;
        damageField.SetValue(boat, null);
    }

    private static void AfterThink(MonoBehaviour __instance, object __state)
    {
        if (__state == null) return;
        object boat = boatField.GetValue(__instance);
        damageField.SetValue(boat, __state);
        int breaches = (int)breachCount.Invoke(__state, null);
        if (breaches == 0 || Equals(stateGetter.Invoke(__instance, null), evading)) return;

        float depth = Mathf.Max(0f, (float)deckDepth.Invoke(boat, null));
        float severity = DamageControl.Severity(floodRate(__state), breaches, depth);
        if (!DamageControl.PumpsWinOnlyOnTop(severity, breaches)) return;
        if (__instance.TryGetComponent(out DamageControl control) && control.FirstOrderToSurface())
            Plugin.Log?.LogInfo($"{Name(__instance)} comes up to pump out water ({floodLevel(__state):P0} flooded)");
        setSubmerged.Invoke(__instance, new object[] { false });
        setThrottle.Invoke(__instance, new object[] { 0.35f });
    }

    // ---- Targets -----------------------------------------------------------------------------------------------------

    private static bool ChooseMissileTarget(MonoBehaviour __instance, Vector3 myPos, float minDist, float maxDist, ref Unit __result)
    {
        __result = null;
        var side = (FactionHQ)sideField.GetValue(__instance);
        if (side == null || side.trackingDatabase == null) return false;
        bool toFire = maxDist <= StrikeRange;
        if (toFire && HasAircraftNear(side, myPos)) return false;

        float best = 0f;
        foreach (TrackingInfo seen in side.trackingDatabase.Values)
        {
            if (seen == null || !seen.TryGetUnit(out Unit unit) || unit.disabled || unit.NetworkHQ == null || unit.NetworkHQ == side) continue;
            bool ship = unit is Ship;
            if (!ship && !(unit is GroundVehicle) && !(unit is Building)) continue;
            if (ship && toFire && Time.timeSinceLevelLoad - seen.lastSpottedTime > ShipContactAge) continue;
            float worth = Worth(ship, unit.definition == null ? 0f : unit.definition.value);
            if (worth <= 0f) continue;
            float distance = Vector3.Distance(myPos, seen.GetPosition().ToLocalPosition());
            if (distance < minDist || distance > maxDist) continue;
            float score = worth * (1.2f - distance / maxDist * 0.5f) * (float)cooldown.Invoke(__instance, new object[] { unit });
            if (score <= best) continue;
            best = score;
            __result = unit;
        }
        return false;
    }

    /// <summary>How much a crew wants to hit something. A cheap vehicle isn't worth giving the boat away; ships come first.</summary>
    internal static float Worth(bool ship, float price)
    {
        if (ship) return 2.5f;
        return price < WorthSurfacing ? 0f : 0.75f + 0.75f * Mathf.Clamp01(price / 60f);
    }

    private static bool HasAircraftNear(FactionHQ side, Vector3 position)
    {
        foreach (TrackingInfo seen in side.trackingDatabase.Values)
            if (seen != null && seen.TryGetUnit(out Unit unit) && unit is Aircraft && !unit.disabled
                && unit.NetworkHQ != null && unit.NetworkHQ != side && seen.Observed()
                && unit.definition != null && unit.definition.roleIdentity.antiSurface > 0.2f && !Submarines.IsSubmarine(unit)
                && FastMath.InRange(unit.transform.position, position, AircraftDanger))
                return true;
        return false;
    }

    // ---- Depth bombs -------------------------------------------------------------------------------------------------

    private static void AfterDepthBomb(MonoBehaviour __instance)
    {
        depthBombs.RemoveAll(bomb => bomb == null || bomb.disabled);
        if (__instance.TryGetComponent(out Missile missile)) depthBombs.Add(missile);
    }

    /// <summary>The pack's crew only looks out for torpedoes.</summary>
    private static void AfterThreat(MonoBehaviour __instance, Vector3 myPos, float maxDist, ref Unit __result)
    {
        if (__result != null || depthBombs.Count == 0) return;
        var side = (FactionHQ)sideField.GetValue(__instance);
        foreach (Missile bomb in depthBombs)
            if (bomb != null && !bomb.disabled && bomb.NetworkHQ != side && FastMath.InRange(bomb.transform.position, myPos, maxDist))
            {
                __result = bomb;
                return;
            }
    }

    // ---- Log ---------------------------------------------------------------------------------------------------------

    private static void AfterFire(MonoBehaviour __instance, bool wantTube, Unit target, bool __result)
    {
        if (!__result) return;
        float distance = Vector3.Distance(__instance.transform.position, target.transform.position) / 1000f;
        Plugin.Log?.LogInfo($"{Name(__instance)} fires a {(wantTube ? "torpedo" : "missile")} at {target.unitName}, {distance:0.0} km away");
    }

    private static void WriteReport(MonoBehaviour __instance)
    {
        if (!__instance.TryGetComponent(out Report report) || !report.IsDue(Time.time) || !__instance.TryGetComponent(out Aircraft aircraft)) return;
        float depth = (float)deckDepth.Invoke(boatField.GetValue(__instance), null);
        float ship = Report.NearestShip((FactionHQ)sideField.GetValue(__instance), __instance.transform.position);
        Plugin.Log?.LogInfo(Report.Line(Name(__instance), stateGetter.Invoke(__instance, null).ToString(), depth, aircraft.speed, ship));
    }

    private static string Name(MonoBehaviour crew) => crew.TryGetComponent(out Unit boat) ? boat.UniqueName : crew.name;
}
