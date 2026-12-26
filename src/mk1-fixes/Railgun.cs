using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The author's shots go through hills, so there was no cover from them. Here they end at the ground or a building, which
/// they still hit.
/// </summary>
internal static class Railgun
{
    /// <summary>How far a shot goes into what stopped it, so that the building it hit is inside its reach.</summary>
    private const float Depth = 3f;

    private static MethodInfo step;

    /// <summary>Shots that have hit the ground. The mod keeps one set of hit parts for each shot, which stands for it here.</summary>
    private static readonly ConditionalWeakTable<object, object> Stopped = new();

    internal static string Find(Assembly mod)
    {
        step = AccessTools.DeclaredMethod(mod.GetType("PWMk1.Weapons.RailgunWeapon"), "ApplyMovingDamage",
            new[] { typeof(Vector3), typeof(Vector3), typeof(HashSet<IDamageable>) });
        return step == null ? "no RailgunWeapon.ApplyMovingDamage" : null;
    }

    internal static void Install(Harmony harmony) => harmony.Patch(step, prefix: new HarmonyMethod(typeof(Railgun), nameof(BeforeStep)));

    private static bool BeforeStep(Vector3 __0, ref Vector3 __1, object __2)
    {
        if (Stopped.TryGetValue(__2, out _)) return false;
        if (!Physics.Linecast(__0, __1, out RaycastHit hit, PhysicsLayers.StaticsMask)) return true;
        Stop(__2);
        __1 = End(__0, __1, hit.distance);
        return true;
    }

    internal static void Stop(object shot) => Stopped.Add(shot, null);

    internal static Vector3 End(Vector3 from, Vector3 to, float distance)
    {
        Vector3 way = to - from;
        float length = way.magnitude;
        return length < 0.01f ? to : from + way * (Math.Min(length, distance + Depth) / length);
    }
}
