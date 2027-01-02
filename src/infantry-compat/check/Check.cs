using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

/// <summary>Starts NO Infantry, this plugin and the Aigaion's bullet patch in the game's order, on the game's own code.</summary>
internal static class Check
{
    private static readonly string[] LeftOut =
        { "InstallPage", "InfantryCargoLoadoutUI", "ParachuteImpactHook", "InfantryNearImpacts", "DeckCrewAttach", "GroundAircraftSpawn" };

    private static string lib;
    private static int failures;

    private static int Main(string[] args)
    {
        lib = Path.Combine(args[0], "lib");
        AppDomain.CurrentDomain.AssemblyResolve += (_, wanted) => Load(new AssemblyName(wanted.Name).Name + ".dll");
        return Run(Path.Combine(args[0], "game"), args[1] == "with");
    }

    private static Assembly Load(string file)
    {
        string path = Path.Combine(lib, file);
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }

    private static int Run(string game, bool withPlugin)
    {
        MethodInfo setPath = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        setPath.Invoke(null, setPath.GetParameters().Select((_, i) => i == 0 ? (object)Path.Combine(game, "NuclearOption.exe") : null).ToArray());
        var warnings = new List<string>();
        BepInEx.Logging.Logger.Listeners.Add(new Listener(warnings));

        Assembly infantry = Load("NOInfantry.dll");
        // Its models come from an asset bundle, which only the game can open.
        new Harmony("check").Patch(AccessTools.Method(infantry.GetType("NOInfantry.Squads.OwnVisualPack"), "Load"),
            new HarmonyMethod(typeof(Check), nameof(Skip)));
        Start(infantry);
        BaseUnityPlugin plugin = withPlugin ? Start(Load("InfantryCompat.dll")) : null;

        MethodInfo fleet = AccessTools.Method(Load("Fleet.dll").GetType("P1112.CarrierOrdnanceCollision"), "Patch");
        bool fleetStarts = true;
        try
        {
            fleet.Invoke(null, new object[] { new Harmony("fleet") });
        }
        catch (TargetInvocationException)
        {
            fleetStarts = false;
        }
        Expect(fleetStarts == withPlugin, withPlugin ? "the Aigaion starts" : "without the plugin the Aigaion doesn't start");
        if (!withPlugin) return failures;

        AccessTools.Method(plugin.GetType(), "Start").Invoke(plugin, null);
        Expect(!warnings.Any(line => line.Contains("is different")), "every part of the plugin finds what it needs", warnings);

        MethodInfo trace = AccessTools.Method(AccessTools.Inner(AccessTools.TypeByName("BulletSim"), "Bullet"), "TrajectoryTrace");
        string[] calls = PatchProcessor.GetCurrentInstructions(trace).Select(line => line.operand).OfType<MethodInfo>()
            .Select(method => method.Name).Where(name => new[] { "Layers", "Linecast", "After" }.Contains(name)).ToArray();
        Expect(calls.SequenceEqual(new[] { "Layers", "Linecast", "After", "Layers", "Linecast", "After" }),
            "both line casts are watched", calls);

        string[] left = Harmony.GetAllPatchedMethods().ToList().SelectMany(method => Patches(Harmony.GetPatchInfo(method)))
            .Select(patch => patch.PatchMethod.DeclaringType.Name).Where(LeftOut.Contains).ToArray();
        Expect(left.Length == 0, "the mod's own screens and deck crews are out", left);

        Type crews = infantry.GetType("NOInfantry.Squads.AirfieldCrew");
        Expect(crews == null || Harmony.GetPatchInfo(AccessTools.Method(crews, "Discover"))?.Prefixes.Count == 1,
            "airfields get no crews" + (crews == null ? " (this version has none)" : ""));

        CheckSquads(infantry, plugin.GetType().Assembly);

        Type settings = infantry.GetType("NOInfantry.Squads.Plugin");
        string[] keys = { "TransportKey", "CommandMapKey", "PickupShortcut", "MortarFireShortcut", "AutoDeployShortcut", "MarkLZShortcut" };
        Expect(keys.All(key => Setting(settings, key) == "None" || Setting(settings, key) == "Not set"), "it has no keys", keys.Select(key => Setting(settings, key)));
        Expect(Setting(settings, "BaseGuardEnabled") == "False", "bases get no guards by themselves");
        Expect(Setting(settings, "AutoMissionObjectives") == "False" && Setting(settings, "AutoEngageNearby") == "False",
            "squads stay where they were sent");
        Expect(AccessTools.Field(settings, "AllowAIReconDrones") == null || Setting(settings, "AllowAIReconDrones") == "False",
            "the computer's pilots carry none of its drones");
        Type helicopters = infantry.GetType("NOInfantry.Squads.HelicopterTransport");
        Expect(helicopters == null || Harmony.GetPatchInfo(AccessTools.Method(helicopters, "Tick"))?.Owners.Contains("compat.infantry") == true,
            "helicopters get no seats of its own" + (helicopters == null ? " (this version has none)" : ""));
        Expect(Setting(settings, "CSAREnabled") == "False", "pilots are rescued the game's way");
        Expect(new[] { "DiagnosticRecorder", "NavigationDiagnostics" }.All(name => AccessTools.Field(settings, name) == null || Setting(settings, name) == "False"),
            "it writes no timings to the log");
        Expect(Setting(settings, "RecommendedBalance") == "True" && Setting(settings, "RifleMagazines") == "8", "it uses its present balance");
        return failures;
    }

