using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// Makes the AC-91's lasers hit what they aim at. The game is built for one turret of a kind on an aircraft. With several it turns each
/// turret to its own target, but never tells the lasers what it is, and when one turret fires, all lasers do. So every beam went
/// straight ahead and passed the missile. Here each laser burns the target of its own turret, or stays dark.
/// </summary>
public sealed class PointDefence : MonoBehaviour
{
    private readonly Dictionary<Unit, float> burning = new Dictionary<Unit, float>();

    /// <summary>Missiles that blew up in a beam, and the seconds that the lasers burned, all added up.</summary>
    internal int Missiles { get; private set; }
    internal float Seconds { get; private set; }

    internal static void Install(Harmony harmony)
    {
        LaserTurret.Needs();
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Turret), nameof(Turret.AttachToWeaponManager)),
            prefix: new HarmonyMethod(typeof(PointDefence), nameof(BeforeAttach)), postfix: new HarmonyMethod(typeof(PointDefence), nameof(AfterAttach)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Turret), nameof(Turret.SetTarget)), postfix: new HarmonyMethod(typeof(PointDefence), nameof(AfterTarget)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Laser), nameof(Laser.Fire)), prefix: new HarmonyMethod(typeof(PointDefence), nameof(BeforeFire)));
    }

    private static void BeforeAttach(Turret __instance, Aircraft aircraft)
    {
        if (Mod.Is(aircraft)) LaserTurret.Prepare(__instance);
    }

    private static void AfterAttach(Turret __instance, Aircraft aircraft)
    {
        if (Mod.Is(aircraft)) LaserTurret.Man(__instance, aircraft);
    }

    private static void AfterTarget(Turret __instance)
    {
        if (__instance.TryGetComponent(out LaserTurret ours)) ours.Aim();
    }

    private static bool BeforeFire(Laser __instance) => !(LaserTurret.Of(__instance) is LaserTurret ours) || ours.MayFire();

    /// <summary>Called in each physics step in which a laser burns this missile.</summary>
    internal void Burns(Unit missile)
    {
        Seconds += Time.fixedDeltaTime;
        if (!burning.ContainsKey(missile)) missile.onDisableUnit += Ended;
        burning[missile] = Time.timeSinceLevelLoad;
    }

    /// <summary>One that ends close to the ship has hit it.</summary>
    private void Ended(Unit missile)
    {
        missile.onDisableUnit -= Ended;
        if (!burning.TryGetValue(missile, out float last)) return;
        burning.Remove(missile);
        if (this != null && Time.timeSinceLevelLoad - last < 0.3f && !FastMath.InRange(missile.transform.position, transform.position, 200f)) Missiles++;
    }

    private void OnDestroy()
    {
        foreach (Unit missile in burning.Keys) if (missile != null) missile.onDisableUnit -= Ended;
    }

    /// <summary>What the game's laser can do, for the log: nothing outside the game tells these numbers.</summary>
    internal static string Numbers(WeaponMount mount)
    {
        Laser laser = mount.prefab.GetComponentInChildren<Laser>(true);
        Turret turret = mount.prefab.GetComponentInChildren<Turret>(true);
        object Of(object from, string field) => AccessTools.Field(from.GetType(), field).GetValue(from);
        TargetRequirements reach = laser.info.targetRequirements;
        return $"{Of(laser, "power")} kW, from a charge of {Of(laser, "minCharge")} kJ, fire {Of(laser, "fireDamage")}, blast {Of(laser, "blastDamage")}, every {Of(laser, "damageTickRate")} s, "
            + $"{reach.minRange:0} to {reach.maxRange:0} m, targets up to {reach.maxSpeed:0} m/s; turns {Of(turret, "traverseRate")} degrees a second, {Of(turret, "minElevation")} to {Of(turret, "maxElevation")} up, "
            + $"{Of(turret, "alignmentType")}, looks every {Of(turret, "targetAssessmentInterval")} s by {Of(turret, "targetAcquisitionMode")}, {((Array)Of(turret, "firingCones")).Length} cones";
    }
}

/// <summary>One laser turret of a flying AC-91.</summary>
public sealed class LaserTurret : MonoBehaviour
{
    /// <summary>Seconds between two searches for a target. The turret also searches when its target is gone, but only among those it knew.</summary>
    private const float Search = 1f;

