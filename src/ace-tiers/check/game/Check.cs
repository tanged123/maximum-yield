// Runs the built plugin against the real NO Aces High and the game's own code, without Unity. See ../../README.md, "Check".
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

static class Check
{
    static readonly Dictionary<GameObject, object[]> parts = new Dictionary<GameObject, object[]>();
    static readonly List<string> failures = new List<string>();
    static readonly List<string> lines = new List<string>();
    static Assembly mod;
    static Type squadron, member, spawner;
    static Encyclopedia book;

    static T New<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    static void Expect(string what, bool good)
    {
        if (!good && !failures.Contains(what)) failures.Add(what);
    }

    static object Components(object owner, Type type)
    {
        object[] all = parts.TryGetValue((GameObject)owner, out object[] found) ? found : new object[0];
        return type.IsArray ? Array.CreateInstance(type.GetElementType(), 0) : all.FirstOrDefault(type.IsInstanceOfType);
    }

    static WeaponMount Mount(string name, int rounds, float price, bool missile = true, bool nuclear = false)
    {
        var info = New<WeaponInfo>();
        info.weaponName = name;
        info.costPerRound = price;
        info.missile = missile;
        info.nuclear = nuclear;
        info.effectiveness.antiAir = 1f;
        var mount = New<WeaponMount>();
        mount.name = mount.jsonKey = name + rounds;
        mount.mountName = rounds > 1 ? name + " x" + rounds : name;
        mount.info = info;
        mount.ammo = rounds;
        return mount;
    }

    static HardpointSet Station(params WeaponMount[] options)
    {
        var set = New<HardpointSet>();
        set.name = "station";
        set.weaponOptions = options.ToList();
        set.hardpoints = new List<Hardpoint> { New<Hardpoint>() };
        set.precludingHardpointSets = new List<byte>();
        return set;
    }

    static AircraftDefinition Jet(string key)
    {
        var made = New<AircraftDefinition>();
        made.jsonKey = key;
        made.unitName = key + " name";
        made.aircraftParameters = New<AircraftParameters>();
        made.unitPrefab = New<GameObject>();
        var aircraft = New<Aircraft>();
        aircraft.weaponManager = New<WeaponManager>();
        aircraft.weaponManager.hardpointSets = new[]
        {
            Station(Mount("Tactical Laser System", 1, 0f, missile: false), Mount("AAM-36 Scimitar", 2, 2f)),
            Station(Mount("MMR-S3", 2, 0.3f), Mount("AAM-36 Scimitar", 2, 2f), Mount("AAM-I", 2, 8f), Mount("AIR-2 Genie", 1, 3f, nuclear: true)),
            Station(Mount("MMR-S3", 2, 0.3f), Mount("PL-16E", 2, 4.5f), Mount("Nova", 2, 9f), Mount("LSWM (7.5kt)", 2, 9f))
        };
        parts[made.unitPrefab] = new object[] { aircraft };
        book.aircraft.Add(made);
        return made;
    }

    public static bool Book(ref Encyclopedia __result) { __result = book; return false; }

    static object Get(object owner, string field) { return AccessTools.Field(owner.GetType(), field).GetValue(owner); }
    static void Set(object owner, string field, object value) { AccessTools.Field(owner.GetType(), field).SetValue(owner, value); }

    static object Squadron(int? tier, params string[] aircraft)
    {
        object made = Activator.CreateInstance(squadron, true);
        Set(made, "Tier", tier);
        if (aircraft.Length > 0) Set(made, "Aircraft", aircraft.ToList());
        return made;
    }

    static AircraftDefinition Fly(object def)
    {
        return (AircraftDefinition)AccessTools.Method(spawner, "PickAirframe").Invoke(null, new[] { def });
    }

    static string[] Arm(object def, AircraftDefinition jet, bool lead)
    {
        object pilot = Activator.CreateInstance(member, true);
        Set(pilot, "Callsign", "Test 1");
        Set(pilot, "Lead", lead);
        MethodInfo pick = AccessTools.Method(spawner, "PickLoadout");
        object fighter = Enum.Parse(mod.GetType("NOAcesHigh.AceRole"), "Fighter");
        var args = new object[] { def, jet, null, 0f, pilot, fighter, 0f };
        var loadout = (Loadout)pick.Invoke(null, args);
        return loadout.mounts.Select(mount => mount.WeaponMount == null ? null : mount.WeaponMount.info.weaponName).ToArray();
    }

    static object Setting<T>(ConfigFile config, string name, T value)
    {
        ConfigEntry<T> entry = config.Bind("Test", name, value);
        AccessTools.Field(mod.GetType("NOAcesHigh.Plugin"), name).SetValue(null, entry);
        return entry;
    }

    sealed class Echo : ILogListener
    {
        public void LogEvent(object sender, LogEventArgs e) { lines.Add(e.Level + ": " + e.Data); }
        public void Dispose() { }
    }

    static int Main(string[] options)
    {
        MethodInfo setPath = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        setPath.Invoke(null, setPath.GetParameters().Select((p, i) => i == 0 ? (object)Path.GetFullPath("game/NuclearOption.exe") : null).ToArray());
        BepInEx.Logging.Logger.Listeners.Add(new Echo());
        AccessTools.Field(typeof(GameObject), "Fake").SetValue(null, (Func<object, Type, object>)Components);
        mod = Assembly.LoadFrom(Path.GetFullPath("lib/NOAcesHigh.dll"));
        squadron = mod.GetType("NOAcesHigh.SquadronDef");
        member = mod.GetType("NOAcesHigh.MemberDef");
        spawner = mod.GetType("NOAcesHigh.AceSpawner");

        book = New<Encyclopedia>();
        book.aircraft = new List<AircraftDefinition>();
        new Harmony("check").Patch(AccessTools.PropertyGetter(typeof(Encyclopedia), "i"), new HarmonyMethod(typeof(Check), "Book"));
        string[] keys = { "Fighter1", "F16XL", "RafaleM_AC8", "Su33_FlankerD", "JF17_Thunder", "Multirole1", "Su57_Felon", "MiG31B", "X02S_StrikeWyvern", "CFA44_Nosferatu", "Untick" };
        foreach (string key in keys) Jet(key);

        var config = new ConfigFile(Path.GetFullPath("aces.cfg"), false);
        Setting(config, "AllowedAirframes", string.Join(";", keys.Where(key => key != "MiG31B")));
        Setting(config, "DisabledWeapons", "");
        Setting(config, "MaxTier", 3);
        Setting(config, "HandmadeWeight", 0f);
        Setting(config, "RivalReturnChance", 0f);
        Setting(config, "RetreatFuel", 0.15f);
        AccessTools.Field(mod.GetType("NOAcesHigh.Plugin"), "Log").SetValue(null, new ManualLogSource("aces"));

        var info = new BepInEx.PluginInfo();
        AccessTools.Property(typeof(BepInEx.PluginInfo), "Instance").SetValue(info, New2(mod.GetType("NOAcesHigh.Plugin")));
        Chainloader.PluginInfos["NOAcesHigh"] = info;

        AccessTools.Property(typeof(Paths), "ConfigPath").SetValue(null, Path.GetFullPath("config"));
        Type pluginType = Assembly.LoadFrom(Path.GetFullPath("lib/AceTiers.dll")).GetType("AceTiers.Plugin");
        object plugin = New2(pluginType);
        AccessTools.Field(typeof(BaseUnityPlugin), "<Logger>k__BackingField").SetValue(plugin, BepInEx.Logging.Logger.CreateLogSource("Ace Tiers"));
        AccessTools.Field(typeof(BaseUnityPlugin), "<Config>k__BackingField").SetValue(plugin, new ConfigFile(Path.GetFullPath("tiers.cfg"), false));
        bool carriers = Install("c75.mothership", "MercatorStealthPods", "MercatorStealthPods.Plugin") && Install("tanged123.droneorders", "DroneOrders", "DroneOrders.Plugin");
        AccessTools.Method(pluginType, "Awake").Invoke(plugin, null);
        Expect("all seven places in NO Aces High were found and patched", new Harmony("tanged123.acetiers").GetPatchedMethods().Count() == 7);
        Expect("and the nine that show an intro", new Harmony("tanged123.acetiers.intros").GetPatchedMethods().Count() == 9);
        Expect("and the three that draw an emblem", new Harmony("tanged123.acetiers.patches").GetPatchedMethods().Count() == 3);
        Expect("and the two that a mission listens to", new Harmony("tanged123.acetiers.missions").GetPatchedMethods().Count() == 2);
        Expect("and the two that a hard manoeuvre goes through", new Harmony("tanged123.acetiers.flying").GetPatchedMethods().Count() == 2);
        CheckArrivals();
        CheckBorder(pluginType.Assembly.GetType("AceTiers.Battlefield"));
        CheckMissions(pluginType.Assembly.GetType("AceTiers.MissionAces"));
        CheckIntros(pluginType.Assembly.GetType("AceTiers.IntroScript"));
        CheckEmblems(plugin);
        if (carriers) CheckMotherships(pluginType.Assembly.GetType("AceTiers.Motherships"));
        else Console.WriteLine("C-75 Mothership or Drone Orders isn't here, so motherships are not checked");

        string[][] tiers = { new[] { "Fighter1", "F16XL", "RafaleM_AC8", "Su33_FlankerD", "JF17_Thunder" }, new[] { "Multirole1", "Su57_Felon" }, new[] { "X02S_StrikeWyvern", "CFA44_Nosferatu" } };
        for (int tier = 1; tier <= 3; tier++)
        {
            string last = null;
            for (int i = 0; i < 200; i++)
            {
                object def = Squadron(tier);
                AircraftDefinition jet = Fly(def);
                Expect("tier " + tier + " flies its own jets, only ticked ones", jet != null && tiers[tier - 1].Contains(jet.jsonKey));
                Expect("no jet twice in a row", jet.jsonKey != last);
                last = jet.jsonKey;
                string[] leader = Arm(def, jet, true), wingman = Arm(def, jet, false);
                Expect("never nuclear", !leader.Concat(wingman).Contains("AIR-2 Genie"));
                Expect("super weapons on the leader of tier 3 only", leader.Contains("Tactical Laser System") == (tier == 3) && !wingman.Contains("Tactical Laser System"));
                Expect("no boss missiles below tier 3", tier == 3 || !leader.Contains("AAM-I"));
                Expect("nothing over the price limit below tier 3", tier == 3 || !leader.Contains("Nova"));
                Expect("tier 1 has ordinary missiles", tier != 1 || leader.All(name => name == null || name == "MMR-S3"));
            }
        }

        Expect("a jet asked for by name stays", Enumerable.Range(0, 20).All(_ => Fly(Squadron(3, "Fighter1")).jsonKey == "Fighter1"));
        object ours = Squadron(3, "X02S_StrikeWyvern", "CFA44_Nosferatu");
        Set(ours, "Handmade", true);
        Set(ours, "Folder", "x/Grey-Wolves-modded");
        Expect("our copies use every jet they list", Enumerable.Range(0, 20).Select(_ => Fly(ours).jsonKey).Distinct().Count() == 2);
        object plain = Squadron(3, "RafaleM_AC8");
        Set(plain, "Handmade", true);
        Set(plain, "Folder", "x/Harbour-Watch-modded");
        AircraftDefinition rafale = Fly(plain);
        Expect("ours are armed as bosses in an ordinary jet", Arm(plain, rafale, true).Contains("Tactical Laser System") &&
            // Which of the dear missiles it takes is up to chance.
            Enumerable.Range(0, 20).Any(_ => Arm(plain, rafale, false).Contains("Nova")));
        Expect("a wingman still has no super weapons", !Arm(plain, rafale, false).Contains("Tactical Laser System"));
        IList pair = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(member));
        for (int i = 0; i < 2; i++) pair.Add(Activator.CreateInstance(member, true));
        Set(plain, "Members", pair);
        Expect("both of a pair have them", Arm(plain, rafale, false).Contains("Tactical Laser System"));
        Set(plain, "Folder", "x/Harbour-Watch");
        Expect("other files are armed by the jet", !Arm(plain, rafale, true).Contains("Tactical Laser System"));
        Set(ours, "Folder", "x/Grey-Wolves");
        Expect("other files keep their first jet", Enumerable.Range(0, 20).All(_ => Fly(ours).jsonKey == "X02S_StrikeWyvern"));

