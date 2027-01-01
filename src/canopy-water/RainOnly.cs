using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CanopyWater;

/// <summary>
/// Reduces Better Weather to the water on the canopy and the aircraft. Its controller does one job per method, so the jobs that
/// belong to Dawn are skipped, and the one method that says how hard it rains is answered by somebody else.
/// </summary>
internal sealed class RainOnly
{
    /// <summary>Lightning, rain sounds and thinner cloud haze.</summary>
    internal static readonly string[] Skipped = { "Flash", "Listen", "KeepHaze" };

    internal delegate void RainSource(out float rain, out float mist);

    /// <summary>How hard it rains and how dense the cloud is, both from 0 to 1.</summary>
    internal static RainSource Rain = None;

    /// <summary>How much of Better Weather's halo around lights in the rain is left. In full, an afterburner at night fills the view.</summary>
    internal const float GlowLeft = .35f;

    private readonly BaseUnityPlugin mod;
    private readonly Harmony patches;
    private readonly FieldInfo sky;
    private readonly MethodInfo[] skipped;
    private readonly MethodInfo weather, falling, wetWorld, hull;

    // Parts of Better Weather's controller. Their types are private to it.
    private static AccessTools.FieldRef<object, object> drops, shafts;
    private static AccessTools.FieldRef<object, object> glow;
    private static AccessTools.FieldRef<object, float> glowing;
    private static AccessTools.FieldRef<object, bool> plainStreaks, shaftsShown;
    private static AccessTools.FieldRef<object, Vector4[]> streaks;

    internal RainOnly(BaseUnityPlugin mod)
    {
        this.mod = mod;
        Type controller = mod.GetType().Assembly.GetType("CanopyRain.RainController", true);
        patches = (Harmony)Field(mod.GetType(), "harmony").GetValue(mod) ?? throw new InvalidOperationException("Better Weather didn't start");
        sky = Field(mod.GetType(), "sky");
        skipped = Array.ConvertAll(Skipped, name => Method(controller, name));
        weather = Method(controller, "Weather");
        ParameterInfo[] asks = weather.GetParameters();
        if (asks.Length != 3 || asks[1].Name != "rain" || asks[2].Name != "mist") throw new MissingMethodException("Better Weather asks for its rain in another way");

        falling = Method(controller, "UpdateFallingRain");
        wetWorld = Method(controller, "UpdateWetWorld");
        hull = Method(controller, "SkinOf");
        if (hull.ReturnType != typeof(List<Renderer>) || Field(controller, "turning").FieldType != typeof(List<Renderer>))
            throw new MissingMethodException("Better Weather lists the parts of an aircraft in another way");
        drops = Part<object>(controller, "world");
        shafts = Part<object>(controller, "shafts");
        glow = Part<object>(controller, "glow");
        glowing = Part<float>(Field(controller, "glow").FieldType, "Haze");
        plainStreaks = Part<bool>(Field(controller, "world").FieldType, "Flat");
        streaks = Part<Vector4[]>(Field(controller, "world").FieldType, "Streaks");
        shaftsShown = Part<bool>(Field(controller, "shafts").FieldType, "Any");
    }

    private static AccessTools.FieldRef<object, T> Part<T>(Type type, string name) => AccessTools.FieldRefAccess<object, T>(Field(type, name));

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
        var skip = new HarmonyMethod(typeof(RainOnly), nameof(Skip));
        foreach (MethodInfo job in skipped) harmony.Patch(job, skip);
        harmony.Patch(weather, new HarmonyMethod(typeof(RainOnly), nameof(Answer)));
        harmony.Patch(falling, postfix: new HarmonyMethod(typeof(RainOnly), nameof(NoDropsInTheAir)));
        harmony.Patch(wetWorld, postfix: new HarmonyMethod(typeof(RainOnly), nameof(NoShaftsLessGlow)));
        harmony.Patch(hull, postfix: new HarmonyMethod(typeof(RainOnly), nameof(OnlyWhatIsSeen)));
    }

    /// <summary>Better Weather cleans up after itself when its plugin is destroyed.</summary>
    internal static void SwitchOff(BaseUnityPlugin mod) => UnityEngine.Object.Destroy(mod);

    private static bool Skip() => false;

    private static bool Answer(out float rain, out float mist)
    {
        Rain(out rain, out mist);
        return false;
    }

    /// <summary>
    /// The same step moves the falling drops and the water that runs off aircraft and roofs. Dawn draws the falling rain, so
    /// Better Weather is left with no drops to draw. Its plain streaks are chosen because its round drops copy the whole
    /// picture first, even when there are none.
    /// </summary>
    private static void NoDropsInTheAir(object __instance)
    {
        object falling = drops(__instance);
        plainStreaks(falling) = true;
        Array.Clear(streaks(falling), 0, streaks(falling).Length);
    }

    /// <summary>
    /// Curtains of rain below the clouds follow the game's own clouds, which Dawn replaces. The halos are worked out anew every time,
    /// so they can be made smaller here.
    /// </summary>
    private static void NoShaftsLessGlow(object __instance)
    {
        shaftsShown(shafts(__instance)) = false;
        glowing(glow(__instance)) *= GlowLeft;
    }

    /// <summary>
    /// Better Weather traces the outline of an aircraft to find the edges that drip. Our own new models hide the old ones with
    /// forceRenderingOff, which it doesn't look at: water would drip from a shape nobody sees.
    /// </summary>
    private static void OnlyWhatIsSeen(List<Renderer> __result, List<Renderer> ___turning)
    {
        __result.RemoveAll(hidden);
        ___turning.RemoveAll(hidden);
    }

    private static readonly Predicate<Renderer> hidden = part => part.forceRenderingOff;

    private static void None(out float rain, out float mist) => rain = mist = 0f;

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);
    internal static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
}
