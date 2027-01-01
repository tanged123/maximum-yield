using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// Keeps the hull in one piece. Near the camera the game gives each part of an aircraft a body of its own and takes it out of
/// its parent. It counts on the middle part being the aircraft itself, as on its own planes. On the Mk.1 the middle is a part
/// below the aircraft and gets no body, so nothing moved it any more: it hung where the aircraft had appeared while the nose,
/// wings and tail dropped onto the wheels. That was the cut behind the cockpit. Here the middle goes back to the aircraft.
/// <para>
/// The front weighs 4.9 t in three bodies that hang on each other, which the author's 12 rounds of sums per step work out
/// too roughly, so its joints get more. How much it takes to break them stays the same.
/// </para>
/// </summary>
internal static class Joints
{
    internal const int Rounds = 60, SpeedRounds = 8;

    /// <summary>Hull parts start with this; flaps and rudders, which are meant to move, don't.</summary>
    private const string HullPart = "PWMk1_";
    private const float Settled = 5f, Tolerated = 0.03f;

    private static bool measured;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(AeroPart), nameof(AeroPart.CreateRB)),
            prefix: new HarmonyMethod(typeof(Joints), nameof(BeforeBody)), postfix: new HarmonyMethod(typeof(Joints), nameof(AfterBody)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(AeroPart), nameof(AeroPart.CreateJoints)), postfix: new HarmonyMethod(typeof(Joints), nameof(AfterJoints)));
    }

    /// <summary>Where a part hung before the game took it out.</summary>
    internal struct Place
    {
        internal Transform Parent;
        internal Vector3 Position;
        internal Quaternion Rotation;
    }

    private static void BeforeBody(AeroPart __instance, out Place __state)
    {
        __state = default;
        if (!Belongs(__instance.parentUnit)) return;
        Transform part = __instance.transform;
        __state = new Place { Parent = part.parent, Position = part.localPosition, Rotation = part.localRotation };
    }

    private static void AfterBody(AeroPart __instance, Place __state)
    {
        if (__state.Parent == null || !HasNoBody(__instance.rb, __instance.gameObject)) return;
        Transform part = __instance.transform;
        part.SetParent(__state.Parent, false);
        part.localPosition = __state.Position;
        part.localRotation = __state.Rotation;
        if (!measured) __instance.parentUnit.StartCoroutine(Measure((Aircraft)__instance.parentUnit));
    }

    /// <summary>Whether a part is moved by the body of another object, so that it has to stay below that one.</summary>
    internal static bool HasNoBody(Rigidbody body, GameObject part) => body == null || body.gameObject != part;

    private static void AfterJoints(AeroPart __instance)
    {
        if (!Belongs(__instance.parentUnit)) return;
        Rigidbody body = __instance.rb;
        if (body == null) return;
        body.solverIterations = Mathf.Max(body.solverIterations, Rounds);
        body.solverVelocityIterations = Mathf.Max(body.solverVelocityIterations, SpeedRounds);
    }

    /// <summary>Writes into the log how well the first Mk.1's hull fits together once it stands, because only the game can show that.</summary>
    private static IEnumerator Measure(Aircraft aircraft)
    {
        yield return new WaitForSeconds(Settled);
        if (measured) yield break;
        measured = true;
        float worst = 0f;
        string where = null;
        foreach (UnitPart part in aircraft.partLookup)
        {
            if (part == null || part.IsDetached() || part.CenterOfMass == null || !part.name.StartsWith(HullPart)) continue;
            // All parts have their origin at the aircraft's, so the same point must lie in the same place for both.
            Vector3 point = part.CenterOfMass.localPosition;
            float off = Vector3.Distance(part.transform.TransformPoint(point), aircraft.transform.TransformPoint(point));
            if (off < worst) continue;
            worst = off;
            where = part.name;
        }
        string found = $"at most {worst * 1000f:0} mm out of place ({where})";
        if (worst > Tolerated) Plugin.Log?.LogWarning("The Mk.1's hull has come apart: " + found);
        else Plugin.Log?.LogInfo("The Mk.1's hull is in one piece: " + found);
    }

    internal static bool Belongs(Unit unit) => unit is Aircraft { definition: { } definition } && definition.jsonKey == Plugin.Key;
}
