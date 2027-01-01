using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MissionWingmen;

/// <summary>
/// The game's pilots fly to an objective only until they meet their first enemy. After that, whoever has no target flies to the nearest
/// airbase, lands and is gone. In a mission that comes in waves, wingmen leave after the first. These patches give armed wingmen a
/// place beside the player instead. What they attack, and how, stays the game's business, and so does going home without weapons or fuel.
/// </summary>
internal static class Patches
{
    internal static void Install(Harmony harmony)
    {
        // First, so that the RTS mode's orders, which use the same methods, have the last word.
        Patch(typeof(AIPilotCombatModes), "NoTarget", nameof(BeforeJetIdles), nameof(AfterJetIdles));
        Patch(typeof(AIHeloCombatState), "NoTarget", nameof(BeforeHelicopterIdles), nameof(AfterHelicopterIdles));
        Patch(typeof(AIPilotCombatModes), "AssessHQTargets", null, nameof(AfterChoice));
        Patch(typeof(AIHeloCombatState), "AssessHQTargets", null, nameof(AfterChoice));
        Patch(typeof(Pilot), nameof(Pilot.SwitchState), nameof(BeforeSwitch), null);

        void Patch(Type type, string name, string prefix, string postfix)
        {
            MethodInfo method = AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
            harmony.Patch(method, Mine(prefix), Mine(postfix));
        }

        static HarmonyMethod Mine(string name) => name == null ? null : new HarmonyMethod(typeof(Patches), name) { priority = Priority.First };
    }

    private static void BeforeJetIdles(Aircraft ___aircraft, bool checkMode, ref float ___timeWithoutTarget, ref float ___lastModeChange)
    {
        if (!checkMode || Wingmen.Of(___aircraft) == null || !Wingmen.IsArmed(___aircraft)) return;
        // The game lands a pilot after 15 seconds without a target, and one who passes an objective after two minutes.
        ___timeWithoutTarget = -1f;
        ___lastModeChange = Time.timeSinceLevelLoad;
    }

    private static void AfterJetIdles(AIPilotCombatModes __instance, Pilot ___pilot, Aircraft ___aircraft, bool checkMode, Unit ___currentTarget,
        ref GlobalPosition ___destination, ref float ___targetHeight, ref bool ___followTerrain, ControlInputs ___controlInputs)
    {
        if (!checkMode || ___currentTarget != null || ___pilot.currentState != __instance) return;
        Wingmen.Wingman wingman = Wingmen.Of(___aircraft);
        if (wingman == null || !Wingmen.IsArmed(___aircraft)) return;
        ___pilot.flightInfo.EnemyContact = false; // so that the game looks for an objective when there is no player to fly with
        if (!Wingmen.Think(wingman, ___aircraft, false)) return;
        ___destination = wingman.Steer;
        ___targetHeight = Mathf.MoveTowards(___targetHeight, wingman.Height, 50f);
        ___followTerrain = true;
        if (!wingman.IsNear) ___controlInputs.throttle = 1f;
    }

    private static void BeforeHelicopterIdles(Aircraft ___aircraft, ref float ___timeWithoutTarget)
    {
        if (Wingmen.Of(___aircraft) != null && Wingmen.IsArmed(___aircraft)) ___timeWithoutTarget = 0f;
    }

    private static void AfterHelicopterIdles(AIHeloCombatState __instance, Pilot ___pilot, Aircraft ___aircraft,
        ref GlobalPosition ___destination, ref float ___desiredHeight)
    {
        if (___pilot.currentState != __instance) return;
        Wingmen.Wingman wingman = Wingmen.Of(___aircraft);
        if (wingman == null || !Wingmen.IsArmed(___aircraft)) return;
        ___pilot.flightInfo.EnemyContact = false;
        if (!Wingmen.Think(wingman, ___aircraft, true)) return;
        ___destination = wingman.Steer;
        ___desiredHeight = Mathf.Max(___desiredHeight, wingman.Height);
    }

    // ---- For the log: what each wingman does, and why it leaves ----------------------------------------------------------

    private static void AfterChoice(Aircraft ___aircraft, Unit ___currentTarget)
    {
        Wingmen.Wingman wingman = Wingmen.Of(___aircraft);
        if (wingman == null || wingman.LastTarget == ___currentTarget) return;
        wingman.LastTarget = ___currentTarget;
        if (___currentTarget == null) Plugin.Log.LogInfo($"{___aircraft.UniqueName}: no target, {Rounds(___aircraft)}");
        else
        {
            string weapon = ___aircraft.weaponManager.currentWeaponStation?.WeaponInfo?.weaponName;
            float distance = FastMath.Distance(___currentTarget.GlobalPosition(), ___aircraft.GlobalPosition()) / 1000f;
            Plugin.Log.LogInfo($"{___aircraft.UniqueName}: attacks {___currentTarget.unitName} with {weapon}, {distance:F1} km, {Rounds(___aircraft)}");
        }
    }

    private static void BeforeSwitch(Pilot __instance, PilotBaseState state)
    {
        if (__instance.currentState == state || !(state is AIPilotLandingState || state is AIHeloLandingState)) return;
        if (Wingmen.Of(__instance.aircraft) == null) return;
        Plugin.Log.LogInfo($"{__instance.aircraft.UniqueName}: goes home, {Rounds(__instance.aircraft)}, fuel {__instance.aircraft.GetFuelLevel():P0}");
    }

    private static string Rounds(Aircraft aircraft)
    {
        int left = 0, full = 0;
        foreach (WeaponStation station in aircraft.weaponStations)
        {
            if (station.WeaponInfo == null || station.WeaponInfo.gun) continue;
            left += station.Ammo;
            full += station.FullAmmo;
        }
        return $"{left} of {full} missiles, bombs and rockets left";
    }
}
