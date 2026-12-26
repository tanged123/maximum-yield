using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// Sets spring, damping and steering lock of the Courier's and Bastion's wheels before each physics step, by
/// <see cref="GearRules"/>. The game and the mod then calculate with them as usual.
/// </summary>
internal static class Gear
{
    /// <summary>A wheel's own values, as the mod's author set them.</summary>
    private sealed class Wheel
    {
        internal bool Ours;
        internal float Spring, Damping, Lock;
    }

    private static readonly ConditionalWeakTable<LandingGear, Wheel> Wheels = new ConditionalWeakTable<LandingGear, Wheel>();

    /// <summary>Returns what went wrong, or null.</summary>
    internal static string Install(Harmony harmony)
    {
        MethodInfo step = AccessTools.DeclaredMethod(typeof(LandingGear), "FixedUpdate");
        if (step == null) return "the game's landing gear has changed";
        foreach (string field in new[] { "aircraft", "springRate", "dampingRate", "steeringLock", "steering", "compressionDistance", "maxCompression" })
            if (AccessTools.DeclaredField(typeof(LandingGear), field) == null) return $"the game's landing gear has no {field}";
        harmony.Patch(step, prefix: new HarmonyMethod(typeof(Gear), nameof(BeforeStep)));
        return null;
    }

    private static void BeforeStep(LandingGear __instance, Aircraft ___aircraft, bool ___steering, float ___compressionDistance, float ___maxCompression,
        ref float ___springRate, ref float ___dampingRate, ref float ___steeringLock)
    {
        if (!Wheels.TryGetValue(__instance, out Wheel own))
        {
            string key = ___aircraft != null && ___aircraft.definition != null ? ___aircraft.definition.jsonKey : null;
            own = new Wheel
            {
                Ours = key == Plugin.CourierKey || key == Plugin.BastionKey,
                Spring = ___springRate, Damping = ___dampingRate, Lock = ___steeringLock,
            };
            Wheels.Add(__instance, own);
        }
        if (!own.Ours) return;
        // The compression is that of the step before, a fiftieth of a second old.
        float stiffness = Plugin.StrongerGear.Value ? GearRules.Stiffness(___compressionDistance, ___maxCompression) : 1f;
        ___springRate = own.Spring * stiffness;
        ___dampingRate = own.Damping * Mathf.Sqrt(stiffness);
        if (___steering)
            ___steeringLock = Plugin.GentlerSteering.Value ? GearRules.SteeringLimit(own.Lock, ___aircraft.speed, GearRules.Wheelbase) : own.Lock;
    }
}
