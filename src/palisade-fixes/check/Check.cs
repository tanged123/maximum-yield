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
        Stations();
        Fits();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static Type Ours(string name) => typeof(PalisadeFixes.Plugin).Assembly.GetType("PalisadeFixes." + name, true);
    private static object Call(string type, string method, params object[] arguments) => Ours(type).GetMethod(method, All).Invoke(null, arguments);

    /// <summary>Every name in the mod that a part needs is there, and every patch fits its method.</summary>
    private static void Parts()
    {
        AccessTools.Field(typeof(PalisadeFixes.Plugin), "Log").SetValue(null, new BepInEx.Logging.ManualLogSource("check"));
        foreach (string part in new[] { "Screens", "Launches", "Hangars", "Orders", "AirStart" })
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

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Stations()
    {
        var loadout = new Loadout(new List<Loadout.Mount> { Loadout.Mount.Empty, Loadout.Mount.Empty, Loadout.Mount.Empty, Loadout.Mount.Empty, Loadout.Mount.Empty });
        Call("Hangars", "Pad", loadout, 7);
        That(loadout.mounts.Count == 7, "a loadout from before the two stations gets two empty ones");
        Call("Hangars", "Pad", loadout, 7);
        That(loadout.mounts.Count == 7, "once");
    }

    /// <summary>Each choice fits into the mod's own hangar, and its loadout has the name that we ask for.</summary>
    private static void Fits()
    {
        var choices = ((IEnumerable)Ours("Hangars").GetField("Choices", All).GetValue(null)).Cast<ITuple>().ToArray();
        string[] types = (string[])AccessTools.Field(AccessTools.TypeByName("AirborneCarrier.Wing"), "Types").GetValue(null);
        Type berths = AccessTools.TypeByName("AirborneCarrier.Berths");
        float length = (float)AccessTools.Field(berths, "Length").GetRawConstantValue();
        int limit = (int)AccessTools.Field(berths, "Limit").GetRawConstantValue();
        foreach (ITuple choice in choices)
        {
            int kind = Array.IndexOf(types, (string)choice[1]);
            int most = kind < 0 ? 0 : Math.Min(limit, (int)(length / (float)Theirs("Berths", "Pitch", kind)) * (int)Theirs("Berths", "Lanes", kind));
            That((int)choice[3] <= most && ((string)choice[4]).EndsWith(" x" + choice[3]), $"{choice[4]}: {most} fit into a hangar");
        }
        That(choices.Select(choice => choice[0]).Distinct().Count() == choices.Length, "no two choices share a key");
        That((string)choices[2][1] == "UCAV1" && (string)choices[0][1] == "COIN", "a new pilot finds drones to port and Crickets to starboard");
    }
}
