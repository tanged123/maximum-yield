using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The author's shots went through hills and only hurt what they touched. Here each goes off once like the game's 1.5 kiloton bomb,
/// with its picture, sound and shock wave: on the first thing in its way that isn't a friend, on the ground or the sea, or in the
/// air where it passes closest to an enemy aircraft or a selected target. That ends the shot.
/// </summary>
internal static class Railgun
{
    /// <summary>In kg of explosive, as the game counts: 1.5 kilotons.</summary>
    internal const float Yield = 1.5e6f;

    /// <summary>The mount of the game's bomb with that yield, which lends its warhead.</summary>
    internal const string Donor = "nuclearBomb1_internal";

    /// <summary>Without that bomb it bursts like a large ordinary one.</summary>
    private const float Fallback = 500f;

    /// <summary>In metres. It goes off in the air when it passes an enemy within this.</summary>
    internal const float Proximity = 80f;

    /// <summary>In metres. Nearer to the aircraft that fired it, only a hit sets it off. The blast reaches about 1.5 km.</summary>
    internal const float ArmedFrom = 1500f;

    /// <summary>How far a shot goes into what stopped it, so that its own damage still counts there.</summary>
    private const float Depth = 3f;

    /// <summary>How far before the surface it bursts. A blast that starts inside a wall reaches nothing.</summary>
    private const float Before = 0.3f;

    internal enum Surface { None, Unit, Ground, Sea, Air }

    private sealed class Shot { internal bool Over; internal float Flown; }

    /// <summary>The mod keeps one set of hit parts for each shot, which stands for it here.</summary>
    private static readonly ConditionalWeakTable<object, Shot> Shots = new();

    private static readonly RaycastHit[] Hits = new RaycastHit[64];
    private static readonly int Solid = ~(PhysicsLayers.ExclusionZonesMask | PhysicsLayers.IgnoreCollisionsMask | PhysicsLayers.MusicAreaMask);
    private static readonly FieldInfo Warhead = AccessTools.Field(typeof(Missile), "warhead"), Used = AccessTools.Field(typeof(Missile.Warhead), "detonated");
    private static readonly MethodInfo Clone = AccessTools.Method(typeof(object), "MemberwiseClone");
    private static Missile.Warhead warhead;
    private static MethodInfo step;
    private static bool failed;

    internal static string Find(Assembly mod)
    {
        step = AccessTools.DeclaredMethod(mod.GetType("PWMk1.Weapons.RailgunWeapon"), "ApplyMovingDamage",
            new[] { typeof(Vector3), typeof(Vector3), typeof(HashSet<IDamageable>) });
        if (Warhead == null || Used == null) return "no Missile.warhead";
        return step == null ? "no RailgunWeapon.ApplyMovingDamage" : null;
    }

    internal static void Install(Harmony harmony) => harmony.Patch(step, prefix: new HarmonyMethod(typeof(Railgun), nameof(BeforeStep)));

    /// <summary>Takes the warhead from the game's own bomb.</summary>
    internal static void Prepare(Encyclopedia book)
    {
        GameObject bomb = book.weaponMounts.Find(mount => mount != null && mount.jsonKey == Donor)?.info?.weaponPrefab;
        Missile missile = bomb == null ? null : bomb.GetComponent<Missile>();
        warhead = missile == null || Mathf.Abs(missile.GetYield() / Yield - 1f) > 0.1f ? null : Warhead.GetValue(missile) as Missile.Warhead;
        if (warhead == null) Plugin.Log?.LogWarning($"The Mk.1's railgun bursts like {Fallback:0} kg only: {Donor} is not the game's 1.5 kt bomb");
        else Plugin.Log?.LogInfo("The Mk.1's railgun has the blast of the game's 1.5 kt bomb");
    }

    // The mod calls this in every frame of a shot's flight, on every player's computer. Only the server's blast does harm.
    private static bool BeforeStep(Weapon __instance, Vector3 __0, ref Vector3 __1, object __2)
    {
        Shot shot = Shots.GetOrCreateValue(__2);
        if (shot.Over) return false;
        try
        {
            Vector3 way = __1 - __0;
            Unit own = __instance.attachedUnit;
            float ground = Physics.Linecast(__0, __1, out RaycastHit hit, PhysicsLayers.StaticsMask) ? hit.distance : float.MaxValue;
            float unit = NearestUnit(own, __0, way, out RaycastHit struck);
            float air = NearestPass(own, __0, __1, shot.Flown);
            shot.Flown += way.magnitude;
            (Surface surface, float distance) = Meet(ground, unit, ToSea(__0, __1, Datum.LocalSeaY), air);
            if (surface == Surface.None) return true;
            shot.Over = true;
            Vector3 normal = surface == Surface.Unit ? struck.normal : surface == Surface.Ground ? hit.normal : Vector3.up;
            Explode(surface, __0 + way.normalized * Mathf.Max(0f, distance - Before), normal == Vector3.zero ? Vector3.up : normal, own);
            __1 = End(__0, __1, distance);
        }
        catch (Exception problem)
        {
            if (!failed) Plugin.Log?.LogError($"The Mk.1's railgun could not burst: {problem}");
            failed = true;
        }
        return true;
    }

