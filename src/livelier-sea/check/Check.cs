// Runs the plugin on the real Client Effects & Weather outside the game. run.sh stubs Unity's native calls first, so this
// covers the numbers and the hooks. How the sea looks can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LivelierSea;
using UnityEngine;

internal static class Check
{
    private static int failures;
    private static Look now;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(folders[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string mods)
    {
        bool refused = false;
        try { Sea.Install(new Harmony("check.other"), () => now); }
        catch (MissingMemberException) { refused = true; }
        That(refused, "without Client Effects & Weather it stops, with a reason");

        Assembly weather = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(mods, "UnifiedEffects.dll")));
        Type state = weather.GetType("BoscaliSummer.Modules.Weather.Domain.SeaState");
        Func<string, float, float> ask = (name, x) => (float)AccessTools.Method(state, name).Invoke(null, new object[] { x });
        Func<float, float> height = wind =>
        {
            var a = new float[16];
            AccessTools.Method(state, "Amplitudes").Invoke(null, new object[] { wind, a });
            return (float)AccessTools.Method(state, "SignificantHeight").Invoke(null, new object[] { a });
        };
        float calm = height(3.5f), breeze = height(8f), storm = height(20f);
        That(calm < breeze && breeze < storm, $"the mod's own waves: {calm:0.0} m at 3.5 m/s, {breeze:0.0} m at 8, {storm:0.0} m at 20");
        That(new[] { 0.0004f, 0.01f, 0.3f, 0.5f }.All(s => Math.Abs(Sea.Limit(s) - ask("WhitecapSigma", s)) < 1e-4f), "foam limits agree with the mod's");

        Sea.Install(new Harmony("check"), () => now);
        now = new Look(true, 0.3f, 8f, true);
        That(height(3.5f) == breeze, "in light wind the waves are those of the setting");
        That(height(20f) == storm, "a storm keeps its own");
        now = new Look(false, 0.3f, 8f, true);
        That(height(3.5f) == calm, "off gives back the mod's waves");

        Func<float, Vector4> sea = wind => new Vector4(0.03f, ask("WhitecapSigma", ask("Whitecaps", wind) * 0.2f), ask("WhitecapSigma", ask("Whitecaps", wind)), ask("Whitecaps", wind));
        Vector4 light = sea(3.5f), more = Sea.Foam(light, 0.3f), gale = sea(22f);
        That(more.x == light.x && more.y < light.y && more.z < light.z && more.w > light.w, "light wind gets foam");
        That(Sea.Foam(light, 0f) == light, "foam 0 leaves it alone");
        That(Sea.Foam(gale, 0.01f).z == gale.z && Sea.Foam(gale, 0.3f).w == gale.w && Sea.Foam(gale, 0.3f).y == gale.y, "a gale never loses any");
        That(Sea.Wind(new Vector4(1f, 0f, 1f, 0.9f)) == new Vector4(1f, 0f, 1f, 0.9f), "nor its ripples");

        Type dressing = weather.GetType("BoscaliSummer.Modules.Weather.Visuals.OceanDressing");
        var tiles = (float[])AccessTools.Field(dressing, "Tile").GetValue(null);
        MethodInfo before = AccessTools.Method(typeof(Sea), "BeforeUpload");
        now = new Look(true, 0.3f, 8f, true);
        before.Invoke(null, null);
        bool wide = tiles[2] == 92f;
        now = new Look(false, 0.3f, 8f, true);
        before.Invoke(null, null);
        That(wide && tiles[2] == 46f, "foam patches grow, and shrink again when it is off");
        MethodInfo upload = AccessTools.Method(dressing, "Upload");
        That(Harmony.GetPatchInfo(upload).Postfixes.Count == 1 && upload.GetParameters().Length == 2, "it follows the mod's upload to the shader");
    }
}
