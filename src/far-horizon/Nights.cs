using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FarHorizon;

/// <summary>
/// Nights with less glow and a longer view. The game's bloom is six times as strong at night as by day. Its storm haze hides lights a few
/// kilometres away, and Dawn adds haze of its own and dims the little light that is left. Days stay as they are.
/// </summary>
internal static class Nights
{
    /// <summary>The game's bloom by day and at night: how strong it is, and how bright something must be to get any.</summary>
    internal const float DayBloom = .5f, NightBloom = 3f, DayThreshold = 1.3f, NightThreshold = .3f;

    /// <summary>How much of the storm's haze, and of Dawn's rain and overcast, is left at night.</summary>
    internal const float HazeLeft = .4f, StormLeft = .5f;

    private static Func<float> glow;
    private static Func<bool> clear;

    /// <summary>1 at night, 0 by day, and between them while the sun is less than 7 degrees below the horizon, as Dawn counts it.</summary>
    internal static float Darkness(float sunHeight)
    {
        float t = Math.Min(Math.Max((sunHeight + .12f) / .12f, 0f), 1f);
        return 1f - t * t * (3f - 2f * t);
    }

    internal static float Bloom(float share) => DayBloom + (NightBloom - DayBloom) * share;

    /// <summary>
    /// Falls late, so that markers and text, which are never brighter than 1, stay crisp up to about half the game's glow. Flames and
    /// lamps are many times brighter and keep theirs.
    /// </summary>
    internal static float Threshold(float share) => DayThreshold + (NightThreshold - DayThreshold) * share * share * share;

    /// <summary>A part that shrinks to <paramref name="left"/> of itself as night falls.</summary>
    internal static float Thinned(float value, float left, float darkness) => value * (1f - (1f - left) * darkness);

    /// <summary>What to multiply the haze's colour by so that a storm no longer darkens it at night.</summary>
    internal static float Undarken(float darkening, float darkness)
    {
        float storm = Math.Min(Math.Max(darkening, 0f), .9f);
        return (1f - storm * (1f - darkness)) / (1f - storm);
    }

    internal static void InstallGlow(Harmony harmony, Func<float> share)
    {
        glow = share;
        harmony.Patch(Method(typeof(LevelInfo), "UpdateBloom"), postfix: Hook(nameof(AfterBloom)));
    }

    internal static void InstallHaze(Harmony harmony, Func<bool> setting)
    {
        clear = setting;
        Type clouds = AccessTools.Inner(typeof(NuclearOption.Effects.VolumetricClouds.VolumetricCloudFeature), "CloudPass") ?? throw new MissingMemberException("Not found: CloudPass");
        MethodInfo density = AccessTools.DeclaredPropertyGetter(clouds, "WeatherHazeDensity") ?? throw new MissingMemberException("Not found: WeatherHazeDensity");
        MethodInfo colour = Method(typeof(LevelInfo), "GetVolumetricHazeColor");
        harmony.Patch(density, postfix: Hook(nameof(AfterDensity)));
        harmony.Patch(colour, postfix: Hook(nameof(AfterColour)));
    }

    internal static void InstallDawn(Harmony harmony, Func<bool> setting)
    {
        clear = setting;
        Type atmosphere = AccessTools.TypeByName(Haze.Dawn) ?? throw new MissingMemberException("Not found: " + Haze.Dawn);
        MethodInfo apply = Method(atmosphere, "Apply");
        foreach (string name in new[] { "rain", "shade" })
            if (!Array.Exists(apply.GetParameters(), p => p.Name == name && p.ParameterType == typeof(float)))
                throw new MissingMemberException("Not found: Apply with " + name);
        harmony.Patch(apply, prefix: Hook(nameof(BeforeDawn)));
    }

    private static MethodInfo Method(Type type, string name) => AccessTools.DeclaredMethod(type, name) ?? throw new MissingMemberException("Not found: " + name);
    private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Nights), name);

    private static float Now()
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        return level == null || level.sun == null ? 0f : Darkness(-level.sun.transform.forward.y);
    }

    // The game sets one of two fixed strengths here. Only the night's is changed, so another mod's own value stays.
    private static void AfterBloom(LevelInfo __instance)
    {
        if (__instance.bloom.intensity.value != NightBloom) return;
        __instance.bloom.intensity.value = Bloom(glow());
        __instance.bloom.threshold.value = Threshold(glow());
    }

    private static void AfterDensity(ref float __result)
    {
        if (__result > 0f && clear()) __result = Thinned(__result, HazeLeft, Now());
    }

    private static void AfterColour(NuclearOption.Effects.VolumetricClouds.VolumetricCloudWeatherState weather, ref Color __result)
    {
        if (!clear() || weather.atmosphereFogDarkening <= 0f) return;
        float lighter = Undarken(weather.atmosphereFogDarkening, Now());
        __result = new Color(__result.r * lighter, __result.g * lighter, __result.b * lighter, __result.a);
    }

    // Dawn works out its haze and how much it dims the sky's light from these two.
    private static void BeforeDawn(ref float rain, ref float shade)
    {
        if (!clear()) return;
        float darkness = Now();
        rain = Thinned(rain, StormLeft, darkness);
        shade = Thinned(shade, StormLeft, darkness);
    }
}
