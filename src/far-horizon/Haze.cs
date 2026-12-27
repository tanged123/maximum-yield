using System;
using System.Reflection;
using HarmonyLib;

namespace FarHorizon;

/// <summary>Tells the part of Client Effects &amp; Weather that sets the haze that the camera is never above 12 km.</summary>
internal static class Haze
{
    /// <summary>Up to this height (m) the mod leaves the haze's thickness to the weather.</summary>
    internal const float ThinsFrom = 12000f;

    private const string Atmosphere = "BoscaliSummer.Modules.Weather.Visuals.RainAtmosphere";

    private static Func<bool> on;

    internal static void Install(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        Type atmosphere = AccessTools.TypeByName(Atmosphere) ?? throw new MissingMemberException("Not found: " + Atmosphere);
        MethodInfo apply = AccessTools.DeclaredMethod(atmosphere, "Apply");
        if (apply == null || !Array.Exists(apply.GetParameters(), p => p.Name == "height" && p.ParameterType == typeof(float)))
            throw new MissingMemberException("Not found: Apply with a height");
        harmony.Patch(apply, prefix: new HarmonyMethod(typeof(Haze), nameof(BeforeApply)));
    }

    // The mod uses this height for two things: thinning the haze, and storm fog, which ends far below 12 km anyway.
    private static void BeforeApply(ref float height)
    {
        if (on()) height = Math.Min(height, ThinsFrom);
    }
}
