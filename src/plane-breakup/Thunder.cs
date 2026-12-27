using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PlaneBreakup;

/// <summary>
/// The JF-17 moves its own wreckage, and takes height 0 for the sea. But the game moves the whole world every time the camera has gone a
/// kilometre, so for someone who looks from high up, 0 is somewhere in the sky. A JF-17 hit there was taken for one on the ground, burst
/// at once, and its pieces came to rest on a sea that isn't there. Here both use the real ground and sea. Which pieces there are, how they
/// look and how they fly off stays the mod's.
/// </summary>
internal static class Thunder
{
    internal const string Mod = "com.jf17.compat035", Damage = "JF17Compat035.JF17DamageModelSync", Landed = "IsWreckAtGroundForDisintegration", Wreckage = "JF17Compat035.JF17GroundWreckagePiece", Fall = "Update", Sparks = "SpawnWorldExplosionSparks";

    private static Action<Vector3, int> sparks;

    /// <summary>What a piece can land on. Not other wreckage, which is falling itself.</summary>
    private static int Ground => PhysicsLayers.StaticsMask | PhysicsLayers.ShipsMask;

    internal static string Patch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo mod)) return null;
        return Patch(harmony, mod.Instance.GetType().Assembly);
    }

    internal static string Patch(Harmony harmony, Assembly mod)
    {
        // All or nothing.
        MethodInfo landed = Method(mod, Damage, Landed), fall = Method(mod, Wreckage, Fall);
        sparks = AccessTools.MethodDelegate<Action<Vector3, int>>(Method(mod, Damage, Sparks));
        harmony.Patch(landed, prefix: new HarmonyMethod(typeof(Thunder), nameof(BeforeLanded)));
        harmony.Patch(fall, prefix: new HarmonyMethod(typeof(Thunder), nameof(BeforeFall)));
        return "wreckage falls to the real ground and sea";
    }

    private static MethodInfo Method(Assembly mod, string type, string name) =>
        AccessTools.DeclaredMethod(mod.GetType(type) ?? throw new TypeLoadException(type), name) ?? throw new MissingMethodException(type, name);

    /// <summary>Whether the wreck is down, so that the mod bursts it. The limits are the mod's.</summary>
    private static bool BeforeLanded(Aircraft ____aircraft, ref bool __result)
    {
        if (____aircraft == null) return true;
        Vector3 place = ____aircraft.transform.position;
        float height = place.y - Datum.LocalSeaY;
        if (Physics.Linecast(place, place + Vector3.down * 10000f, out RaycastHit hit, Ground)) height = Mathf.Min(height, hit.distance);
        height -= ____aircraft.definition.spawnOffset.y;
        __result = height <= 4.5f || (height <= 7f && ____aircraft.speed < 3f);
        return false;
    }

    /// <summary>
    /// One frame of a piece on its way down, with the mod's own numbers. Nothing of the mod's code for this may run while the piece moves:
    /// it would put the piece back on its false sea. The mod still removes the piece when it is old.
    /// </summary>
    private static bool BeforeFall(Component __instance, ref Vector3 ___Velocity, ref Vector3 ___AngularVelocity, float ___RestHeight, float ___Lifetime, ref float ____age, ref bool ____settled, ref int ____bounces)
    {
        float time = Time.deltaTime;
        if (____settled || time <= 0f || time > .25f || ____age + time >= ___Lifetime) return true;
        ____age += time;
        Transform piece = __instance.transform;
        Vector3 place = piece.position;
        Move(ref ___Velocity, ref ___AngularVelocity, place.y < Datum.LocalSeaY, time);
        Vector3 way = ___Velocity * time;
        if (___Velocity.y <= 1f && Physics.Raycast(place, way, out RaycastHit hit, way.magnitude + ___RestHeight + .14f, Ground, QueryTriggerInteraction.Ignore))
        {
            float speed = -Vector3.Dot(___Velocity, hit.normal);
            piece.position = hit.point + hit.normal * ___RestHeight;
            Bounce(ref ___Velocity, hit.normal, ____bounces == 0 ? Random.Range(.3f, .48f) : Random.Range(.16f, .28f));
            ___AngularVelocity *= .62f;
            ____bounces++;
            if (speed > 6.5f) sparks(hit.point + hit.normal * .1f, Mathf.Clamp((int)(speed * .7f), 6, 18));
            ____settled = ____bounces >= 2 && ___Velocity.sqrMagnitude < 1.2f;
            if (____settled) piece.rotation = Quaternion.FromToRotation(piece.up, hit.normal) * piece.rotation;
            return false;
        }
        piece.position = place + way;
        piece.Rotate(___AngularVelocity * time, Space.World);
        return false;
    }

    /// <summary>A little drag in the air, and much under water, where a piece sinks at about 2 m/s.</summary>
    private static void Move(ref Vector3 velocity, ref Vector3 spin, bool wet, float time)
    {
        velocity += Physics.gravity * time;
        velocity *= 1f - .1f * time;
        if (!wet) return;
        velocity *= Mathf.Max(0f, 1f - 4.5f * time);
        spin *= Mathf.Max(0f, 1f - 3.5f * time);
    }

    /// <summary>Slows a piece along the ground, and sends it back up with a share of the speed it came down with, 3 m/s at most.</summary>
    private static void Bounce(ref Vector3 velocity, Vector3 normal, float share)
    {
        Vector3 into = normal * Vector3.Dot(velocity, normal);
        velocity = (velocity - into) * .72f - into * share;
        velocity.y = Mathf.Min(velocity.y, 3f);
    }
}
