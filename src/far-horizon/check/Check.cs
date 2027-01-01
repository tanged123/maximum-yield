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
        Trails(folders[0]);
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
    private static void Trails(string mods)
    {
        bool refused = false;
        try { Contrails.Install(new Harmony("check.none"), () => true); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "without the mod's contrails the plugin stops, with a reason");

        // The mod carries its contrails in a DLL inside its own, and loads that at the start.
        Assembly outer = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "UnifiedEffects.dll")));
        var bytes = new MemoryStream();
        using (Stream inner = outer.GetManifestResourceStream("UnifiedEffects.Modules.KROP.UnifiedEffects.dll")) inner.CopyTo(bytes);
        Assembly krop = Assembly.Load(bytes.ToArray());
        var harmony = new Harmony("check.trails");
        Contrails.Install(harmony, () => true);
        That(harmony.GetPatchedMethods().Count() == 3, "the mod's contrails are hooked in three places");

        Type trails = krop.GetType("KropClientEffects.Patches.ContrailEffectPatch");
        That((int)AccessTools.Field(trails, "MaxParticles").GetValue(null) == Contrails.MostPoints, "a trail of the mod holds 1000 points");
        That(Math.Abs((float)AccessTools.Field(trails, "FastSpeedThresholdMetersPerSecond").GetValue(null) - Contrails.SlowBelow) < .01f,
            "the mod halves the spacing below 600 km/h");

        // The mod's own numbers: 50 m between points, 180 s of life, 1.55 m wide at first and 40 m after 10 s.
        const float spacing = 50f, life = 180f, step = 1f / 60f;
        // The mod's counter, step by step for ten minutes: the longest stretch (m) flown without a point, which is drawn as one straight line.
        Func<float, bool, float> longest = (speed, ours) =>
        {
            var gone = new System.Collections.Generic.Queue<float>();
            float counter = 0f, since = 0f, worst = 0f;
            for (float now = 0f; now < 600f; now += step)
            {
                while (gone.Count > 0 && gone.Peek() <= now) gone.Dequeue();
                if (ours) counter -= Contrails.Excess(speed, step, spacing, life);
                counter += step * speed / (speed >= Contrails.SlowBelow ? spacing : spacing / 2f);
                worst = Math.Max(worst, since += step * speed);
                if (counter < 1f) continue;
                counter = 0f;
                if (gone.Count >= Contrails.MostPoints) continue;
                gone.Enqueue(now + life);
                since = 0f;
            }
            return worst;
        };
        float before = longest(400f, false), after = longest(400f, true);
        That(before > 10000f && after < 100f, $"at 400 m/s the longest straight piece is {before / 1000f:F1} km in the mod and {after:F0} m with the plugin");
        That(new[] { 50f, 120f, 160f, 170f, 250f, 300f, 600f, 1000f, 2500f }.All(v => longest(v, true) < Contrails.Spacing(v, spacing, life) + 2f * v * step + 1f),
            "from 50 to 2,500 m/s a trail never runs out of points");
        That(Contrails.Excess(250f, step, spacing, life) == 0f && Contrails.Excess(100f, step, spacing, life) == 0f, "at 250 and 100 m/s the spacing is the mod's own");

        var widths = Contrails.Widths(1.553991f, 40f, 10f, life);
        That(Math.Abs(widths[1].width * 1.553991f - 40f) < .01f && Math.Abs(widths[2].width * 1.553991f - 120f) < .01f, "a trail is 40 m wide after 10 s and 120 m at its end");
        That(Contrails.Opacity.Length <= 8 && Contrails.Opacity.Last().opacity == 0f && Contrails.Opacity.Zip(Contrails.Opacity.Skip(1), (a, b) => a.time < b.time).All(x => x),
            "the opacity has no more steps than Unity takes, in order, and ends at nothing");
        Fits("FarHorizon", "Contrails", 5, "the contrails");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Trees()
    {
        var harmony = new Harmony("check.trees");
        FarHorizon.Forests.Patches.Install(harmony, () => false);
        That(harmony.GetPatchedMethods().Count() == 3, "the game's tree drawing is hooked in three places");

        Fits("FarHorizon.Forests", null, 20, "the far forests");
    }

    // Compiling a method fails where it names something this version of the game lacks or keeps private.
    private static void Fits(string space, string type, int atLeast, string what)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        MethodBase[] ours = typeof(Haze).Assembly.GetTypes().Where(t => t.Namespace == space && (type == null || t.Name == type))
            .SelectMany(t => t.GetMethods(any).Cast<MethodBase>().Concat(t.GetConstructors(any))).Where(m => !m.IsAbstract && m.GetMethodBody() != null).ToArray();
        string broken = "";
        foreach (MethodBase method in ours)
            try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
            catch (Exception e) { broken += " " + method.DeclaringType.Name + "." + method.Name + ": " + e.Message; }
        That(ours.Length > atLeast && broken == "", $"all {ours.Length} methods of {what} fit this game" + broken);
    }
}
