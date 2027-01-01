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
        CheckPilots();
        CheckCrews();
        CheckShips();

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

    /// <summary>The same stand-in, or the real Overwatch: a call by a pilot of ours, and one by a pilot who isn't.</summary>
    private static void CheckPilots()
    {
        Assembly overwatch = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Overwatch");
        Directory.CreateDirectory("pilots-pack/pilots");
        foreach (string clip in new[] { "calm", "fight", "two" }) File.WriteAllText("pilots-pack/pilots/" + clip + ".ogg", clip);
        File.WriteAllText("pilots-pack/pilots/pilots.json", @"{'calm': ['air_landed'],
            'callsigns': {'Viper 2-1': {'voice': 'a', 'text': 'Viper two-one', 'calm': 'calm.ogg', 'fight': 'fight.ogg'}},
            'voices': {'a': {'air_fox_two': [{'file': 'two.ogg', 'text': 'Fox two.'}]}}}".Replace((char)39, '"'));
        typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.PilotVoices").GetMethod("Install", All)
            .Invoke(null, new object[] { new Harmony("pilots"), Path.GetFullPath("pilots-pack") });
        Expect("Overwatch's recordings are as expected: " + string.Join("; ", warnings), warnings.Count == 0);

        Expect("every recording is prepared before anyone calls", Prepared("PilotVoices", 3) && warnings.Count == 0);

        Type castType = overwatch.GetType("Overwatch.Audio.ProductionCast"), libraryType = overwatch.GetType("Overwatch.Speech.RecordedRadioLibrary");
        object cast = Activator.CreateInstance(castType, true), library = Activator.CreateInstance(libraryType, true);
        Func<string, string> voiceOf = callsign => (string)castType.GetMethod("CapturedPilotVoice", All).Invoke(cast, new object[] { callsign });
        string voice = voiceOf("Viper 2-1").Substring("__radio_pool__:".Length);
        Expect("a pilot of ours has a voice of ours", voice.Contains("Viper 2-1") && Radio.HasOwnVoice("Viper 2-1"));
        Expect("others don't", (voiceOf("Nomad 1-1") ?? "").Contains("Nomad") == false && !Radio.HasOwnVoice("Nomad 1-1"));
        Expect("a drone has nobody to speak", voiceOf("Gopher 1-1") == null && castType.GetMethod("AssignedVoice", All).Invoke(cast, new object[] { "air", "Kestrel 1-1" }) != null
            && castType.GetMethod("AssignedVoice", All).Invoke(cast, new object[] { "air", "Dart 2-1" }) == null);
        Type uncrewed = typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.Uncrewed");
        Func<string, bool> drone = key => (bool)uncrewed.GetMethod("IsKey", All).Invoke(null, new object[] { key });
        Expect("drones are known by their type", new[] { "UCAV1", "P_MiniDrone1", "JP_FQ20_A", "JP_FQ20_AN", "qs46", "baanish_q4d_volley", "UGV1_SAM" }.All(drone)
            && !drone("JP_FS20_E") && !drone("CargoJet1") && !drone(null));
        var named = (Dictionary<string, string>)uncrewed.GetMethod("Named", All).Invoke(null, new object[] { new Dictionary<string, string> { ["P_MiniDrone1"] = "Gnat" } });
        Expect("a drone without a name gets a drone's, not a pilot's", named["P_MiniDrone1"] == "Gnat" && named["JP_FQ20_A"] == "Gopher");
        Expect("hit by a friend it is the same", (string)castType.GetMethod("AssignedVoice", All).Invoke(cast, new object[] { "air", "Viper 2-1" }) == voice);

        var call = new object[] { voice, "air_fox_two", new Dictionary<string, string>(), null, null };
        MethodInfo pick = libraryType.GetMethod("TryPickFresh", All);
        Expect("Overwatch finds our recording", (bool)pick.Invoke(library, call));
        Type line = call[4].GetType();
        Expect("with callsign and phrase", (string)line.GetField("Text", All).GetValue(call[4]) == "Viper two-one. Fox two.");
        object recipe = line.GetField("Recipe", All).GetValue(call[4]);
        string parts = string.Join(" ", (string[])recipe.GetType().GetField("Files", All).GetValue(recipe));
        Expect("made of the recording for a fight and the phrase", parts.IndexOf("fight.ogg") >= 0 && parts.IndexOf("two.ogg") > parts.IndexOf("fight.ogg"));
        Expect("an event nobody recorded stays silent", !(bool)pick.Invoke(library, new object[] { voice, "air_landed", new Dictionary<string, string>(), null, null }));
    }

    private static bool Prepared(string voices, int count)
    {
        object recordings = typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield." + voices).GetField("recordings", All).GetValue(null);
        PropertyInfo prepared = recordings.GetType().GetProperty("Prepared", All);
        for (int i = 0; i < 100 && (int)prepared.GetValue(recordings, null) < count; i++) System.Threading.Thread.Sleep(50);
        return (int)prepared.GetValue(recordings, null) == count;
    }

    /// <summary>With the stand-in only, whose lines are made up here: crews and towers of ours, and those that stay Overwatch's.</summary>
    private static void CheckCrews()
    {
        Assembly overwatch = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Overwatch");
        Type libraryType = overwatch.GetType("Overwatch.Speech.RecordedRadioLibrary"), line = overwatch.GetType("Overwatch.Speech.RecordedRadioLine");
        var lines = libraryType.GetField("Lines", All)?.GetValue(null) as System.Collections.IDictionary;
        if (lines == null) return; // the real Overwatch
        Directory.CreateDirectory("crews-pack/crews");
        foreach (string clip in new[] { "calm", "fight", "go", "help1", "help2", "clear" }) File.WriteAllText("crews-pack/crews/" + clip + ".ogg", clip);
        File.WriteAllText("crews-pack/crews/crews.json", @"{'calm': ['tac_moving'],
            'callsigns': {'Hunter 2': {'voice': 'a', 'text': 'Hunter two', 'calm': 'calm.ogg', 'fight': 'fight.ogg'}},
            'voices': {'a': {'tac_moving': [{'file': 'go.ogg', 'text': 'Off we go.'}],
                'support_pack_armor/urgent': [{'file': 'help1.ogg', 'text': 'Tanks!'}, {'file': 'help2.ogg', 'text': 'More tanks!'}]}},
            'towers': {'The Farm': {'voice': 'b', 'lines': {'Cleared.': {'file': 'clear.ogg', 'text': 'Cleared, dear.'}}}}}".Replace((char)39, '"'));
        Type crews = typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.CrewVoices");
        crews.GetMethod("Install", All).Invoke(null, new object[] { new Harmony("crews"), Path.GetFullPath("crews-pack") });
        Expect("the crews' recordings are prepared: " + string.Join("; ", warnings), Prepared("CrewVoices", 6) && warnings.Count == 0);

        Action<string, string, string, string> has = (key, text, delivery, place) =>
        {
            object l = Activator.CreateInstance(line, true);
            foreach (var fact in new Dictionary<string, string> { { "Voice", "unit-1" }, { "Key", key }, { "Text", text }, { "Delivery", delivery }, { "Location", place } })
                line.GetField(fact.Key, All).SetValue(l, fact.Value);
            lines["unit-1/" + key] = l;
        };
        has("tac_moving", "Hunter two. Moving.", "composed", null);
        has("support_pack_armor", "Hunter two! Armor!", "urgent", "none");
        has("armor_help_location", "Hunter two! Armor at Maris!", "urgent", "Maris");
        has("tower_proc_takeoff", "Cleared.", null, null);
        MethodInfo pick = libraryType.GetMethod("TryPickFresh", All);
        object library = Activator.CreateInstance(libraryType, true);
        Func<string, string, string, Delegate, string> say = (key, slot, who, fresh) =>
        {
            var call = new object[] { "unit-1", key, new Dictionary<string, string> { { slot, who } }, fresh, null };
            return (bool)pick.Invoke(library, call) ? (string)line.GetField("Text", All).GetValue(call[4]) : null;
        };
        Expect("a crew of ours says it in its own words", say("tac_moving", "ground_callsign", "Hunter 2", null) == "Hunter two. Off we go." && Radio.HasOwnVoice("Hunter 2"));
        Expect("another crew keeps Overwatch's", say("tac_moving", "ground_callsign", "Hunter 1", null) == "Hunter two. Moving." && !Radio.HasOwnVoice("Hunter 1"));
        Expect("and so does a line that names a place", say("armor_help_location", "ground_callsign", "Hunter 2", null) == "Hunter two! Armor at Maris!");
        string first = say("support_pack_armor", "ground_callsign", "Hunter 2", null), second = say("support_pack_armor", "ground_callsign", "Hunter 2", null);
        Expect("a phrase returns only after the others", first != second && first.EndsWith("anks!") && second.EndsWith("anks!"));
        Delegate never = Delegate.CreateDelegate(typeof(Predicate<>).MakeGenericType(line), typeof(Check).GetMethod("Never", All));
        Expect("no call if Overwatch has heard them all", say("support_pack_armor", "ground_callsign", "Hunter 2", never) == null);

        var shifts = new HashSet<string>();
        bool steady = true;
        for (int mission = 0; mission < 40; mission++)
        {
            crews.GetMethod("NewMission", All).Invoke(null, null);
            string now = say("tower_proc_takeoff", "tower_station", "The Farm", null);
            shifts.Add(now);
            steady &= say("tower_proc_takeoff", "tower_station", "APPROACH|The Farm", null) == now;
            for (int i = 0; i < 5; i++) steady &= say("tower_proc_takeoff", "tower_station", "The Farm", null) == now;
        }
        Expect("both controllers work at a tower, one in each mission", steady && shifts.SetEquals(new[] { "Cleared.", "Cleared, dear." }));
        Expect("other towers keep theirs", say("tower_proc_takeoff", "tower_station", "Maris Airport", null) == "Cleared.");
        Expect("Overwatch's own lines are as they were", (string)line.GetField("Text", All).GetValue(lines["unit-1/tower_proc_takeoff"]) == "Cleared." && warnings.Count == 0);
    }

    private static void CheckShips()
    {
        Type comms = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Overwatch").GetType("Overwatch.Comms.CommsDirector");
        Type ships = typeof(Plugin).Assembly.GetType("RadioDirector.Battlefield.ShipCalls");
        ships.GetMethod("Install", All).Invoke(null, new object[] { new Harmony("ships") });
        Expect("Overwatch's ships are as expected: " + string.Join("; ", warnings), warnings.Count == 0);
        MethodInfo send = comms.GetMethod("Send");
        if (send == null) return; // the real Overwatch
        object director = Activator.CreateInstance(comms, true);
        Func<string, bool, bool> says = (key, controller) => (bool)send.Invoke(director, new object[] { key, controller });
        Expect("a ship reports a leak once in a while", says("condition_flood", false) && !says("condition_flood", false));
        Expect("other news goes through", says("condition_fire", false) && says("condition_urgent", false) && says("condition_urgent", false) && says("hit", true) && says("hit", true));
        ships.GetMethod("NewMission", All).Invoke(null, null);
        Expect("and again in the next mission", says("condition_flood", false));
    }

    private static bool Never(object line) { return false; }

    private static void Set(string property, object value) => typeof(Plugin).GetProperty(property, All).SetValue(null, value, null);

    private static void Expect(string what, bool ok)
    {
        Console.WriteLine((ok ? "ok      " : "FAILED  ") + what);
        if (!ok) Environment.ExitCode = 1;
    }
}
