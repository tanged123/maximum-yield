using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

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

    // Where the game keeps the weather it is heading for, after the mission or its "Random conditions" changed it.
    private static readonly AccessTools.FieldRef<LevelInfo, float>
        Conditions = AccessTools.FieldRefAccess<LevelInfo, float>("targetConditions"),
        CloudHeight = AccessTools.FieldRefAccess<LevelInfo, float>("targetCloudHeight"),
        SkyDelay = AccessTools.FieldRefAccess<LevelInfo, float>("conditionsChangeDelay"),
        WindSpeed = AccessTools.FieldRefAccess<LevelInfo, float>("windTargetSpeed"),
        WindHeading = AccessTools.FieldRefAccess<LevelInfo, float>("windTargetHeading"),
        WindDelay = AccessTools.FieldRefAccess<LevelInfo, float>("windChangeDelay");

    private static MethodInfo moves, seeds, captured, setSky;
    private static Sky sky;

    internal static void Install(Harmony harmony)
    {
        // Everything is looked up first, so that a changed version of the mod is left alone as a whole.
        Type manager = Find(Manager), settings = Find(Settings);
        moves = Getter(settings, "TapeMoves", typeof(ConfigEntry<bool>));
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
        ((ConfigEntry<bool>)moves.Invoke(___settings, null)).Value = false;
        var seed = (ConfigEntryBase)seeds.Invoke(___settings, null);
        seed.BoxedValue = Enum.Parse(seed.SettingType, "Mission"); // the same mission has the same sky
        sky = new Sky(Conditions(level), CloudHeight(level), Wind(level));
        Plugin.Log?.LogInfo($"The mission's weather: conditions {sky.Conditions:0.00}, clouds at {sky.CloudHeight:0} m, {level.timeOfDay:0.0} h");
    }

    private static void AfterUpdate(object __instance, ref Vector3 ___baselineWindVelocity)
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (sky == null || level == null || !(bool)captured.Invoke(__instance, null)) return;
        Follow(__instance, level, Time.deltaTime, ref ___baselineWindVelocity);
    }

    internal static void Follow(object manager, LevelInfo level, float seconds, ref Vector3 wind)
    {
        if (sky.BlowTowards(Wind(level), WindDelay(level), seconds)) wind = sky.Wind;
        if (!sky.ChangeTowards(Conditions(level), CloudHeight(level), SkyDelay(level), seconds)) return;
        setSky.Invoke(manager, new object[] { sky.Conditions, sky.CloudHeight, null, false });
        Plugin.Log?.LogInfo($"The mission changes the weather: conditions {sky.Conditions:0.00}, clouds at {sky.CloudHeight:0} m");
    }

    private static Vector3 Wind(LevelInfo level)
    {
        float heading = WindHeading(level) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)) * WindSpeed(level);
    }

    private static bool Never() => false;

    private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(ClientEffects), name);

    private static Type Find(string name) => AccessTools.TypeByName(name) ?? throw new MissingMemberException("Not found: " + name);

    private static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        AccessTools.DeclaredMethod(type, name, parameters.Length == 0 ? null : parameters) ?? throw new MissingMethodException(type.Name, name);

    private static MethodInfo Getter(Type type, string name, Type expected)
    {
        MethodInfo get = AccessTools.PropertyGetter(type, name);
        if (get == null || !expected.IsAssignableFrom(get.ReturnType)) throw new MissingMemberException(type.Name, name);
        return get;
    }
}