        // The launch itself needs a mission, so only the tier is looked at: with no target side it stops right after.
        MethodInfo spawn = AccessTools.Method(spawner, "SpawnInner");
        Func<object, int, int?> launch = (def, index) =>
        {
            object[] args = spawn.GetParameters().Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            args[0] = def;
            args[Array.FindIndex(spawn.GetParameters(), p => p.Name == "encounterIndex")] = index;
            spawn.Invoke(null, args);
            return (int?)Get(def, "Tier");
        };
        MethodInfo untitled = AccessTools.Method(pluginType, "LeaveUntitled");
        Func<string, bool, string> tagline = (title, written) =>
        {
            object def = Squadron(null), flight = Activator.CreateInstance(mod.GetType("NOAcesHigh.ActiveEncounter"), true);
            Set(def, "Title", title);
            Set(def, "Handmade", written);
            Set(flight, "Title", title ?? "Invented");
            untitled.Invoke(null, new[] { def, flight });
            return (string)Get(flight, "Title");
        };
        Expect("a named squadron without a tagline has none", tagline(null, true) == "");
        Expect("one with a tagline keeps it", tagline("The Old Guard", true) == "The Old Guard");
        Expect("a generated squadron keeps the mod's", tagline(null, false) == "Invented");
        var first = Enumerable.Range(0, 300).Select(_ => launch(Squadron(null), 0)).ToList();
        var later = Enumerable.Range(0, 300).Select(_ => launch(Squadron(null), 5)).ToList();
        Expect("first squadrons are tier 1 and 2", first.Contains(1) && first.Contains(2) && !first.Contains(3));
        Expect("later squadrons are tier 2 and 3", later.Contains(2) && later.Contains(3) && !later.Contains(1));
        Expect("a tier that was asked for stays", launch(Squadron(3), 0) == 3);

        // What the mod would launch by itself: never a boss as the first squadron.
        MethodInfo choice = AccessTools.Method(pluginType, "NoBossFirst");
        Func<int, object, object> afterChoice = (launched, def) =>
        {
            AccessTools.Field(mod.GetType("NOAcesHigh.Encounters"), "_count").SetValue(null, launched);
            var args = new[] { def };
            choice.Invoke(null, args);
            return args[0];
        };
        object boss = Squadron(3, "X02S_StrikeWyvern"), usual = Squadron(2);
        Expect("a boss is replaced as the first squadron", afterChoice(0, boss) != boss && Get(afterChoice(0, boss), "Tier") == null);
        Expect("a boss may come second", afterChoice(1, boss) == boss);
        Expect("other squadrons may come first", afterChoice(0, usual) == usual);

        Attackers(pluginType);

        // Our squadron files, read and checked by the mod itself.
        MethodInfo validate = AccessTools.Method(mod.GetType("NOAcesHigh.SquadronCheck"), "Validate"), readRadio = AccessTools.Method(mod.GetType("NOAcesHigh.RadioScript"), "Read");
        string[] files = Directory.GetFiles(Path.GetFullPath("squadrons"), "squadron.json", SearchOption.AllDirectories);
        Expect("there are squadron files", files.Length > 0);
        foreach (string file in files)
        {
            JObject raw = JObject.Parse(File.ReadAllText(file));
            object def = raw.ToObject(squadron);
            Set(def, "Folder", Path.GetDirectoryName(file));
            Set(def, "Handmade", true);
            var problems = new List<string>();
            readRadio.Invoke(null, new[] { def, problems });
            problems.AddRange((List<string>)validate.Invoke(null, new[] { def, raw }));
            // Unity itself reads colours and pictures, and Steam knows the liveries, so those can't be judged here.
            var unseen = new List<string> { "is not a colour", "could not be read as an image", "workshop livery" };
            // This repository leaves the music out.
            if (!options.Contains("music")) unseen.AddRange(new[] { "intro", "loop", "outro" }.Select(part => "Music \"" + part + "\": \"music/"));
            foreach (string problem in problems.Where(problem => !unseen.Any(problem.Contains))) failures.Add(Path.GetFileName(Path.GetDirectoryName(file)) + ": " + problem);
        }

