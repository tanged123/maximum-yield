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
