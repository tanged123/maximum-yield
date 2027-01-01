using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The author's shots go through hills, so there was no cover from them, and only what they touched took harm. Here they end at
/// the ground, a building or the sea, and each bursts once: at the first ship, vehicle or building in its way, or where it ends.
/// Shots at aircraft don't burst.
/// </summary>
internal static class Railgun
{
    /// <summary>The burst in kg of explosive. A large bomb has 500. It does most harm within 5 m and hurts soft targets up to about 30 m.</summary>
    internal const float Burst = 100f;

    /// <summary>The game's missile with a warhead of that size, which lends its explosions.</summary>
    internal const string Donor = "AGM_heavy";

    /// <summary>How far a shot goes into what stopped it, so that the building it hit is inside its reach.</summary>
    private const float Depth = 3f;

    /// <summary>How far before the surface it bursts. A blast that starts inside a wall reaches nothing.</summary>
    private const float Before = 0.3f;

    internal enum Surface { None, Unit, Ground, Sea }

    private sealed class Shot { internal bool HasBurst, Over; }

    /// <summary>The mod keeps one set of hit parts for each shot, which stands for it here.</summary>
    private static readonly ConditionalWeakTable<object, Shot> Shots = new();

    private static readonly RaycastHit[] Hits = new RaycastHit[64];
    private static readonly Dictionary<Surface, GameObject> Effects = new();
    private static readonly int Solid = ~(PhysicsLayers.ExclusionZonesMask | PhysicsLayers.IgnoreCollisionsMask | PhysicsLayers.MusicAreaMask);
    private static MethodInfo step;
    private static bool failed;

    internal static string Find(Assembly mod)
    {
        step = AccessTools.DeclaredMethod(mod.GetType("PWMk1.Weapons.RailgunWeapon"), "ApplyMovingDamage",
            new[] { typeof(Vector3), typeof(Vector3), typeof(HashSet<IDamageable>) });
        return step == null ? "no RailgunWeapon.ApplyMovingDamage" : null;
    }

    internal static void Install(Harmony harmony) => harmony.Patch(step, prefix: new HarmonyMethod(typeof(Railgun), nameof(BeforeStep)));

    /// <summary>Takes the explosions from the game's own missile.</summary>
    internal static void Prepare(Encyclopedia book)
    {
        Missile missile = book.missiles.Find(unit => unit != null && unit.jsonKey == Donor)?.unitPrefab?.GetComponent<Missile>();
        object warhead = missile == null ? null : AccessTools.Field(typeof(Missile), "warhead").GetValue(missile);
        Effects.Clear();
        if (warhead != null)
            foreach ((Surface surface, string field) in new[] { (Surface.Unit, "armorEffect"), (Surface.Ground, "terrainEffect"), (Surface.Sea, "underwaterEffect") })
                if (AccessTools.Field(warhead.GetType(), field)?.GetValue(warhead) is GameObject effect && effect != null) Effects[surface] = effect;
        if (Effects.Count < 3) Plugin.Log?.LogWarning($"The Mk.1's railgun bursts without a picture: {Donor} has {Effects.Count} of 3 explosions");
    }

    // The mod calls this in every frame of a shot's flight, on every player's computer. Only the server's call does harm.
    private static bool BeforeStep(Weapon __instance, Vector3 __0, ref Vector3 __1, object __2)
    {
        Shot shot = Shots.GetOrCreateValue(__2);
        if (shot.Over) return false;
        try
        {
            Vector3 way = __1 - __0;
            float ground = Physics.Linecast(__0, __1, out RaycastHit hit, PhysicsLayers.StaticsMask) ? hit.distance : float.MaxValue;
            RaycastHit struck = default;
            float unit = shot.HasBurst ? float.MaxValue : NearestUnit(__instance.attachedUnit, __0, way, out struck);
            (Surface surface, float distance, bool ends) = Meet(ground, unit, ToSea(__0, __1, Datum.LocalSeaY));
            if (surface != Surface.None && !shot.HasBurst)
            {
                shot.HasBurst = true;
                Vector3 normal = surface == Surface.Unit ? struck.normal : surface == Surface.Ground ? hit.normal : Vector3.up;
                Explode(surface, __0 + way.normalized * Mathf.Max(0f, distance - Before), normal, __instance.attachedUnit);
            }
            if (!ends) return true;
            shot.Over = true;
            __1 = End(__0, __1, Mathf.Min(ground, distance));
        }
        catch (Exception problem)
        {
            if (!failed) Plugin.Log?.LogError($"The Mk.1's railgun could not burst: {problem}");
            failed = true;
        }
        return true;
    }

    /// <summary>
    /// What a shot meets first in one step, how far away, and whether its way ends in this step. It goes on through a unit, but if
    /// the ground is right behind, it ends there all the same.
    /// </summary>
    internal static (Surface Surface, float Distance, bool Ends) Meet(float ground, float unit, float sea)
    {
        float end = Mathf.Min(ground, sea);
        bool ends = end < float.MaxValue;
        // The parts of a building are units and ground at once.
        if (unit < float.MaxValue && unit <= end + Before) return (Surface.Unit, unit, ends);
        return ends ? (ground <= sea ? Surface.Ground : Surface.Sea, end, true) : (Surface.None, 0f, false);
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
    internal static bool IsTarget(Unit unit, Unit own) => unit != null && unit != own && !(unit is Aircraft) && !(unit is Missile);

    private static void Explode(Surface surface, Vector3 place, Vector3 normal, Unit owner)
    {
        if (Effects.TryGetValue(surface, out GameObject effect) && effect != null)
        {
            GameObject shown = UnityEngine.Object.Instantiate(effect, Datum.origin);
            // As the game places them: the one on water stands upright, the others look away from the surface.
            shown.transform.SetPositionAndRotation(place, surface == Surface.Sea || normal == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(normal));
            UnityEngine.Object.Destroy(shown, 30f);
        }
        DamageEffects.BlastFrag(Burst, place, owner == null ? PersistentID.None : owner.persistentID, PersistentID.None);
    }

    internal static Vector3 End(Vector3 from, Vector3 to, float distance)
    {
        Vector3 way = to - from;
        float length = way.magnitude;
        return length < 0.01f ? to : from + way * (Math.Min(length, distance + Depth) / length);
    }
}
