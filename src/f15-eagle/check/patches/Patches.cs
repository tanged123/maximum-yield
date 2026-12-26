// Installs the plugin's patches on the real game and F-15EX code outside the game, and tries what works without Unity.
// Unity's native calls must be stubbed first with startup-check/Stub.cs; run.sh does all of it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using F15Eagle;
using HarmonyLib;
using UnityEngine;

internal static class Patches
{
    private static readonly List<string> Warnings = new List<string>();
    private static int failures;

    // args: folders to load DLLs from.
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? args.Select(folder => Path.Combine(folder, name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void Run()
    {
        var log = new ManualLogSource("check");
        log.LogEvent += (_, e) =>
        {
            Console.WriteLine("  " + e.Level + ": " + e.Data);
            if (e.Level != LogLevel.Info) Warnings.Add(e.Data.ToString());
        };
        Assembly ex = typeof(F15exMtd.F15Engines).Assembly;
        Plugin.Apply(new Harmony(Plugin.Guid), log);
        That(Warnings.Count == 0, "every patch finds its method, and every name check is rewritten");

        // Each class looks up the private fields it needs when it is first used.
        foreach (Type type in typeof(Plugin).Assembly.GetTypes().Where(type => !type.IsNested && type.TypeInitializer != null))
            That(Loads(type), type.Name + " finds its fields");
        That(AccessTools.Field(typeof(ControlsFilter.FlyByWire), "gLimitPositive") != null, "the G limit is where it was");
        That(AccessTools.Method(ex.GetType("F15exMtd.F15MassAndFuel"), "CenterZ", new[] { typeof(Aircraft), typeof(AeroPart) }) != null, "the F-15EX's centre of a part is where it was");
        That(AccessTools.Field(typeof(Hardpoint), "pylonOptions") != null, "the pylon list is where it was");

        That(Variant.All.All(variant => (bool)Call(ex, "MaeIntegrated.EmbeddedStartup", "Affected", variant.Key)) && !(bool)Call(ex, "MaeIntegrated.EmbeddedStartup", "Affected", "Fighter1"), "start-up screens: ours join, others don't");
        That(Variant.All.All(variant => Seats(ex, variant.Key) == Seats(ex, Eagle.ExKey)) && Seats(ex, Eagle.ExKey) == 1 && Seats(ex, "Fighter1") == -1, "warning lights: same places as in the F-15EX");
        That(Variant.All.All(variant => !ExLinks.IsNeither(variant.Key, Eagle.ExKey)) && !ExLinks.IsNeither(Eagle.ExKey, Eagle.ExKey) && ExLinks.IsNeither("Fighter1", Eagle.ExKey) && ExLinks.IsNeither(null, Eagle.ExKey), "name checks accept the three F-15s only");

        // The shared tables are empty here, so those three links must say so and nothing else may fail.
        Warnings.Clear();
        ExLinks.FinishPrefab((AircraftDefinition)FormatterServices.GetUninitializedObject(typeof(AircraftDefinition)));
        That(Warnings.Count == 3 && Warnings.All(warning => warning.Contains("no shared table")), "links that no longer fit cost only themselves");
        foreach (Variant variant in Variant.All)
        {
            object tune = Call(ex, "Macmillan.Handling.Airframes", "Find", variant.Key);
            string[] names = { "Pull", "PB", "RD", "RY" };
            float[] wanted = { Variant.Pull, variant.Answer[5], variant.Answer[9], variant.Answer[15] };
            That(tune != null && names.Select(name => Number(tune, name)).SequenceEqual(wanted), "flight control tuning: the " + variant.Code + "'s own numbers");
        }
        That(Number(Call(ex, "Macmillan.Handling.Airframes", "Find", Eagle.ExKey), "Pull") == 9.3f, "flight control tuning: the F-15EX's unchanged");

        // The F-15EX's patch must run first, whichever was installed first.
        var exHarmony = new Harmony(Plugin.ExGuid);
        AccessTools.Method(typeof(F15exMtd.F15Engines), "Install").Invoke(null, new object[] { exHarmony });
        MethodInfo tick = AccessTools.DeclaredMethod(typeof(Turbojet), "FixedUpdate");
        string[] order = PatchProcessor.GetSortedPatchMethods(tick, Harmony.GetPatchInfo(tick).Prefixes.ToArray()).Select(method => method.DeclaringType.Name).ToArray();
        That(order.SequenceEqual(new[] { "F15Engines", "EagleEngines" }), "engines: the F-15EX's numbers first, then ours (" + string.Join(", ", order) + ")");
    }

    private static bool Loads(Type type)
    {
        try
        {
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            return true;
        }
        catch (TypeInitializationException ex)
        {
            Console.WriteLine("  " + ex.InnerException);
            return false;
        }
    }

    private static int Seats(Assembly ex, string key) => ((Array)Call(ex, "MaeWarnings.Positions", "For", key))?.Length ?? -1;

    private static object Call(Assembly ex, string type, string method, string key) => ExLinks.Find(ex, type, method).Invoke(null, new object[] { key });

    private static float Number(object tune, string name) => (float)AccessTools.Field(tune.GetType(), name).GetValue(tune);

    private static void That(bool ok, string what)
    {
        if (!ok) failures++;
        Console.WriteLine((ok ? "ok    " : "FAILED ") + what);
    }
}
