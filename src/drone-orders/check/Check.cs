// Runs the plugin on the real code of the game and of C-75 Mothership, outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using DroneOrders;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Assembly.LoadFrom(Path.GetFullPath("MercatorStealthPods.dll"));
        // The mods whose own rules the wingmen have to get past, where they were handed over.
        foreach (string other in Directory.GetFiles("others", "*.dll")) Assembly.LoadFrom(Path.GetFullPath(other));
        Key();
        Words();
        Radio();
        Rows();
        Rails();
        Patches();
        Kinds();
        Plans();
        Stations();
        Joining();
        AcesDrones();
        HydraBays();
        Paints();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void Paints()
    {
        string[] names = { "BDF Air Superiority Grey - A", "BDF Low Visibility Grey - A", "PALA Desert Tactical - A", "PALA Night Interceptor - A" };
        string[] sides = { "Boscali", "Boscali", "Primeva", "Primeva" };
        That(Paint.Choose(names, sides, "Boscali") == 0 && Paint.Choose(names, sides, "Primeva") == 2, "a drone wears its side's standard paint");
        That(Paint.Choose(names, sides, null) < 0, "no side, no choice");
        That(Paint.Choose(names, new string[4], "Primeva") == 2, "a title can say whose paint it is");
        string[] files = { "MQ-99", "PALA Distortion (Radium)", "BDF Temperate Geometric (Faith)" };
        That(Paint.Choose(new[] { "Matte Black" }, new string[1], "Boscali") < 0 && Paint.Choose(files, new string[3], "Boscali") == 2 && Paint.Choose(files, new string[3], "Primeva") == 1, "a Q-4D finds its side's paint among the livery files");
        That(Paint.SideOf("Night", "Primeva") == "Primeva" && Paint.SideOf("BDFN Strike", null) == "Boscali" && Paint.SideOf("PALAN Blue", "") == "Primeva", "whose livery the leader wears");
        That(Paint.SideOf("Archer", null) == null && Paint.SideOf("BDF vs PALA", null) == null && Paint.SideOf(null, null) == null, "a squadron's own livery leaves it to the side it fights for");
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Says(string text, string wanted)
    {
        string got = Messages.Needed(text);
        That(got == wanted, $"\"{text.Replace('\n', '/')}\" -> \"{got.Replace('\n', '/')}\"" + (got == wanted ? "" : $", not \"{wanted}\""));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Key()
    {
        AccessTools.PropertySetter(typeof(BepInEx.Paths), "BepInExConfigPath").Invoke(null, new object[] { Path.GetFullPath("BepInEx.cfg") });
        var file = new ConfigFile(Path.GetFullPath("key.cfg"), false);
        ConfigEntry<KeyCode> key = file.Bind("Orders", "WheelKey", KeyCode.C, "");
        DroneOrders.Plugin.FreeKey(key);
        That(key.Value == KeyCode.O, "the mod's default key C becomes O");
        key.Value = KeyCode.J;
        DroneOrders.Plugin.FreeKey(key);
        That(key.Value == KeyCode.J, "a key that the player chose stays");
    }

    // The texts are those the mod builds in Recovery.cs, Flight.cs and Relaunch.cs.
    private static void Words()
    {
        Says("Hammerhead 3 on approach: arrestor arm down", "");
        Says("Hammerhead 3 recovered, rearming; 1 left in this drop bay", "");
        Says("Hammerhead 3 recovered; nothing left to rearm it with: rearm at a base", "Hammerhead 3 recovered; nothing left to rearm it with: rearm at a base");
        Says("Hammerhead 3 rearmed and ready (Q-4D (Strike)); 4 reloads left aboard", "");
        Says("Hammerhead 3 rearmed and ready (Q-4D (Strike)); that was the last reload", "Hammerhead 3 ready, that was the last reload");
        Says("Hammerhead 3 rearmed and ready (Q-4D (Strike), not enough money for a RADAR HUNTER); 4 reloads left aboard", "Hammerhead 3 ready, not enough money for a RADAR HUNTER");
        Says("Empty stealth pod released", "");
        Says("Hammerheads 1, 2 returning", "");
        Says("Hammerhead 2 goes out again (Q-4D (Strike))", "");
        Says("Missile inbound: Guardian launched", "Missile inbound: Guardian launched");
        Says("Hammerhead 2 (STRIKE) lost to T9K41 Boltstrike", "Hammerhead 2 (STRIKE) lost to T9K41 Boltstrike");
        Says("Hammerhead 2: out of weapons, coming home", "Hammerhead 2: out of weapons, coming home");
        Says("Hammerhead 2 is out of fuel and lands at a base", "Hammerhead 2 is out of fuel and lands at a base");
        Says("3 Hammerheads: attack T9K41\nHammerhead 2: nothing against that target", "Hammerhead 2: nothing against that target");
        Says("Hammerhead 1: hold here", "");
        Says("Hammerheads: select a target first", "Hammerheads: select a target first");
        Says("No Hammerheads out", "No Hammerheads out");
        That(Messages.Named("Hammerhead 2 (HYDRA A2A) lost") == "Drone 2 (HYDRA A2A) lost" && Messages.Named("No Hammerheads out") == "No drones out", "every type is called a drone");
        That(Messages.Noted("C-31F", false, "2 Hammerheads: hunt\nHammerhead 2 lost") == "C-31F (computer): 2 drones: hunt; Drone 2 lost", "a report is one line in the log");
    }

    private static void Called(string text, string wanted)
    {
        string got = string.Join(" ", Calls.In(text).Select(call => call.What + call.Number));
        That(got == wanted, $"\"{text.Replace('\n', '/')}\" is said as \"{got}\"" + (got == wanted ? "" : $", not \"{wanted}\""));
    }

    private static void Radio()
    {
        Called("Hammerhead 3 launched (Q-4D (Strike))", "away3");
        Called("Hammerhead launched (Q-4D (Strike))", "");
        Called("3 Hammerheads: attack T9K41\nHammerhead 2: nothing against that target", "attack0 unable2");
        Called("Hammerhead 1, 2: nothing against that target", "unable0");
        Called("Hammerhead 1: attack 3 targets", "attack1");
        Called("Hammerhead 1: escort me", "escort1");
        Called("4 Hammerheads: hold there", "hold0");
        Called("Hammerheads 1, 2 returning", "returning0");
        Called("Hammerhead 12 returning", "returning12");
        Called("Hammerhead 2 (RADAR HUNTER) lost to T9K41 Boltstrike", "lost2");
        Called("Hammerhead 2: out of weapons, target still there", "empty.target2");
        Called("Hammerhead 2: out of weapons, coming home", "empty2");
        Called("Hammerhead 2 is out of fuel and lands at a base", "fuel2");
        Called("Hammerhead 5: R-77 shot down", "missile5");
        Called("Hammerhead 3 recovered, rearming; 1 left in this drop bay", "aboard3");
        Called("Hammerhead 3 back in its pod, rearming with the pod's supplies", "aboard3");
        Called("Hammerhead 3 rearmed and ready (Q-4D (Strike)); 4 reloads left aboard", "ready3");
        Called("Hammerhead 3 rearmed and ready (Q-4D (Strike)); that was the last reload", "last3");
        Called("Hammerheads: select a target first\nEmpty stealth pod released", "");
    }

    private static void Rows()
    {
        Row row = Row.Flying(2, "STRIKE", "Attacking", "T9K41 Boltstrike Launcher", "2+1", 0.64f);
        That(row.Text == "2 Strike, attacking T9K41 Boltstrike, 2+1, fuel 64%" && !row.Warn, row.Text);
        row = Row.Flying(1, "SWARM", "Returning", "", "0+0", 0.5f);
        That(row.Text == "1 Swarm, returning, empty, fuel 50%" && row.Warn, row.Text + " is a warning");
        That(Row.Flying(1, "SCOUT", "Holding", "", "4+2", 0.2f).Warn, "little fuel is a warning");
        That(Row.Rearming(4, "HIVE", 44.2f).Text == "4 Hive, rearming, 45 s", "a drone being rearmed counts down");
        That(Row.Lost(3, "FQ-102").Text == "3 FQ-102, lost", "a designation keeps its capitals");
        That(Row.Reloads(0).Warn && !Row.Reloads(1).Warn, "no reloads left is a warning");
        foreach (string name in Enum.GetNames(AccessTools.TypeByName("MercatorStealthPods.Doing")))
            That(Row.Doing(name, "") != "", $"{name} reads \"{Row.Doing(name, "")}\"");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Patches()
    {
        var harmony = new Harmony("check");
        Installs("what other carriers need of the mod", Fleet.Find);
        Installs("other drones' names", () => Drones.Install(harmony));
        Installs("the launches", () => Launches.Install(harmony));
        Installs("orders without bays", () => Homeless.Install(harmony));
        Installs("the larger carriers", () => Carriers.Install(harmony));
        Installs("carriers that take Hydras back", () => Hydras.Install(harmony));
        Installs("paint", () => Paint.Install(harmony));
        Installs("other plugins' carriers", () => Hosts.Install(harmony));
        That(Hosts.Further(268f) == 108f && Hosts.Further(40f) == 0f, "escorts stay clear of a wider carrier");
        That(!Hosts.Add(null, null, null, null) && !Hosts.Is(null), "no carrier, no orders");
        Installs("wingmen", () => Wingmen.Install(harmony));
        Installs("a jammed drone", () => Jammed.Install(harmony));
        Installs("tactics", () => Tactics.Install(harmony));
        Installs("the drone list", () => DroneList.Install(harmony));
        Installs("the messages", () => Messages.Install(harmony));
        Installs("the aircraft limit", () => SideLimit.Install(harmony));
        Installs("the drones of a carrier", Carried.Find);
        That(!Carried.Is(null), "no aircraft is no drone");
        That(Carried.PreyFor(null, null) == null, "without another plugin the drones choose for themselves");
        Prefixed("StatusPanel", "Show");
        Prefixed("Deck", "Report");
        List<Patch> before = Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(FactionHQ), "DeployAIAircraft")).Prefixes.ToList();
        That(before.Count == 1 && before[0].priority > Priority.First, "the drones are left out before any other mod counts");
    }

    private static void Hung(string wanted, params float?[] readyAt)
    {
        string got = string.Join(" ", Carriers.Places(readyAt));
        That(got == wanted, $"rails ({string.Join(", ", readyAt.Select(at => at?.ToString() ?? "empty"))}) hang at {got}" + (got == wanted ? "" : $", not {wanted}"));
    }

    // The C-31F's own places come from its DropDoor.Park.
    private static void Rails()
    {
        Hung("0 1 2 3", 0f, 0f, 0f, 0f);
        Hung("0 1 2 3", null, 0f, 0f, 0f);
        Hung("3 0 1 2", 60f, null, 0f, 0f);
        Hung("0 0 3 0", null, null, 50f, null);
        Hung("2 0 1 3", 70f, 50f, 60f, float.PositiveInfinity);
        That(Carriers.Place(new Vector3(0f, -4.48f, 0f)) == 0 && Carriers.Place(new Vector3(0f, -2.09f, 0f)) == 1, "the two rails in the middle are told apart");
        That(Carriers.Place(new Vector3(-1.095f, -1.95f, 0f)) == 2 && Carriers.Place(new Vector3(1.095f, -1.95f, 0f)) == 3, "and the two at the sides");
    }

    private static T Ask<T>(string method, object about) => (T)Mothership.Method("Hammerheads", method).Invoke(null, new[] { about });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Kinds()
    {
        for (int i = 0; i < Drones.Others.Length; i++)
        {
            string key = Drones.Others[i].Key, name = Drones.Others[i].Name;
            int index = Ask<int>("IndexOf", key);
            That(index == Drones.FirstIndex + i && Ask<string>("KeyAt", index) == key && Ask<string>("ShortName", key) == name, $"{key} is {name}, number {index}");
        }
        That(Ask<int>("IndexOf", "bomb") == 0 && Ask<string>("KeyAt", 63) == "", "anything else stays unknown");
    }

    /// <summary>What drones do for a task, and which one stays as a guard.</summary>
    private static void Plans()
    {
        That(Tactics.SkillOf("UCAV1_internal_A2A") == Tactics.Skill.Air && Tactics.SkillOf("JP_FQ20_A") == Tactics.Skill.Any && Tactics.SkillOf(null) == Tactics.Skill.Any, "skills");
        foreach (string mantis in new[] { "MY_MQ53L_AGM", "MY_MQ53L_AGR" })
            That(Tactics.For(Tactics.Task.FightAir, Tactics.SkillOf(mantis)) == Tactics.Role.Aboard && Tactics.For(Tactics.Task.HelpArmy, Tactics.SkillOf(mantis)) == Tactics.Role.Hunt, mantis + " hunts on the ground only");
        foreach (Tactics.Skill skill in Enum.GetValues(typeof(Tactics.Skill)))
        {
            That(Tactics.For(Tactics.Task.Ready, skill) == Tactics.Role.Aboard, "ready keeps " + skill);
            That(Tactics.For(Command.Say.Keep, skill) == Tactics.Role.Guard, "keep " + skill);
            That(Tactics.For(Command.Say.Recall, skill) == Tactics.Role.Aboard, "recall " + skill);
        }
        That(Tactics.For(Tactics.Task.HelpArmy, Tactics.Skill.Ground) == Tactics.Role.Hunt && Tactics.For(Tactics.Task.HelpArmy, Tactics.Skill.Air) == Tactics.Role.Guard, "help army");
        That(Tactics.For(Tactics.Task.FightAir, Tactics.Skill.Ground) == Tactics.Role.Aboard && Tactics.For(Tactics.Task.FightAir, Tactics.Skill.Air) == Tactics.Role.Hunt, "fight air");
        That(Tactics.For(Command.Say.Send, Tactics.Skill.Shield) == Tactics.Role.Guard, "a guardian isn't sent");
        var a = Tactics.Skill.Air; var g = Tactics.Skill.Ground;
        That(Tactics.Guard(new[] { g, a }) == -1 && Tactics.Guard(new[] { g, a, a }) == 1 && Tactics.Guard(new[] { g, g, g }) == -1 && Tactics.Guard(new[] { a, a, Tactics.Skill.Shield }) == -1, "one guard");
        That(Wingmen.Choices.All(choice => Drones.Others.Any(kind => kind.Key == choice.Drone)), "every wingman has a name in the list");
        That(Wingmen.Choices.All(choice => choice.Drone == Drones.Hammerhead || choice.Drone == Drones.Hydra || Drones.IsHeavy(choice.Kind)), "every heavy wingman has a job");
        That(Wingmen.Choices.Select(choice => choice.Kind + choice.Count).Distinct().Count() == Wingmen.Choices.Length, "no job twice");
        That(Wingmen.Offered("F35A_Vector2080").Count() == 12 && Wingmen.Offered("Fighter1").Count() == 8 && Wingmen.Offered(Wingmen.TwinSeat).Count() == Wingmen.Choices.Length, "only two seats can lead twice as many");
        var classes = ((IEnumerable<FieldInfo>)AccessTools.TypeByName("MercatorStealthPods.Hammerheads").GetFields(AccessTools.all)).Where(field => field.IsLiteral && field.FieldType == typeof(string)).Select(field => (string)field.GetRawConstantValue()).ToList();
        foreach (var choice in Wingmen.Choices.Where(choice => choice.Drone == Drones.Hammerhead))
            That(classes.Contains(choice.Kind) && Tactics.SkillOf(choice.Kind) != Tactics.Skill.Any, $"{choice.Name} is a class of the carriers' drones");
    }

    private static Loadout Of(int stations) => new Loadout(Enumerable.Repeat(Loadout.Mount.Empty, stations).ToList());

    private static void Stations()
    {
        Func<int, int, int> Padded = (had, wanted) => { Loadout loadout = Of(had); Wingmen.Pad(loadout, wanted); return loadout.mounts.Count; };
        That(Padded(7, 8) == 8 && Padded(8, 8) == 8 && Padded(7, 13) == 7 && Padded(0, 1) == 0, "a loadout gets one entry for the station, and only if that is what it lacks");
        string[] known = File.ReadAllLines("aircraft.toml").Where(line => line.StartsWith("[")).Select(line => line.Trim('[', ']', ' ')).ToArray();
        That(Wingmen.WithoutStation.Contains("J20_NativeMinimum"), "the J-20A keeps exactly its own stations");
        That(Wingmen.WithoutStation.Contains("Reasonix_J35"), "the J-35 keeps exactly its own stations");
        That(Wingmen.WithoutStation.All(Wingmen.Leaders.ContainsKey), "aces can still bring drones with those fighters");
        if (AccessTools.TypeByName("ErogeWeaponPack.Wt42.WtCatalog") is Type catalog)
            That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(catalog, "AddSu35"))?.Prefixes.Count == 1, "the weapon pack doesn't see the Su-35S's station for drones");
        else Console.WriteLine("      without the Eroge Weapon Pack its Su-35S rule isn't checked");
        HardpointSet[] six = Enumerable.Range(0, 6).Select(i => new HardpointSet { name = "bay " + i }).ToArray(), seven = six.Append(new HardpointSet { name = Wingmen.Station }).ToArray();
        That(Wingmen.Own(seven).SequenceEqual(six) && ReferenceEquals(Wingmen.Own(seven), Wingmen.Own(seven)) && ReferenceEquals(Wingmen.Own(six), six) && Wingmen.Own(null) == null, "a list without our station is made once, and only where it is there");
        if (AccessTools.TypeByName("Reasonix.J20.SingleDll.Native0354") is Type copies)
        {
            int places = Harmony.GetAllPatchedMethods().Count(method => method.DeclaringType.Assembly.GetName().Name.StartsWith("Reasonix.J20.", StringComparison.Ordinal) && Harmony.GetPatchInfo(method).Transpilers.Count == 1);
            That(places == 16, places + " methods of the J-20's mod don't see the J-20S's station for drones");
            That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(copies, "Snapshot"))?.Postfixes.Count == 1, "nor its entry in a loadout");
        }
        else Console.WriteLine("      without the J-20A its plugins aren't checked");
        That(Wingmen.MayHave(true, true, true) && Wingmen.MayHave(true, false, true), "a player's fighter brings drones that the mission keeps off the hangar list");
        That(!Wingmen.MayHave(false, true, true) && Wingmen.MayHave(false, false, true), "the computer keeps to the mission's list");
        That(!Wingmen.MayHave(true, false, false) && !Wingmen.MayHave(false, false, false), "nobody gets the other side's drones where each side keeps to its own");
        if (AccessTools.TypeByName("EqualizerMod.FactionArsenals") != null)
            That(AccessTools.Field(typeof(Wingmen), "ofThisSide").GetValue(null) != null, "Equalizer is asked about the sides");
        else Console.WriteLine("      without Equalizer the sides' own arsenals aren't checked");
        string[] unknown = Wingmen.Leaders.Keys.Except(known).ToArray();
        Console.WriteLine($"      {Wingmen.Leaders.Count} fighters bring wingmen; not in units/aircraft.toml: {(unknown.Length == 0 ? "none" : string.Join(", ", unknown))}");
    }

    /// <summary>A Unity object that the game's code takes for a living one.</summary>
    private static T Alive<T>() where T : UnityEngine.Object
    {
        var made = (T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(made, new IntPtr(1));
        return made;
    }

    /// <summary>Which aces bring drones, and whether the parts of NO Aces High that this needs are there.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AcesDrones()
    {
        That(Aces.Brings(1, 2, 0, 0.2f) && !Aces.Brings(1, 2, 0, 0.3f) && !Aces.Brings(1, 2, 1, 0f), "tier 1: one pilot, seldom");
        That(Aces.Brings(2, 4, 0, 0.4f) && !Aces.Brings(2, 4, 0, 0.6f) && !Aces.Brings(2, 4, 1, 0f), "tier 2: one pilot, every other time");
        That(Aces.Brings(3, 4, 0, 0.99f) && Aces.Brings(3, 4, 1, 0.4f) && !Aces.Brings(3, 4, 2, 0f), "tier 3: the first always, a second one often, no third");
        That(!Aces.Brings(3, Aces.LargeSquadron, 1, 0f), "one pilot of a large squadron");
        Func<int, bool, int> Fitting = (tier, heavy) => Enumerable.Range(0, Wingmen.Choices.Length).Count(choice => Aces.Suits(choice, tier, heavy));
        That(Fitting(1, true) == 2 && Fitting(2, false) == 4 && Fitting(3, true) == 6, $"{Fitting(1, true)}, {Fitting(2, false)} and {Fitting(3, true)} classes to choose from");
        That(Enumerable.Range(0, Wingmen.Choices.Length).All(i => !Aces.Suits(i, 3, true) || Tactics.SkillOf(Wingmen.Choices[i].Kind) != Tactics.Skill.Ground), "none of them for ground targets");
        if (AccessTools.TypeByName("NOAcesHigh.Encounters") == null) { Console.WriteLine("      without NO Aces High its parts aren't checked"); return; }
        Installs("drones with aces", () => Aces.Install(new Harmony("check.aces")));
    }

    /// <summary>How a fighter's drones get off the ground, and when they join in the air instead.</summary>
    private static void Joining()
    {
        That(!Wingmen.Flies(0f, 90f) && !Wingmen.Flies(200f, 20f) && Wingmen.Flies(60f, 100f), "drones that join in the air wait until the fighter flies");
        That(Wingmen.Speed(0f, 300f) == 140f && Wingmen.Speed(200f, 600f) == 240f && Wingmen.Speed(500f, 300f) == 240f, "a little faster than the fighter, and not faster than they can");
        That(!Wingmen.TooSlow(145f, false) && Wingmen.TooSlow(200f, false) && !Wingmen.TooSlow(200f, true) && Wingmen.TooSlow(300f, true), "a drone has time to taxi, and more on the runway");
        That(Wingmen.FromShip(Drones.Hydra) && Wingmen.FromShip(Drones.Kestrel) && !Wingmen.FromShip(Drones.Vortex) && !Wingmen.FromShip(Drones.Hammerhead), "two kinds start from ships");
        That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(Hangar), "CanSpawnAircraft"))?.Postfixes.Count == 1, "a hangar that fits the fighter fits its drones");
        HiddenDrone();
    }

    /// <summary>The Vortex mod refuses an aircraft that is hidden in its settings, except while a wingman asks.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HiddenDrone()
    {
        Type rule = AccessTools.TypeByName("JpT.NuclearOption.VortexConventional.Fs20VariantAvailability");
        if (rule == null) { Console.WriteLine("      without the Vortex mod its rule isn't checked"); return; }
        var drone = Alive<AircraftDefinition>();
        drone.jsonKey = Drones.Vortex;
        AccessTools.Field(rule, "localMask").SetValue(null, (ushort)(4095 & ~(1 << 8)));
        MethodInfo request = AccessTools.DeclaredMethod(AccessTools.Inner(rule, "TrySpawn"), "Prefix");
        Func<bool> Allowed = () => (bool)request.Invoke(null, new object[] { null, drone, null });
        FieldInfo asking = AccessTools.Field(typeof(Wingmen), "asking");
        That(!Allowed(), "the Vortex mod refuses the hidden FQ-20A");
        asking.SetValue(null, drone);
        That(Allowed(), "but not as a wingman");
        asking.SetValue(null, null);
        That(!Allowed(), "and refuses it again afterwards");
    }

    private static AircraftDefinition Kind(string key)
    {
        var type = Alive<AircraftDefinition>();
        type.jsonKey = key;
        return type;
    }

    /// <summary>A bay with a drone of this type in it; if one is given, a drone that its arm is out for.</summary>
    private static object Bay(AircraftDefinition type, Aircraft expecting = null, bool attached = true)
    {
        Type kind = AccessTools.Inner(Mothership.Type("Deck"), "Bay");
        object bay = Activator.CreateInstance(kind, true);
        Action<string, object> Set = (field, value) => AccessTools.Field(kind, field).SetValue(bay, value);
        var unit = Alive<MountedUnit>();
        unit.definition = type;
        unit.ammo = 1;
        var arm = (Component)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(Mothership.Type("RecoveryArm"));
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(arm, new IntPtr(1));
        PropertyInfo now = Mothership.Property("RecoveryArm", "Now");
        now.SetValue(arm, Enum.ToObject(now.PropertyType, expecting != null ? 2 : 0));
        var hardpoint = new Hardpoint { part = attached ? Alive<UnitPart>() : null };
        Set("Unit", unit);
        Set("Arm", arm);
        Set("Hardpoint", hardpoint);
        Set("Coming", expecting);
        return bay;
    }

    /// <summary>Which bay takes which drone, in the mod's own objects.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HydraBays()
    {
        AircraftDefinition q4d = Kind(Drones.Hammerhead), hydra = Kind(Drones.Hydra);
        That(Hydras.GetsArm(Hydras.Mercator, hydra, 1) && !Hydras.GetsArm(Hydras.Mercator, hydra, 2) && !Hydras.GetsArm(Hydras.Mercator, q4d, 1), "on the C-75 only a Hydra that hangs alone gets an arm here");
        That(Hydras.GetsArm(Carriers.Transport, hydra, 1) && Hydras.GetsArm("jp_bg280_bomber", q4d, 2) && !Hydras.GetsArm(Carriers.Transport, Kind(Drones.Kestrel), 1), "the other carriers' Q-4D and Hydras do, and no FQ-106");

        AircraftDefinition mantis = Kind(Drones.Mantis);
        That(Drones.Is(mantis) && Hydras.GetsArm(Hydras.Mercator, mantis, 1) && Hydras.GetsArm(Carriers.Transport, mantis, 1), "a small Mantis gets an arm on all of them");
        That(!Hydras.Is(mantis), "and hangs where a Q-4D does, not as low as a Hydra");

        var drone = Alive<Aircraft>();
        ((Unit)drone).definition = hydra;
        var other = Alive<Aircraft>();
        ((Unit)other).definition = q4d;
        MethodInfo room = AccessTools.DeclaredMethod(typeof(Hydras), "HasRoom");
        Func<Aircraft, object[], bool> Room = (one, all) =>
        {
            object deck = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(Mothership.Type("Deck"));
            FieldInfo field = Mothership.Field("Deck", "Bays");
            var list = (System.Collections.IList)Activator.CreateInstance(field.FieldType);
            foreach (object bay in all) list.Add(bay);
            field.SetValue(deck, list);
            // The mod's own methods, as they are patched, give the same answer.
            if ((bool)AccessTools.DeclaredMethod(typeof(Hydras), "IsMixed").Invoke(null, new[] { deck }))
            {
                bool way = (bool)Mothership.Method("Deck", "Way").Invoke(deck, new object[] { one, false });
                object place = AccessTools.DeclaredMethod(Mothership.Type("Deck"), "Place", new[] { typeof(Aircraft), typeof(bool) }).Invoke(deck, new object[] { one, false });
                That(way && place == null, "its way in is a bay of its type, and a full one is no place for it");
            }
            return (bool)room.Invoke(null, new[] { deck, one });
        };
        That(!Room(drone, new[] { Bay(q4d), Bay(q4d) }) && !Room(other, new[] { Bay(hydra) }), "no drone goes to a bay of the other type");
        var small = Alive<Aircraft>();
        ((Unit)small).definition = mantis;
        That(!Room(small, new[] { Bay(q4d) }) && !Room(small, new[] { Bay(hydra) }) && Room(small, new[] { Bay(mantis) }), "nor does a Mantis");
        That(Room(drone, new[] { Bay(hydra), Bay(hydra) }), "bays of one type are left to the mod, which can use the hold");
        That(!Room(drone, new[] { Bay(hydra), Bay(q4d) }), "with both types aboard a full bay takes nobody");
        That(Room(drone, new[] { Bay(hydra, drone), Bay(q4d) }) && !Room(other, new[] { Bay(hydra, other), Bay(q4d) }), "but the one that its arm is out for");
        That(!Room(drone, new[] { Bay(hydra, null, false) }), "a bay that was shot off takes nobody");
        foreach (var method in new[] { "Never", "For_", "SparePod", "Way", "Offered" })
            That(Harmony.GetPatchInfo(Mothership.Method("Deck", method))?.Owners.Count > 0, $"Deck.{method} knows the types");
    }

    private static void Prefixed(string type, string method) =>
        That(Harmony.GetPatchInfo(Mothership.Method(type, method))?.Prefixes.Count == 1, $"{type}.{method} is patched");

    private static void Installs(string what, Action install)
    {
        try
        {
            install();
            That(true, what + " fits this version of the mod");
        }
        catch (Exception e)
        {
            That(false, what + " doesn't fit: " + e);
        }
    }
}
