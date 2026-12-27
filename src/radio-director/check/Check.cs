using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using RadioDirector;

/// <summary>Patches the real game's code and lets it send messages through the missions' stories. Started by run.sh.</summary>
internal static class Check
{
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> warnings = new List<string>();

    private static void Main()
    {
        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, Path.GetFullPath("bepinex.cfg"), null);
        AccessTools.Property(typeof(BepInEx.Paths), "CachePath").SetValue(null, Path.GetFullPath("cache"), null);
        var config = new ConfigFile(Path.GetFullPath("radio.cfg"), true);
        Set("Enabled", config.Bind("Radio", "Enabled", true));
        Set("Reactions", config.Bind("Radio", "Reactions In Every Mission", Amount.Normal));
        Set("Volume", config.Bind("Radio", "Volume", 0.9f));
        var log = new ManualLogSource("check");
        log.LogEvent += (sender, e) => { if (e.Level == LogLevel.Warning) warnings.Add(e.Data.ToString()); };
        typeof(Plugin).GetField("Log", All).SetValue(null, log);

        Type speech = typeof(Plugin).Assembly.GetType("RadioDirector.Speech"), events = typeof(Plugin).Assembly.GetType("RadioDirector.Events");
        speech.GetMethod("ReadPacks", All).Invoke(null, new object[] { Path.GetFullPath("packs") });
        var harmony = new Harmony("check");
        events.GetMethod("Install", All).Invoke(null, new object[] { harmony });
        Expect("nothing is missing in this version of the game: " + string.Join("; ", warnings), warnings.Count == 0);
        Expect("six places of the game are listened to", harmony.GetPatchedMethods().Count() == 6);
        typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.BattleWatch").GetMethod("Install", All).Invoke(null, new object[] { harmony });
        Expect("the reactions find their places too: " + string.Join("; ", warnings), warnings.Count == 0);
        Expect("nine places are listened to with the reactions", harmony.GetPatchedMethods().Count() == 9);

        CheckSquadronNames();

        var director = (Director)speech.GetField("Director", All).GetValue(null);
        object host = FormatterServices.GetUninitializedObject(typeof(Plugin));
        object messages = FormatterServices.GetUninitializedObject(typeof(MissionMessages));
        MethodInfo show = typeof(MissionMessages).GetMethod("ShowMessgeLocal", All);
        foreach (string file in Directory.GetFiles("packs", "script.json", SearchOption.AllDirectories))
        {
            Script script = Script.Parse(File.ReadAllText(file));
            speech.GetMethod("Begin", All).Invoke(null, new[] { host, script.Mission });
            Expect(script.Mission + " listens", Radio.Listens("message"));
            var start = new Happening("mission started");
            Radio.Raise(ref start); // what the older compiler makes of "in"
            Script.Trigger first = script.Triggers.First(t => t.On == "message");
            // The game's own code puts the text on the screen, which would fail here: so nothing fails if ours takes over.
            show.Invoke(messages, show.GetParameters().Select((p, i) => i == 0 ? first.When.Text : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray());
            Cue? cue = director.Next(1f, false);
            Expect(script.Mission + " speaks its first message", cue != null && cue.Value.Line.Id == first.Play[0][0]);
        }
        speech.GetMethod("Begin", All).Invoke(null, new[] { host, "Another mission" });
        Expect("other missions are left alone", !Radio.Listens("message"));
    }

    /// <summary>With a stand-in that has the same shape as Overwatch 1.12. Give OVERWATCH the path of the real one to try that.</summary>
    private static void CheckSquadronNames()
    {
        Assembly overwatch = Assembly.LoadFrom(Environment.GetEnvironmentVariable("OVERWATCH") ?? Path.GetFullPath("Overwatch.dll"));
        typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.Callsigns").GetMethod("Install", All).Invoke(null, new object[] { new Harmony("names"), "packs" });
        Expect("Overwatch is as expected: " + string.Join("; ", warnings), warnings.Count == 0);
        MethodInfo nameOf = AccessTools.Method(overwatch.GetType("Overwatch.Game.CallsignRoster"), "Override");
        Type unit = nameOf.GetParameters()[0].ParameterType;
        Func<string, uint, string, bool, string> name = (key, id, settings, aircraft) =>
        {
            object u = Activator.CreateInstance(unit);
            unit.GetField("Id", All).SetValue(u, id);
            unit.GetField("DefinitionKey", All).SetValue(u, key);
            unit.GetField("IsAircraft", All).SetValue(u, aircraft);
            return (string)nameOf.Invoke(null, new[] { u, settings });
        };
        Expect("a type without an aircraft in the air gets no name", name("F15E_Dummy", 0, "", true) == null);
        string first = name("one", 1, "", true);
        Expect("two of a type share a name", first != null && name("one", 2, "", true) == first);
        Expect("another type has another", name("two", 3, "", true) != null && name("two", 3, "", true) != first);
        Expect("the player's setting wins", name("one", 1, "one=Rooster", true) == "Rooster");
        Expect("ships keep Overwatch's names", name("ship", 4, "", false) == null);
    }

    private static void Set(string property, object value) => typeof(Plugin).GetProperty(property, All).SetValue(null, value, null);

    private static void Expect(string what, bool ok)
    {
        Console.WriteLine((ok ? "ok      " : "FAILED  ") + what);
        if (!ok) Environment.ExitCode = 1;
    }
}
