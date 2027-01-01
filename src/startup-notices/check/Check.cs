// Runs the plugin's patches on the real Blueprinter code outside the game. run.sh stubs Unity's native
// calls first, so whether Unity still logs the mesh errors can only be seen in the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using StartupNotices;
using UnityEngine;

internal static class Check
{
    private const string Tagged = "0.35.4_acecombatreloads-v1.3";
    private static readonly Harmony Harmony = new Harmony("check");
    private static int failures;

    // args: folders to load DLLs from, the HD exteriors' DLLs if installed.
    private static int Main(string[] args)
    {
        string[] folders = args.Where(Directory.Exists).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.Combine(f, name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        CheckOutdated();
        CheckFlood();
        foreach (string dll in args.Where(a => a.EndsWith("HD.dll"))) CheckExterior(Assembly.LoadFrom(dll));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    // Name, version and game version of the mods in the pack, as Blueprinter logged them (a selection).
    private static readonly string[][] Pack =
    {
        new[] { "A-55B Evictor", "1.0.2", "0.35" },
        new[] { "Aryx FS-41 Eclipse", "1.2.5", "0.35.0" },
        new[] { "ErogeNavalCollection", "0.1.77", "0.35.4" },
        new[] { "1509_PalaFighter1", "1.0.2", "0.34.6" },
        new[] { "PhoenixShipPack", "0.2.1", "0.34.2" },
        new[] { "FQ-106", "2.4.0", "0.34.2" },
        new[] { "J-36 Yulong", "0.0.17", "0.34.6" },
    };

    private static void CheckOutdated()
    {
        var log = new ManualLogSource("check");
        StartupNotices.Plugin.Log = log;
        var blueprinter = (Blueprinter.Plugin)FormatterServices.GetUninitializedObject(typeof(Blueprinter.Plugin));
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(blueprinter, new IntPtr(1));
        AccessTools.Field(typeof(BepInEx.BaseUnityPlugin), "<Logger>k__BackingField").SetValue(blueprinter, log);
        Blueprinter.Plugin.Instance = blueprinter;

        That(Reported(Tagged).Count == Pack.Length, "without the plugin, every mod is reported (the bug)");
        OutdatedCheck.Install(Harmony);

        OutdatedCheck.IsLoaded = _ => true;
        That(Reported(Tagged).Count == 0, "nothing in the pack is reported");
        That(Reported("0.35.4").Count == 0, "the same without Ace Combat Reloads");
        That(Reported(Tagged, new[] { "New Mod", "1.0", "0.34.6" }).SequenceEqual(new[] { "New Mod  1.0" }), "a new 0.34 mod is reported");
        That(Reported(Tagged, new[] { "FQ-106", "2.5.0", "0.34.6" }).SequenceEqual(new[] { "FQ-106  2.5.0" }), "another version of a covered mod is reported");
        That(Reported("0.36.0_acecombatreloads-v1.3").Count == Pack.Length, "after a game update to 0.36, every mod is reported");

        OutdatedCheck.IsLoaded = guid => guid != "tanged123.erogecompat";
        That(Reported(Tagged).SequenceEqual(new[] { "J-36 Yulong  0.0.17" }), "a covered mod is reported when its helper is missing");
    }

    private static List<string> Reported(string game, params string[][] extra)
    {
        Blueprinter.Plugin.Instance.GameVersion = game;
        var registry = new BundleRegistry();
        foreach (string[] mod in Pack.Concat(extra))
            registry.Bundles.Add(new LoadedBundle { Manifest = new PatchManifest { modName = mod[0], modVersion = mod[1], gameVersion = mod[2] } });
        AccessTools.Method(typeof(BundleRegistry), "CheckOutdatedMods").Invoke(registry, null);
        return registry.OutdatedMods;
    }

    // The exteriors count 120 frames before they load anything, so the count shows whether they run. The Chicane has none.
    private static void CheckExterior(Assembly exterior)
    {
        string name = exterior.GetName().Name;
        That(HdExteriors.MakeWait(Harmony, exterior), name + ": can be made to wait");
        Type skins = exterior.GetType("Skins", true);
        FieldInfo frames = skins.GetField("wait", AccessTools.all);
        if (frames == null)
        {
            CheckEarlyModels(exterior);
            return;
        }
        FieldInfo aircraft = AccessTools.Field(AccessTools.TypeByName("Encyclopedia"), "Lookup");
        MethodInfo step = skins.GetMethod("Step", AccessTools.all);
        int start = (int)frames.GetValue(null);
        aircraft.SetValue(null, null);
        step.Invoke(null, null);
        That((int)frames.GetValue(null) == start, name + ": waits while the aircraft are missing");
        aircraft.SetValue(null, Activator.CreateInstance(aircraft.FieldType));
        step.Invoke(null, null);
        That((int)frames.GetValue(null) == start - 1, name + ": starts when they are loaded");
    }

    // Unity's meshes don't work here, so the mod's reader is replaced by one that only notes the name.
    private static void CheckEarlyModels(Assembly exterior)
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        foreach (string file in new[] { "cap.chm", "m_nose.mrc", "parts.txt" }) File.WriteAllText(Path.Combine(folder, file), "");
        Type plugin = exterior.GetType("ChicaneHD", true);
        FieldInfo on = plugin.GetField("on", AccessTools.all), early = plugin.GetField("preload", AccessTools.all);
        on.SetValue(null, true);
        early.SetValue(null, false);
        That(!HdExteriors.ReadModelsEarly(Harmony, exterior, folder), "ChicaneHD: left alone when its LoadEarly is off");
        early.SetValue(null, true);
        Harmony.Patch(exterior.GetType("Files", true).GetMethod("Get", AccessTools.all), prefix: new HarmonyMethod(typeof(Check), nameof(NoteModel)));
        That(HdExteriors.ReadModelsEarly(Harmony, exterior, folder) && HdExteriors.ModelsLeft == 2, "ChicaneHD: both kinds of model are listed, nothing else");
        Directory.Delete(folder, true);

        FieldInfo aircraft = AccessTools.Field(AccessTools.TypeByName("Encyclopedia"), "Lookup");
        MethodInfo next = AccessTools.Method(typeof(HdExteriors), "ReadNextModel");
        aircraft.SetValue(null, null);
        next.Invoke(null, null);
        That(ModelsRead.Count == 0, "ChicaneHD: no model is read before the aircraft are loaded");
        aircraft.SetValue(null, Activator.CreateInstance(aircraft.FieldType));
        next.Invoke(null, null);
        That(ModelsRead.Count == 1, "ChicaneHD: one model a frame");
        next.Invoke(null, null);
        next.Invoke(null, null);
        That(ModelsRead.OrderBy(m => m, StringComparer.Ordinal).SequenceEqual(new[] { "cap", "m_nose" }), "ChicaneHD: every model is read once");
    }

    private static readonly List<string> ModelsRead = new List<string>();

    private static bool NoteModel(string name)
    {
        ModelsRead.Add(name);
        return false;
    }

    private static void CheckFlood()
    {
        That(Logged("Broken", LogType.Error, 3) == 3, "without the plugin, three errors count (the bug)");
        FloodCount.Install(Harmony);
        That(Logged("NetworkManagerNuclearOption was not preloaded by menu", LogType.Error, 100) == 0, "the game's note about loading never counts");
        That(Logged("Broken", LogType.Warning, 100) == 0, "warnings don't count");
        That(Logged("Broken", LogType.Error, FloodCount.Few - 1) == 0, "a few errors don't count");
        That(Logged("Broken", LogType.Exception, 1) == FloodCount.Few, "one more, and all of them count");
        That(Logged("Broken", LogType.Error, 200) == 200, "a flood counts in full");
        TimeSpan later = TimeSpan.FromMinutes(1);
        That(FloodCount.Release(later) == 0, "the next five seconds start again");
        for (int i = 2; i < FloodCount.Few; i++) FloodCount.Release(later);
        That(FloodCount.Release(later + TimeSpan.FromSeconds(5)) == 0, "errors spread over a longer time don't add up");
    }

    /// <summary>What Blueprinter's count goes up by.</summary>
    private static int Logged(string message, LogType type, int times)
    {
        object monitor = FormatterServices.GetUninitializedObject(typeof(ErrorFloodMonitor));
        FieldInfo count = AccessTools.Field(typeof(ErrorFloodMonitor), "errors");
        for (int i = 0; i < times; i++) AccessTools.Method(typeof(ErrorFloodMonitor), "OnLog").Invoke(monitor, new object[] { message, "", type });
        return (int)count.GetValue(monitor);
    }
}
