using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CanopyWater;

/// <summary>Reads the rain at the camera from Dawn, and stops Dawn from drawing its own drops on the canopy.</summary>
internal sealed class DawnRain
{
    private readonly MethodInfo water, draw, wetness;
    private readonly Func<object> live;
    private readonly AccessTools.FieldRef<object, float> rain, cloud, snow;

    internal DawnRain(Assembly[] loaded)
    {
        // Dawn carries its weather inside its own file and loads it when it starts.
        Assembly core = loaded.FirstOrDefault(a => a.GetName().Name == "DawnVisualPack.Core") ?? throw new DllNotFoundException("DawnVisualPack.Core");
        const string weather = "BoscaliSummer.Features.Weather.";
        Type manager = core.GetType(weather + "Runtime.WeatherManager", true), glass = core.GetType(weather + "Visuals.CanopyShaderDressing", true);
        live = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>),
            AccessTools.PropertyGetter(manager, "Live") ?? throw new MissingMemberException(manager.FullName, "Live"));
        rain = Number(manager, "viewPrecipitation");
        cloud = Number(manager, "viewCondensation");
        snow = Number(manager, "viewSnow");
        water = GlassOnly.Method(glass, "UpdateSim");
        draw = GlassOnly.Method(glass, "Draw");
        wetness = GlassOnly.Method(core.GetType(weather + "Domain.CanopyShaderParams", true), "Wetness");
        if (draw.ReturnType != typeof(bool) || wetness.ReturnType != typeof(float)) throw new MissingMethodException("Dawn draws its canopy rain in another way");
    }

    private static AccessTools.FieldRef<object, float> Number(Type type, string name) => AccessTools.FieldRefAccess<object, float>(GlassOnly.Field(type, name));

    /// <summary>
    /// Dawn has already taken roofs and the height of the clouds into account. Its snow melts into no drops here. Outside a
    /// mission, and with Dawn switched off in its settings, it is dry.
    /// </summary>
    internal void AtTheCamera(out float falling, out float mist)
    {
        falling = mist = 0f;
        object manager = live();
        if (manager == null) return;
        falling = Mathf.Clamp01(rain(manager) * (1f - Mathf.Clamp01(snow(manager))));
        mist = Mathf.Clamp01(cloud(manager));
    }

    internal void Install(Harmony harmony)
    {
        harmony.Patch(water, new HarmonyMethod(typeof(DawnRain), nameof(Skip)));
        harmony.Patch(draw, new HarmonyMethod(typeof(DawnRain), nameof(NothingDrawn)));
        // Without its drops on the glass Dawn would fall back to simpler ones. Dry glass has neither.
        harmony.Patch(wetness, new HarmonyMethod(typeof(DawnRain), nameof(Dry)));
    }

    private static bool Skip() => false;

    private static bool NothingDrawn(out bool __result) => __result = false;

    private static bool Dry(out float __result)
    {
        __result = 0f;
        return false;
    }
}
