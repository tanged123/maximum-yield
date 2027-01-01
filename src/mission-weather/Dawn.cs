using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using static MissionWeather.Lookup;

namespace MissionWeather;

/// <summary>
/// Dawn Visual Pack (from 0.3.0) reads the mission's weather once, rounds it to one of five kinds, and with "Random conditions" goes
/// on with a random list of its own. It also has a "weather action" in its settings (F1) that changes it in flight. These patches keep
/// Dawn at the mission's weather, as fine as the mission has it, follow the mission's changes, and take the action away. How Dawn draws
/// that weather stays its own.
/// </summary>
internal static class Dawn
{
    internal const string Id = "com.dawnvisualpack.environment";

    private const string Manager = "BoscaliSummer.Features.Weather.Runtime.WeatherManager";
    private const string Settings = "BoscaliSummer.Features.Weather.Configuration.WeatherSettings";
    private const string Rounds = "DawnVisualPack.WeatherRounds"; // the list
    private const string Start = "DawnVisualPack.MissionWind"; // tells the list what the mission wants
    private const string GameHook = "DawnVisualPack.Unity6Weather";
    private const string Runtime = "DawnVisualPack.VisualPackRuntime";

    // Settings that change the weather itself. The mission decides that now, so they would do nothing.
    private static readonly HashSet<string> Decided = new HashSet<string>
        { "WeatherCommand", "TapeMoves", "Pace", "SeedMode", "FixedSeed", "WindVariability" };

    private static MethodInfo moves, windVaries, seeds, captured, isHost;
    private static ConstructorInfo wish;
    private static FieldInfo wishes, strength, coverage;
    private static Func<float, float> cover;
    private static Sky sky; // none for a guest in someone else's game: there the host's Dawn decides
    private static float speed, turbulence; // the wind that Dawn was told last, and the mission's turbulence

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
        MethodInfo told = Method(Find(Start), "Configure");
        Type mission = Find(Rounds + "+Mission");
        wishes = Field(rounds, "Settings", mission);
        strength = Field(mission, "Strength", typeof(float));
        coverage = Field(mission, "Coverage", typeof(float));
        var numbers = new[] { typeof(float), typeof(float), typeof(float), typeof(float), typeof(float) };
        wish = AccessTools.DeclaredConstructor(mission, numbers) ?? throw new MissingMethodException(mission.Name, ".ctor");
        if (string.Join(" ", wish.GetParameters().Select(p => p.Name)) != "random conditions height speed turbulence") throw new MissingMethodException(mission.Name, ".ctor");
        cover = AccessTools.MethodDelegate<Func<float, float>>(Method(rounds, "Cover", typeof(float)));
        MethodInfo ownWeather = Method(Find(GameHook), "OwnWeather"), action = Method(Find(Runtime), "ApplyWeatherCommand");

        HarmonyMethod first = Mine(nameof(BeforeStart));
        first.priority = Priority.First; // Dawn asks for the mission's weather in a prefix of its own
        harmony.Patch(start, prefix: first);
        harmony.Patch(update, postfix: Mine(nameof(AfterUpdate)));
        harmony.Patch(told, postfix: Mine(nameof(Tell)));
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
        turbulence = level.windTurbulence;
    }

    private static void AfterUpdate(object __instance, ref Vector3 ___baselineWindVelocity)
    {
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (sky == null || level == null || !(bool)captured.Invoke(__instance, null)) return;
        Follow(level, Time.deltaTime, ref ___baselineWindVelocity);
    }

    internal static void Follow(LevelInfo level, float seconds, ref Vector3 wind)
    {
        bool blows = Mission.BlowTowards(sky, level, seconds), changes = Mission.ChangeTowards(sky, level, seconds);
        if (blows) wind = sky.Wind;
        // Dawn works its list out anew each time, so a wind that is still changing is told in steps.
        float off = Mathf.Abs(sky.Wind.magnitude - speed);
        if (changes || off >= 0.1f || (!blows && off > 0f)) Tell();
    }

    /// <summary>
    /// Gives Dawn the weather as a mission that never changes. Dawn itself would allow five kinds of weather. Its scale is the game's:
    /// from 0, clear, through 0.63, where its rain begins, to 1, a thunderstorm.
    /// </summary>
    private static void Tell()
    {
        if (sky == null) return;
        speed = sky.Wind.magnitude;
        float conditions = Mathf.Clamp01(sky.Conditions);
        object wanted = wish.Invoke(new object[] { 0f, conditions, sky.CloudHeight, speed, turbulence });
        strength.SetValue(wanted, conditions);
        coverage.SetValue(wanted, cover(conditions));
        wishes.SetValue(null, wanted);
    }

    private static bool Never() => false;

    private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(Dawn), name);
}
