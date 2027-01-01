// The same for Dawn Visual Pack: its own weather code runs here, with the plugin's hooks, and has to give back the mission's weather.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MissionWeather;
using UnityEngine;

internal static class DawnCheck
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static bool host = true;
    private static Type keyType, fieldType, nativeType;

    private static bool Host(ref bool __result) { __result = host; return false; }
    private static bool Instead() => false;
    private static HarmonyMethod Mine(string name, int priority = Priority.Normal) => new HarmonyMethod(typeof(DawnCheck), name) { priority = priority };

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Run(string mods)
    {
        bool refused = false;
        try { Dawn.Install(new Harmony("check.nodawn")); }
        catch (MissingMemberException) { refused = true; }
        Check.That(refused, "Dawn: without it the plugin stops, with a reason");

        // As the mod starts: it unpacks its weather code from its own file, then hooks itself and the game.
        Assembly pack = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "DawnVisualPack.dll")));
        var core = (Assembly)AccessTools.Method(pack.GetType("DawnVisualPack.EmbeddedCore"), "Initialize").Invoke(null, null);
        Type managerType = core.GetType("BoscaliSummer.Features.Weather.Runtime.WeatherManager");
        Type settingsType = core.GetType("BoscaliSummer.Features.Weather.Configuration.WeatherSettings");
        keyType = core.GetType("BoscaliSummer.Features.Weather.Domain.WeatherKey");
        fieldType = core.GetType("BoscaliSummer.Features.Weather.Domain.WeatherField");
        nativeType = core.GetType("BoscaliSummer.Features.Weather.Domain.NativeWeather");
        Dawn.Install(new Harmony("check.dawn"));
        Check.That(true, "Dawn: every hook fits this version");
        Type gameHook = pack.GetType("DawnVisualPack.Unity6Weather");
        AccessTools.Method(gameHook, "Install").Invoke(Check.Blank(gameHook), new object[] { new ManualLogSource("dawn") });
        string itself = "com.dawnvisualpack.environment.unity6weather";
        Check.That(Harmony.GetPatchInfo(AccessTools.Method(typeof(LevelInfo), "UpdateSimulation")).Transpilers.Any(p => p.owner == itself)
            && Harmony.GetPatchInfo(AccessTools.Method(fieldType, "Sample")).Prefixes.Any(p => p.owner == itself), "its own hooks are in as well");
        Check.That(!(bool)AccessTools.Method(gameHook, "OwnWeather").Invoke(null, new object[] { null }), "the game goes on changing its weather");

        var last = new Harmony("check.dawn.last");
        last.Patch(AccessTools.Method(core.GetType("BoscaliSummer.Core.Game.GameAccess"), "IsServer"), prefix: Mine(nameof(Host)));
        MethodInfo start = AccessTools.DeclaredMethod(managerType, "CaptureBaseline");
        last.Patch(start, prefix: Mine(nameof(Instead), Priority.Last));
        MethodInfo action = AccessTools.Method(pack.GetType("DawnVisualPack.VisualPackRuntime"), "ApplyWeatherCommand");
        object storm = Enum.ToObject(action.GetParameters()[0].ParameterType, 8);
        Check.That(Check.Silent(() => action.Invoke(Check.Blank(action.DeclaringType), new[] { storm })), "its weather action does nothing");

        string file = Path.GetTempFileName();
        object settings = Activator.CreateInstance(settingsType, Any, null, new object[] { new ConfigFile(file, false) }, null);
        Func<string, object> value = name => ((ConfigEntryBase)AccessTools.Property(settingsType, name).GetValue(settings)).BoxedValue;
        ((ConfigEntry<bool>)AccessTools.Property(settingsType, "TapeMoves").GetValue(settings)).Value = true; // Dawn's own default
        object manager = Check.Blank(managerType);
        AccessTools.Field(managerType, "settings").SetValue(manager, settings);

        var level = (LevelInfo)Check.Blank(typeof(LevelInfo));
        Action<string, float> set = (name, v) => AccessTools.Field(typeof(LevelInfo), name).SetValue(level, v);
        set("conditionsChangeDelay", 300f); set("windChangeDelay", 300f); set("windTargetSpeed", 12f); set("windTargetHeading", 90f);
        Action<float, float> mission = (conditions, height) =>
        {
            set("targetConditions", conditions); set("targetCloudHeight", height);
            start.Invoke(manager, new object[] { level, 0f });
        };

        host = false;
        mission(0.95f, 1500f);
        Check.That((bool)value("TapeMoves") && Rain(At(0f, true)) < 0.1f, "a guest in someone else's game gets the host's weather");
        float[] own = Enumerable.Range(0, 60).Select(i => Cover(At(i * 120f, true))).ToArray();
        Check.That(own.Max() - own.Min() > 0.3f, $"by itself Dawn changes the sky: cover {own.Min():0.00} to {own.Max():0.00} in two hours");

        host = true;
        mission(0.1f, 2800f);
        Check.That(!(bool)value("TapeMoves") && value("SeedMode").ToString() == "Mission", "now the sky stays, and belongs to the mission");
        object first = At(0f, true), later = At(7000f, true);
        Check.That(Cover(first) == Cover(later) && Rain(later) == 0f, $"a clear mission stays clear and dry (cover {Cover(later):0.00})");
        Check.That(Mathf.Abs(Get(later, "NativeDeck") - 2800f) < 1f, "its clouds hang where the mission has them");
        foreach (float conditions in new[] { 0.3f, 0.5f, 0.7f, 0.95f })
        {
            mission(conditions, 1500f);
            object point = At(3000f, false);
            Console.WriteLine($"      conditions {conditions:0.00}: cover {Cover(point):0.00}, rain {Rain(point):0.00}, lightning {Get(point, "LightningRate"):0.00}");
        }
        float[] covers = new[] { 0.3f, 0.35f, 0.4f, 0.45f, 0.5f }.Select(c => { mission(c, 1500f); return Cover(At(0f, false)); }).ToArray();
        Check.That(Enumerable.Range(1, 4).All(i => covers[i] > covers[i - 1] + 0.01f), "more clouds with each step of conditions, not five kinds of weather");
        mission(0.95f, 1500f);
        Check.That(Rain(At(0f, false)) > 10f && Get(At(0f, false), "LightningRate") > 0f, "a mission with a storm starts in one");

        // "Before the Storm" in short: fair weather that the mission turns into a storm.
        mission(0.1f, 2800f);
        set("targetConditions", 0.95f); set("targetCloudHeight", 1500f); set("windTargetSpeed", 18f);
        var wind = new Vector3(12f, 0f, 0f);
        for (int i = 0; i < 1500; i++) Dawn.Follow(level, 1f, ref wind);
        Check.That(Rain(At(1500f, false)) > 10f && Mathf.Abs(Get(At(1500f, false), "NativeDeck") - 1500f) < 1f, "a storm that the mission brings arrives");
        Check.That(Mathf.Abs(wind.x - 18f) < 0.01f, "and so does its wind");
        object told = AccessTools.Field(pack.GetType("DawnVisualPack.WeatherRounds"), "Settings").GetValue(null);
        Check.That(Get(told, "Speed") == 18f && (int)AccessTools.Field(told.GetType(), "BaseSeconds").GetValue(told) == 0, "and Dawn's wind blows as strongly, in a sky that stays");
        Check.That(Mathf.Abs(Wind(wind, (float)value("WindVariability")) - 18f) < 0.01f, "at the mission's strength");

        var all = new ConfigFile(file + ".all", false);
        Activator.CreateInstance(pack.GetType("DawnVisualPack.PluginConfig"), Any, null, new object[] { all }, null);
        Func<string[]> shown = () => all.Where(s => s.Key.Section == "Weather" && s.Value.Description.Tags.Any(t =>
            true.Equals(AccessTools.Field(t.GetType(), "Browsable")?.GetValue(t)))).Select(s => s.Key.Key).ToArray();
        string[] before = shown();
        Dawn.HideSettings(all);
        string gone = string.Join(", ", before.Except(shown()).OrderBy(n => n));
        Check.That(gone == "FixedSeed, Pace, SeedMode, TapeMoves, WeatherCommand, WindVariability", "no longer in its settings window: " + gone);
        File.Delete(file);
        File.Delete(file + ".all");
    }

    // Dawn's weather in the middle of the map, as it works it out once a second.
    private static object At(float seconds, bool moving)
    {
        return AccessTools.Method(fieldType, "Regional").Invoke(Field(seconds, moving), null);
    }

    private static object Field(float seconds, bool moving)
    {
        ConstructorInfo make = keyType.GetConstructors(Any).First(c => c.GetParameters().Length > 10);
        object[] values = make.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        values[0] = 1234u; values[1] = 0f; values[2] = moving; values[3] = (byte)0; // seed, start, moving, clear
        object field = Activator.CreateInstance(fieldType, true);
        AccessTools.Method(fieldType, "Build").Invoke(field, new[] { make.Invoke(values), seconds, 40000f, 40000f, 12f, 1f, moving });
        return field;
    }

    private static float Get(object point, string name) => (float)AccessTools.Field(point.GetType(), name).GetValue(point);
    private static float Rain(object point) => Get(point, "RainRate");
    private static float Cover(object point) => Get(point, "SkyCover");

    private static float Wind(Vector3 mission, float variability)
    {
        MethodInfo server = AccessTools.Method(nativeType, "Server");
        Type baseline = server.GetParameters()[1].ParameterType.GetElementType();
        object values = baseline.GetConstructors(Any).First(c => c.GetParameters().Length == 8)
            .Invoke(new object[] { mission.x, mission.y, mission.z, 0f, 0.05f, 0.88f, variability, 1f });
        return Get(server.Invoke(null, new[] { Field(1500f, false), values }), "WindX");
    }
}
