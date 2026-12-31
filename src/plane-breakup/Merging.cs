using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace PlaneBreakup;

/// <summary>
/// A fault of the game that hits every aircraft, its own too. Far from the camera an aircraft becomes one physics body, and the bodies of
/// its parts are removed. Unity only does that at the end of the frame. A part that is shot off before then can't get a new body, stays
/// without one, and stops the calculation of lift and drag for ALL aircraft with an error in every physics step, until the part is gone:
/// for 7 and 10 seconds in one match. Here such a part breaks off once the old bodies are gone, a frame later.
/// </summary>
internal static class Merging
{
    /// <summary>What the game runs for a part that breaks off. The end of the name is a number made up when the game is built.</summary>
    private const string Breaks = "UserCode_RpcBreakPart_";

    /// <summary>The old bodies are gone after a frame or two. Should one stay, the part breaks off the way the game does it.</summary>
    internal const int MostFrames = 10;

    private static readonly ConditionalWeakTable<Unit, List<Break>> waiting = new ConditionalWeakTable<Unit, List<Break>>();
    private static Action<Unit, DamageableIndex, Vector3Compressed, Vector3Compressed> breakPart;
    private static bool due;

    private sealed class Break
    {
        internal DamageableIndex Part;
        internal Vector3Compressed Velocity, Place;
    }

    internal static string Patch(Harmony harmony)
    {
        MethodInfo original = Original();
        breakPart = AccessTools.MethodDelegate<Action<Unit, DamageableIndex, Vector3Compressed, Vector3Compressed>>(original);
        harmony.Patch(original, prefix: new HarmonyMethod(typeof(Merging), nameof(BeforeBreak)));
        return "a part shot off while its aircraft's physics change waits a frame";
    }

    internal static MethodInfo Original() => AccessTools.GetDeclaredMethods(typeof(Unit)).Single(m => m.Name.StartsWith(Breaks, StringComparison.Ordinal));

    private static bool BeforeBreak(Unit __instance, DamageableIndex __0, Vector3Compressed __1, Vector3Compressed __2)
    {
        if (due || !HasOldBodies(__instance) || !__instance.isActiveAndEnabled) return true;
        List<Break> breaks = waiting.GetOrCreateValue(__instance);
        // The part still counts as attached, so the game reports it again with every further hit.
        if (breaks.Any(b => b.Part.Index == __0.Index)) return false;
        breaks.Add(new Break { Part = __0, Velocity = __1, Place = __2 });
        if (breaks.Count == 1) __instance.StartCoroutine(BreakLater(__instance, breaks));
        return false;
    }

    private static IEnumerator BreakLater(Unit unit, List<Break> breaks)
    {
        for (int frame = 0; frame < MostFrames && (frame == 0 || HasOldBodies(unit)); frame++) yield return null;
        Break[] all = breaks.ToArray();
        breaks.Clear();
        foreach (Break b in all)
        {
            due = true;
            try { breakPart(unit, b.Part, b.Velocity, b.Place); }
            catch (Exception problem) { Debug.LogException(problem); }
            finally { due = false; }
        }
    }

    /// <summary>Whether a part that now moves with its aircraft still has the body it had on its own.</summary>
    private static bool HasOldBodies(Unit unit)
    {
        if (!(unit is Aircraft)) return false;
        foreach (UnitPart part in unit.partLookup)
        {
            if (!(part is AeroPart aero) || aero == null || !aero.HasSimplePhysics() || aero.IsDetached()) continue;
            Rigidbody body = OwnBody(aero);
            if (body != null && body != unit.rb) return true;
        }
        return false;
    }

    private static Rigidbody OwnBody(AeroPart part) => part.GetComponent<Rigidbody>();
}
