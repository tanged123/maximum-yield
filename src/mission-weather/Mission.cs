using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace MissionWeather;

/// <summary>
/// The weather that the running mission asks for. The game keeps it apart from the weather of the moment, which the weather mods
/// overwrite, and changes it when the mission does or when its "Random conditions" and "Random direction" do.
/// </summary>
internal static class Mission
{
    private static readonly AccessTools.FieldRef<LevelInfo, float>
        Conditions = AccessTools.FieldRefAccess<LevelInfo, float>("targetConditions"),
        CloudHeight = AccessTools.FieldRefAccess<LevelInfo, float>("targetCloudHeight"),
        SkyDelay = AccessTools.FieldRefAccess<LevelInfo, float>("conditionsChangeDelay"),
        WindSpeed = AccessTools.FieldRefAccess<LevelInfo, float>("windTargetSpeed"),
        WindHeading = AccessTools.FieldRefAccess<LevelInfo, float>("windTargetHeading"),
        WindDelay = AccessTools.FieldRefAccess<LevelInfo, float>("windChangeDelay");

    /// <summary>The sky at the start of a mission.</summary>
    internal static Sky Start(LevelInfo level)
    {
        var sky = new Sky(Conditions(level), CloudHeight(level), Wind(level));
        Plugin.Log?.LogInfo($"The mission's weather: conditions {sky.Conditions:0.00}, clouds at {sky.CloudHeight:0} m, {level.timeOfDay:0.0} h");
        return sky;
    }

    /// <summary>True when the sky took a step towards what the mission wants now.</summary>
    internal static bool ChangeTowards(Sky sky, LevelInfo level, float seconds)
    {
        if (!sky.ChangeTowards(Conditions(level), CloudHeight(level), SkyDelay(level), seconds)) return false;
        Plugin.Log?.LogInfo($"The mission changes the weather: conditions {sky.Conditions:0.00}, clouds at {sky.CloudHeight:0} m");
        return true;
    }

    /// <summary>True when the wind changed.</summary>
    internal static bool BlowTowards(Sky sky, LevelInfo level, float seconds) => sky.BlowTowards(Wind(level), WindDelay(level), seconds);

    /// <summary>
    /// Both weather mods grew from the same one and share three settings: whether weather moves across the map, whether the clouds
    /// make the wind stronger or weaker, and where the sky's random shape comes from. Held, sky and wind stay as the mission has
    /// them, and the same mission has the same sky every time.
    /// </summary>
    internal static void Hold(object settings, MethodInfo moves, MethodInfo windVaries, MethodInfo seeds)
    {
        ((ConfigEntry<bool>)moves.Invoke(settings, null)).Value = false;
        ((ConfigEntry<float>)windVaries.Invoke(settings, null)).Value = 0f;
        var seed = (ConfigEntryBase)seeds.Invoke(settings, null);
        seed.BoxedValue = Enum.Parse(seed.SettingType, "Mission");
    }

    private static Vector3 Wind(LevelInfo level)
    {
        float heading = WindHeading(level) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)) * WindSpeed(level);
    }
}
