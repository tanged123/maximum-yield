using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CanopyWater;

/// <summary>
/// Reduces Better Weather to the water on the canopy. Its controller does one job per method, so the other jobs are skipped,
/// and the one method that says how hard it rains is answered by somebody else.
/// </summary>
internal sealed class GlassOnly
{
    /// <summary>Lightning, rain sounds, falling drops, thinner cloud haze, and wet hulls with rain shafts and lamp glow.</summary>
    internal static readonly string[] Skipped = { "Flash", "Listen", "UpdateFallingRain", "KeepHaze", "UpdateWetWorld" };

    internal delegate void RainSource(out float rain, out float mist);

    /// <summary>How hard it rains and how dense the cloud is, both from 0 to 1.</summary>
    internal static RainSource Rain = None;

    private readonly BaseUnityPlugin mod;
    private readonly Harmony patches;
    private readonly FieldInfo sky;
    private readonly MethodInfo[] skipped;
    private readonly MethodInfo weather;

    internal GlassOnly(BaseUnityPlugin mod)
    {
        this.mod = mod;
        Type controller = mod.GetType().Assembly.GetType("CanopyRain.RainController", true);
        patches = (Harmony)Field(mod.GetType(), "harmony").GetValue(mod) ?? throw new InvalidOperationException("Better Weather didn't start");
        sky = Field(mod.GetType(), "sky");
        skipped = Array.ConvertAll(Skipped, name => Method(controller, name));
        weather = Method(controller, "Weather");
        ParameterInfo[] asks = weather.GetParameters();
        if (asks.Length != 3 || asks[1].Name != "rain" || asks[2].Name != "mist") throw new MissingMethodException("Better Weather asks for its rain in another way");
    }

    /// <summary>
    /// Takes back what Better Weather changed in the game when it started: clouds, cloud shadows, fog and lightning. Its
    /// part that moves the storms puts everything back by itself when it is destroyed.
    /// </summary>
    internal void TakeSkyAway()
    {
        patches.UnpatchSelf();
        if (sky.GetValue(mod) is UnityEngine.Object moving && moving) UnityEngine.Object.DestroyImmediate(moving);
    }

    internal void Install(Harmony harmony)
    {
        var skip = new HarmonyMethod(typeof(GlassOnly), nameof(Skip));
        foreach (MethodInfo job in skipped) harmony.Patch(job, skip);
        harmony.Patch(weather, new HarmonyMethod(typeof(GlassOnly), nameof(Answer)));
    }

    /// <summary>Better Weather cleans up after itself when its plugin is destroyed.</summary>
    internal static void SwitchOff(BaseUnityPlugin mod) => UnityEngine.Object.Destroy(mod);

    private static bool Skip() => false;

    private static bool Answer(out float rain, out float mist)
    {
        Rain(out rain, out mist);
        return false;
    }

    private static void None(out float rain, out float mist) => rain = mist = 0f;

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);
    internal static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
}
