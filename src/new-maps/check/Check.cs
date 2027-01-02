// Runs the plugin's code on the real game outside the game: every patch must find its place, every method must fit this game
// version, and every map file in data/ must be readable. How the maps look and fly can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NewMaps;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Skip(1).Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Patches();
        Methods();
        Detail();
        Pieces();
        Maps(folders[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Patches()
    {
        var harmony = new Harmony("check");
        foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly).Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0))
            try
            {
                var done = harmony.CreateClassProcessor(type).Patch();
                That(done != null && done.Count > 0, type.Name + " finds its place in the game");
            }
            catch (Exception e) { That(false, type.Name + ": " + (e.InnerException ?? e).Message); }
    }

    // Compiling a method fails where it names something this version of the game lacks or keeps private.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Methods()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        MethodBase[] ours = AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly).Where(t => !t.ContainsGenericParameters)
            .SelectMany(t => t.GetMethods(any).Cast<MethodBase>().Concat(t.GetConstructors(any)))
            .Where(m => !m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() != null).ToArray();
        string broken = "";
        foreach (MethodBase method in ours)
            try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
            catch (Exception e) { broken += "\n      " + method.DeclaringType.Name + "." + method.Name + ": " + e.Message; }
        That(ours.Length > 200 && broken == "", $"all {ours.Length} methods fit this game" + broken);
    }

    // The ground must never change its detail in a visible jump, whatever the graphics card reports.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Detail()
    {
        var detail = new GroundDetail();
        float before = detail.PixelError, jump = 1f, most = before;
        Action<int, int> read = (pieces, times) =>
        {
            for (int i = 0; i < times; i++, before = detail.PixelError)
            {
                detail.Read(pieces);
                jump = Math.Max(jump, Math.Max(detail.PixelError / before, before / detail.PixelError));
                most = Math.Max(most, detail.PixelError);
            }
        };
        for (int i = 0; i < 20; i++) { read(1500, 50); read(int.MaxValue, 5); read(0, 1); }
        That(jump < 1.011f && most < 2.2f, $"false readings barely touch the ground's detail (steps of {jump:F3}, {most:F2} pixels at most)");
        read(7000, 500);
        That(jump < 1.011f && most == GroundDetail.Coarsest, "a crowded view stops at " + most + " pixels");
        read(2000, 500);
        That(jump < 1.011f && detail.PixelError == GroundDetail.Finest, "an easy view gets all its detail back");
    }

    // Every finest cell of a made-up mountain map that the camera sees must lie in exactly one chosen piece, also when the list is far too short.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Pieces()
    {
        const int res = 1024, depth = 6;
        const float cell = 25f, metres = res * cell, west = -metres / 2f;
        var heights = new float[res * res];
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++) heights[z * res + x] = (float)(900.0 * Math.Sin(x * .021) * Math.Cos(z * .034) + 60.0 * Math.Sin(x * .9 + z * .7));
        float[] nodes = TerrainQuadtree.BuildNodes(heights, res, depth, cell);
        foreach (int room in new[] { 4096, 100, 1 })
        {
            var pieces = new GroundPieces(nodes, depth, west, west, metres, room);
            int cells = 1 << depth, holes = 0, doubled = 0, seen = 0, most = 0, control = 0;
            for (int view = 0; view < 64; view++)
            {
                double yaw = view * .7;
                pieces.CameraX = (float)(6000.0 * Math.Sin(view));
                pieces.CameraY = 150f + 40f * view;
                pieces.CameraZ = (float)(6000.0 * Math.Cos(view * 1.3));
                pieces.SplitFactor = TerrainQuadtree.SplitFactor(1440f, 60f, 2f);
                // Two upright planes, 45 degrees to either side of where the camera looks; the other four let everything through.
                for (int i = 0; i < 6; i++)
                {
                    double way = yaw + (i == 0 ? .785 : -.785);
                    float a = i < 2 ? (float)Math.Sin(way) : 0f, c = i < 2 ? (float)Math.Cos(way) : 0f;
                    pieces.Planes[4 * i] = a;
                    pieces.Planes[4 * i + 1] = 0f;
                    pieces.Planes[4 * i + 2] = c;
                    pieces.Planes[4 * i + 3] = i < 2 ? -(a * pieces.CameraX + c * pieces.CameraZ) : 1f;
                }
                pieces.Choose();
                most = Math.Max(most, pieces.Count);
                var times = new int[cells * cells];
                for (int i = 0; i < pieces.Count; i++)
                {
                    (int d, int px, int pz) = TerrainQuadtree.Decode(pieces.Visible[i]);
                    int wide = cells >> d;
                    for (int z = pz * wide; z < (pz + 1) * wide; z++)
                        for (int x = px * wide; x < (px + 1) * wide; x++) times[z * cells + x]++;
                }
                float size = metres / cells;
                for (int z = 0; z < cells; z++)
                    for (int x = 0; x < cells; x++)
                    {
                        float mx = west + (x + .5f) * size, mz = west + (z + .5f) * size;
                        bool inView = true;
                        for (int i = 0; i < 2; i++) inView &= pieces.Planes[4 * i] * mx + pieces.Planes[4 * i + 2] * mz + pieces.Planes[4 * i + 3] > 0f;
                        if (times[z * cells + x] > 1) doubled++;
                        if (!inView) { if (times[z * cells + x] == 0) control++; continue; }
                        seen++;
                        if (times[z * cells + x] == 0) holes++;
                    }
            }
            That(holes == 0 && doubled == 0 && seen > 10000 && most <= room && (room == 1 || control > 10000),
                $"no holes in the ground with room for {room} pieces ({most} used, {seen} places in view, {holes} without ground, {doubled} drawn twice)");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Maps(string data)
    {
        if (!Directory.Exists(data)) { Console.WriteLine("      no data folder here, so the map files are not checked"); return; }
        foreach (string file in Directory.GetFiles(data, "*.map.json"))
        {
            string id = Path.GetFileName(file).Replace(".map.json", "");
            MapManifest map = MapManifest.Parse(File.ReadAllText(file));
            string problem = map == null ? "empty" : map.Problem();
            That(problem == null && map.id == id, id + ": the description is complete" + (problem == null ? "" : ": " + problem));
            string bundle = Path.Combine(data, id + ".bsmap");
            That(File.Exists(bundle) && new FileInfo(bundle).Length == map.bundleBytes, id + ": the map file has the size its description names");
        }
    }
}
