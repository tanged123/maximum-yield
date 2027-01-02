using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Winchester;

/// <summary>
/// The game's pilots go home when no weapon has a target left, and a gun with rounds always finds one. So a jet that had fired its
/// missiles flew on at the enemy with the gun. Here it gives up its target instead and flies home at full power. It still evades
/// missiles on the way, because that is part of the game's combat state; near the airbase the game's own landing takes over.
/// </summary>
internal static class Patches
{
    /// <summary>How near its airbase a jet stops hurrying and joins the landing pattern, in metres.</summary>
    private const float Near = 20000f;

    /// <summary>More than the 15 seconds without a target after which the game lands a pilot.</summary>
    private const float LandNow = 16f;

    private sealed class Leaver { }

    private static readonly ConditionalWeakTable<Aircraft, Leaver> leaving = new ConditionalWeakTable<Aircraft, Leaver>();
    private static AccessTools.FieldRef<AIPilotCombatModes, int> attackMode;
    private static int gunRun;

    internal static void Install(Harmony harmony)
    {
        attackMode = AccessTools.FieldRefAccess<AIPilotCombatModes, int>("attackMode");
        gunRun = (int)Enum.Parse(AccessTools.DeclaredField(typeof(AIPilotCombatModes), "attackMode").FieldType, "UsingFixedGuns");
        Patch("AssessHQTargets", nameof(BeforeChoice), null);
        // Mission Wingmen patches this too, with a higher priority. So the last word on a jet without missiles is this one's.
        Patch("NoTarget", nameof(BeforeIdle), nameof(AfterIdle));

        void Patch(string name, string prefix, string postfix)
        {
            MethodInfo method = AccessTools.DeclaredMethod(typeof(AIPilotCombatModes), name) ?? throw new MissingMethodException(nameof(AIPilotCombatModes), name);
            harmony.Patch(method, Mine(prefix), Mine(postfix));
        }

        static HarmonyMethod Mine(string name) => name == null ? null : new HarmonyMethod(typeof(Patches), name);
    }

    /// <summary>Every five seconds a pilot picks a target. One who is going home picks none.</summary>
    /// <returns>False when the game's own choice is skipped.</returns>
    private static bool BeforeChoice(AIPilotCombatModes __instance, Aircraft ___aircraft, ref Airbase ___nearestAirbase, ref bool ___allowTargetAssessment,
        ref Unit ___currentTarget, ref WeaponInfo ___currentWeaponInfo, ref CombatAI.TargetSearchResults ___targetSearchResults)
    {
        // The game holds on to a target in the middle of an attack. Only a gun run may be cut short.
        if (!___allowTargetAssessment && attackMode(__instance) != gunRun) return true;
        if (!GoesHome(___aircraft, ref ___nearestAirbase)) return true;
        ___allowTargetAssessment = true;
        ___currentTarget = null;
        ___currentWeaponInfo = null;
        ___targetSearchResults = new CombatAI.TargetSearchResults(null, null, 0f, true, false);
        ___aircraft.weaponManager.ClearTargetList();
        return false;
    }

    /// <summary>Whether this pilot is on the way home. Without an airbase to land at, the game's pilots would bail out, so they fight on.</summary>
    /// <param name="home">The pilot's airbase. The game looks for it only when a pilot starts to fight, and it may be lost by now.</param>
    private static bool GoesHome(Aircraft aircraft, ref Airbase home)
    {
        Airbase open = Rule.IsSpent(aircraft) && !OtherMods.HasRtsOrder(aircraft) ? OpenAirbase(aircraft) : null;
        if (open == null)
        {
            if (aircraft != null) leaving.Remove(aircraft);
            return false;
        }
        home = open;
        if (!leaving.TryGetValue(aircraft, out _))
        {
            leaving.Add(aircraft, new Leaver());
            Plugin.Log.LogInfo($"{aircraft.unitName} has no missiles left and goes home, {Distance(aircraft, home) / 1000f:F0} km");
        }
        return true;
    }

    /// <summary>The nearest airbase that the game's landing would take this aircraft to, or null. Asks what AIPilotLandingState asks.</summary>
    private static Airbase OpenAirbase(Aircraft aircraft)
    {
        if (aircraft.NetworkHQ == null) return null;
        AircraftParameters parameters = aircraft.GetAircraftParameters();
        RunwayQuery query = new RunwayQuery
        {
            RunwayType = RunwayQueryType.Landing,
            MinSize = parameters.verticalLanding ? aircraft.definition.length : parameters.takeoffDistance,
            LandingSpeed = parameters.verticalLanding ? 0f : Mathf.Sqrt(aircraft.GetMass() / aircraft.definition.aircraftInfo.maxWeight) * parameters.landingSpeed,
            TailHook = aircraft.weaponManager.HasTailHook()
        };
        Airbase nearest = aircraft.NetworkHQ.GetNearestAirbase(aircraft.transform.position, query);
        return nearest != null && nearest.RequestLanding(aircraft, query).HasValue ? nearest : null;
    }

    private static bool IsLeaving(Aircraft aircraft, Airbase home) => home != null && aircraft != null && leaving.TryGetValue(aircraft, out _);

    private static float Distance(Aircraft aircraft, Airbase home) => FastMath.Distance(home.center.position.ToGlobalPosition(), aircraft.GlobalPosition());

    private static void BeforeIdle(Aircraft ___aircraft, Airbase ___nearestAirbase, bool checkMode, ref float ___timeWithoutTarget)
    {
        if (!checkMode || !IsLeaving(___aircraft, ___nearestAirbase)) return;
        // Since the last look, up to five seconds ago, the RTS mode may have given an order, or the airbase may have fallen.
        if (OtherMods.HasRtsOrder(___aircraft)) leaving.Remove(___aircraft);
        else ___timeWithoutTarget = Distance(___aircraft, ___nearestAirbase) < Near && OpenAirbase(___aircraft) != null ? LandNow : 0f;
    }

    private static void AfterIdle(AIPilotCombatModes __instance, Pilot ___pilot, Aircraft ___aircraft, Airbase ___nearestAirbase, bool checkMode,
        ref GlobalPosition ___destination, ref bool ___followTerrain, ControlInputs ___controlInputs)
    {
        if (!checkMode || ___pilot.currentState != __instance || !IsLeaving(___aircraft, ___nearestAirbase)) return;
        ___destination = ___nearestAirbase.center.position.ToGlobalPosition();
        ___followTerrain = true;
        ___controlInputs.throttle = 1f;
    }
}
