using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mantis.Family;
using UnityEngine;

namespace Mantis;

/// <summary>
/// The game lands a pilot who has had no target for 15 seconds, and flies all of them low. This drone finds targets by staying up and
/// looking. So a computer-flown one circles at medium height, and the RQ-53 high up, beside the last place where it had a target, or the nearest objective,
/// until it is out of weapons or low on fuel. What it attacks, and how, and how it dodges missiles, stays the game's business.
/// </summary>
internal static class Loiter
{
    private sealed class Watch
    {
        internal bool Seen, Told;
        internal GlobalPosition Place;
    }

    private static readonly ConditionalWeakTable<Aircraft, Watch> watches = new ConditionalWeakTable<Aircraft, Watch>();

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(Methods.Of(typeof(AIPilotCombatModes), "NoTarget"),
            new HarmonyMethod(typeof(Loiter), nameof(BeforeIdle)), new HarmonyMethod(typeof(Loiter), nameof(AfterIdle)));
        harmony.Patch(Methods.Of(typeof(AIPilotCombatModes), "ManageAltitude"), postfix: new HarmonyMethod(typeof(Loiter), nameof(AfterAltitude)));
    }

    private static bool IsOurs(Aircraft aircraft, out Rules.Watch beat)
    {
        beat = Rules.Medium;
        if (aircraft == null) return false;
        string key = aircraft.definition.jsonKey;
        if (key == FamilyList.High) beat = Rules.High;
        else if (key != Prototype.Key && key != FamilyList.Sea) return false;
        return !OtherMods.HasRtsOrder(aircraft);
    }

    /// <summary>The unarmed one never has a weapon, which the game takes for a reason to go home.</summary>
    private static bool IsSpent(Aircraft aircraft, CombatAI.TargetSearchResults results) => results.outOfAmmo && aircraft.definition.jsonKey != FamilyList.High;

    private static void BeforeIdle(Aircraft ___aircraft, Airbase ___nearestAirbase, bool checkMode, ref float ___timeWithoutTarget, ref float ___lastModeChange,
        ref CombatAI.TargetSearchResults ___targetSearchResults)
    {
        if (!checkMode || !IsOurs(___aircraft, out _) || IsSpent(___aircraft, ___targetSearchResults) || !TryWatch(___aircraft, ___nearestAirbase, out _)) return;
        ___timeWithoutTarget = -1f;
        ___lastModeChange = Time.timeSinceLevelLoad; // two minutes after it, the game lands a pilot who passes an objective
    }

    private static void AfterIdle(AIPilotCombatModes __instance, Pilot ___pilot, Aircraft ___aircraft, Airbase ___nearestAirbase, bool checkMode, Unit ___currentTarget,
        ref GlobalPosition ___destination, ref bool ___followTerrain, ref bool ___aimVelocity, ControlInputs ___controlInputs, ref CombatAI.TargetSearchResults ___targetSearchResults)
    {
        if (!checkMode || ___currentTarget != null || !IsOurs(___aircraft, out Rules.Watch beat) || ___pilot.currentState != __instance || IsSpent(___aircraft, ___targetSearchResults)) return;
        if (!TryWatch(___aircraft, ___nearestAirbase, out GlobalPosition place)) return;
        GlobalPosition home = ___nearestAirbase.center.position.ToGlobalPosition(), here = ___aircraft.GlobalPosition();
        (float middleX, float middleZ) = Rules.Middle(beat, place.x, place.z, home.x, home.z);
        (float x, float z) = Rules.Next(beat, here.x, here.z, middleX, middleZ);
        ___destination = new GlobalPosition(x, here.y, z);
        ___followTerrain = true; // holds the height of ManageAltitude over whatever is below
        ___aimVelocity = true;
        if (Rules.NeedsPower(beat, ___aircraft.speed, ___aircraft.radarAlt)) ___controlInputs.throttle = 1f;
    }

    /// <summary>
    /// Once a second. The game takes height away on the way to a target and whenever a radar finds the aircraft. This gives back as much as
    /// keeps it at medium height in peace, and still lets it dive away from a radar.
    /// </summary>
    private static void AfterAltitude(Aircraft ___aircraft, Unit ___currentTarget, ref float ___targetHeight)
    {
        if (!IsOurs(___aircraft, out Rules.Watch beat)) return;
        if (___currentTarget != null)
        {
            if (___currentTarget.radarAlt > 10f && ___currentTarget is Aircraft) return; // the game matches an aircraft's height
            if (___aircraft.NetworkHQ.TryGetKnownPosition(___currentTarget, out GlobalPosition known)) Remember(___aircraft, known);
        }
        ___targetHeight = Rules.NextHeight(beat, ___targetHeight, ___aircraft.radarAlt);
    }

    private static void Remember(Aircraft aircraft, GlobalPosition place)
    {
        Watch watch = watches.GetOrCreateValue(aircraft);
        watch.Seen = true;
        watch.Place = place;
    }

    /// <summary>What to circle. Without an airbase of its own to go back to, the drone is left to the game.</summary>
    private static bool TryWatch(Aircraft aircraft, Airbase home, out GlobalPosition place)
    {
        place = default;
        if (home == null || aircraft.NetworkHQ == null) return false;
        Watch watch = watches.GetOrCreateValue(aircraft);
        if (watch.Seen) place = watch.Place;
        else if (!MissionPosition.TryGetClosestPosition(aircraft, out place)) return false;
        if (watch.Told) return true;
        watch.Told = true;
        Plugin.Log.LogInfo($"{aircraft.unitName} has no target and circles {(watch.Seen ? "where it had the last one" : "near an objective")}");
        return true;
    }
}
