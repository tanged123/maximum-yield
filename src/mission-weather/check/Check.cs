// Runs the plugin on the real weather mods outside the game. run.sh stubs Unity's native calls first, so this covers
// the hooks, the mod's settings and the steps of a changing sky. How the sky looks can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using MissionWeather;
using UnityEngine;

internal static class Check
{
    private static int failures, steps;
    private static float lastConditions, lastHeight;
    private static bool ran;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Steps();
        Hooks(folders[0]);
        DawnCheck.Run(folders[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    internal static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Steps()
    {
        var sky = new Sky(0.1f, 2800f, Vector3.zero);
        int changes = 0;
        for (int i = 0; i < 600 * 60; i++) if (sky.ChangeTowards(0.1f, 2800f, 240f, 1f / 60f)) changes++;
        That(changes == 0, "a mission that leaves its weather alone keeps its sky");

        float halfway = -1f;
        for (int i = 0; i < 1500 * 60; i++)
        {
            if (sky.ChangeTowards(0.95f, 1800f, 300f, 1f / 60f)) changes++;
            if (i == 60 * 60) halfway = sky.Conditions;
        }
        That(halfway > 0.2f && halfway < 0.6f, $"a storm over 300 s is on its way after a minute ({halfway:0.00})");
        That(sky.Conditions == 0.95f && sky.CloudHeight == 1800f, "and arrives exactly");
        That(changes > 5 && changes < 30, $"in {changes} steps");
        That(!sky.BlowTowards(Vector3.zero, 1f, 1f), "no wind change without one");
        for (int i = 0; i < 2000; i++) sky.BlowTowards(new Vector3(0f, 0f, 18f), 300f, 1f);
        That(sky.Wind == new Vector3(0f, 0f, 18f), "the wind arrives too");
    }

    // These run after the plugin's hooks and before the mod's own code, which needs the game.
    private static bool Instead() { ran = true; return false; }
    private static bool InsteadOfSky(float conditions, float cloudHeight, ref bool __result)
    {
        steps++; lastConditions = conditions; lastHeight = cloudHeight; __result = true;
        return false;
    }

    internal static object Blank(Type type) => System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hooks(string mods)
    {
        bool refused = false;
        try { ClientEffects.Install(new Harmony("check.other")); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "without Client Effects & Weather it stops, with a reason");

        Assembly mod = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "UnifiedEffects.dll")));
        Type managerType = mod.GetType("BoscaliSummer.Modules.Weather.Runtime.WeatherManager");
        Type panelType = mod.GetType("BoscaliSummer.Modules.Weather.Presentation.MetOfficeMfdLauncher");
        MethodInfo start = AccessTools.DeclaredMethod(managerType, "CaptureBaseline");
        MethodInfo window = AccessTools.DeclaredMethod(managerType, "ToggleConsole"), panel = AccessTools.DeclaredMethod(panelType, "Update");
        ClientEffects.Install(new Harmony("check"));
        That(true, "every hook fits this version of the mod");

        var last = new Harmony("check.last");
        HarmonyMethod instead = new HarmonyMethod(typeof(Check), nameof(Instead)) { priority = Priority.Last };
        last.Patch(start, prefix: instead);
        last.Patch(AccessTools.DeclaredMethod(managerType, "SetManualOverride"), prefix: new HarmonyMethod(typeof(Check), nameof(InsteadOfSky)));

        // The mod's real settings, as they are on a fresh install.
        string file = Path.GetTempFileName();
        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, file + ".core"); // ConfigFile wants one
        Type settingsType = mod.GetType("BoscaliSummer.Modules.Weather.Configuration.WeatherSettings");
        object settings = Activator.CreateInstance(settingsType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
            new object[] { new ConfigFile(file, false) }, null);
        Func<string, object> value = name => ((ConfigEntryBase)AccessTools.Property(settingsType, name).GetValue(settings)).BoxedValue;
        That((bool)value("TapeMoves") && value("SeedMode").ToString() == "Random", "by itself the mod moves a random sky");

        object manager = Blank(managerType);
        AccessTools.Field(managerType, "settings").SetValue(manager, settings);
        var level = (LevelInfo)Blank(typeof(LevelInfo));
        Action<string, float> set = (name, v) => AccessTools.Field(typeof(LevelInfo), name).SetValue(level, v);
        set("targetConditions", 0.1f); set("targetCloudHeight", 2800f); set("conditionsChangeDelay", 240f); set("windChangeDelay", 240f);
        set("windTargetSpeed", 3f); set("windTargetHeading", 90f);
        start.Invoke(manager, new object[] { level, 0f });
        That(ran, "the mod still reads the mission's weather");
        That(!(bool)value("TapeMoves") && value("SeedMode").ToString() == "Mission", "now the sky stays, and belongs to the mission");

        var wind = new Vector3(3f, 0f, 0f);
        ClientEffects.Follow(manager, level, 1f, ref wind);
        That(steps == 0 && wind == new Vector3(3f, 0f, 0f), "nothing changes by itself");
        set("targetConditions", 0.95f); set("targetCloudHeight", 1800f); set("conditionsChangeDelay", 300f);
        set("windTargetSpeed", 18f); set("windChangeDelay", 300f);
        for (int i = 0; i < 1500; i++) ClientEffects.Follow(manager, level, 1f, ref wind);
        That(steps > 1 && lastConditions == 0.95f && lastHeight == 1800f, "the storm of a mission reaches the mod");
        That(Mathf.Abs(wind.x - 18f) < 0.01f && Mathf.Abs(wind.z) < 0.01f, "and so does its wind");

        // Blank objects: the mod's own code would fail on them, so these pass only if it doesn't run.
        That(Silent(() => window.Invoke(manager, null)), "the weather window stays closed");
        object map = Blank(panelType);
        foreach (string name in new[] { "settings", "weather" })
            AccessTools.Field(panelType, name).SetValue(map, name == "settings" ? settings : manager);
        That(Silent(() => panel.Invoke(map, null)), "the map gets no weather button");
        File.Delete(file);
    }

    internal static bool Silent(Action action)
    {
        try { action(); return true; }
        catch (Exception problem) { Console.WriteLine("      " + (problem.InnerException ?? problem).Message); return false; }
    }
}
