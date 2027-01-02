// Runs the circling on the real code of the game's pilots, outside the game, and looks up every field of the game that the prototype's
// completion writes. run.sh stubs Unity's native calls first, so positions come from the answers below. A stand-in for the RTS mode is
// at the end of this file. What the finished drone looks and flies like, only the game shows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] args)
    {
        string[] folders = args.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Fields(File.ReadAllText(args[0]));
        Run();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static void Set(object owner, string field, object value) => AccessTools.Field(owner.GetType(), field).SetValue(owner, value);

    private static T Get<T>(object owner, string field) => (T)AccessTools.Field(owner.GetType(), field).GetValue(owner);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Fields(string source)
    {
        var owners = new Dictionary<string, Type> { ["eye"] = typeof(TargetDetector), ["laser"] = typeof(LaserDesignator), ["flares"] = typeof(FlareEjector) };
        int found = 0;
        Action<Type, string> Look = (type, field) => // mcs knows no local functions
        {
            found++;
            if (type == null || AccessTools.Field(type, field) == null) That(false, $"{type?.Name ?? "a type"} has no {field}");
        };
        foreach (Match match in Regex.Matches(source, @"Methods\.Field\(typeof\((\w+)\), ""(\w+)""\)")) Look(typeof(Aircraft).Assembly.GetType(match.Groups[1].Value), match.Groups[2].Value);
        foreach (Match match in Regex.Matches(source, @"Set\((eye|laser|flares), ""(\w+)"",")) Look(owners[match.Groups[1].Value], match.Groups[2].Value);
        foreach (Match match in Regex.Matches(Regex.Match(source, @"string same in new\[\] \{(.+?)\}").Groups[1].Value, @"""(\w+)""")) Look(typeof(FlareEjector), match.Groups[1].Value);
        Look(AccessTools.Field(typeof(ControlsFilter), "flyByWire")?.FieldType, "gLimitPositive");
        That(found >= 30, $"{found} fields of the game are looked up");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        AccessTools.PropertySetter(typeof(Mantis.Plugin), "Log").Invoke(null, new object[] { new BepInEx.Logging.ManualLogSource("check") });
        var harmony = new Harmony("check");
        harmony.Patch(AccessTools.PropertyGetter(typeof(Unit), "NetworkHQ"), Ours(nameof(AnswerSide)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Time), "timeSinceLevelLoad"), Ours(nameof(AnswerTime)));
        harmony.Patch(AccessTools.Method(typeof(MissionPosition), "TryGetClosestPosition", new[] { typeof(Unit), typeof(GlobalPosition).MakeByRefType() }), Ours(nameof(AnswerObjective)));
        harmony.Patch(AccessTools.Method(typeof(FactionHQ), "TryGetKnownPosition"), Ours(nameof(AnswerKnown)));
        harmony.Patch(AccessTools.Method(typeof(AIPilotCombatModes), "LeaveState"), Ours(nameof(Skip)));
        Mantis.OtherMods.Find();
        Mantis.Loiter.Install(harmony);
        Mantis.Plugin.WatchList(harmony);
        That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes))?.Postfixes.Count == 1, "the plugin hears when the game's list is filled");

        That(Stays(new Case()), "a drone without a target stays up near an objective");
        That(Stays(new Case { Key = "MY_MQ53N" }) && Stays(new Case { Key = "MY_RQ53" }), "so do the carrier and the high-altitude version");
        That(!Stays(new Case { Key = "CAS1" }), "other aircraft go home after 15 seconds, as in the game");
        That(Stays(new Case { Met = true }), "it also stays after it has met an enemy, which the game's pilots don't");
        That(!Stays(new Case { Empty = true }), "out of weapons, it goes home");
        That(!Stays(new Case { LowFuel = true }), "low on fuel, it goes home");
        That(!Stays(new Case { HasObjective = false }), "with nothing to watch, it goes home");
        That(Stays(new Case { HasObjective = false, Target = true }), "it circles where it had its last target");
        That(!Stays(new Case { Ordered = true, HasObjective = false, Target = true }), "one with an order of the RTS mode is left to that");

        AIPilotCombatModes state = Fly(new Case());
        Height(state, 20);
        That(Get<float>(state, "targetHeight") <= Mantis.Rules.Medium.Lead + 0.1f && Get<float>(state, "targetHeight") > 100f, "it asks for a gentle climb");
        GlobalPosition to = Get<GlobalPosition>(state, "destination");
        That(Get<bool>(state, "followTerrain") && Math.Abs(Distance(to, 42000f, 0f) - Mantis.Rules.Medium.Radius) < 1f, "it steers for the circle on home's side of the objective");
        That(Get<ControlInputs>(state, "controlInputs").throttle == 1f, "and climbs at full power");
        state = Fly(new Case { Ordered = true });
        Set(state, "targetHeight", 1000f);
        Height(state, 1);
        That(Get<float>(state, "targetHeight") == 1000f, "the RTS mode's height isn't touched");
    }

    private static float Distance(GlobalPosition at, float x, float z) => (float)Math.Sqrt((at.x - x) * (at.x - x) + (at.z - z) * (at.z - z));

    private sealed class Case
    {
        internal string Key = "MQ53Mantis";
        internal bool Met, Empty, LowFuel, HasObjective = true, Target, Ordered;
    }

    private static AIPilotCombatModes Fly(Case what)
    {
        now = 200f;
        objective = what.HasObjective;
        side = New<FactionHQ>();
        Aircraft aircraft = New<Aircraft>();
        AircraftDefinition definition = New<AircraftDefinition>();
        definition.jsonKey = what.Key;
        definition.aircraftParameters = New<AircraftParameters>();
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, definition);
        Pilot pilot = New<Pilot>();
        pilot.aircraft = aircraft;
        pilot.flightInfo = new Pilot.FlightInfo { EnemyContact = what.Met };
        pilot.AILandingState = New<AIPilotLandingState>();
        GroundControlRts.CommanderAirCommandService.Ordered = what.Ordered ? aircraft : null;

        AIPilotCombatModes state = New<AIPilotCombatModes>();
        Set(state, "pilot", pilot);
        Set(state, "aircraft", aircraft);
        Set(state, "controlInputs", new ControlInputs());
        Set(state, "attackMode", Enum.Parse(AccessTools.Field(typeof(AIPilotCombatModes), "attackMode").FieldType, "NoTarget"));
        Set(state, "aircraftParameters", definition.aircraftParameters);
        Set(state, "missileAlerts", new List<Missile>());
        Set(state, "targetSearchResults", new CombatAI.TargetSearchResults(null, null, 0f, what.Empty, false));
        object fuel = FormatterServices.GetUninitializedObject(AccessTools.Inner(typeof(PilotBaseState), "FuelChecker"));
        Set(fuel, "enoughFuel", !what.LowFuel);
        Set(fuel, "lastFuelCheck", 100000f);
        Set(state, "fuelChecker", fuel);
        Airbase home = New<Airbase>();
        home.center = New<Transform>();
        Set(state, "nearestAirbase", home);
        pilot.currentState = state;
        if (what.Target)
        {
            Set(state, "currentTarget", New<GroundVehicle>());
            Height(state, 1);
            Set(state, "currentTarget", null);
        }
        return state;
    }

    /// <summary>What the game does once a second, for this long.</summary>
    private static void Height(AIPilotCombatModes state, int seconds)
    {
        for (int second = 0; second < seconds; second++)
        {
            AccessTools.Method(typeof(AIPilotCombatModes), "ManageAltitude").Invoke(state, null);
            if (Get<Unit>(state, "currentTarget") == null) AccessTools.Method(typeof(AIPilotCombatModes), "NoTarget").Invoke(state, new object[] { false, true });
        }
    }

    private static bool Stays(Case what)
    {
        AIPilotCombatModes state = Fly(what);
        Pilot pilot = Get<Pilot>(state, "pilot");
        try
        {
            for (int second = 0; second < 300 && pilot.currentState == state; second++, now++)
            {
                if (second == 20 && !what.Met) pilot.flightInfo.EnemyContact = what.Key == "CAS1" || !what.HasObjective;
                AccessTools.Method(typeof(AIPilotCombatModes), "NoTarget").Invoke(state, new object[] { false, true });
            }
        }
        catch (TargetInvocationException) when (pilot.currentState != state) { } // the landing itself needs a real airbase
        return pilot.currentState == state;
    }

    private static FactionHQ side;
    private static float now;
    private static bool objective;

    private static HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Check), name);

    private static bool Skip() => false;

    private static bool AnswerSide(ref FactionHQ __result)
    {
        __result = side;
        return false;
    }

    private static bool AnswerTime(ref float __result)
    {
        __result = now;
        return false;
    }

    /// <summary>50 km east of home.</summary>
    private static bool AnswerObjective(ref GlobalPosition destination, ref bool __result)
    {
        destination = new GlobalPosition(50000f, 0f, 0f);
        __result = objective;
        return false;
    }

    private static bool AnswerKnown(ref GlobalPosition __1, ref bool __result)
    {
        __1 = new GlobalPosition(30000f, 0f, 0f);
        __result = true;
        return false;
    }
}

namespace GroundControlRts
{
    internal sealed class CommanderAirCommandService
    {
        internal static Aircraft Ordered;
        internal static CommanderAirCommandService Instance { get; } = new CommanderAirCommandService();
        internal object GetMissionMode(Aircraft aircraft) => aircraft != null && aircraft == Ordered ? "Patrol" : null;
    }
}