        foreach (string line in lines.Where(line => line.StartsWith("Error"))) failures.Add(line);
        Console.WriteLine(string.Join("\n", lines.Where(line => line.Contains("Tier")).GroupBy(line => line.Substring(0, 12)).SelectMany(g => g.Take(3))));
        foreach (string failure in failures) Console.WriteLine("FAILED: " + failure);
        if (failures.Count == 0) Console.WriteLine("Ace Tiers with NO Aces High " + mod.GetName().Version + ": all checks passed.");
        return failures.Count == 0 ? 0 : 1;
    }

    // A flight on a strike: who stays when the ground weapons are gone, and who counts as lost.
    static void Attackers(Type pluginType)
    {
        MethodInfo fightOn = AccessTools.Method(pluginType, "FightOn"), leave = AccessTools.Method(pluginType, "LeaveQuietly");
        MethodInfo roleOf = AccessTools.Method(mod.GetType("NOAcesHigh.Roles"), "Of");
        Func<Aircraft, string, bool> stays = (aircraft, line) => !(bool)fightOn.Invoke(null, new object[] { aircraft, line });

        object flight = Flight(out List<Aircraft> jets, 4, 4);
        Expect("low fuel still sends an attacker home", !stays(jets[0], "bingo"));
        Expect("an attacker with missiles stays", stays(jets[0], "winchester"));
        Expect("it is a fighter from then on", roleOf.Invoke(null, new object[] { jets[0] }).ToString() == "Fighter" && Get(Pilots(flight)[0], "Role").ToString() == "Fighter");
        Expect("the strike goes on while another attacks", Get(flight, "Mission").ToString() == "Strike");
        Expect("out of missiles too, a fighter goes home", !stays(jets[0], "winchester"));
        Expect("the second attacker stays", stays(jets[1], "winchester"));
        Expect("with no attacker left the flight hunts", Get(flight, "Mission").ToString() == "Hunt");

        Flight(out jets, 1);
        Expect("one missile for self-defence is not enough", !stays(jets[0], "winchester"));
        Flight(out jets, 4);
        jets[0].definition.roleIdentity.antiAir = 0f;
        Expect("a bomber goes home", !stays(jets[0], "winchester"));
        flight = Flight(out jets, 4, 4);
        Set(Pilots(flight)[1], "Vital", true);
        Expect("a convoy goes home", !stays(jets[0], "winchester"));

        flight = Flight(out jets, 4, 4);
        leave.Invoke(null, new object[] { jets[0] });
        jets[1].disabled = true;
        leave.Invoke(null, new object[] { jets[1] });
        Expect("an ace that left is not lost", !(bool)Get(Pilots(flight)[0], "Alive"));
        Expect("an ace that was shot down is", (bool)Get(Pilots(flight)[1], "Alive"));

        // The same through the mod's own steps, so that the patches are what decides.
        Type tactics = mod.GetType("NOAcesHigh.AceTactics"), encounters = mod.GetType("NOAcesHigh.Encounters");
        MethodInfo checkRetreat = AccessTools.Method(tactics, "CheckRetreat"), prune = AccessTools.Method(encounters, "PruneLost"), despawn = AccessTools.Method(encounters, "Despawn");
        flight = Flight(out jets, 4, 4);
        checkRetreat.Invoke(null, new object[] { jets[0] });
        Expect("the mod itself keeps an attacker with missiles", Get(Pilots(flight)[0], "Role").ToString() == "Fighter" && !lines.Any(line => line.Contains("retreating")));
        checkRetreat.Invoke(null, new object[] { jets[0] });
        Expect("and does not send it home at the next look", !lines.Any(line => line.Contains("retreating")));
        despawn.Invoke(null, new object[] { jets[0], "Test 1" });
        jets[0].disabled = true;
        prune.Invoke(null, new[] { flight });
        Expect("the mod does not report an ace that left as down", !lines.Any(line => line.Contains("Ace down")));
    }

    static bool Yes(ref bool __result) { __result = true; return false; }

    static MissionRunner running;
    static Mission mission;
    static bool Running(ref MissionRunner __result) { __result = running; return false; }
    static bool Current(ref Mission __result) { __result = mission; return false; }

    // A mission that calls squadrons through its objectives, played with the game's own objectives. Only the launch and the pilots are made up.
    static void CheckMissions(Type missions)
    {
        var harmony = new Harmony("check.missions");
        Func<string, HarmonyMethod> own = name => new HarmonyMethod(typeof(Check), name);
        harmony.Patch(AccessTools.PropertyGetter(mod.GetType("NOAcesHigh.Session"), "Authoritative"), own("Yes"));
        harmony.Patch(AccessTools.PropertyGetter(typeof(MissionManager), "Runner"), own("Running"));
        harmony.Patch(AccessTools.PropertyGetter(typeof(MissionManager), "CurrentMission"), own("Current"));
        Type encounter = mod.GetType("NOAcesHigh.ActiveEncounter");
        FieldInfo skip = AccessTools.Field(mod.GetType("NOAcesHigh.SettingsMenu"), "SkipThisMission");
        MethodInfo look = AccessTools.Method(missions, "Look"), countDown = AccessTools.Method(missions, "CountDown");
        Action<string, object> put = (field, value) => AccessTools.Field(missions, field).SetValue(null, value);
        var handmade = (IList)AccessTools.Field(mod.GetType("NOAcesHigh.Squadrons"), "Handmade").GetValue(null);
        foreach (string folder in new[] { "x/Archer", "x/Archer-modded", "x/Lamplighters-modded" })
        {
            object def = Squadron(3);
            Set(def, "Squadron", folder.Substring(2).Split('-')[0]);
            Set(def, "Folder", folder);
            handmade.Add(def);
        }
        bool flying = false, works = true;
        var launched = new List<string>();
        object fight = null, helped = null;
        Func<object, object> launch = def =>
        {
            launched.Add((string)Get(def, "Folder"));
            if (!works) return null;
            object made = Activator.CreateInstance(encounter, true);
            for (int i = 1; i <= 3; i++)
            {
                object pilot = Activator.CreateInstance(mod.GetType("NOAcesHigh.AceMember"), true);
                Set(pilot, "Callsign", (string)Get(def, "Squadron") + " " + i);
                ((IList)Get(made, "Members")).Add(pilot);
            }
            return made;
        };
        put("flies", (Func<FactionHQ, bool>)(_ => flying));
        put("enemy", (Func<object, FactionHQ, object>)((def, _) => fight = launch(def)));
        put("ally", (Func<object, object, object>)((def, against) => { helped = against; return launch(def); }));
        var side = New<FactionHQ>();
        var all = new Dictionary<string, Objective>();
        Action<string[]> play = names =>
        {
            launched.Clear();
            all = names.ToDictionary(name => name, name =>
            {
                var saved = New<NuclearOption.SavedMission.Objectives.WaitTimeSavedObjective>();
                saved.UniqueName = name;
                var made = (Objective)New2(typeof(Objective).Assembly.GetType("NuclearOption.SavedMission.Objectives.WaitTimeObjective"));
                AccessTools.Field(typeof(Objective), "SavedObjective").SetValue(made, saved);
                AccessTools.Field(typeof(Objective), "Outcomes").SetValue(made, new List<Outcome>());
                AccessTools.Field(typeof(Objective), "hq").SetValue(made, side);
                made.Status = ObjectiveStatus.Running;
                return made;
            });
            mission = New<Mission>();
            var objectives = new MissionObjectives(all.Values.ToList(), new List<Outcome>(), all.Values.First());
            mission.RuntimeObjectives = objectives;
            running = new MissionRunner(objectives);
            running.ActiveObjectives.AddRange(all.Values);
            running.activeByFaction[side] = all.Values.ToList();
        };
        Action step = () => { put("nextLook", -1f); look.Invoke(null, null); };
        Func<string, bool> done = name => all[name].Status == ObjectiveStatus.Complete;
        Action<object, int> shoot = (squad, i) => { object pilot = ((IList)Get(squad, "Members"))[i]; countDown.Invoke(null, new[] { squad, pilot }); Set(pilot, "Alive", false); };

        skip.SetValue(null, false);
        play(new[] { "Destroy the bridge" });
        step();
        Expect("an ordinary mission keeps its random squadrons", !(bool)skip.GetValue(null) && launched.Count == 0);

        play(new[] { "Aces: Archer", "Ace down: Archer 1", "Ace down: Archer 2", "Aces left: Archer 1", "Wait" });
        step();
        Expect("a mission with its own squadrons gets no others", (bool)skip.GetValue(null));
        Expect("nobody is called before the player flies", launched.Count == 0);
        flying = true;
        step(); step();
        Expect("the squadron is called once, from our own copy", launched.SequenceEqual(new[] { "x/Archer-modded" }));
        Expect("nothing is done while all fly", !all.Keys.Any(done));
        Set(((IList)Get(fight, "Members"))[1], "Alive", false);
        shoot(fight, 1);
        step();
        Expect("a pilot that left isn't shot down", !done("Ace down: Archer 2") && !done("Aces left: Archer 1"));
        shoot(fight, 0);
        step();
        Expect("a pilot that was shot down is", done("Ace down: Archer 1") && !done("Aces left: Archer 1"));
        shoot(fight, 2);
        step();
        Expect("the mission hears when few are left", done("Aces left: Archer 1") && !done("Aces: Archer"));
        Set(fight, "Ended", true);
        step();
        Expect("and when the fight is over", done("Aces: Archer") && !done("Wait"));

        play(new[] { "Aces: Archer" });
        step();
        Expect("a restarted mission starts over", launched.Count == 1 && !done("Aces: Archer"));
        Objective help = null;
        play(new[] { "Aces: Archer", "Allied aces: Lamplighters" });
        help = all["Allied aces: Lamplighters"];
        running.ActiveObjectives.Remove(help);
        step();
        running.ActiveObjectives.Add(help);
        step();
        Expect("friends help against the squadron that is up", launched.Last() == "x/Lamplighters-modded" && helped == fight && done("Allied aces: Lamplighters"));
        Set(fight, "Ended", true);
        play(new[] { "Aces: Nobody", "Allied aces: Lamplighters" });
        step();
        Expect("a mission goes on without a squadron that isn't there", done("Aces: Nobody") && done("Allied aces: Lamplighters") && launched.Count == 0);
        works = false;
        play(new[] { "Aces: Archer" });
        step();
        Expect("a failed launch is tried again later", launched.Count == 1 && !done("Aces: Archer"));
        var tries = (IDictionary)AccessTools.Field(missions, "tries").GetValue(null);
        for (int i = 0; i < 2; i++)
        {
            foreach (object key in tries.Keys.Cast<object>().ToList()) tries[key] = (((ValueTuple<int, float>)tries[key]).Item1, -1f);
            step();
        }
        Expect("and given up after three", launched.Count == 3 && done("Aces: Archer"));

        int expected = lines.RemoveAll(line => line.Contains("there is no such squadron") || line.Contains("goes on without it"));
        Expect("both are in the log", expected == 2);
        harmony.UnpatchSelf();
        running = null;
        handmade.Clear();
        skip.SetValue(null, false);
    }

    static Vector2 halfMap;
    static bool Half(ref Vector2 half, ref bool __result) { half = halfMap; __result = true; return false; }
    static bool East(ref Vector3 __result) { __result = new Vector3(1f, 0f, 0f); return false; }
    static bool Side(ref FactionHQ __result) { __result = New<FactionHQ>(); return false; }
    static object[] helped;
    static bool Note(float? distanceOverride) { helped = new[] { AccessTools.Field(spawner, "Placement").GetValue(null), distanceOverride }; return false; }

    // The mod's own search for a safe place, with nobody on the map, and its launch of friendly aces up to the point where they'd appear.
    static void CheckArrivals()
    {
        var harmony = new Harmony("check.arrivals");
        harmony.Patch(AccessTools.Method(mod.GetType("NOAcesHigh.Encounters"), "TryGetMapHalfExtents"), new HarmonyMethod(typeof(Check), "Half"));
        harmony.Patch(AccessTools.Method(spawner, "DirectionToNearestBase"), new HarmonyMethod(typeof(Check), "East"));
        harmony.Patch(AccessTools.Method(spawner, "AceSideFor"), new HarmonyMethod(typeof(Check), "Side"));
        halfMap = new Vector2(41000f, 41000f);
        MethodInfo safe = AccessTools.Method(spawner, "SafeSpawn"), spawn = AccessTools.Method(spawner, "SpawnInner");
        FactionHQ hunted = New<FactionHQ>();
        Func<GlobalPosition, float, Vector3> place = (player, distance) =>
        {
            var args = new object[] { hunted, player, new Vector3(1f, 0f, 0f), distance };
            safe.Invoke(null, args);
            Vector3 dir = (Vector3)args[2];
            float metres = (float)args[3];
            return new Vector3(player.x + dir.x * metres, metres, player.z + dir.z * metres);
        };
        Func<Vector3, bool> inside = spot => Math.Abs(spot.x) <= 36001f && Math.Abs(spot.z) <= 36001f;
        Vector3 at = place(new GlobalPosition(-30000f, 3000f, 0f), 60000f);
        Expect("a place inside the map is left alone", at.y == 60000f && at.x == 30000f);
        at = place(new GlobalPosition(0f, 3000f, 0f), 60000f);
        Expect("the mod's usual distance no longer ends outside the map", inside(at) && at.x > 0f && at.y >= 34999f);
        at = place(new GlobalPosition(-250000f, 30000f, 10000f), 60000f);
        Expect("nor does flying far away before they come", inside(at) && at.x < -35000f);

        harmony.Patch(spawn, new HarmonyMethod(typeof(Check), "Note") { priority = Priority.Last });
        Action<GlobalPosition, float?, bool> launch = (anchor, distance, stagger) =>
            spawn.Invoke(null, new object[] { Squadron(2), anchor, null, hunted, 0, distance, null, stagger });
        launch(new GlobalPosition(20000f, 3000f, 0f), 36000f, true);
        var sent = (ValueTuple<Vector3, bool>)helped[0];
        Expect("friendly aces arrive inside it too", inside(new Vector3(20000f + sent.Item1.x * (float)helped[1], 0f, sent.Item1.z * (float)helped[1])) && !sent.Item2);
        Expect("and the next squadron gets its own direction", AccessTools.Field(spawner, "Placement").GetValue(null) == null);
        launch(new GlobalPosition(20000f, 3000f, 0f), 3000f, false);
        Expect("test launches at a distance stay", helped[0] == null && (float)helped[1] == 3000f);
        harmony.UnpatchSelf();
        Expect("every move is in the log", lines.RemoveAll(line => line.Contains("Aces arrive inside the map")) == 3);
    }

    static readonly Dictionary<Unit, Vector2> places = new Dictionary<Unit, Vector2>();
    static List<Aircraft> flying;
    static float clock;
    static ConstructorInfo spot;
    static bool Place(Unit unit, ref object __result) { places.TryGetValue(unit, out Vector2 at); __result = spot.Invoke(new object[] { at.x * 1000f, at.y * 1000f }); return false; }
    static bool Now(ref float __result) { __result = clock; return false; }
    static bool Flying(ref IEnumerable<Aircraft> __result) { __result = flying.Where(jet => !jet.disabled).ToList(); return false; }
    static bool NoPlayers(ref NuclearOption.Networking.Player[] __result) { __result = new NuclearOption.Networking.Player[0]; return false; }

    // Asks the mod itself whom an ace hunts and whether it holds off, with aircraft put at places in km on a map of 82 x 82 km.
    static void CheckBorder(Type battlefield)
    {
        var harmony = new Harmony("check.border");
        Func<string, HarmonyMethod> own = name => new HarmonyMethod(typeof(Check), name);
        Type encounters = mod.GetType("NOAcesHigh.Encounters");
        spot = battlefield.Assembly.GetType("AceTiers.Spot").GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)[0];
        harmony.Patch(AccessTools.Method(encounters, "TryGetMapHalfExtents"), own("Half"));
        harmony.Patch(AccessTools.Method(encounters, "SideAircraft"), own("Flying"));
        harmony.Patch(AccessTools.Method(mod.GetType("NOAcesHigh.Session"), "FlyingPlayers"), own("NoPlayers"));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Time), "time"), own("Now"));
        harmony.Patch(AccessTools.Method(battlefield, "At"), own("Place"));
        halfMap = new Vector2(41000f, 41000f);
        AccessTools.Field(encounters, "_active").SetValue(null, null);

        object flight = Flight(out List<Aircraft> jets, 4, 4);
        Set(flight, "Mission", Enum.Parse(mod.GetType("NOAcesHigh.AceMission"), "Hunt"));
        object fighter = Enum.Parse(mod.GetType("NOAcesHigh.AceRole"), "Fighter");
        foreach (Aircraft jet in jets) AccessTools.Method(mod.GetType("NOAcesHigh.Roles"), "Set").Invoke(null, new object[] { jet, fighter });
        Set(flight, "SquadronName", "Test Squadron");
        Set(flight, "TargetHQ", New<FactionHQ>());
        Set(flight, "HuntAny", true);
        Aircraft player = New<Aircraft>(), friend = New<Aircraft>();
        ((Unit)friend).unitName = "FS-12";
        Set(flight, "AITarget", player);
        Set(flight, "NextRetarget", float.MaxValue);
        flying = new List<Aircraft> { player };
        MethodInfo target = AccessTools.Method(encounters, "TargetOf"), hold = AccessTools.Method(mod.GetType("NOAcesHigh.GroundWar"), "TryGetHold");
        MethodInfo hunted = AccessTools.Method(encounters, "HuntedAircraft");
        Func<Aircraft> prey = () => (Aircraft)target.Invoke(null, new object[] { jets[0] });
        object[] asked = null;
        Func<Aircraft, bool> holds = jet => { clock += 5f; asked = new object[] { jet, null, null }; return (bool)hold.Invoke(null, asked); };

        places[jets[0]] = places[jets[1]] = new Vector2(20f, 0f);
        places[player] = new Vector2(30f, 0f);
        Expect("an ace attacks inside the map", !holds(jets[0]) && prey() == player);
        places[player] = new Vector2(300f, 0f);
        Expect("it waits for a player who has left", holds(jets[0]) && prey() == player);
        var course = (GlobalPosition)asked[1];
        Expect("near the border, inside, at a height", course.x > 15000f && course.x < 41000f && Math.Abs(course.z) < 41000f && course.y >= 2999f && (float)asked[2] > 0.5f);
        Expect("it isn't dealt somebody that far away", !((IEnumerable<Aircraft>)hunted.Invoke(null, new object[] { jets[0] })).Contains(player));
        var other = New<Aircraft>();
        places[other] = new Vector2(400f, 0f);
        Expect("ordinary aircraft are left alone", !holds(other));
        flying.Add(friend);
        places[friend] = new Vector2(-30f, 10f);
        clock += 5f;
        Expect("it goes for somebody else in the map", prey() == friend && !holds(jets[0]));
        Expect("who is on its list", ((IEnumerable<Aircraft>)hunted.Invoke(null, new object[] { jets[0] })).SequenceEqual(new[] { friend }));
        places[player] = new Vector2(48f, 0f);
        Expect("and for the player again when they come back", prey() == player && !holds(jets[0]));
        places[player] = new Vector2(300f, 0f);
        friend.disabled = true;
        Expect("a target that was shot down is dropped at once", prey() == player);
        Set(Pilots(flight)[1], "Vital", true);
        Expect("a convoy keeps its course", !holds(jets[0]));
        harmony.UnpatchSelf();
        Expect("the log says it once", lines.RemoveAll(line => line.Contains("Test Squadron turns back at the map's border, its target is 259 km outside")) == 1 &&
            lines.RemoveAll(line => line.Contains("goes for FS-12")) == 1);
        Expect("no trouble at the border", !lines.Any(line => line.Contains("chase somebody")));
    }

    static bool Readable(ref bool __result) { __result = true; return false; }

    // Lets the mod make emblems the way it does for a new squadron, and looks at the pictures its background tasks return.
    // They are left in the folder "emblems" (raw, 4 bytes a pixel, rows from the bottom) for a look at them.
    static void CheckEmblems(object plugin)
    {
        Type emblem = mod.GetType("NOAcesHigh.Emblem"), shapes = mod.GetType("NOAcesHigh.EmblemShape"), sides = mod.GetType("NOAcesHigh.Side");
        MethodInfo generate = AccessTools.Method(emblem, "Generate");
        // Unity's own part, which holds the pixels, isn't here.
        new Harmony("check").Patch(AccessTools.PropertyGetter(typeof(Texture2D), "isReadable"), new HarmonyMethod(typeof(Check), "Readable"));
        var painting = (IList)AccessTools.Field(emblem, "Painting").GetValue(null);
        Func<string, Color, string, Color32[][]> make = (name, colour, shape) =>
        {
            painting.Clear();
            generate.Invoke(null, new object[] { name, colour, Enum.Parse(shapes, shape), Enum.ToObject(sides, 0), null });
            return painting.Cast<object>().Select(entry => ((System.Threading.Tasks.Task<Color32[]>)AccessTools.Field(entry.GetType(), "Item2").GetValue(entry)).Result).ToArray();
        };
        Directory.CreateDirectory("emblems");
        string[] names = { "Slate Team", "Umbra Noctis", "Berkut", "The Granite Guard", "Gunmetal Company", "Fulminata", "Epsilon Flight", "Hill Country Free Flyers",
            "Étoile d'Or", "Крылья", "Midnight Team", "Ferrum Tempestatis", "Rosomakha", "Cobalt Team", "The Oak Guard", "Ivory Team" };
        for (int i = 0; i < names.Length; i++)
        {
            Color colour = names[i] == "Midnight Team" ? new Color(0.1f, 0.12f, 0.24f) : names[i] == "Ivory Team" ? new Color(0.9f, 0.88f, 0.8f) : Color.HSVToRGB(i * 0.31f % 1f, 0.7f, 0.85f);
            Color32[][] sizes = make(names[i], colour, i % 3 == 2 ? "Skull" : "Composed");
            Expect("an emblem has a small and a sharp version", sizes.Length == 2 && sizes[0].Length == 256 * 256 && sizes[1].Length == 1024 * 1024);
            Color32[] sharp = sizes[1];
            Expect(names[i] + "'s emblem is a patch: clear corners, a full middle", sharp[0].a == 0 && sharp[1023].a == 0 && sharp[512 * 1024 + 512].a == 255);
            Expect(names[i] + "'s emblem fills its picture", Enumerable.Range(0, 1024).Any(y => sharp[y * 1024 + 60].a > 0) && Enumerable.Range(0, 1024).Any(y => sharp[y * 1024 + 963].a > 0));
            // Cloth and stitches give a patch hundreds of tones. The mod's own badge has a few and the steps between them.
            Expect(names[i] + "'s emblem is sewn", sharp.Where((_, at) => at % 7 == 0).Select(p => p.r << 16 | p.g << 8 | p.b).Distinct().Count() > 1500);
            File.WriteAllBytes($"emblems/{i:00}.raw", sharp.SelectMany(p => new[] { p.r, p.g, p.b, p.a }).ToArray());
        }
        Expect("two squadrons with the same figure and colours still differ by name", !make("Alpha", Color.red, "Composed")[1].SequenceEqual(make("Beta", Color.red, "Composed")[1]));
        object setting = AccessTools.Field(plugin.GetType(), "settings").GetValue(null);
        var sewn = (ConfigEntry<bool>)AccessTools.Field(setting.GetType(), "sewnEmblems").GetValue(setting);
        sewn.Value = false;
        Expect("the mod draws its own badge when the setting is off", make("Gamma", Color.red, "Composed")[1].Select(p => p.r << 16 | p.g << 8 | p.b).Distinct().Count() < 1500);
        sewn.Value = true;
        painting.Clear();
        CheckPaint(plugin.GetType().Assembly);
        CheckSkins(plugin.GetType().Assembly);
    }

    // How a painted jet looks can't be judged here. This is whether the mod's own livery takes the colours and the figure.
    static void CheckPaint(Assembly plugin)
    {
        Type recipes = mod.GetType("NOAcesHigh.LiveryRecipe"), image = mod.GetType("NOAcesHigh.LiveryImage");
        MethodInfo design = AccessTools.Method(mod.GetType("NOAcesHigh.LiveryDesign"), "Build"), before = AccessTools.Method(plugin.GetType("AceTiers.JetPaint"), "Before");
        Expect("the plugin takes part in painting a jet", Harmony.GetPatchInfo(design).Owners.Any(owner => owner.EndsWith(".paint")));
        Func<string, string, object> recipe = (name, picture) =>
        {
            object made = AccessTools.Method(recipes, "For").Invoke(null, new object[] { name, new Color(0.85f, 0.25f, 0.25f), "blotch", null, null, false });
            if (picture != null) AccessTools.Method(recipes, "Wearing").Invoke(made, new object[] { picture });
            return made;
        };
        Func<object, object> worn = made =>
        {
            object patch = Activator.CreateInstance(image, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { 1, 1, new Color32[1] }, null);
            var args = new[] { made, patch, null };
            before.Invoke(null, args);
            return args[1] == patch ? null : args[1];
        };
        object ours = recipe("Alpha", null), style = Get(ours, "Style"), marking = worn(ours);
        Expect("a made-up squadron's jet wears the figure", marking != null && ((Color32[])Get(marking, "Px")).Length == 512 * 512);
        Expect("its bands are in the patch's red, not the bare colour", ((Color)Get(style, "Accent")).r < 0.8f && ((Color)Get(style, "Accent")).r > ((Color)Get(style, "Accent")).g * 1.5f);
        Expect("a camouflaged jet has colour on its tail", new[] { "FinColour", "FinBands", "Rudder" }.Any(trim => (bool)Get(style, trim)));
        Expect("a squadron with a picture of its own keeps its livery", worn(recipe("Alpha", "emblem.png")) == null);
        Expect("so does one whose emblem wasn't sewn", worn(recipe("Never Seen", null)) == null);
    }

    // An intro is only seen in the game, but a file that can't be read, a cut off the beat or a camera inside a jet shows here.
    // Jets that hide the aircraft they were made from. Their look needs the game; this is whether the hooks hold and the sheets are joined well.
    static void CheckSkins(Assembly plugin)
    {
        Type forge = mod.GetType("NOAcesHigh.LiveryForge"), surface = mod.GetType("NOAcesHigh.LiverySurface");
        foreach (MethodInfo hooked in new[] { "Dress", "GetAirframe", "Hang", "Cover" }.Select(name => AccessTools.Method(forge, name)).Concat(new[] { "Read", "Print" }.Select(name => AccessTools.Method(surface, name))))
            Expect("the plugin takes part in " + hooked.Name, Harmony.GetPatchInfo(hooked)?.Owners.Any(owner => owner.EndsWith(".skins")) == true);
        List<CodeInstruction> tick = PatchProcessor.GetCurrentInstructions(AccessTools.Method(mod.GetType("NOAcesHigh.IntroDirector"), "Tick"));
        int asked = tick.FindIndex(step => step.Calls(AccessTools.Method(forge, "Painting")));
        Expect("an intro waits longer for the paint", (float)tick[tick.FindLastIndex(asked, step => step.opcode == System.Reflection.Emit.OpCodes.Ldc_R4)].operand == 15f);
        Type iterator = forge.GetNestedTypes(BindingFlags.NonPublic).First(type => type.Name.StartsWith("<GetAirframe>"));
        Expect("the shape of a jet can be caught on its way", AccessTools.Field(iterator, "done") != null);

        Type sheets = plugin.GetType("AceTiers.SkinSheets");
        Func<int, object> layout = count => Activator.CreateInstance(sheets, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { count, new Dictionary<string, int> { { "wing", count - 1 } } }, null);
        Func<object, int, Vector2, Vector2> place = (made, sheet, at) => (Vector2)AccessTools.Method(sheets, "Place").Invoke(made, new object[] { sheet, at });
        object one = layout(1), five = layout(5);
        Expect("one sheet stays as it is", place(one, 0, new Vector2(0.3f, 0.7f)) == new Vector2(0.3f, 0.7f));
        Vector2 middle = place(five, 4, new Vector2(0.5f, 0.5f)), over = place(five, 0, new Vector2(1.2f, -0.1f));
        Expect("the fifth of five sheets starts the second row", Mathf.Abs(middle.x - 0.125f) < 0.001f && Mathf.Abs(middle.y - 0.375f) < 0.001f);
        Expect("paint never comes from the sheet beside it", over.x < 0.25f && over.y > 0f);
        MethodInfo sheetOf = AccessTools.Method(sheets, "SheetOf");
        Expect("a part without a sheet keeps its paint", (int)sheetOf.Invoke(five, new object[] { "wing" }) == 4 && (int)sheetOf.Invoke(five, new object[] { "door" }) == -1);

        const int size = 512;
        var old = Enumerable.Repeat(new Color32(150, 160, 170, 255), size * size).ToArray();
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (x == 60) old[y * size + x] = new Color32(90, 100, 110, 255);
                if (x >= 150 && x < 250) old[y * size + x] = new Color32(70, 75, 80, 255);
                if (x >= 350 && x < 400) old[y * size + x] = x == 375 ? new Color32(20, 20, 20, 255) : new Color32(170, 20, 20, 255);
            }
        var lines = (byte[])AccessTools.Method(sheets, "Lines").Invoke(null, new object[] { old, size });
        Expect("a panel line stays", lines[size * 200 + 60] < 110);
        Expect("camouflage and roundels don't", Enumerable.Range(0, size).Where(x => x != 60).All(x => lines[size * 200 + x] == 128));
    }

    static void CheckIntros(Type script)
    {
        MethodInfo read = AccessTools.Method(script, "Read");
        Func<string, string> refusal = json =>
        {
            try { read.Invoke(null, new object[] { json }); return null; }
            catch (TargetInvocationException ex) when (ex.InnerException is FormatException) { return ex.InnerException.Message; }
        };
        const string shot = "{\"beats\": 4, \"from\": [0, 0, 2]}";
        Func<string, string> file = more => "{\"beat\": 1, \"shots\": [" + shot + more + "}";
        Expect("a simple intro is read", refusal(file("], \"card\": 1")) == null);
        Expect("an intro needs shots", refusal("{\"beat\": 1, \"card\": 0}") == "it has no shots");
        Expect("an intro can't go on for ever", refusal(file(string.Concat(Enumerable.Repeat("," + shot, 4)) + "], \"card\": 1")).Contains("more than 16"));
        Expect("the squadron's card can be read", refusal(file("], \"card\": 2")).Contains("3 seconds before the end"));
        Expect("only the mod's entrances", refusal(file("], \"card\": 1, \"entrance\": {\"kind\": \"loop\", \"at\": 1}")).Contains("loop"));
        Expect("a line needs its pilot", refusal(file("], \"card\": 1, \"radio\": [{\"at\": 0, \"text\": \"Hello\"}]")).Contains("needs a pilot"));

        Expect("scissors are for two", refusal(file("], \"card\": 1, \"moves\": [{\"at\": 0, \"until\": 2, \"pilots\": [\"A\"], \"scissors\": 1}]")).Contains("scissors are for two"));
        Expect("a flight can't be drawn into itself", refusal(file("], \"card\": 1, \"spacing\": 0.1")) != null);
        Expect("a move is within the intro", refusal(file("], \"card\": 1, \"moves\": [{\"at\": 2, \"until\": 5}]")).Contains("within the intro"));
        Expect("a move rolls or turns", refusal(file("], \"card\": 1, \"moves\": [{\"at\": 1, \"until\": 2, \"rolls\": 1, \"turn\": 30}]")).Contains("either"));
        Expect("only one thing steers the jets", refusal(file("], \"card\": 1, \"moves\": [{\"at\": 1, \"until\": 2}], \"entrance\": {\"kind\": \"vertical\", \"at\": 1}")).Contains("only one"));
        Expect("no shot in full speed", refusal("{\"beat\": 1, \"card\": 1, \"shots\": [{\"beats\": 4, \"pace\": 3, \"from\": [0, 0, 2]}]}").Contains("pace"));
        Expect("scramjets need a pilot", refusal(file("], \"card\": 1, \"scramjets\": {\"at\": 1}")).Contains("pilot"));
        CheckMoves(script, read);

        int intros = 0;
        foreach (string path in Directory.GetFiles("squadrons", "intro.json", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(Path.GetDirectoryName(path)), why = refusal(File.ReadAllText(path));
            Expect(name + "'s intro can be read: " + why, why == null);
            if (why != null) continue;
            intros++;
            object intro = read.Invoke(null, new object[] { File.ReadAllText(path) });
            CheckIntro(name, script, intro);
            JObject squadron = JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path), "squadron.json")));
            string[] members = squadron["members"].Select(member => (string)member["callsign"]).ToArray();
            foreach (string formation in ((string)squadron["formation"] ?? "vic").Split(',')) CheckFormation(name, script, intro, members, formation.Trim());
        }
        Console.WriteLine(intros + " squadrons have an intro of their own");
        CheckShelf(script);
        CheckThemes(script.Assembly);
        CheckSteady(script);
    }

    /// The mod itself looks for music: a squadron it made up gets a theme of its tier, the player's own music goes first.
    static void CheckThemes(Assembly tiers)
    {
        Type themes = tiers.GetType("AceTiers.SharedThemes"), track = AccessTools.Inner(mod.GetType("NOAcesHigh.Music"), "TrackRef");
        string shelf = Path.GetFullPath("themes"), players = (string)AccessTools.Property(mod.GetType("NOAcesHigh.Music"), "Folder").GetValue(null, null);
        if (Directory.Exists(players)) Directory.Delete(players, true);
        var known = ((IEnumerable)AccessTools.Method(themes, "Read").Invoke(null, null)).Cast<object>().ToList();
        foreach (object theme in known)
            foreach (string file in new[] { "intro.ogg", "theme.ogg", "outro.ogg" })
            {
                Directory.CreateDirectory(Path.Combine(shelf, (string)Get(theme, "Name")));
                File.WriteAllText(Path.Combine(shelf, (string)Get(theme, "Name"), file), "");
            }
        AccessTools.Method(themes, "Apply").Invoke(null, new object[] { new Harmony("themes"), mod, shelf, new ManualLogSource("themes") });
        MethodInfo find = AccessTools.Method(mod.GetType("NOAcesHigh.Music"), "Find");
        Func<object, string, string> part = (flight, slot) => { object found = find.Invoke(null, new[] { flight, slot }); return found == null ? null : (string)AccessTools.Field(track, "Path").GetValue(found); };
        Func<int, string, object> made = (tier, folder) =>
        {
            object flight = Activator.CreateInstance(mod.GetType("NOAcesHigh.ActiveEncounter"), true), def = Squadron(tier);
            Set(def, "Folder", folder);
            Set(flight, "Def", def);
            Set(flight, "Tier", tier);
            return flight;
        };
        for (int tier = 1; tier <= 3; tier++)
        {
            string last = null;
            var round = new HashSet<string>();
            int all = known.Count(theme => (int)Get(theme, "Tier") == tier);
            for (int i = 0; i < 3 * all; i++)
            {
                object flight = made(tier, null);
                string loop = part(flight, "loop"), name = Path.GetFileName(Path.GetDirectoryName(loop));
                Expect("a squadron of tier " + tier + " gets a theme of its tier", known.Any(theme => (string)Get(theme, "Name") == name && (int)Get(theme, "Tier") == tier));
                Expect("all parts are from one theme", File.Exists(loop) && part(flight, "intro") == Path.Combine(shelf, name, "intro.ogg") && part(flight, "outro") == Path.Combine(shelf, name, "outro.ogg"));
                Expect("a part that we don't have stays silent", part(flight, "escape") == null);
                Expect("not the same theme twice in a row", name != last);
                last = name;
                if (i % all == 0) round.Clear();
                Expect("tier " + tier + " plays all its themes before one comes again", round.Add(name));
            }
        }
        Expect("a hand-made squadron without music stays silent", part(made(3, "x/Somebody"), "loop") == null);
        Directory.CreateDirectory(players);
        File.WriteAllText(Path.Combine(players, "loop.mp3"), "");
        object theirs = made(1, null);
        Expect("the player's own music goes first", part(theirs, "loop") == Path.Combine(players, "loop.mp3") && part(theirs, "intro") == null);
        Directory.Delete(players, true);
    }

    static void CheckIntro(string name, Type script, object intro)
    {
        float beat = (float)Get(intro, "beat"), first = (float)Get(intro, "firstBeat");
        for (float theme = 0f; theme < 5f; theme += 0.1f)
        {
            float cut = (float)AccessTools.Method(script, "CutIn").Invoke(intro, new object[] { theme }), beats = (theme + cut - first) / beat;
            Expect(name + "'s intro starts on a beat, soon but not at once", cut >= 0.39f && cut <= beat + 0.41f && Mathf.Abs(beats - Mathf.Round(beats)) < 0.01f);
        }
        foreach (object shown in (IEnumerable)Get(intro, "Shots"))
            foreach (string point in new[] { "From", "To" })
            {
                // Offsets are in jet lengths. A jet is flat, so a camera above or below it may come twice as close.
                var at = (Vector3)Get(shown, point);
                Expect(name + "'s camera keeps out of the jets", Get(shown, "Pilot") == null || new Vector3(at.x, at.y * 2f, at.z).magnitude > 0.65f);
            }
        float game = (float)AccessTools.Method(script, "GameTime").Invoke(intro, new object[] { 0f, 100f, 0.35f });
        Expect($"{name}'s intro leaves the player's jet alone for {game:0.0} s at most", game < 9f);
        foreach (object move in (IEnumerable)Get(intro, "Moves"))
        {
            float rolls = Mathf.Abs((float)Get(move, "Rolls")), time = (float)AccessTools.Method(script, "GameTime").Invoke(intro, new object[] { Get(move, "Start"), Get(move, "End"), 0.35f });
            Expect(name + "'s jets can roll that fast", rolls * 2f * Mathf.PI / time < 3.4f);
        }
        CheckCamera(name, script, intro);
    }

    /// The intros for any squadron: each flight of fighters finds some, whoever flies in it, and not the same one twice.
    static void CheckShelf(Type script)
    {
        Assembly tiers = script.Assembly;
        MethodInfo all = AccessTools.Method(tiers.GetType("AceTiers.IntroShelf"), "Read");
        Func<List<object>> shelf = () => ((IEnumerable)all.Invoke(null, null)).Cast<object>().ToList();
        foreach (object intro in shelf())
        {
            string name = (string)Get(intro, "Name");
            var parts = ((IEnumerable)AccessTools.Property(script, "Pilots").GetValue(intro, null)).Cast<string>().ToList();
            Expect(name + " names parts, not pilots", parts.Count > 0 && parts.All(part => part.StartsWith("#")));
            int fewest = (int)Get(intro, "Fewest");
            foreach (object shot in (IEnumerable)Get(intro, "Shots"))
                Expect(name + " shows nobody who may be missing", Get(shot, "Pilot") == null || int.Parse(((string)Get(shot, "Pilot")).Substring(1)) <= fewest);
            string[] pilots = Enumerable.Range(1, fewest).Select(i => "Ace " + i).ToArray();
            AccessTools.Method(script, "Cast").Invoke(intro, new object[] { pilots });
            Expect(name + " is flown by the squadron's pilots", ((IEnumerable)Get(intro, "Shots")).Cast<object>().All(shot => Get(shot, "Pilot") == null || pilots.Contains((string)Get(shot, "Pilot"))));
            CheckIntro(name, script, intro);
            // The mod makes flights of up to four. In larger ones a long echelon may close up; then the mod itself pulls the jets apart.
            for (int jets = fewest; jets <= Mathf.Min(6, (int)Get(intro, "Most")); jets++)
                foreach (string formation in new[] { "vic", "diamond", "fingerfour", "echelonright", "trail", "lineabreast" })
                {
                    object flown = shelf().First(one => (string)Get(one, "Name") == name);
                    string[] flight = Enumerable.Range(1, jets).Select(i => "Ace " + i).ToArray();
                    AccessTools.Method(script, "Cast").Invoke(flown, new object[] { flight });
                    CheckFormation(name + " with " + jets, script, flown, flight, formation);
                }
            foreach (object theme in (IEnumerable)AccessTools.Method(tiers.GetType("AceTiers.SharedThemes"), "Read").Invoke(null, null))
            {
                AccessTools.Method(script, "KeepTime").Invoke(intro, new object[] { Get(theme, "Beat"), Get(theme, "FirstBeat") });
                Expect(name + " is short enough for " + Get(theme, "Name"), (float)AccessTools.Property(script, "Length").GetValue(intro, null) <= 16f);
                CheckIntro(name + " to " + Get(theme, "Name"), script, intro);
            }
        }
        for (int jets = 1; jets <= 12; jets++)
        {
            var fit = shelf().Where(one => jets >= (int)Get(one, "Fewest") && jets <= (int)Get(one, "Most")).ToList();
            Expect("two intros or more for " + jets + " jets", fit.Count >= 2);
            Expect("one without rolls for " + jets + " large aircraft", fit.Any(one => ((IEnumerable)Get(one, "Moves")).Cast<object>().All(move => (float)Get(move, "Rolls") == 0f)));
        }
        Console.WriteLine(shelf().Count + " intros are for any squadron");
    }

    /// Who flies what and when, which way that is, and how much of the game's time a stretch with different paces takes.
    static void CheckMoves(Type script, MethodInfo read)
    {
        CheckFlying(script, read);
        object intro = read.Invoke(null, new object[] { @"{""beat"": 2, ""card"": 0, ""shots"": [{""beats"": 1, ""pace"": 2, ""from"": [0, 0, 2]}, {""beats"": 2, ""from"": [0, 0, 2]}],
            ""moves"": [{""at"": 1, ""until"": 2, ""pilots"": [""B""], ""climb"": 90e-1}, {""at"": 0, ""until"": 2, ""turn"": 90}, {""at"": 0, ""until"": 1, ""pilots"": [""C""], ""turn"": 90, ""outward"": true}]}" });
        Func<string, float, object> of = (pilot, seconds) => AccessTools.Method(script, "MoveOf").Invoke(intro, new object[] { pilot, seconds });
        Func<object, Vector3> course = move => (Vector3)AccessTools.Method(move.GetType(), "Course").Invoke(move, new object[] { Vector3.forward, -1f });
        Expect("a move for all is for all", of("A", 1f) != null && of("A", 1f) == of("B", 1f) && of("A", 3f) == of("A", 1f));
        Expect("the move that began last counts", of("B", 3f) != of("A", 3f));
        Expect("no move before or after", of("A", -0.1f) == null && of("A", 4f) == null);
        Expect("a turn goes to the right", (course(of("A", 1f)) - Vector3.right).magnitude < 0.01f);
        Expect("a turn outward goes away from the leader", (course(of("C", 1f)) - Vector3.left).magnitude < 0.01f);
        Expect("a climb goes up", course(of("B", 3f)).y > 0.1f && course(of("B", 3f)).z > 0.9f);
        MethodInfo rates = AccessTools.Method(of("A", 1f).GetType(), "Rates");
        Func<Vector3, Vector3, Vector3> turning = (up, to) => (Vector3)rates.Invoke(null, new object[] { Vector3.forward, up, Vector3.forward * 230f, to, 5f });
        Vector3 level = turning(Vector3.up, Vector3.right), banked = turning(new Vector3(0.98f, 0.2f, 0f).normalized, Vector3.right);
        Expect("a jet rolls into its turn first", level.z < -2f && Mathf.Abs(level.y) < 0.01f);
        Expect("then it pulls round to the right", banked.y > 0.15f && Mathf.Abs(banked.z) < 0.2f);
        Expect("on course it does nothing", turning(Vector3.up, Vector3.forward).magnitude < 0.001f);
        Expect("the pace changes the game's time", Mathf.Abs((float)AccessTools.Method(script, "GameTime").Invoke(intro, new object[] { 1f, 4f, 0.3f }) - (0.6f + 0.6f)) < 0.001f);
    }

    /// Jets as points with lift and a different thrust each, flown by an intro. Calls back at every step with their places and directions.
    static object FlyIntro(Type script, object intro, string name, string[] pilots, Vector3[] places, float size, Action<float, Vector3[], Vector3[], Vector3[]> seen)
    {
        const float step = 1f / 60f, slow = 0.35f;
        Type flightType = script.Assembly.GetType("AceTiers.IntroFlight"), jetType = script.Assembly.GetType("AceTiers.IntroJet");
        object flight = Activator.CreateInstance(flightType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { intro, slow }, null);
        MethodInfo see = AccessTools.Method(flightType, "See"), fly = AccessTools.Method(flightType, "Fly"), close = AccessTools.Method(flightType, "TooClose"), game = AccessTools.Method(script, "GameTime");
        Vector3[] at = (Vector3[])places.Clone(), way = places.Select(_ => Vector3.forward * 230f).ToArray(), up = places.Select(_ => Vector3.up).ToArray();
        float length = (float)AccessTools.Property(script, "Length").GetValue(intro, null), time = 0f;
        for (float seconds = 0f; seconds < length; seconds += step)
        {
            var jets = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(jetType));
            for (int i = 0; i < pilots.Length; i++)
            {
                object jet = Activator.CreateInstance(jetType, true);
                Set(jet, "Pilot", pilots[i]);
                Set(jet, "Position", at[i]);
                Set(jet, "Velocity", way[i]);
                Set(jet, "Forward", way[i].normalized);
                Set(jet, "Up", up[i]);
                Set(jet, "Size", size);
                jets.Add(jet);
            }
            see.Invoke(flight, new object[] { time, jets });
            float passed = (float)game.Invoke(intro, new object[] { seconds, seconds + step, slow });
            for (int i = 0; i < pilots.Length; i++)
            {
                Expect($"in {name}'s intro {pilots[i]} keeps clear of the others at {seconds:0.0} s", !(bool)close.Invoke(flight, new object[] { pilots[i] }));
                object[] args = { pilots[i], seconds, -1f, null, null };
                if ((bool)fly.Invoke(flight, args))
                {
                    var turning = (Vector3)args[3];
                    float angle = turning.magnitude * passed;
                    Vector3 axis = turning.magnitude > 0.0001f ? turning.normalized : Vector3.up;
                    Func<Vector3, Vector3> turned = v => v * Mathf.Cos(angle) + Vector3.Cross(axis, v) * Mathf.Sin(angle) + axis * (Vector3.Dot(axis, v) * (1f - Mathf.Cos(angle)));
                    way[i] = turned(way[i]) + ((Vector3)args[4] + way[i].normalized * (i % 3 - 1f) * 2f) * passed;
                    up[i] = turned(up[i]);
                    up[i] = (up[i] - way[i].normalized * Vector3.Dot(up[i], way[i].normalized)).normalized;
                }
                at[i] += way[i] * passed;
            }
            time += passed;
            seen(seconds, at, way, up);
        }
        return flight;
    }

    /// The whole intro from the places the mod gives the jets.
    static void CheckFormation(string name, Type script, object intro, string[] pilots, string formation)
    {
        if (!((IEnumerable)Get(intro, "Moves")).Cast<object>().Any()) return;
        object kind = Enum.Parse(mod.GetType("NOAcesHigh.FormationKind"), formation, true);
        MethodInfo offset = AccessTools.Method(mod.GetType("NOAcesHigh.Formations"), "Offset");
        // The mod counts a place's third part backwards.
        Vector3[] places = pilots.Select((_, i) => Vector3.Scale((Vector3)offset.Invoke(null, new[] { kind, i }), new Vector3(1f, 1f, -1f))).ToArray();
        FlyIntro(script, intro, name + " in " + formation, pilots, places, 18f, (time, at, way, up) => { });
    }

    /// A flight turns as one, a wave runs through it, and two that scissor stay on opposite sides of each other.
    static void CheckFlying(Type script, MethodInfo read)
    {
        Func<string, object> intro = moves => read.Invoke(null, new object[] { @"{""beat"": 1, ""card"": 0, ""spacing"": 0.5, ""shots"": [{""beats"": 9, ""pace"": 2, ""from"": [0, 0, 2]}], ""moves"": [" + moves + "]}" });
        string[] four = { "A", "B", "C", "D" };
        var line = new[] { Vector3.zero, Vector3.right * 80f, Vector3.left * 80f, Vector3.right * 160f };
        const float size = 18f;

        float apart = 0f;
        Vector3[] end = null, heading = null;
        FlyIntro(script, intro(@"{""at"": 0, ""until"": 9, ""turn"": 60}"), "a", four, line, size, (time, at, way, up) =>
        {
            apart = Mathf.Max(apart, up.Max(one => Vector3.Angle(one, up[0])));
            end = (Vector3[])at.Clone();
            heading = (Vector3[])way.Clone();
        });
        Expect($"all bank alike in a turn together ({apart:0} degrees apart at most)", apart < 8f);
        Expect("all have turned", heading.All(way => Vector3.Angle(way, new Vector3(Mathf.Sin(Mathf.PI / 3f), 0f, 0.5f)) < 8f));
        Expect("and all are in their places, drawn closer", Enumerable.Range(1, 3).All(i => (end[i] - end[0] - line[i] * 0.5f).magnitude < 4f));

        var banked = new Dictionary<int, float>();
        FlyIntro(script, intro(@"{""at"": 1, ""until"": 9, ""turn"": 60, ""delay"": 0.5}"), "a", four, line, size, (time, at, way, up) =>
        {
            for (int i = 0; i < 4; i++) if (!banked.ContainsKey(i) && up[i].y < 0.9f) banked[i] = time;
        });
        Expect("a wave runs from the side of the turn to the other", banked.Count == 4 && banked[3] < banked[1] && banked[1] < banked[0] && banked[0] < banked[2]);
        Expect("half a beat after one another", Mathf.Abs(banked[2] - banked[3] - 1.5f) < 0.2f);

        float nearest = float.MaxValue, turns = 0f;
        Vector3 before = Vector3.zero;
        FlyIntro(script, intro(@"{""at"": 0, ""until"": 9, ""pilots"": [""A"", ""B""], ""scissors"": 1}"), "a", new[] { "A", "B" }, new[] { Vector3.zero, Vector3.right * 80f }, size, (time, at, way, up) =>
        {
            Vector3 between = at[1] - at[0];
            nearest = Mathf.Min(nearest, between.magnitude);
            if (before != Vector3.zero) turns += Vector3.Angle(before, between) / 360f;
            before = between;
        });
        Expect($"two that scissor go once round each other ({turns:0.00})", turns > 0.85f && turns < 1.2f);
        Expect($"and never touch ({nearest:0} m)", nearest > size * 1.4f);
    }

    /// Films a flight that goes straight on, picture by picture. A camera that crosses the vertical spins at hundreds of degrees a second.
    static void CheckCamera(string name, Type script, object intro)
    {
        const float step = 1f / 30f, speed = 80f; // the flight in slow motion
        float size = name.StartsWith("Leviathan") ? 78f : name.StartsWith("Rookery") ? 100f : 18f; // a bomber and a transport; all other leaders are fighters
        Type subjectType = script.Assembly.GetType("AceTiers.IntroSubject");
        foreach (object shot in (IEnumerable)Get(intro, "Shots"))
        {
            float start = (float)Get(shot, "Start"), end = (float)Get(shot, "End"), scale = Get(shot, "Pilot") == null ? size * 2.5f : size;
            Func<float, object> at = time => Activator.CreateInstance(subjectType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { new Vector3(0f, 0f, speed * (time - start)), Vector3.forward, scale }, null);
            object stand = (bool)Get(shot, "Stays") ? AccessTools.Method(shot.GetType(), "Stand").Invoke(shot, new[] { at(start), speed }) : null;
            Vector3 lastAhead = Vector3.zero, lastUp = Vector3.zero;
            for (float time = start; time < end; time += step)
            {
                object view = AccessTools.Method(shot.GetType(), "Place").Invoke(shot, new[] { at(time), AccessTools.Method(shot.GetType(), "Through").Invoke(shot, new object[] { time }), stand });
                Vector3 ahead = ((Vector3)Get(view, "LookAt") - (Vector3)Get(view, "Position")).normalized, up = (Vector3)Get(view, "Up");
                Expect(name + "'s camera has a clear up", Mathf.Abs(up.magnitude - 1f) < 0.01f && Mathf.Abs(Vector3.Dot(ahead, up)) < 0.01f);
                if (time > start)
                {
                    float turn = (ahead - lastAhead).magnitude / step * Mathf.Rad2Deg, roll = Mathf.Abs(Vector3.Dot(up - lastUp, Vector3.Cross(up, ahead))) / step * Mathf.Rad2Deg;
                    Expect($"{name}'s camera turns calmly in the shot at {start:0.0} s ({turn:0} degrees a second)", turn < 75f);
                    Expect($"{name}'s camera doesn't spin in the shot at {start:0.0} s ({roll:0} degrees a second)", roll < 20f);
                }
                lastAhead = ahead;
                lastUp = up;
            }
        }
    }

    /// An ace that turns hard doesn't throw the camera about, and a new shot doesn't start where the last one was.
    static void CheckSteady(Type script)
    {
        Type steadyType = script.Assembly.GetType("AceTiers.IntroSteady"), subjectType = script.Assembly.GetType("AceTiers.IntroSubject"), shotType = script.Assembly.GetType("AceTiers.IntroShot");
        object steady = Activator.CreateInstance(steadyType, true), first = Activator.CreateInstance(shotType, true), second = Activator.CreateInstance(shotType, true);
        Func<object, float, Vector3, Vector3, Vector3> follow = (shot, seconds, jet, ahead) =>
        {
            object subject = Activator.CreateInstance(subjectType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { jet, ahead, 20f }, null);
            object seen = AccessTools.Method(steadyType, "Follow").Invoke(steady, new[] { shot, seconds, jet, subject });
            Expect("a shot stays with its jet", ((Vector3)Get(seen, "Position") - jet).magnitude < 0.01f);
            return (Vector3)Get(seen, "Ahead");
        };
        var turned = new Vector3(1f, 0f, 1f).normalized;
        follow(first, 0f, Vector3.zero, Vector3.forward);
        Expect("a jet's turn reaches the camera slowly", Vector3.Dot(follow(first, 0.02f, Vector3.one, turned), Vector3.forward) > 0.999f);
        for (float time = 0.04f; time < 6f; time += 0.02f) follow(first, time, Vector3.one * time, turned);
        Expect("but fully in the end", Vector3.Dot(follow(first, 6f, Vector3.one, turned), turned) > 0.999f);
        Expect("a new shot starts afresh", Vector3.Dot(follow(second, 6.02f, Vector3.one, Vector3.forward), Vector3.forward) > 0.9999f);
    }

    static List<object> Pilots(object flight) { return ((IEnumerable)Get(flight, "Members")).Cast<object>().ToList(); }

    static object Flight(out List<Aircraft> jets, params int[] missiles)
    {
        object flight = Activator.CreateInstance(mod.GetType("NOAcesHigh.ActiveEncounter"), true);
        Set(flight, "Mission", Enum.Parse(mod.GetType("NOAcesHigh.AceMission"), "Strike"));
        object strike = Enum.Parse(mod.GetType("NOAcesHigh.AceRole"), "Strike");
        jets = new List<Aircraft>();
        foreach (int count in missiles)
        {
            var jet = New<Aircraft>();
            ((Unit)jet).definition = New<AircraftDefinition>();
            jet.definition.roleIdentity.antiAir = 1f;
            var station = New<WeaponStation>();
            station.WeaponInfo = Mount("MMR-S3", 1, 0.3f).info;
            station.Ammo = count;
            jet.weaponStations = new List<WeaponStation> { station };
            object pilot = Activator.CreateInstance(mod.GetType("NOAcesHigh.AceMember"), true);
            Set(pilot, "Aircraft", jet);
            Set(pilot, "Callsign", "Test " + (jets.Count + 1));
            Set(pilot, "Role", strike);
            ((IList)Get(flight, "Members")).Add(pilot);
            AccessTools.Method(mod.GetType("NOAcesHigh.Roles"), "Set").Invoke(null, new object[] { jet, strike });
            ((IDictionary)AccessTools.Field(mod.GetType("NOAcesHigh.Encounters"), "EncByAce").GetValue(null)).Add(jet, flight);
            jets.Add(jet);
        }
        return flight;
    }

    static bool Install(string guid, string name, string type)
    {
        string file = Path.GetFullPath("lib/" + name + ".dll");
        if (!File.Exists(file)) return false;
        var info = new BepInEx.PluginInfo();
        AccessTools.Property(typeof(BepInEx.PluginInfo), "Instance").SetValue(info, New2(Assembly.LoadFrom(file).GetType(type, true)));
        Chainloader.PluginInfos[guid] = info;
        return true;
    }

    static readonly Dictionary<Aircraft, List<object>> bays = new Dictionary<Aircraft, List<object>>();
    static readonly Dictionary<Aircraft, List<Aircraft>> sent = new Dictionary<Aircraft, List<Aircraft>>();
    static readonly List<string> radio = new List<string>();
    static float fuel;
    static bool BaysOf(Aircraft a, ref IEnumerable<object> __result) { __result = bays[a]; return false; }
    static bool HeldOf(ref List<object> __result) { __result = new List<object>(); return false; }
    static bool OutOf(Aircraft a, ref List<Aircraft> __result) { __result = sent[a]; return false; }
    static bool IsLoaded(object __instance, ref bool __result) { __result = !sent.Any(ship => bays[ship.Key].Take(ship.Value.Count).Contains(__instance)); return false; }
    static bool KindOf(ref string __result) { __result = "UCAV1_internal_A2A"; return false; }
    static bool NoGround(ref float __result) { __result = 300f; return false; }
    static bool FuelOf(ref float __result) { __result = fuel; return false; }
    static bool Said(string key) { radio.Add(key); return false; }
    static bool Hunted(ref Aircraft __result) { __result = flying[0]; return false; }

    // Four motherships with the real mods around them. What is in a bay and what is out is made up, because that needs Unity.
    static void CheckMotherships(Type motherships)
    {
        Expect("the eight places that motherships need were found and patched", new Harmony("tanged123.acetiers.motherships").GetPatchedMethods().Count() == 8);
        Expect("the log says so", lines.Any(line => line.Contains("Ace squadrons can fly motherships")));
        Assembly mothership = Assembly.LoadFrom(Path.GetFullPath("lib/MercatorStealthPods.dll"));
        Delegate prey = (Delegate)AccessTools.Field(Assembly.LoadFrom(Path.GetFullPath("lib/DroneOrders.dll")).GetType("DroneOrders.Carried"), "Prey").GetValue(null);
        Expect("Drone Orders asks for the swarm's target", prey != null);
        MethodInfo cannotHunt = AccessTools.Method(mod.GetType("NOAcesHigh.Roles"), "CannotHunt");
        Func<string, bool> hunts = key => { var made = New<AircraftDefinition>(); made.jsonKey = key; return !(bool)cannotHunt.Invoke(null, new object[] { made }); };
        Expect("motherships hunt, other transports don't", hunts("C31F_Transport") && hunts("jp_bg280_bomber") && !hunts("C130_Courier"));

        Type bay = mothership.GetType("MercatorStealthPods.Deck+Bay"), encounters = mod.GetType("NOAcesHigh.Encounters");
        var harmony = new Harmony("check.motherships");
        Func<string, HarmonyMethod> own = name => new HarmonyMethod(typeof(Check), name);
        harmony.Patch(AccessTools.Method(motherships, "Bays"), own("BaysOf"));
        harmony.Patch(AccessTools.Method(motherships, "Held"), own("HeldOf"));
        harmony.Patch(AccessTools.Method(motherships, "Out"), own("OutOf"));
        harmony.Patch(AccessTools.Method(motherships, "Ground"), own("NoGround"));
        harmony.Patch(AccessTools.PropertyGetter(bay, "Loaded"), own("IsLoaded"));
        harmony.Patch(AccessTools.PropertyGetter(bay, "Kind"), own("KindOf"));
        harmony.Patch(AccessTools.Method(mod.GetType("NOAcesHigh.Chatter"), "Say"), own("Said"));
        harmony.Patch(AccessTools.Method(typeof(Aircraft), "GetFuelLevel"), own("FuelOf"));
        harmony.Patch(AccessTools.Method(encounters, "TargetOf"), own("Hunted"));
        harmony.Patch(AccessTools.Method(encounters, "TryGetMapHalfExtents"), own("Half"));
        harmony.Patch(AccessTools.Method(motherships.Assembly.GetType("AceTiers.Battlefield"), "At"), own("Place"));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Time), "time"), own("Now"));
        halfMap = new Vector2(41000f, 41000f);
        fuel = 0.8f;

        Flight(out List<Aircraft> ships, 0, 0, 0, 0);
        Aircraft player = New<Aircraft>();
        flying = new List<Aircraft> { player };
        int[] aboard = { 8, 8, 6, 6 };
        for (int i = 0; i < 4; i++)
        {
            bays[ships[i]] = Enumerable.Range(0, aboard[i]).Select(_ => New2(bay)).ToList();
            sent[ships[i]] = new List<Aircraft>();
            places[ships[i]] = new Vector2(30f, i * 0.2f);
        }
        MethodInfo command = AccessTools.Method(motherships, "Command");
        FieldInfo duty = AccessTools.Field(bay, "Duty");
        object[] orders = null;
        // What the mod then launches: one from each ship every three seconds.
        Action look = () =>
        {
            foreach (Aircraft ship in ships.Where(ship => !ship.disabled))
            {
                orders = new object[] { ship, false, new GlobalPosition(0f, 0f, 0f), false, 0f, true };
                command.Invoke(null, orders);
                Expect("a mothership doesn't go home by itself", (bool)orders[1]);
                if (bays[ship].Any(one => duty.GetValue(one) != null))
                {
                    var drone = New<Aircraft>();
                    drone.weaponStations = ships.Select(_ => { var gun = New<WeaponStation>(); gun.WeaponInfo = Mount("MMR-S3", 1, 0.3f).info; gun.Ammo = 2; return gun; }).ToList();
                    sent[ship].Add(drone);
                }
            }
            clock += 3f;
        };
        places[player] = new Vector2(-38f, 0f);
        look();
        Expect("no launch from too far away", sent.Values.All(drones => drones.Count == 0) && radio.Count == 0);
        places[player] = new Vector2(-20f, 0f);
        for (int i = 0; i < 20; i++) look();
        Expect("they circle in the map, short of the target", orders[2] is GlobalPosition station && station.x > 5000f && station.x <= 30000f && (bool)orders[3]);
        Expect("24 drones are out, six from each", sent.Values.All(drones => drones.Count == 6));
        Expect("the squadron calls the launch once", radio.SequenceEqual(new[] { "salvo" }));
        int swarm = ships.Sum(ship => sent[ship].Count(drone => ReferenceEquals(prey.DynamicInvoke(ship, drone), player)));
        Expect("eight of them go for the target together", swarm == 8);
        ships[3].disabled = true;
        for (int i = 0; i < 10; i++) look();
        Expect("the others launch what they have left", sent[ships[0]].Count == 8 && sent[ships[1]].Count == 8);

        MethodInfo fightOn = AccessTools.Method(motherships.Assembly.GetType("AceTiers.Plugin"), "FightOn");
        Expect("without missiles of its own a mothership stays", !(bool)fightOn.Invoke(null, new object[] { ships[0], "winchester" }));
        fuel = 0.1f;
        command.Invoke(null, new object[] { ships[0], false, new GlobalPosition(0f, 0f, 0f), false, 0f, true });
        Expect("it leaves when fuel is low", radio.Contains("bingo"));
        Expect("and its drones no longer get targets", prey.DynamicInvoke(ships[0], sent[ships[0]][0]) == null);
        Expect("no trouble with motherships", !lines.Any(line => line.Contains("may not fight as they should")));
        AccessTools.Method(motherships, "Reset").Invoke(null, null);
        harmony.UnpatchSelf();
    }

    static object New2(Type type) { return FormatterServices.GetUninitializedObject(type); }
}
