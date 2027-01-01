using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// Ships' anti-submarine rockets. The pack makes them from a copy of the game's infrared missile and flies them itself, but
/// leaves the missile's seeker at work. That one blows up a missile whose motor is out and that is slow, and the rocket has no
/// motor and never reports its speed, so it went off half a second after launch, above the ship that fired it. Here that seeker
/// stays off. The pack's other weapons are copies of bombs, whose seeker doesn't do this. Now that the rockets arrive, ships fire them by the same rules as
/// aircraft drop torpedoes (<see cref="Hunters.TorpedoIsDue"/>), and not without ammunition.
/// </summary>
internal static class ShipRockets
{
    /// <summary>Nearer than this, in metres, the torpedo under the rocket would go off beside the ship.</summary>
    internal const float MinRange = 500f;

    /// <summary>In seconds. How often the pack itself looks for targets.</summary>
    private const float ScanPause = 1.5f;

    private static readonly MethodInfo TryGetUnit = AccessTools.Method(typeof(TrackingInfo), nameof(TrackingInfo.TryGetUnit));
    private static readonly Dictionary<PersistentID, float> lastRocket = new Dictionary<PersistentID, float>();

    private static Type round;
    private static Ship shooter;

    /// <summary>Returns what is missing in the pack, or null when everything was found. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        Type rocket = mod.GetType("Akula941.AswRound");
        Type launcher = mod.GetType("Akula941.ShipAswController");
        MethodInfo fire = launcher == null ? null : AccessTools.DeclaredMethod(launcher, "FixedUpdate");
        MethodInfo aim = rocket == null ? null : AccessTools.DeclaredMethod(rocket, "SetTarget", new[] { typeof(Unit) });
        if (fire == null || AccessTools.DeclaredField(launcher, "ship")?.FieldType != typeof(Ship)
            || AccessTools.DeclaredField(launcher, "nextScan")?.FieldType != typeof(float)) return "no ShipAswController";
        if (aim == null) return "no AswRound.SetTarget";
        if (PatchProcessor.ReadMethodBody(fire).Count(line => TryGetUnit.Equals(line.Value)) != 1) return "ships choose targets in another way";

        round = rocket;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(IRSeeker), nameof(IRSeeker.Initialize)),
            prefix: new HarmonyMethod(typeof(ShipRockets), nameof(BeforeSeekerStarts)));
        harmony.Patch(fire, prefix: new HarmonyMethod(typeof(ShipRockets), nameof(BeforeScan)),
            transpiler: new HarmonyMethod(typeof(ShipRockets), nameof(ChooseHere)));
        harmony.Patch(aim, postfix: new HarmonyMethod(typeof(ShipRockets), nameof(AfterLaunch)));
        return null;
    }

    internal static void Forget()
    {
        lastRocket.Clear();
        shooter = null;
    }

    /// <summary>A seeker that was never started neither looks for targets nor checks the speed.</summary>
    private static bool BeforeSeekerStarts(IRSeeker __instance) => __instance.GetComponentInParent(round) == null;

    private static bool BeforeScan(Ship ___ship, ref float ___nextScan)
    {
        shooter = ___ship;
        if (___ship == null || Time.time < ___nextScan) return true;
        if (HasAmmunition(___ship.weaponStations.Select(station => station.Ammo))) return true;
        ___nextScan = Time.time + ScanPause;
        return false;
    }

    /// <summary>
    /// The pack counts a ship's rockets apart from its weapons, so a ship whose ammunition a mission took away still fired.
    /// One without any weapons has nothing that could be empty.
    /// </summary>
    internal static bool HasAmmunition(IEnumerable<int> stations)
    {
        bool armed = false;
        foreach (int ammo in stations)
        {
            if (ammo > 0) return true;
            armed = true;
        }
        return !armed;
    }

    private static IEnumerable<CodeInstruction> ChooseHere(IEnumerable<CodeInstruction> code) =>
        code.Select(line => line.Calls(TryGetUnit)
            ? new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ShipRockets), nameof(TryGetTarget))).MoveLabelsFrom(line)
            : line);

    /// <summary>Stands in for the game's method of the same use: false keeps the ship from firing at this contact.</summary>
    private static bool TryGetTarget(TrackingInfo contact, out Unit unit)
    {
        if (!contact.TryGetUnit(out unit)) return false;
        if (unit == null || shooter == null) return true;
        bool submarine = Submarines.IsSubmarine(unit);
        if (!submarine && !(unit is Missile)) return true; // the pack passes over it
        float distance = Vector3.Distance(shooter.transform.position, unit.transform.position);
        float sinceLast = lastRocket.TryGetValue(unit.persistentID, out float last) ? Time.timeSinceLevelLoad - last : float.PositiveInfinity;
        return MayFire(submarine, distance, contact.Observed(), sinceLast);
    }

    /// <summary>A torpedo on its way to the ship can't wait for the last rocket.</summary>
    internal static bool MayFire(bool submarine, float distance, bool heard, float sinceLast) =>
        distance >= MinRange && (!submarine || Hunters.TorpedoIsDue(heard, sinceLast));

    /// <summary>Only ships tell a rocket its target this way, right after the launch.</summary>
    private static void AfterLaunch(Unit tgt)
    {
        if (tgt == null) return;
        lastRocket[tgt.persistentID] = Time.timeSinceLevelLoad;
        if (shooter == null) return;
        float distance = Vector3.Distance(shooter.transform.position, tgt.transform.position);
        Plugin.Log?.LogInfo($"{shooter.unitName} fires an anti-submarine rocket at {tgt.unitName}, {distance / 1000f:0.0} km away");
    }
}
