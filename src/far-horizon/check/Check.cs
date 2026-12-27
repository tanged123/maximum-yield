// Runs the plugin on the real Client Effects & Weather outside the game. run.sh stubs Unity's native calls first, so this
// covers the numbers and the hook. How the horizon looks can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using FarHorizon;

internal static class Check
{
    private static int failures;
    private static bool on;
    private static float seen;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(folders[0]);
        Trees();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    // Runs after the plugin's hook and before the mod's own code, which needs the game.
    private static bool Look(float height)
    {
        seen = height;
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string mods)
    {
        bool refused = false;
        try { Haze.Install(new Harmony("check.other"), () => on); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "without Client Effects & Weather it stops, with a reason");

        Assembly weather = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "UnifiedEffects.dll")));
        MethodInfo scale = AccessTools.Method(weather.GetType("BoscaliSummer.Modules.Weather.Domain.HighAir"), "FogScale");
        Func<float, float> haze = h => (float)scale.Invoke(null, new object[] { h });
        That(haze(Haze.ThinsFrom) == 1f && haze(Haze.ThinsFrom + 1000f) < 1f, "the mod thins the haze above 12 km, and not below");

        // The game's thinnest haze at the 80 km where the picture ends: how much of the sea still shows through.
        Func<float, double> shows = h => Math.Exp(-3e-5 * 80000 * haze(h));
        Console.WriteLine($"      sea showing at the edge from 60 km up: {shows(60000f):P0} with the mod, {shows(0f):P0} with the game's haze");

        Type atmosphere = weather.GetType("BoscaliSummer.Modules.Weather.Visuals.RainAtmosphere");
        MethodInfo apply = AccessTools.DeclaredMethod(atmosphere, "Apply");
        var harmony = new Harmony("check");
        Haze.Install(harmony, () => on);
        harmony.Patch(apply, prefix: new HarmonyMethod(typeof(Check), nameof(Look)) { priority = Priority.Last });
        object it = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(atmosphere);
        Func<float, float> told = h =>
        {
            object[] a = apply.GetParameters().Select(p => p.Name == "height" ? h : p.HasDefaultValue ? p.DefaultValue
                : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            apply.Invoke(it, a);
            return seen;
        };
        on = true;
        That(told(3000f) == 3000f && told(11999f) == 11999f, "below 12 km nothing changes");
        That(told(60000f) == Haze.ThinsFrom && haze(told(60000f)) == 1f, "from 60 km up the haze is the game's own");
        on = false;
        That(told(60000f) == 60000f, "off gives back the mod's thin haze");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Trees()
    {
        var harmony = new Harmony("check.trees");
        FarHorizon.Forests.Patches.Install(harmony, () => false);
        That(harmony.GetPatchedMethods().Count() == 3, "the game's tree drawing is hooked in three places");

        // Compiling a method fails where it names something this version of the game lacks or keeps private.
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        MethodBase[] ours = typeof(Haze).Assembly.GetTypes().Where(t => t.Namespace == "FarHorizon.Forests")
            .SelectMany(t => t.GetMethods(any).Cast<MethodBase>().Concat(t.GetConstructors(any))).Where(m => !m.IsAbstract && m.GetMethodBody() != null).ToArray();
        string broken = "";
        foreach (MethodBase method in ours)
            try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
            catch (Exception e) { broken += " " + method.DeclaringType.Name + "." + method.Name + ": " + e.Message; }
        That(ours.Length > 20 && broken == "", $"all {ours.Length} methods of the far forests fit this game" + broken);
    }
}
