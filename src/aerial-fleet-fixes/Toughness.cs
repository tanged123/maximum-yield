using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AerialFleetFixes;

/// <summary>
/// An escort is lost when its hull or one wing section reaches zero, and two things made that quick: one missile costs such a section 7 to 16 of
/// its 100 hit points, and every launcher, gun or engine that blows up takes another 15 to 45 from the section it sits on. Five of the eight
/// launchers on the back of Gyges were enough.
/// So hits on the sections and blasts inside them both count less. Weapons and radar are as easy to shoot off as before.
/// </summary>
internal static class Toughness
{
    internal const float Default = 4f;

    /// <summary>
    /// Blast tolerance of an engine bank, 6 and 1.5 in the mod. Each escort has only two banks, and a small missile destroyed one. Now each takes
    /// about 25 of them, like one of the Aigaion's eight engines. It grows with the setting.
    /// </summary>
    private const float EngineBlast = 150f;

    private static float times;

    internal static void Install(Harmony harmony, Assembly mod, float toughness)
    {
        times = toughness;
        if (times <= 1f) return;
        const string modules = "AerialFleetEscorts.EscortModules";
        // Found first, so that a missing one leaves the ships as they were.
        MethodInfo hull = Find(mod, modules, "EscortHullArmor"), inside = Find(mod, modules, "EscortSubsystemArmor"),
            cookoff = Find(mod, "AerialFleetEscorts.EscortDetonations", "ApplyControlledInternalDamage");
        harmony.Patch(hull, postfix: new HarmonyMethod(typeof(Toughness), nameof(AfterHull)));
        harmony.Patch(inside, postfix: new HarmonyMethod(typeof(Toughness), nameof(AfterSubsystem)));
        harmony.Patch(cookoff, prefix: new HarmonyMethod(typeof(Toughness), nameof(BeforeCookoff)));
    }

    private static MethodInfo Find(Assembly mod, string type, string name) =>
        AccessTools.DeclaredMethod(mod.GetType(type, throwOnError: true), name) ?? throw new MissingMethodException(type, name);

    // The mod makes a new ArmorProperties for each part, so these change only that part.
    private static void AfterHull(ArmorProperties __result) => Strengthen(__result, times);

    private static void AfterSubsystem(ArmorProperties __result, bool isEngine)
    {
        if (isEngine) Strengthen(__result, Mathf.Max(1f, EngineBlast * times / Default / __result.blastTolerance));
    }

    /// <summary>The mod takes this many hit points off a section, whatever its armour.</summary>
    private static void BeforeCookoff(ref float targetHpLoss) => targetHpLoss /= times;

    private static void Strengthen(ArmorProperties armour, float by)
    {
        armour.pierceTolerance *= by;
        armour.blastTolerance *= by;
        armour.fireTolerance *= by;
    }
}
