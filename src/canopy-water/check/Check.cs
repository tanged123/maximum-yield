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
        var glass = new GlassOnly(mod);
        var sky = new DawnRain(AppDomain.CurrentDomain.GetAssemblies());
        That(Patches("check") == 0 && Patches("local.betterweather") >= 4, "looking everything up changes nothing yet");
        glass.TakeSkyAway();
        That(Patches("local.betterweather") == 0, "then nothing of it is left in the game");
        glass.Install(ours);
        sky.Install(ours);
        GlassOnly.Rain = sky.AtTheCamera;

        Type controller = betterWeather.GetType("CanopyRain.RainController", true);
        object rain = FormatterServices.GetUninitializedObject(controller);
        foreach (string job in GlassOnly.Skipped)
        {
            MethodInfo method = AccessTools.Method(controller, job);
            object[] nothing = method.GetParameters().Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            // The controller was never set up, so a job that still ran would fail on its empty fields.
            bool quiet = true;
            try { method.Invoke(method.IsStatic ? null : rain, nothing); } catch (TargetInvocationException) { quiet = false; }
            That(quiet && Harmony.GetPatchInfo(method).Prefixes.Count == 1, "Better Weather no longer does " + job);
        }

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
    }
}