    /// <summary>What sets a shot off first in one step, and how far along the step.</summary>
    internal static (Surface Surface, float Distance) Meet(float ground, float unit, float sea, float air)
    {
        float end = Mathf.Min(ground, sea), first = Mathf.Min(end, unit);
        // Passing something is only a reason to go off when nothing is hit before.
        if (air < first) return (Surface.Air, air);
        // The parts of a building are units and ground at once.
        if (unit < float.MaxValue && unit <= end + Before) return (Surface.Unit, unit);
        return end < float.MaxValue ? (ground <= sea ? Surface.Ground : Surface.Sea, end) : (Surface.None, 0f);
    }

    /// <summary>How far it is along the way to the surface of the sea, if the way goes down through it.</summary>
    internal static float ToSea(Vector3 from, Vector3 to, float level) =>
        from.y > level && to.y <= level ? (to - from).magnitude * ((from.y - level) / (from.y - to.y)) : float.MaxValue;

    private static float NearestUnit(Unit own, Vector3 from, Vector3 way, out RaycastHit nearest)
    {
        nearest = default;
        float distance = float.MaxValue;
        for (int i = Physics.RaycastNonAlloc(from, way.normalized, Hits, way.magnitude, Solid) - 1; i >= 0; i--)
        {
            if (Hits[i].distance >= distance || !IsTarget(Hits[i].collider.GetComponentInParent<IDamageable>()?.GetUnit(), own)) continue;
            nearest = Hits[i];
            distance = nearest.distance;
        }
        return distance;
    }

    /// <summary>Whether a shot bursts on it.</summary>
    internal static bool IsTarget(Unit unit, Unit own) => unit != null && unit != own && !(unit is Missile) && !IsFriend(unit, own);

    private static bool IsFriend(Unit unit, Unit own) => own != null && own.NetworkHQ != null && unit.NetworkHQ == own.NetworkHQ;

    /// <summary>How far along the step the shot passes an enemy closest. Other units than aircraft count only if they are selected.</summary>
    private static float NearestPass(Unit own, Vector3 from, Vector3 to, float flown)
    {
        float nearest = float.MaxValue;
        if (own == null || flown + (to - from).magnitude < ArmedFrom) return nearest;
        List<Unit> selected = own is Aircraft aircraft && aircraft.weaponManager != null ? aircraft.weaponManager.GetTargetList() : null;
        foreach (Unit unit in UnitRegistry.allUnits)
        {
            if (unit == null || unit.disabled || !IsTarget(unit, own) || unit.NetworkHQ == null) continue;
            if (!(unit is Aircraft) && (selected == null || !selected.Contains(unit))) continue;
            float along = Pass(from, to, unit.transform.position);
            if (along < nearest && flown + along >= ArmedFrom) nearest = along;
        }
        return nearest;
    }

    /// <summary>How far along the step it is nearest to a place, if that is within <see cref="Proximity"/> and it doesn't come nearer after the step.</summary>
    internal static float Pass(Vector3 from, Vector3 to, Vector3 place)
    {
        Vector3 way = to - from;
        float length = way.magnitude, along = length < 0.01f ? 0f : Vector3.Dot(place - from, way) / length;
        if (along < 0f || along >= length) return float.MaxValue;
        return (from + way * (along / length) - place).sqrMagnitude <= Proximity * Proximity ? along : float.MaxValue;
    }

    private static void Explode(Surface surface, Vector3 place, Vector3 normal, Unit owner)
    {
        PersistentID by = owner == null ? PersistentID.None : owner.persistentID;
        if (warhead == null)
        {
            DamageEffects.BlastFrag(Fallback, place, by, PersistentID.None);
            return;
        }
        // A warhead goes off only once, so each shot has its own.
        var own = (Missile.Warhead)Clone.Invoke(warhead, null);
        Used.SetValue(own, false);
        own.Detonate(null, by, place, normal, true, Yield, surface == Surface.Unit, surface == Surface.Ground);
    }

    internal static Vector3 End(Vector3 from, Vector3 to, float distance)
    {
        Vector3 way = to - from;
        float length = way.magnitude;
        return length < 0.01f ? to : from + way * (Math.Min(length, distance + Depth) / length);
    }
}
