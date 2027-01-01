using System;
using System.Reflection;
using HarmonyLib;

namespace FarHorizon;

/// <summary>Tells the part of a weather mod that sets the haze that the camera is never above 12 km.</summary>
internal static class Haze
{
    /// <summary>Up to this height (m) the mods leave the haze's thickness to the weather.</summary>
    internal const float ThinsFrom = 12000f;

    /// <summary>Where Client Effects &amp; Weather sets the haze.</summary>
    internal const string ClientEffects = "BoscaliSummer.Modules.Weather.Visuals.RainAtmosphere";

    /// <summary>Where Dawn sets it. Both mods come from the same source.</summary>
    internal const string Dawn = "BoscaliSummer.Features.Weather.Visuals.RainAtmosphere";

    private static Func<bool> on;

    internal static void Install(Harmony harmony, string mod, Func<bool> setting)
    {
        on = setting;
        Type atmosphere = AccessTools.TypeByName(mod) ?? throw new MissingMemberException("Not found: " + mod);
        MethodInfo apply = AccessTools.DeclaredMethod(atmosphere, "Apply");
        if (apply == null || !Array.Exists(apply.GetParameters(), p => p.Name == "height" && p.ParameterType == typeof(float)))
            throw new MissingMemberException("Not found: Apply with a height");
        harmony.Patch(apply, prefix: new HarmonyMethod(typeof(Haze), nameof(BeforeApply)));
    }

    // The mods use this height for two things: thinning the haze, and weather near the ground, which ends far below 12 km anyway.
    private static void BeforeApply(ref float height)
    {
        if (on()) height = Math.Min(height, ThinsFrom);
    }
}
