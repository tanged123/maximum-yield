// Runs the plugin on the real Submarine Pack and the game's code outside the game. run.sh stubs Unity's native calls first.
// Components don't work out there, so a submarine getting its crew can only be seen in the game's log.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using NuclearOption.SavedMission;
using SubmarineFixes;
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
        Run(Assembly.LoadFrom(Path.GetFullPath(Path.Combine(folders[0], "SubmarinePack.dll"))));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly mod)
    {
        string problem = Submarines.Install(new Harmony("check.crew"), mod);
        That(problem == null, "the plugin knows this version's submarines" + (problem == null ? "" : ": " + problem));
        MethodInfo spawn = typeof(Spawner).GetMethods(AccessTools.all).Single(m => m.Name == "TrySpawnAircraft" && m.GetParameters().Length == 3);
        That(Patched(spawn), "it sees aircraft that a mission places");
        That(Patched(AccessTools.Method(mod.GetType("Akula941.FactionSubDirector"), "SpawnPairForFaction")), "it sees the pack launch a pair");

        That(Submarines.StartsSubmerged(-57f, 7f, 0f), "a boat 50 m down starts submerged");
        That(!Submarines.StartsSubmerged(-5.5f, 7f, 0f), "one with its deck above water doesn't");
        That(Submarines.StartsSubmerged(-1057f, 7f, -1000f), "also after the game has shifted its world");

        That(!Submarines.PackMayLaunch(false, MissionWith("COIN")) && !Submarines.PackMayLaunch(false, null), "the pack launches no boats of its own");
        That(Submarines.PackMayLaunch(true, MissionWith("COIN")), "unless the setting asks for them");
        That(!Submarines.PackMayLaunch(true, MissionWith("COIN", "LVT_Borei")), "and even then not in a mission that brings some");

        Mission undertow = MissionWith("COIN");
        undertow.ships = new List<SavedShip> { Ship("UT_Fathom") };
        That(!Submarines.HasSubmarines(undertow), "Undertow's frigate is no submarine");
        undertow.ships.Add(Ship("UT_Scylla"));
        That(Submarines.HasSubmarines(undertow), "but its Scylla is");

        problem = HunterWeapons.Install(new Harmony("check.weapons"), mod);
        That(problem == null, "the plugin knows this version's weapons" + (problem == null ? "" : ": " + problem));
        That(Patched(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes)), "it sees the unit list");
        int calls = 0;
        HunterWeapons.mount = _ => calls++;
        HunterWeapons.AddToNewUnits();
        That(calls == 0, "nothing happens before the list was loaded");
        var list = New<Encyclopedia>();
        list.aircraft = new List<AircraftDefinition> { New<AircraftDefinition>() };
        AccessTools.Method(typeof(HunterWeapons), "AfterListLoaded").Invoke(null, new object[] { list });
        HunterWeapons.AddToNewUnits();
        HunterWeapons.AddToNewUnits();
        That(calls == 1, "the pack goes over a list once");
        list.aircraft.Add(New<AircraftDefinition>());
        HunterWeapons.AddToNewUnits();
        That(calls == 2, "and again after it has grown");

        That(HunterWeapons.IsHunter("Gravely_DD", 1900f) && !HunterWeapons.IsHunter("Type022E_PB", 45f), "a later destroyer gets rockets, a missile boat doesn't");
        That(!HunterWeapons.IsHunter("UT_Scylla", 800f) && !HunterWeapons.IsHunter("P1112_Aigaion", 7500f), "nor does a submarine or a flying fortress");
        List<ShipDefinition> shown = null;
        HunterWeapons.mountOnShips = e => shown = e.ships;
        list.ships = new List<ShipDefinition> { ShipType("Gravely_DD", 1900f), ShipType("UT_Scylla", 800f) };
        List<ShipDefinition> before = list.ships;
        HunterWeapons.AddToNewUnits();
        That(shown != null && shown.Count <= 1 && list.ships == before, "the list is whole again afterwards");

        RunCrews(mod);
        RunHunters(mod);
        RunShipRockets(mod);

        problem = Donors.Install(new Harmony("check.donors"), mod);
        That(problem == null, "the plugin knows how this version chooses what it copies" + (problem == null ? "" : ": " + problem));
        foreach (string chooser in new[] { "Weapons:Prepare", "AswWeapons:RegisterAll" })
        {
            string[] part = chooser.Split(':');
            var called = PatchProcessor.GetCurrentInstructions(AccessTools.Method(mod.GetType("Akula941." + part[0]), part[1]))
                .Select(code => code.operand as MethodInfo).Where(m => m != null).ToList();
            That(called.Count(m => m.Name == "FromTheGame") == 1 && !called.Any(m => m.Name == "FindObjectsOfTypeAll" && m.ReturnType == typeof(WeaponInfo[])),
                part[0] + " only sees the game's weapons");
        }
        var names = new Dictionary<WeaponInfo, string>();
        Donors.nameOf = weapon => names[weapon];
        Func<string, WeaponInfo> weaponNamed = name => { var weapon = New<WeaponInfo>(); names[weapon] = name; return weapon; };
        WeaponInfo[] game = Donors.Names.Select(weaponNamed).ToArray(), all = game.Append(weaponNamed("ADMM")).ToArray();
        That(Donors.Pick(all).SequenceEqual(game), "another mod's missile is left out");
        That(Donors.Pick(all.Skip(1).ToArray()).Length == all.Length - 1, "if the game's are gone, the pack chooses for itself");

        That(Submarines.Install(new Harmony("check.other"), typeof(string).Assembly) != null
            && HunterWeapons.Install(new Harmony("check.other"), typeof(string).Assembly) != null
            && Donors.Install(new Harmony("check.other"), typeof(string).Assembly) != null
            && Crews.Install(new Harmony("check.other"), typeof(string).Assembly) != null
            && ShipRockets.Install(new Harmony("check.other"), typeof(string).Assembly) != null
            && Hunters.Install(new Harmony("check.other"), typeof(string).Assembly) != null, "a pack that has changed is left alone");
    }

    private static void RunCrews(Assembly mod)
    {
        string problem = Crews.Install(new Harmony("check.crews"), mod);
        That(problem == null, "the plugin knows this version's crews" + (problem == null ? "" : ": " + problem));
        Type crew = mod.GetType("Akula941.SubAIController");
        foreach (string name in new[] { "Bind", "Think", "FindBestMissileTarget", "FindNearestIncomingThreat", "TryFireStation" })
            That(Patched(AccessTools.Method(crew, name)), "it changes " + name);

        That(Crews.Worth(false, 9f) == 0f && Crews.Worth(false, 25f) > 0f, "a truck isn't worth surfacing for, a radar is");
        That(Crews.Worth(true, 26f) > Crews.Worth(false, 5000f), "ships come first");

        // One ordinary torpedo hit, as the pack counts it.
        const float hit = 1f;
        That(DamageControl.FloodRate(hit, 1, 52f) > 0f && DamageControl.FloodRate(hit, 1, 0f) < 0f, "a leak that sinks a deep boat can be pumped out on top");
        That(DamageControl.PumpsWinOnlyOnTop(hit, 1), "so the crew comes up");
        That(!DamageControl.PumpsWinOnlyOnTop(0.3f, 1), "a small leak lets it stay down");
        That(!DamageControl.PumpsWinOnlyOnTop(4f, 3), "and a lost boat fights on");
        That(Math.Abs(DamageControl.Severity(DamageControl.FloodRate(1.7f, 2, 40f), 2, 40f) - 1.7f) < 0.001f, "the size of the leaks follows from the rising water");
    }

    private static void RunHunters(Assembly mod)
    {
        string problem = Hunters.Install(new Harmony("check.hunters"), mod);
        That(problem == null, "the plugin knows this version's hunting weapons" + (problem == null ? "" : ": " + problem));
        foreach (string name in new[] { "AnalyzeTarget", "ChooseHQTarget" })
            That(Patched(AccessTools.Method(typeof(CombatAI), name)), "it changes " + name);
        That(Patched(AccessTools.Method(typeof(FactionHQ), "IsTargetPositionAccurate")), "it lets hunters search");

        That(Report.Line("Boat", "Patrol", 50f, 8f, 31200f) == "Boat: Patrol, deck 50 m down, 8 m/s, nearest known enemy ship 31.2 km away", "a crew reports what it does");
        That(Report.Line("Boat", "SurfaceStrike", -2f, 4f, float.PositiveInfinity) == "Boat: SurfaceStrike, on the surface, 4 m/s, no enemy ship known", "also with no ship in sight");
        That(Hunters.IsWorthSearching(300f) && !Hunters.IsWorthSearching(700f), "a contact is searched for ten minutes");
        That(Hunters.TorpedoIsDue(true, 60f) && !Hunters.TorpedoIsDue(true, 5f) && !Hunters.TorpedoIsDue(false, 60f), "torpedoes wait for a fresh contact and for the last one");
        That(Hunters.BuoyIsDue(false, 60f) && !Hunters.BuoyIsDue(true, 60f) && Hunters.BuoyIsDue(true, 230f), "more buoys follow while nothing is heard");

        Vector3 torpedo = Hunters.Entry(new Vector3(0f, 240f, 0f), new Vector3(100f, 0f, 0f), 240f, false);
        That(Math.Abs(torpedo.x - 1000f) < 1f && Math.Abs(torpedo.y) < 0.01f, "a torpedo drifts 1 km from 240 m up at 100 m/s");
        Vector3 buoy = Hunters.Entry(new Vector3(0f, 100f, 0f), new Vector3(60f, 0f, 0f), 100f, true);
        That(buoy.x > 260f && buoy.x < 280f, "a buoy falls 270 m ahead of a helicopter");
    }

    private static void RunShipRockets(Assembly mod)
    {
        string problem = ShipRockets.Install(new Harmony("check.rockets"), mod);
        That(problem == null, "the plugin knows this version's ship rockets" + (problem == null ? "" : ": " + problem));
        MethodInfo fire = AccessTools.Method(mod.GetType("Akula941.ShipAswController"), "FixedUpdate"), start = AccessTools.DeclaredMethod(typeof(IRSeeker), "Initialize");
        That(Patched(start) && Patched(fire) && Patched(AccessTools.Method(mod.GetType("Akula941.AswRound"), "SetTarget")), "it changes how they start and who fires them");
        var called = PatchProcessor.GetCurrentInstructions(fire).Select(code => code.operand as MethodInfo).Where(m => m != null).ToList();
        That(called.Count(m => m.Name == "TryGetTarget") == 1 && !called.Any(m => m.DeclaringType == typeof(TrackingInfo) && m.Name == "TryGetUnit"), "ships ask the plugin about each contact");
        That(ShipRockets.HasAmmunition(new[] { 0, 0, 8 }) && ShipRockets.HasAmmunition(new int[0]) && !ShipRockets.HasAmmunition(new[] { 0, 0 }), "a ship that a mission emptied doesn't fire");
        That(ShipRockets.MayFire(true, 12000f, true, 60f) && !ShipRockets.MayFire(true, 12000f, false, 60f), "a submarine has to be heard right now");
        That(!ShipRockets.MayFire(true, 12000f, true, 5f) && ShipRockets.MayFire(false, 3000f, false, 5f), "one rocket at a time per submarine, but not per torpedo");
        That(!ShipRockets.MayFire(true, 300f, true, 60f) && !ShipRockets.MayFire(false, 300f, true, 60f), "nothing goes off beside the ship");
    }

    private static bool Patched(MethodBase method)
    {
        Patches all = Harmony.GetPatchInfo(method);
        return all != null && all.Prefixes.Concat(all.Postfixes).Concat(all.Finalizers).Any(patch => patch.owner.StartsWith("check."));
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static SavedShip Ship(string type)
    {
        var ship = New<SavedShip>();
        ship.type = type;
        return ship;
    }

    private static ShipDefinition ShipType(string key, float price)
    {
        var type = New<ShipDefinition>();
        type.jsonKey = key;
        type.value = price;
        return type;
    }

    private static Mission MissionWith(params string[] types)
    {
        var mission = New<Mission>();
        mission.aircraft = types.Select(type => { var plane = New<SavedAircraft>(); plane.type = type; return plane; }).ToList();
        return mission;
    }
}
