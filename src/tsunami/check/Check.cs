// Runs the wave's numbers and its hook outside the game, and times them. run.sh stubs Unity's native calls first.
// How it looks, and what the graphics card needs for it, can only be seen in the game.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Tsunami;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(args.Length > 0 ? args[0] : null);
        Sea();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    // Nuke Aftermath must still have the three places we hook into, and lose exactly the fires that lie under water.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Sea()
    {
        if (!File.Exists("NoNukeAftermath.dll")) { Console.WriteLine("      no NoNukeAftermath.dll given, so the fires at sea are not checked"); return; }
        try
        {
            Type mod = Assembly.LoadFrom(Path.GetFullPath("NoNukeAftermath.dll")).GetType("Talamander.NukeAftermath.Plugin", true);
            bool wanted = true;
            That(SeaBlast.Connect(new Harmony("sea"), mod, () => wanted), "Nuke Aftermath's blast, burnt ground and fires are found");

            Type fire = mod.Assembly.GetType("Talamander.NukeAftermath.GroundFires+Fire", true);
            var fires = (System.Collections.IList)Activator.CreateInstance(typeof(System.Collections.Generic.List<>).MakeGenericType(fire));
            foreach (float y in new[] { -40f, 12f, -0.5f, 0.5f, 300f })
            {
                object one = Activator.CreateInstance(fire, true);
                AccessTools.Field(fire, "pos").SetValue(one, new Vector3(0f, y, 0f));
                fires.Add(one);
            }
            MethodInfo drop = AccessTools.Method(typeof(SeaBlast), "NoFires");
            wanted = false;
            drop.Invoke(null, new object[] { fires });
            bool all = fires.Count == 5;
            wanted = true;
            drop.Invoke(null, new object[] { fires });
            That(all && fires.Count == 3, "on a shore the fires in the water go and those on land stay, and the setting switches that off");

            MethodInfo ground = AccessTools.Method(typeof(SeaBlast), "NoGround");
            object[] deep = { new Vector3(0f, Datum.LocalSeaY - 60f, 0f), true }, land = { new Vector3(0f, Datum.LocalSeaY + 5f, 0f), true };
            ground.Invoke(null, deep);
            ground.Invoke(null, land);
            That(!(bool)deep[1] && (bool)land[1], "a blast over the sea floor counts as one without ground, a blast on land doesn't");
        }
        catch (Exception e) { That(false, "Nuke Aftermath: " + (e.InnerException ?? e)); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string dump)
    {
        MethodInfo start = AccessTools.Method(typeof(Shockwave), "Start");
        That(start != null && AccessTools.Field(typeof(Shockwave), "yieldKilotons") != null && AccessTools.Field(typeof(Shockwave), "ownerID") != null,
            "the game still has the blast it hooks into");

        foreach (float kt in new[] { 0.5f, 1.5f, 20f, 250f })
        {
            var w = new Swell(kt, 1f);
            float highest = 0f, seconds = 0f, km1 = 0f;
            while (!w.Over && seconds < 1000f)
            {
                w.Advance(0.02f);
                seconds += 0.02f;
                highest = Math.Max(highest, w.OpenSeaHeight);
                if (km1 == 0f && w.Front >= 1000f) km1 = w.OpenSeaHeight;
            }
            That(highest > 4f && highest <= 45f && w.Range <= 6000f && w.OpenSeaHeight < 0.01f,
                $"{kt} kt: {highest:0} m at most, {km1:0} m after 1 km, runs {w.Range / 1000f:0.0} km in {seconds:0} s and sinks away");
        }

        // Land in the east from 1000 m out: flat for the wave there, open sea in the west.
        var wave = new Swell(20f, 1f);
        Action<Swell, Func<float, float, float>, float> run = (w, ground, to) =>
        {
            while (w.Front < to)
            {
                w.Advance(0.016f);
                for (int i = 0; i < 24; i++)
                {
                    float e, n;
                    int d = w.NextProbe(out e, out n);
                    w.Ground(d, ground(e, n));
                }
            }
        };
        run(wave, (e, n) => e > 1000f ? 3f : 0f, 1200f);
        float ashore = wave.HeightTowards(1f, 0f);
        run(wave, (e, n) => e > 1000f ? 3f : 0f, 2500f);
        That(ashore > 3f && wave.HeightTowards(1f, 0f) < 1f && wave.HeightTowards(-1f, 0f) > 5f,
            $"flat land: still {ashore:0} m high after about 100 m ashore, gone 1.4 km inland, unhurt in the other directions");
        var cliff = new Swell(20f, 1f);
        run(cliff, (e, n) => e > 1000f ? 200f : 0f, 1300f);
        That(cliff.HeightTowards(1f, 0f) < 2f, "a cliff stops it");

        That(WaveRunner.Share(10f, 2f) == 1f && WaveRunner.Share(10f, 8f) == 0.5f && WaveRunner.Share(10f, 12f) == 0f && WaveRunner.Share(5f, -2f) == 1f,
            "what stands deep in the wave breaks, what stands or flies above it stays whole");
        That(Plugin.HighestBlast(1f) == 25f && Plugin.HighestBlast(1000f) == 100f, "only a blast near the water counts");

        var points = new Vector3[WaveLook.PointCount];
        var normals = new Vector3[WaveLook.PointCount];
        var fresh = new Swell(20f, 1f);
        run(fresh, (e, n) => 0f, 700f);
        fresh.Shape(points, normals);
        That(points.All(p => !float.IsNaN(p.y)) && normals.All(n => Math.Abs(n.magnitude - 1f) < 1e-3f && n.y > 0f), "the shape is whole");
        if (dump != null) Dump(dump, points, normals);

        for (int i = 0; i < 200; i++) fresh.Shape(points, normals);
        var clock = Stopwatch.StartNew();
        const int rounds = 2000;
        for (int i = 0; i < rounds; i++)
        {
            for (int p = 0; p < 24; p++)
            {
                float e, n;
                fresh.Ground(fresh.NextProbe(out e, out n), 0f);
            }
            fresh.Shape(points, normals);
        }
        double ms = clock.Elapsed.TotalMilliseconds / rounds;
        That(ms < 1.0, $"its sums take {ms:0.00} ms a frame here (without the game's ground checks and the drawing)");
    }

    private static void Dump(string folder, Vector3[] points, Vector3[] normals)
    {
        using (var f = new BinaryWriter(File.Create(Path.Combine(folder, "mesh.bin"))))
            for (int i = 0; i < points.Length; i++)
                foreach (float v in new[] { points[i].x, points[i].y, points[i].z, normals[i].x, normals[i].y, normals[i].z }) f.Write(v);
        using (var f = new BinaryWriter(File.Create(Path.Combine(folder, "picture.bin"))))
            foreach (Color32 c in WaveLook.Picture()) { f.Write(c.r); f.Write(c.g); f.Write(c.b); f.Write(c.a); }
    }
}
