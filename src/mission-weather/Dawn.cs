using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using static MissionWeather.Lookup;

namespace MissionWeather;

/// <summary>
/// Dawn Visual Pack changes the weather every two to five minutes, from a random list that only begins with the mission's weather. It
/// also has a "weather action" in its settings (F1) that changes it in flight. These patches give Dawn the mission's weather instead
/// of its list and take the action away. How Dawn draws that weather stays its own.
/// </summary>
internal static class Dawn
{
    internal const string Id = "com.dawnvisualpack.environment";

    private const string Manager = "BoscaliSummer.Features.Weather.Runtime.WeatherManager";
    private const string Settings = "BoscaliSummer.Features.Weather.Configuration.WeatherSettings";
    private const string Rounds = "DawnVisualPack.WeatherRounds"; // the random list
    private const string GameHook = "DawnVisualPack.Unity6Weather";
    private const string Runtime = "DawnVisualPack.VisualPackRuntime";

    // Settings that change the weather itself. The mission decides that now, so they would do nothing.
    private static readonly HashSet<string> Decided = new HashSet<string>
        { "WeatherCommand", "TapeMoves", "Pace", "SeedMode", "FixedSeed", "WindVariability" };

    private static MethodInfo moves, windVaries, seeds, captured, isHost;
    private static Sky sky; // none for a guest in someone else's game: there the host's Dawn decides

    internal static void Install(Harmony harmony)
    {
        // Everything is looked up first, so that a changed version of the mod is left alone as a whole.
        Type manager = Find(Manager), settings = Find(Settings), rounds = Find(Rounds);
        moves = Getter(settings, "TapeMoves", typeof(ConfigEntry<bool>));
        seeds = Getter(settings, "SeedMode", typeof(ConfigEntryBase));
        windVaries = Getter(settings, "WindVariability", typeof(ConfigEntry<float>));
        captured = Getter(manager, "IsCaptured", typeof(bool));
        isHost = Getter(manager, "CanCommand", typeof(bool));
        MethodInfo start = Method(manager, "CaptureBaseline"), update = Method(manager, "Update");
        MethodInfo level = Method(rounds, "Target"), cloudBase = Getter(rounds, "Base", typeof(float));
        MethodInfo ownWeather = Method(Find(GameHook), "OwnWeather"), action = Method(Find(Runtime), "ApplyWeatherCommand");

        harmony.Patch(start, prefix: Mine(nameof(BeforeStart)));
        harmony.Patch(update, postfix: Mine(nameof(AfterUpdate)));
        harmony.Patch(level, prefix: Mine(nameof(MissionConditions)));
        harmony.Patch(cloudBase, prefix: Mine(nameof(MissionCloudHeight)));
        harmony.Patch(ownWeather, prefix: Mine(nameof(Never))); // Dawn asks here whether to skip the game's own changes of weather
        harmony.Patch(action, prefix: Mine(nameof(Never)));
    }

    /// <summary>Takes the settings that do nothing any more out of the settings window (F1).</summary>
    internal static void HideSettings(ConfigFile dawn)
    {
        foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> setting in dawn)
        {
            if (setting.Key.Section != "Weather" || !Decided.Contains(setting.Key.Key)) continue;
            foreach (object tag in setting.Value.Description.Tags)
                AccessTools.Field(tag.GetType(), "Browsable")?.SetValue(tag, false);
        }
    }

    // Once per mission, before the mod makes its sky from the mission's weather.
    private static void BeforeStart(object __instance, LevelInfo level, object ___settings)
    {
        sky = null;
        if (!(bool)isHost.Invoke(__instance, null)) return;
        Mission.Hold(___settings, moves, windVaries, seeds);
        sky = Mission.Start(level);
    }

    private static void AfterUpdate(object __instance, ref Vector3 ___baselineWindVelocity)
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (sky == null || level == null || !(bool)captured.Invoke(__instance, null)) return;
        Follow(level, Time.deltaTime, ref ___baselineWindVelocity);
    }

    internal static void Follow(LevelInfo level, float seconds, ref Vector3 wind)
    {
        if (Mission.BlowTowards(sky, level, seconds)) wind = sky.Wind;
        Mission.ChangeTowards(sky, level, seconds); // Dawn asks for the new values by itself, once a second
    }

    // Dawn's own scale is the game's: from 0, clear, through 0.63, where its rain begins, to 1, a thunderstorm.
    private static bool MissionConditions(ref float __result)
    {
        if (sky == null) return true;
        __result = Mathf.Clamp01(sky.Conditions);
        return false;
    }

    private static bool MissionCloudHeight(ref float __result)
    {
        if (sky == null) return true;
        __result = sky.CloudHeight;
        return false;
    }

    private static bool Never() => false;

    private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(Dawn), name);
}