    /// <summary>The parts that need no scene: which kinds are offered, how big they are, and that the game drops them.</summary>
    private static void CheckSquads(Assembly infantry, Assembly own)
    {
        Type catalog = infantry.GetType("NOInfantry.Squads.Catalog");
        var specs = (Array)AccessTools.Field(catalog, "Specs").GetValue(null);
        string[] kinds = specs.Cast<object>().Select(spec => (string)AccessTools.Field(spec.GetType(), "Key").GetValue(spec)).ToArray();
        var offered = (HashSet<string>)AccessTools.Field(own.GetType("InfantryCompat.Roster"), "Offered").GetValue(null);
        Expect(offered.Count == 8 && offered.All(key => kinds.Contains(key.Substring("LEO_INF_".Length))), "the mod has all eight kinds", kinds);

        var book = Blank<Encyclopedia>();
        book.vehicles = new List<VehicleDefinition>();
        book.buildings = new List<BuildingDefinition>();
        foreach (string key in kinds.Select(kind => "LEO_INF_" + kind).Concat(new[] { "LEO_FIELD_AA23", "MBT1" }))
        {
            var unit = Blank<VehicleDefinition>();
            unit.jsonKey = key;
            unit.width = 4.2f;
            unit.height = 1.82f;
            unit.manpower = 8;
            book.vehicles.Add(unit);
        }
        AccessTools.Method(own.GetType("InfantryCompat.Roster"), "Sort").Invoke(null, new object[] { book });
        VehicleDefinition[] shown = book.vehicles.Where(unit => unit.IsAllowed(false)).ToArray();
        Expect(shown.Length == 9 && shown.Any(unit => unit.jsonKey == "MBT1"), "eight kinds and the game's own vehicles are on offer",
            shown.Select(unit => unit.jsonKey));
        VehicleDefinition squad = shown.First(unit => unit.jsonKey == "LEO_INF_STANDARD_SQUAD");
        Expect(squad.width < 1.9f && squad.length < 2.8f && squad.height < 1.7f && shown.First(unit => unit.jsonKey == "MBT1").width > 4f,
            "a squad fits half of the Ibis's bay and the Bustard's, a tank doesn't pack");

        Expect(book.vehicles.Any(unit => unit.jsonKey == (string)AccessTools.Field(own.GetType("InfantryCompat.TroopLoad"), "SquadKey").GetRawConstantValue()
            && unit.IsAllowed(false)), "the squad that gets out of the game's own load is on offer");

        book.aircraft = new List<AircraftDefinition>();
        foreach (string key in new[] { (string)AccessTools.Field(infantry.GetType("NOInfantry.Squads.ReconDroneAirframe"), "Key").GetRawConstantValue(), "COIN" })
        {
            var aircraft = Blank<AircraftDefinition>();
            aircraft.jsonKey = key;
            book.aircraft.Add(aircraft);
        }
        AccessTools.Method(own.GetType("InfantryCompat.Roster"), "HideAircraft").Invoke(null, new object[] { book });
        MethodBase install = AccessTools.Method(infantry.GetType("NOInfantry.Squads.ReconDroneAirframe"), "Install");
        Expect(book.aircraft.Single(aircraft => aircraft.IsAllowed(false)).jsonKey == "COIN" && Harmony.GetPatchInfo(install)?.Owners.Contains("compat.infantry") == true,
            "the recon drone is in no list of aircraft, the Cricket is");

        string[] owners = new[] { "get_IsAirdroppable", "DeployFromRamp", "MoveFromDepot", "Initialize", "InitiallyAutonomous", "Fire", "Deploy", "OnCollisionEnter", "Fireball", "GetAvailableWeaponsNonAlloc", "SelectAIAircraftWeapons", "CanReserveVehicles", "CanWithdrawVehicles", "GetVehicleSupplyRemaining" }.Where(name =>
            !Harmony.GetAllPatchedMethods().Any(method => method.Name == name && Harmony.GetPatchInfo(method).Owners.Contains("compat.infantry"))).ToArray();
        Expect(owners.Length == 0, "ramp, parachute, depot door, orders, the game's own troops, the bay, crashes, the weapon list and the stock are taken care of", owners);

        WeaponMount crates = Rack("Custom Cargo", true, false), seats = Rack("Infantry x40", false, true), missiles = Rack("AGM-48", false, false);
        Expect(Left(own, seats, crates, missiles) == "Custom Cargo, AGM-48" && Left(own, seats, missiles) == "Infantry x40, AGM-48" && Left(own, new WeaponMount[] { null }) == "none",
            "the game's own troops leave the list only where cargo is on it", new[] { Left(own, seats, crates, missiles), Left(own, seats, missiles) });

        // The same through the game's own method, which every weapon list asks.
        var bay = Blank<HardpointSet>();
        bay.weaponOptions = new List<WeaponMount> { seats, crates, missiles };
        var listed = new List<WeaponMount>();
        WeaponChecker.GetAvailableWeaponsNonAlloc(null, bay, null, null, false, listed);
        Expect(listed.SequenceEqual(new[] { crates, missiles }), "the game's list of a bay with cargo leaves its own troops out",
            listed.Select(mount => mount.mountName));

        var side = Blank<FactionHQ>();
        AccessTools.Field(typeof(FactionHQ), "VehicleSupply").SetValue(side, Activator.CreateInstance(AccessTools.Field(typeof(FactionHQ), "VehicleSupply").FieldType));
        VehicleDefinition tank = shown.First(unit => unit.jsonKey == "MBT1"), gunners = shown.First(unit => unit.jsonKey == "LEO_INF_MG_TEAM");
        FactionHQ.RuntimeSupply pending;
        var none = new Dictionary<VehicleDefinition, FactionHQ.RuntimeSupply>();
        Expect(side.CanWithdrawVehicles(squad, 5) && side.CanReserveVehicles(squad, 1, none, out pending) && pending.Count == 0 && side.GetVehicleSupplyRemaining(squad) == 64,
            "the ordinary squad needs no stock");
        Expect(new[] { tank, gunners }.All(unit => !side.CanWithdrawVehicles(unit, 1) && !side.CanReserveVehicles(unit, 1, none, out pending) && side.GetVehicleSupplyRemaining(unit) == 0),
            "tanks and other squads do");

        MethodInfo place = AccessTools.Method(own.GetType("InfantryCompat.Riders"), "Place");
        UnityEngine.Vector3[] men = Enumerable.Range(0, 8).Select(i => (UnityEngine.Vector3)place.Invoke(null, new object[] { i, 8, squad.length })).ToArray();
        Expect(men.All(man => Math.Abs(man.x) < squad.width / 2f && Math.Abs(man.z) < squad.length / 2f) && men.Distinct().Count() == 8,
            "eight waiting soldiers fit in their room in the bay");
        Func<float, float, float> Strike = (mass, speed) => (float)AccessTools.Method(own.GetType("InfantryCompat.Crashes"), "StrikeRadius").Invoke(null, new object[] { mass, speed });
        Expect(Strike(8000f, 5f) == 0f && Strike(1000f, 50f) > 4f && Strike(1000f, 50f) < 7f && Strike(50000f, 200f) == 10f,
            "a landing hurts nobody, a crash does");
    }

