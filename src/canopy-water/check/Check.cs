// Installs the plugin over the real Better Weather and Dawn, outside the game, and asks both what they still do.
// run.sh stubs Unity's native calls first.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx;
using CanopyWater;
using HarmonyLib;
using UnityEngine;

static class Check
{
    static int failures;

    static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(Assembly.LoadFrom(Path.GetFullPath(args[0])), Assembly.LoadFrom(Path.GetFullPath(args[1])));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    static int Patches(string owner) => Harmony.GetAllPatchedMethods().Count(m => Harmony.GetPatchInfo(m).Owners.Contains(owner));

    /// <summary>Runs only what the plugin adds after a job of the controller.</summary>
    static void After(string job, object controller) =>
        Harmony.GetPatchInfo(AccessTools.Method(controller.GetType(), job)).Postfixes.Single().PatchMethod.Invoke(null, new[] { controller });

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly betterWeather, Assembly dawn)
    {
        // Better Weather as it is after its own start: its patches are in the game. Its sky part needs the running game.
        Type type = betterWeather.GetType("CanopyRain.Plugin", true);
        var mod = (BaseUnityPlugin)FormatterServices.GetUninitializedObject(type);
        AccessTools.Field(type, "Log").SetValue(null, new BepInEx.Logging.ManualLogSource("check"));
        var patches = new Harmony("local.betterweather");
        AccessTools.Field(type, "harmony").SetValue(mod, patches);
        AccessTools.Method(betterWeather.GetType("CanopyRain.Compat", true), "PatchEach").Invoke(null, new object[] { patches });
        That(Patches("local.betterweather") >= 4, "Better Weather changes the game's fog, haze and lightning by itself");

        AccessTools.Method(dawn.GetType("DawnVisualPack.EmbeddedCore", true), "Initialize").Invoke(null, null);

        var ours = new Harmony("check");
        var water = new RainOnly(mod);
        var sky = new DawnRain(AppDomain.CurrentDomain.GetAssemblies());
        That(Patches("check") == 0 && Patches("local.betterweather") >= 4, "looking everything up changes nothing yet");
        water.TakeSkyAway();
        That(Patches("local.betterweather") == 0, "then nothing of it is left in the game");
        water.Install(ours);
        sky.Install(ours);
        RainOnly.Rain = sky.AtTheCamera;

        Type controller = betterWeather.GetType("CanopyRain.RainController", true);
        object rain = FormatterServices.GetUninitializedObject(controller);
        foreach (string job in RainOnly.Skipped)
        {
            MethodInfo method = AccessTools.Method(controller, job);
            object[] nothing = method.GetParameters().Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            // The controller was never set up, so a job that still ran would fail on its empty fields.
            bool quiet = true;
            try { method.Invoke(method.IsStatic ? null : rain, nothing); } catch (TargetInvocationException) { quiet = false; }
            That(quiet && Harmony.GetPatchInfo(method).Prefixes.Count == 1, "Better Weather no longer does " + job);
        }

        // Its own types, filled in by hand: the controller needs the running game to set itself up.
        object air = FormatterServices.GetUninitializedObject(AccessTools.Field(controller, "world").FieldType);
        object shafts = FormatterServices.GetUninitializedObject(AccessTools.Field(controller, "shafts").FieldType);
        object glow = FormatterServices.GetUninitializedObject(AccessTools.Field(controller, "glow").FieldType);
        AccessTools.Field(glow.GetType(), "Haze").SetValue(glow, 1f);
        AccessTools.Field(controller, "glow").SetValue(rain, glow);
        var streaks = new[] { Vector4.one, Vector4.one, Vector4.one };
        AccessTools.Field(air.GetType(), "Streaks").SetValue(air, streaks);
        AccessTools.Field(air.GetType(), "Any").SetValue(air, true);
        AccessTools.Field(shafts.GetType(), "Any").SetValue(shafts, true);
        AccessTools.Field(controller, "world").SetValue(rain, air);
        AccessTools.Field(controller, "shafts").SetValue(rain, shafts);
        After("UpdateFallingRain", rain);
        That((bool)AccessTools.Field(air.GetType(), "Flat").GetValue(air) && streaks.All(s => s == Vector4.zero), "it draws no falling drops, and doesn't copy the picture for them");
        That((bool)AccessTools.Field(air.GetType(), "Any").GetValue(air), "but still the water that runs off");
        After("UpdateWetWorld", rain);
        That(!(bool)AccessTools.Field(shafts.GetType(), "Any").GetValue(shafts), "no curtains of rain under clouds that aren't there");
        That((float)AccessTools.Field(glow.GetType(), "Haze").GetValue(glow) == RainOnly.GlowLeft, "lights in the rain have smaller halos");
        That(Harmony.GetPatchInfo(AccessTools.Method(controller, "SkinOf")).Postfixes.Count == 1, "parts that our models hide don't drip");

        Assembly core = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "DawnVisualPack.Core");
        Type managerType = core.GetType("BoscaliSummer.Features.Weather.Runtime.WeatherManager", true);
        MethodInfo ask = AccessTools.Method(controller, "Weather");
        Func<Vector2> asked = () =>
        {
            object[] to = { Vector3.zero, 9f, 9f };
            ask.Invoke(null, to);
            return new Vector2((float)to[1], (float)to[2]);
        };
        That(asked() == Vector2.zero, "without a mission the glass is dry");
        object manager = FormatterServices.GetUninitializedObject(managerType);
        AccessTools.PropertySetter(managerType, "Live").Invoke(null, new[] { manager });
        Action<float, float, float> Sky = (falling, cloud, snow) =>
        {
            AccessTools.Field(managerType, "viewPrecipitation").SetValue(manager, falling);
            AccessTools.Field(managerType, "viewCondensation").SetValue(manager, cloud);
            AccessTools.Field(managerType, "viewSnow").SetValue(manager, snow);
        };
        Sky(0.75f, 0.25f, 0f);
        That(asked() == new Vector2(0.75f, 0.25f), "Better Weather rains as hard as Dawn does, and mists over in Dawn's clouds");
        Sky(0.75f, 0f, 1f);
        That(asked() == Vector2.zero, "snow leaves no drops");
        Sky(3f, 2f, 0f);
        That(asked() == Vector2.one, "and nothing goes beyond full");

        Type dressing = core.GetType("BoscaliSummer.Features.Weather.Visuals.CanopyShaderDressing", true);
        object drops = FormatterServices.GetUninitializedObject(dressing);
        MethodInfo draw = AccessTools.Method(dressing, "Draw"), wetness = AccessTools.Method(core.GetType("BoscaliSummer.Features.Weather.Domain.CanopyShaderParams", true), "Wetness");
        That(!(bool)draw.Invoke(drops, new object[] { null, null, 1f, 1f }) && Harmony.GetPatchInfo(draw).Prefixes.Count == 1, "Dawn draws no drops of its own");
        That((float)wetness.Invoke(null, new object[] { 1f, 1f, 0f, 1f }) == 0f, "nor its simpler ones, because its glass is dry");

        int before = Patches("check");
        new WetPaving(AppDomain.CurrentDomain.GetAssemblies(), new BepInEx.Logging.ManualLogSource("check")).Install(ours);
        That(Patches("check") == before + 2, "Dawn's wet ground is found");
        That(string.Join(" ", WetPaving.PavedSlots(new[] { "runway1", "asphalt", "runway_markings" })) == "0 1", "an airbase gets wet on its concrete and asphalt");
        That(WetPaving.PavedSlots(new[] { "buildings_trim1", "runway1" }).Length == 0, "a hangar with the same concrete doesn't");
        float wet = 0f;
        for (int i = 0; i < 350; i++) wet = WetPaving.Wetter(wet, 1f, 0.1f);
        That(wet > 0.99f, "the ground is soaked after 35 seconds of full rain");
        for (int i = 0; i < 900; i++) wet = WetPaving.Wetter(wet, 0f, 0.1f);
        That(wet > 0.49f && wet < 0.51f, "and half dry a minute and a half after it");
        That(WetPaving.Reach(0f) == 3500f && WetPaving.Reach(1e6f) == 26000f, "from higher up it looks wet further out");
    }
}
