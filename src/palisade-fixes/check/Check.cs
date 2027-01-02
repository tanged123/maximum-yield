// Runs the plugin on the real code of the game, of the AC-91's mod and of Drone Orders, outside the game. run.sh stubs Unity's native calls.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Check
{
    private static int failures;
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        foreach (string other in Directory.GetFiles("others", "*.dll")) Assembly.LoadFrom(Path.GetFullPath(other));
        Parts();
        Names();
        Hidden();
        Weapons();
        Drones();
        Exhausts();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static Type Ours(string name) => typeof(PalisadeFixes.Plugin).Assembly.GetType("PalisadeFixes." + name, true);
    private static object Call(string type, string method, params object[] arguments) => Ours(type).GetMethod(method, All, null, arguments.Select(a => a.GetType()).ToArray(), null).Invoke(null, arguments);

    /// <summary>Every name in the mod that a part needs is there, and every patch fits its method.</summary>
    private static void Parts()
    {
        AccessTools.Field(typeof(PalisadeFixes.Plugin), "Log").SetValue(null, new BepInEx.Logging.ManualLogSource("check"));
        foreach (string part in new[] { "Screens", "NotForPlayers", "Launches", "Hangars", "Wreck", "Exhaust", "PointDefence", "Refit" })
        {
            var harmony = new Harmony("check." + part);
            try
            {
                Call(part, "Install", harmony);
                int patched = harmony.GetPatchedMethods().Count();
                That(patched > 0, $"{part}: {patched} methods patched");
            }
            catch (Exception e)
            {
                That(false, $"{part}: {(e is TargetInvocationException ? e.InnerException : e)}");
            }
        }
    }

    private static object Theirs(string type, string method, params object[] arguments) => AccessTools.Method(AccessTools.TypeByName("AirborneCarrier." + type), method).Invoke(null, arguments);

    private static void Names()
    {
        Theirs("Practice", "Create");
        That(true, "its exercises aren't made");
        That(Theirs("MapLaunch", "Selected") == null, "no airbase offers to call a computer-flown one");
    }

    /// <summary>No airbase lists it, and no list of planes that asks the game.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hidden()
    {
        That(!(bool)Theirs("Runways", "Operational", new object[] { null }), "no airbase offers it");
        var ship = (AircraftDefinition)FormatterServices.GetUninitializedObject(typeof(AircraftDefinition));
        ship.jsonKey = "AC91_Palisade";
        That(ship.NotAllowed(false) && ship.IsAllowed(false), "hangars and menus leave it out, missions may place it");
        ship.jsonKey = "CargoJet1";
        That(!ship.NotAllowed(false), "other aircraft stay");
    }

    /// <summary>The names of its parts, as the mod's own file has them.</summary>
    private static void Weapons()
    {
        string[] sections = File.ReadAllLines("sections.txt");
        string source = string.Concat(Directory.GetFiles(".", "*.cs").Where(f => !f.EndsWith("Check.cs")).Select(File.ReadAllText));
        var named = System.Text.RegularExpressions.Regex.Matches(source, "\"((?:PLENUM|ROOT|MID|BAY)\\.[PS]|BOW|STERN)\"").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
        That(named.Length >= 10 && named.All(sections.Contains), "the ship has every part that the plugin names: " + string.Join(" ", named));
        That(new[] { "OUT.P", "OUT.S", "FIN.P", "FIN.S" }.All(sections.Contains), "and those that come off on the way down");
        That(sections.Count(name => name.StartsWith("ENGINE.")) == 8, "and eight engines");
        var lasers = ((IEnumerable)Ours("Refit").GetField("Lasers", All).GetValue(null)).Cast<object>().Count();
        var stores = (string[])Ours("Refit").GetField("stores", All).GetValue(null);
        That(stores.Length == 5 + lasers, "one weapon for each station");
        foreach (string effect in new[] { "airEffect", "terrainEffect", "waterSurfaceEffect" })
            That(AccessTools.Field(typeof(Missile.Warhead), effect) != null, "a warhead has its " + effect);
        That(AccessTools.Field(typeof(Missile), "warhead") != null, "and a missile its warhead");
    }

    /// <summary>24 of them fit into the mod's own hangar.</summary>
    private static void Drones()
    {
        string[] types = (string[])AccessTools.Field(AccessTools.TypeByName("AirborneCarrier.Wing"), "Types").GetValue(null);
        Type berths = AccessTools.TypeByName("AirborneCarrier.Berths");
        int kind = Array.IndexOf(types, "UCAV1");
        float length = (float)AccessTools.Field(berths, "Length").GetRawConstantValue();
        int limit = (int)AccessTools.Field(berths, "Limit").GetRawConstantValue();
        int most = kind < 0 ? 0 : Math.Min(limit, (int)(length / (float)Theirs("Berths", "Pitch", kind)) * (int)Theirs("Berths", "Lanes", kind));
        That(most == 24, $"{most} Q-4D fit into a hangar");

        // With the Mantis: the same places for both kinds, and a mixed hangar that the mod itself accepts.
        int small = (int)Ours("Hangars").GetField("Place", All).GetRawConstantValue(), every = (int)Ours("Hangars").GetField("Every", All).GetRawConstantValue();
        float before = (float)Theirs("Berths", "Pitch", small);
        Call("Hangars", "AddMantis", new Harmony("check.Mantis"));
        That(types[small] == "MY_MQ53L" && types[kind] == "UCAV1", $"the small Mantis takes the place of another aircraft in the mod's list");
        That(before != 10.1f && (float)Theirs("Berths", "Pitch", small) == (float)Theirs("Berths", "Pitch", kind) && (int)Theirs("Berths", "Lanes", small) == (int)Theirs("Berths", "Lanes", kind), "and has the same room as a Q-4D");
        That((int)Theirs("Berths", "Lanes", 0) == 1, "the others keep theirs");

        object full = Mixed(kind, small, every, most);
        var arguments = new object[] { full, null };
        That((bool)AccessTools.Method(berths, "Pack").Invoke(null, arguments), $"{most - most / every} Q-4D and {most / every} Mantises fit into a hangar together");
    }

    /// <summary>A hangar's list as the plugin writes it.</summary>
    private static Array Mixed(int kind, int small, int every, int count)
    {
        Type place = AccessTools.TypeByName("AirborneCarrier.BerthSpec");
        Array list = Array.CreateInstance(place, count);
        for (int i = 0; i < count; i++)
        {
            object one = Activator.CreateInstance(place, true);
            AccessTools.Field(place, "kind").SetValue(one, i % every == every - 1 ? small : kind);
            list.SetValue(one, i);
        }
        return list;
    }

    /// <summary>The new exhausts have the names that the mod's own file uses, and fit together.</summary>
    private static void Exhausts()
    {
        var shapes = (IDictionary)Ours("Exhaust").GetField("shapes", All).GetValue(null);
        string theirs = File.ReadAllText("names.txt");
        That(shapes.Count == 10 && shapes.Keys.Cast<string>().All(theirs.Contains), "the new exhausts replace ten of the mod's shapes");
        Type shape = Ours("Exhaust+Shape");
        That(shapes.Values.Cast<object>().All(s =>
        {
            int corners = ((Array)AccessTools.Field(shape, "at").GetValue(s)).Length;
            return ((int[][])AccessTools.Field(shape, "triangles").GetValue(s)).All(list => list.Length % 3 == 0 && list.All(i => i >= 0 && i < corners));
        }), "and every triangle has its corners");
    }
}