    private static WeaponMount Rack(string name, bool cargo, bool troops)
    {
        var mount = Blank<WeaponMount>();
        mount.mountName = name;
        mount.Cargo = cargo;
        mount.Troops = troops;
        return mount;
    }

    /// <summary>What a bay's weapon list still shows.</summary>
    private static string Left(Assembly own, params WeaponMount[] mounts)
    {
        List<WeaponMount> list = mounts.ToList();
        AccessTools.Method(own.GetType("InfantryCompat.TroopChoice"), "TakeOut").Invoke(null, new object[] { list });
        return string.Join(", ", list.Select(mount => ReferenceEquals(mount, null) ? "none" : mount.mountName));
    }

    private static T Blank<T>() => (T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));

    private static bool Skip() => false;

    private static IEnumerable<Patch> Patches(Patches of) => of.Prefixes.Concat(of.Postfixes).Concat(of.Transpilers).Concat(of.Finalizers);

    private static string Setting(Type settings, string field)
    {
        object entry = AccessTools.Field(settings, field).GetValue(null);
        return entry.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly).GetValue(entry).ToString();
    }

    private static BaseUnityPlugin Start(Assembly mod)
    {
        Type type = mod.GetTypes().Single(candidate => candidate.IsDefined(typeof(BepInPlugin), false));
        var about = type.GetCustomAttribute<BepInPlugin>();
        var info = (PluginInfo)Activator.CreateInstance(typeof(PluginInfo), true);
        AccessTools.Property(typeof(PluginInfo), "Metadata").SetValue(info, about);
        AccessTools.Property(typeof(PluginInfo), "Location").SetValue(info, mod.Location);
        Chainloader.PluginInfos[about.GUID] = info;
        var plugin = (BaseUnityPlugin)Activator.CreateInstance(type, true);
        AccessTools.Property(typeof(PluginInfo), "Instance").SetValue(info, plugin);
        AccessTools.Method(type, "Awake").Invoke(plugin, null);
        return plugin;
    }

    private static void Expect(bool fine, string what, IEnumerable<string> found = null)
    {
        Console.WriteLine((fine ? "ok    " : "WRONG ") + what + (fine || found == null ? "" : ": " + string.Join(", ", found)));
        if (!fine) failures++;
    }

    private sealed class Listener : BepInEx.Logging.ILogListener
    {
        private readonly List<string> warnings;

        internal Listener(List<string> warnings) => this.warnings = warnings;

        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs line)
        {
            if ((line.Level & (BepInEx.Logging.LogLevel.Warning | BepInEx.Logging.LogLevel.Error)) != 0) warnings.Add(line.Data.ToString());
        }

        public void Dispose()
        {
        }
    }
}
