using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using static MissionWeather.Lookup;

namespace MissionWeather;

/// <summary>
/// Client Effects &amp; Weather reads the mission's weather once, then moves other weather across the map, with a new random sky at
/// every start. It also has a panel on the map and a window that change the weather and the clock in flight. These patches keep the
/// sky that the mission asks for, let it change only when the mission changes it, and close the panel and the window.
/// The mod's rain, clouds, sounds and other effects stay.
/// </summary>
internal static class ClientEffects
{
    internal const string Id = "aaron.boscali.weather-unified";

    private const string Manager = "BoscaliSummer.Modules.Weather.Runtime.WeatherManager";
    private const string MapPanel = "BoscaliSummer.Modules.Weather.Presentation.MetOfficeMfdLauncher";
    private const string Settings = "BoscaliSummer.Modules.Weather.Configuration.WeatherSettings";

    private static MethodInfo moves, windVaries, seeds, captured, setSky;
    private static Sky sky;

    internal static void Install(Harmony harmony)
    {
        // Everything is looked up first, so that a changed version of the mod is left alone as a whole.
        Type manager = Find(Manager), settings = Find(Settings);
        moves = Getter(settings, "TapeMoves", typeof(ConfigEntry<bool>));
        windVaries = Getter(settings, "WindVariability", typeof(ConfigEntry<float>));
        seeds = Getter(settings, "SeedMode", typeof(ConfigEntryBase));
        captured = Getter(manager, "IsCaptured", typeof(bool));
        setSky = Method(manager, "SetManualOverride", typeof(float), typeof(float), typeof(float?), typeof(bool));
        MethodInfo start = Method(manager, "CaptureBaseline"), update = Method(manager, "Update"), window = Method(manager, "ToggleConsole");
        MethodInfo panel = Method(Find(MapPanel), "Update");

        harmony.Patch(start, prefix: Mine(nameof(BeforeStart)));
        harmony.Patch(update, postfix: Mine(nameof(AfterUpdate)));
        harmony.Patch(window, prefix: Mine(nameof(Never)));
        harmony.Patch(panel, prefix: Mine(nameof(Never))); // this is where it adds its button to the map
    }

    // Once per mission, before the mod makes its sky from the mission's weather.
    private static void BeforeStart(LevelInfo level, object ___settings)
    {
        Mission.Hold(___settings, moves, windVaries, seeds);
        sky = Mission.Start(level);
    }

    private static void AfterUpdate(object __instance, ref Vector3 ___baselineWindVelocity)
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (sky == null || level == null || !(bool)captured.Invoke(__instance, null)) return;
        Follow(__instance, level, Time.deltaTime, ref ___baselineWindVelocity);
    }

    internal static void Follow(object manager, LevelInfo level, float seconds, ref Vector3 wind)
    {
        if (Mission.BlowTowards(sky, level, seconds)) wind = sky.Wind;
        if (Mission.ChangeTowards(sky, level, seconds))
            setSky.Invoke(manager, new object[] { sky.Conditions, sky.CloudHeight, null, false });
    }

    private static bool Never() => false;

    private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(ClientEffects), name);
}
