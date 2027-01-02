// Runs the plugin on the real Client Effects & Weather and Dawn outside the game. run.sh stubs Unity's native calls first, so this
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
        Night();
        Lightnings();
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
        try { Haze.Install(new Harmony("check.other"), Haze.ClientEffects, () => on); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "without the weather mod it stops, with a reason");

        Assembly effects = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "UnifiedEffects.dll")));
        Thins(effects, "BoscaliSummer.Modules.Weather.Domain.HighAir", Haze.ClientEffects, "Client Effects & Weather");

        // Dawn carries its weather inside its own file.
        Assembly dawn = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "DawnVisualPack.dll")));
        AccessTools.Method(dawn.GetType("DawnVisualPack.EmbeddedCore", true), "Initialize").Invoke(null, null);
        Assembly core = Assembly.Load("DawnVisualPack.Core");
        Thins(core, "BoscaliSummer.Features.Weather.Domain.HighAir", Haze.Dawn, "Dawn");
        Edge(dawn);
    }

    // Dawn's own haze at the edge of the sea, with the pack's settings: a clear day, and the thinnest haze of the game.
    private static void Edge(Assembly dawn)
    {
        Type air = dawn.GetType("DawnVisualPack.AirScattering", true);
        ConstructorInfo make = air.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        Func<float, float, double> shows = (height, distance) =>
        {
            object sample = make.Invoke(new object[] { height, .5f, .3f, 0f, 0f, 44f, .7f, .6f });
            return Math.Exp(-3e-5 * distance * (float)AccessTools.Field(air, "FogGain").GetValue(sample));
        };
        Console.WriteLine($"      sea showing at its edge with Dawn, from 10 km up: {shows(10000f, Sea.GameSees):P0} at 80 km, {shows(10000f, Sea.SeaSeen):P1} at 180 km");
        That(new[] { 5000f, 10000f, 20000f, 60000f }.All(h => shows(h, Sea.SeaSeen) < .03), "with Dawn less than 3 % of the sea shows at its new edge, from any height");

        float[] distances = Sea.Distances(19);
        That(distances.Length == 32 && distances[19] == 0f && distances.Where((_, layer) => layer != 19).All(d => d == Sea.GameSees),
            "only the sea is drawn farther than before");
        var harmony = new Harmony("check.sea");
        Sea.Install(harmony, () => true);
        That(harmony.GetPatchedMethods().Single().Name == "OnEnable", "the camera is set when the game's camera starts");
        Fits("FarHorizon", "Sea", 3, "the sea");
    }

    private static void Thins(Assembly weather, string air, string where, string mod)
    {
        MethodInfo scale = AccessTools.Method(weather.GetType(air, true), "FogScale");
        Func<float, float> haze = h => (float)scale.Invoke(null, new object[] { h });
        That(haze(Haze.ThinsFrom) == 1f && haze(Haze.ThinsFrom + 1000f) < 1f, mod + " thins the haze above 12 km, and not below");

        // The game's thinnest haze at the 80 km where the picture ends: how much of the sea still shows through.
        Func<float, double> shows = h => Math.Exp(-3e-5 * 80000 * haze(h));
        Console.WriteLine($"      sea showing at 80 km from 60 km up: {shows(60000f):P0} with {mod}, {shows(0f):P0} with the game's haze");

        Type atmosphere = weather.GetType(where, true);
        MethodInfo apply = AccessTools.DeclaredMethod(atmosphere, "Apply");
        var harmony = new Harmony("check." + mod);
        Haze.Install(harmony, where, () => on);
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
        That(told(3000f) == 3000f && told(11999f) == 11999f, mod + ": below 12 km nothing changes");
        That(told(60000f) == Haze.ThinsFrom && haze(told(60000f)) == 1f, mod + ": from 60 km up the haze is the game's own");
        on = false;
        That(told(60000f) == 60000f, mod + ": off gives back the thin haze");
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

    // After Run, which loads Dawn.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Night()
    {
        var harmony = new Harmony("check.nights");
        Nights.InstallGlow(harmony, () => .4f);
        Nights.InstallHaze(harmony, () => true);
        Nights.InstallDawn(harmony, () => true);
        That(harmony.GetPatchedMethods().Count() == 4, "the nights are hooked in four places, one of them in Dawn");
        That(Nights.Darkness(.3f) == 0f && Nights.Darkness(0f) == 0f && Nights.Darkness(-.12f) == 1f && Nights.Darkness(-.06f) == .5f, "it is day until the sun is down, and night soon after");
        That(Nights.Bloom(1f) == 3f && Nights.Bloom(0f) == .5f && Math.Abs(Nights.Threshold(1f) - .3f) < 1e-6f, "a night glow of 1 is the game's own, 0 is the day's");
        // What URP's bloom takes from a colour of this brightness, with its soft edge of half the threshold.
        Func<float, float, double> glows = (light, share) =>
        {
            double from = Math.Pow(Nights.Threshold(share), 2.2), edge = from / 2, soft = Math.Min(Math.Max(light - from + edge, 0), 2 * edge);
            return Math.Max(light - from, soft * soft / (4 * edge)) * Nights.Bloom(share);
        };
        That(glows(1f, .4f) < .05 * glows(1f, 1f), $"a marker or text on the HUD glows {glows(1f, .4f) / glows(1f, 1f):P1} as strongly as in the game");
        That(glows(10f, .4f) > .3 * glows(10f, 1f), $"a flame ten times as bright still glows {glows(10f, .4f) / glows(10f, 1f):P0} as strongly");
        That(Nights.Thinned(.7f, Nights.HazeLeft, 0f) == .7f && Nights.Undarken(.45f, 0f) == 1f && Nights.Undarken(0f, 1f) == 1f, "by day nothing changes, nor does the colour without a storm");
        That(Math.Abs(.55f * Nights.Undarken(.45f, 1f) - 1f) < 1e-5f, "at night a storm doesn't darken the haze");

        // A flame 6 km away in the heaviest storm: the game's cloud haze, then Dawn's rain haze over the game's thin one.
        Type sky = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "DawnVisualPack.Core").GetType("BoscaliSummer.Features.Weather.Domain.RainSkyMath", true);
        Func<string, float, float> dawn = (name, x) => (float)AccessTools.Method(sky, name).Invoke(null, new object[] { x });
        Func<float, double> haze = x => Math.Max(5e-5 * dawn("FogMultiplier", x) * dawn("ShadeFog", x), (float)AccessTools.Method(sky, "HazeFloor").Invoke(null, new object[] { x, x }));
        double before = Math.Exp(-6000 * (.0005 + haze(1f))), after = Math.Exp(-6000 * (Nights.Thinned(.0005f, Nights.HazeLeft, 1f) + haze(Nights.Thinned(1f, Nights.StormLeft, 1f))));
        That(before < .01 && after > .08, $"of a flame 6 km away in a storm at night {after:P0} shows instead of {before:P1}");
        Fits("FarHorizon", "Nights", 8, "the nights");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Lightnings()
    {
        var harmony = new Harmony("check.storms");
        Storms.Install(harmony, () => true);
        Storms.InstallDawn(harmony, () => true);
        That(harmony.GetPatchedMethods().Count() == 2, "the lightning is hooked in two places, one of them in Dawn");

        // The game puts its light at (place + sum of the 30 points) / 30, with the place counted from a moving origin.
        var origin = new UnityEngine.Vector3(5000f, -40f, -12000f);
        var strike = new UnityEngine.Vector3(31000f, 2300f, -8000f);
        That((Storms.StrikePlace((strike + origin + strike * 30f) / 30f, origin) - strike).magnitude < 1f, "a flash is where the game's strike and its thunder are");

        // What the cloud shader shows of a light at this distance, in front of thick cloud.
        Func<double, double, double, double> shows = (strength, reach, d) => strength * Math.Pow(Math.Max(1 - Math.Pow(d / reach, 4), 0), 2) / (4 * Math.PI * d * d);
        double most = 0, longest = 0; int bolts = 0, together = 0; bool inside = true, ends = true;
        for (int n = 0; n < 2000; n++)
        {
            var flash = new Flash(new Random(n), n % 2 == 0);
            if (flash.Bolts.Count > 0) bolts++;
            foreach (UnityEngine.Vector3 light in flash.Lights) inside &= light.y >= Flash.Lowest && light.y <= Flash.Highest;
            int first = 0;
            for (float t = 0; t < Flash.Length; t += .01f)
            {
                double sum = 0; int lit = 0;
                for (int i = 0; i < Flash.Spots; i++)
                {
                    float b = flash.Brightness(i, t);
                    if (b > .5f) lit++;
                    // Seen 300 m above the cloud base, right below this spot.
                    sum = Math.Max(sum, b * shows(Flash.Strength, Flash.Reach, flash.Lights[i].y - 300));
                }
                if (lit == Flash.Spots) first++;
                most = Math.Max(most, sum);
                if (sum > .02) longest = Math.Max(longest, t);
            }
            if (first > 5) together++;
            ends &= flash.Brightest(Flash.Length) == 0f;
        }
        double ball = shows(2e7, 20000, 300);
        That(inside && ends && bolts == 1000, "every flash stays inside the clouds and goes out; half of them have bolts when asked");
        That(most < 1.0, $"the brightest spot shows {most:F2}, a bit less than white; the game's ball {ball:F0} at 300 m");
        That(together < 200, $"all spots light up at once in {together / 20.0:F1}% of the flashes, so the clouds flicker in parts");
        That(longest > .4 && longest < 1.1, $"the longest flicker lasts {longest:F2} s");
        That(StormLights.Flashes * Flash.Spots + StormLights.Grounds <= 16, "the game's clouds take all lights at once");
        That(StormLights.Entry > Flash.Strength && Flash.NearCamera(300f) * shows(Flash.Strength, Flash.Reach, 300) < 1, "a strike that comes down is brighter than a flash in the clouds, and one next to the camera doesn't blind");

        Type director = AccessTools.TypeByName("BoscaliSummer.Features.Weather.Domain.LightningMath");
        MethodInfo envelope = AccessTools.Method(director, "FlashEnvelope");
        bool same = true;
        for (float t = 0; t < .8f; t += .01f) same &= Math.Abs((float)envelope.Invoke(null, new object[] { t }) - StormLights.Stroke(t)) < 1e-4f;
        That(same, "the light of a strike flickers as Dawn's bolt does");
        Fits("FarHorizon", "Storms", 6, "the lightning");
        Fits("FarHorizon", "StormLights", 10, "its lights");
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
