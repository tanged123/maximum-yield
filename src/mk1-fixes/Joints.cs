using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The aircraft is built from bodies of up to 4 t that hang on each other, but stands on legs that belong to the middle one.
/// With the author's 12 rounds of sums per step the physics couldn't hold the heavy front up, so it sagged and left a gap
/// behind the cockpit. More rounds make the same joints stiffer. How much it takes to break them stays the same.
/// </summary>
internal static class Joints
{
    internal const int Rounds = 60, SpeedRounds = 8;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(AeroPart), nameof(AeroPart.CreateJoints)), postfix: new HarmonyMethod(typeof(Joints), nameof(AfterJoints)));

    private static void AfterJoints(AeroPart __instance)
    {
        if (!Belongs(__instance.parentUnit)) return;
        Rigidbody body = __instance.rb;
        if (body == null) return;
        body.solverIterations = Mathf.Max(body.solverIterations, Rounds);
        body.solverVelocityIterations = Mathf.Max(body.solverVelocityIterations, SpeedRounds);
    }

    internal static bool Belongs(Unit unit) => unit is Aircraft { definition: { } definition } && definition.jsonKey == Plugin.Key;
}