    /// <summary>The ship's hull reaches this far from any of its lasers.</summary>
    private const float Hull = 200f;

    private static readonly AccessTools.FieldRef<Turret, float> interval = AccessTools.FieldRefAccess<Turret, float>("targetAssessmentInterval");
    private static readonly AccessTools.FieldRef<Turret, AimSolver> solver = AccessTools.FieldRefAccess<Turret, AimSolver>("aimSolver");
    private static readonly System.Reflection.FieldInfo finds = AccessTools.Field(typeof(Turret), "targetAcquisitionMode");
    private static readonly object byDatalink = Enum.Parse(finds.FieldType, "datalink");
    private static readonly AccessTools.FieldRef<Laser, bool> ownPower = AccessTools.FieldRefAccess<Laser, bool>("vehicularPowerSupply");
    private static readonly AccessTools.FieldRef<Laser, float> clear = AccessTools.FieldRefAccess<Laser, float>("nearClip");
    private static readonly Dictionary<Laser, LaserTurret> all = new Dictionary<Laser, LaserTurret>();

    private Turret turret;
    private Laser laser;
    private Aircraft ship;
    private PointDefence defence;
    private float asked = -1f;
    private bool may;

    /// <summary>Looks up the names above, so that a missing one shows at the start.</summary>
    internal static void Needs() => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(LaserTurret).TypeHandle);

    internal static LaserTurret Of(Laser laser) => all.TryGetValue(laser, out LaserTurret ours) ? ours : null;

    /// <summary>It shoots at all that its side sees, as a ship's do. The C-75's own camera looks only down.</summary>
    internal static void Prepare(Turret turret)
    {
        if (LaserOf(turret) == null) return;
        finds.SetValue(turret, byDatalink);
        interval(turret) = Mathf.Min(interval(turret), Search);
    }

    internal static void Man(Turret turret, Aircraft ship)
    {
        Laser laser = LaserOf(turret);
        if (laser == null) return;
        LaserTurret ours = turret.gameObject.AddComponent<LaserTurret>();
        ours.turret = turret;
        ours.laser = laser;
        ours.ship = ship;
        ours.defence = ship.GetComponent<PointDefence>();
        // The jammers empty the one capacitor that all would share.
        ownPower(laser) = true;
        all[laser] = ours;
    }

    /// <summary>The one in the same mount: the nearest above the turret that has any.</summary>
    private static Laser LaserOf(Turret turret)
    {
        Laser found = null;
        for (Transform at = turret.transform; at != null && found == null && at.GetComponent<Aircraft>() == null; at = at.parent) found = at.GetComponentInChildren<Laser>(true);
        return found;
    }

    private void OnDestroy()
    {
        if (!ReferenceEquals(laser, null)) all.Remove(laser);
    }

    /// <summary>The turret has a new target, or none. The game measures the angle from the first laser on the ship, which can be 80 m away.</summary>
    internal void Aim()
    {
        if (laser == null || turret == null) return;
        Unit target = turret.GetTarget();
        laser.SetTarget(target);
        solver(turret).SetTarget(ship, target, laser.transform, laser.info);
    }

    /// <summary>Asked several times in a step, because each turret that fires asks for every laser.</summary>
    internal bool MayFire()
    {
        if (asked == Time.fixedTime) return may;
        asked = Time.fixedTime;
        Unit target = turret != null ? turret.GetTarget() : null;
        may = target != null && !target.disabled && turret.IsOnTarget()
            && FastMath.InRange(target.transform.position, laser.transform.position, laser.info.targetRequirements.maxRange) && !Blocked(target.transform.position);
        if (may && target is Missile && defence != null) defence.Burns(target);
        return may;
    }

    /// <summary>Whether the ship itself is in the way.</summary>
    private bool Blocked(Vector3 target)
    {
        Vector3 from = laser.transform.position, way = target - from;
        float far = way.magnitude;
        way /= Mathf.Max(far, 0.01f);
        return Physics.Linecast(from + way * clear(laser), from + way * Mathf.Min(far, Hull), out RaycastHit hit, ~(int)PhysicsLayers.ExclusionZonesMask)
            && hit.collider.GetComponentInParent<Aircraft>() == ship && !hit.collider.transform.IsChildOf(turret.transform);
    }
}
