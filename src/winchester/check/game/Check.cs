// Runs the plugin on the real code of the game's pilots, outside the game. run.sh stubs Unity's native calls first, so every position
// and every clock is zero. Stand-ins for Aces High and the RTS mode are at the end of this file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;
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
    private static void Run()
    {
        AccessTools.PropertySetter(typeof(BepInEx.Paths), "BepInExConfigPath").Invoke(null, new object[] { Path.GetFullPath("BepInEx.cfg") });
        ConfigEntry<bool> on = new ConfigFile(Path.GetFullPath("winchester.cfg"), false).Bind("General", "Enabled", true, "");
        AccessTools.Field(typeof(Winchester.Plugin), "enabledSetting").SetValue(null, on);
        AccessTools.PropertySetter(typeof(Winchester.Plugin), "Log").Invoke(null, new object[] { new BepInEx.Logging.ManualLogSource("check") });
        var harmony = new Harmony("check");
        harmony.Patch(AccessTools.PropertyGetter(typeof(Aircraft), "Player"), Ours(nameof(AnswerPlayer)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Unit), "NetworkHQ"), Ours(nameof(AnswerSide)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Time), "timeSinceLevelLoad"), Ours(nameof(AnswerTime)));
        harmony.Patch(AccessTools.Method(typeof(FastMath), "Distance", new[] { typeof(GlobalPosition), typeof(GlobalPosition) }), Ours(nameof(AnswerDistance)));
        harmony.Patch(AccessTools.Method(typeof(FactionHQ), "GetNearestAirbase", new[] { typeof(Vector3), typeof(RunwayQuery) }), Ours(nameof(AnswerAirbase)));
        harmony.Patch(AccessTools.Method(typeof(Airbase), "RequestLanding"), Ours(nameof(AnswerLanding)));
        harmony.Patch(AccessTools.Method(typeof(Aircraft), "GetMass"), Ours(nameof(AnswerMass)));
        // These need a real aircraft and battlefield. Who picks a target, and when a pilot lands, is what matters here.
        harmony.Patch(AccessTools.Method(typeof(AIPilotCombatModes), "LeaveState"), Ours(nameof(Skip)));
        harmony.Patch(AccessTools.Method(typeof(WeaponManager), "ClearTargetList"), Ours(nameof(Skip)));
        harmony.Patch(AccessTools.Method(typeof(CombatAI), "ChooseHQTarget"), Ours(nameof(FindEnemy)));
        harmony.Patch(AccessTools.Method(typeof(WeaponManager), "AddTargetList"), Ours(nameof(Skip)));
        harmony.Patch(AccessTools.Method(typeof(FactionHQ), "GetTrackingData"), Ours(nameof(Skip)));
        Winchester.OtherMods.Find();
        Winchester.Patches.Install(harmony);
        That(true, "every method and field of the game that the plugin uses is there");

        That(GoesHome(new Case()), "a fighter with an empty rack and a full gun leaves its target");
        That(!GoesHome(new Case { Stations = "gun:200/200 missile:1/4" }), "one missile left: it fights on");
        That(!GoesHome(new Case { Stations = "gun:200/200 missile:0/4 laser:1/1" }), "a laser left: it fights on");
        That(GoesHome(new Case { Stations = "gun:200/200 missile:0/4 jammer:1/1 camera:2/2" }), "a jammer and a camera pod don't keep a fighter there");
        That(!GoesHome(new Case { Stations = "gun:200/200" }), "a jet that took off with only its gun fights on");
        That(!GoesHome(new Case { Stations = "missile:0/4 cargo:1/1" }), "one with cargo delivers it first");
        That(!GoesHome(new Case { Key = "CAS1" }), "an attack plane uses its gun");
        That(!GoesHome(new Case { Type = Pilot.PilotType.Helo }), "a helicopter stays");
        That(!GoesHome(new Case { Now = 110f }), "ten seconds after its last launch a pilot still guides the missile");
        That(!GoesHome(new Case { HasBase = false }), "without an airbase it fights on, as the game would have it bail out");
        That(!GoesHome(new Case { HasBase = false, KnowsBase = true }), "nor if the airbase it knows from before the fight is lost");
        That(!GoesHome(new Case { HasRunway = false }), "nor if no runway there takes it");
        That(GoesHome(new Case { KnowsBase = false }), "an airbase taken since then will do");
        foreach (string drone in new[] { "UCAV1", "P_MiniDrone1", "kestrel", "JP_FQ20_A", "JP_FQ20_AN", "JP_EF20_G", "ADF11F_WeaponUAV" })
            That(!GoesHome(new Case { Key = drone }), "the drone " + drone + " stays");
        That(!GoesHome(new Case { Ace = true }), "aces are left to Aces High");
        That(!GoesHome(new Case { Ordered = true }), "a jet with an order of the RTS mode is left to that");
        That(!GoesHome(new Case { Player = true }), "a player's own aircraft is never touched");
        That(!GoesHome(new Case { Assessing = false }), "an attack that the game doesn't interrupt goes on");
        That(GoesHome(new Case { Assessing = false, Mode = "UsingFixedGuns" }), "a gun run is cut short");
        ConfigEntry<bool> reloads = new ConfigFile(Path.GetFullPath("reloads.cfg"), false).Bind("General", "AffectAI", true, "");
        AccessTools.Field(typeof(Winchester.OtherMods), "reloads").SetValue(null, reloads);
        That(!GoesHome(new Case()), "with reloads in flight for the computer, nobody leaves");
        reloads.Value = false;
        That(GoesHome(new Case()), "without them, as in this pack, it leaves");
        on.Value = false;
        That(!GoesHome(new Case()), "switched off: as in the game");
        on.Value = true;

        That(!Lands(60000f, out float throttle) && throttle == 1f, "60 km from home it flies there at full power");
        That(Lands(15000f, out _), "15 km from home the game's landing takes over");
        That(!Lands(15000f, out _, () => GroundControlRts.CommanderAirCommandService.Ordered = leaver), "an order of the RTS mode on the way home counts at once");
        That(!Lands(15000f, out _, () => field = null), "if the last airbase falls on the way home, it doesn't land, which would mean bailing out");
        // What Mission Wingmen does to keep an armed wingman beside its player. To it, a gun is a weapon.
        harmony.Patch(AccessTools.Method(typeof(AIPilotCombatModes), "NoTarget"),
            new HarmonyMethod(typeof(Check), nameof(KeepWingman)) { priority = Priority.First }, new HarmonyMethod(typeof(Check), nameof(SlowDown)) { priority = Priority.First });
        That(!Lands(60000f, out throttle) && throttle == 1f, "a wingman of Mission Wingmen flies home as well");
        That(Lands(15000f, out _), "and lands");
    }

    private sealed class Case
    {
        /// <summary>What is on the stations: kind:rounds/full load.</summary>
        internal string Stations = "gun:200/200 missile:0/4", Key = "Fighter1", Mode = "FlyingToTarget";
        internal Pilot.PilotType Type = Pilot.PilotType.Plane;
        internal float Now = 200f;
        internal bool HasBase = true, HasRunway = true, KnowsBase = true, Ace, Ordered, Player, Assessing = true;
    }

    private static AIPilotCombatModes Fly(Case what)
    {
        now = what.Now;
        Aircraft aircraft = New<Aircraft>();
        AircraftDefinition definition = New<AircraftDefinition>();
        definition.jsonKey = what.Key;
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, definition);
        aircraft.weaponManager = New<WeaponManager>();
        aircraft.weaponStations = what.Stations.Split(' ').Select(Station).ToList();
        Pilot pilot = New<Pilot>();
        pilot.aircraft = aircraft;
        pilot.pilotType = what.Type;
        pilot.flightInfo = new Pilot.FlightInfo { EnemyContact = true };
        aircraft.pilots = new[] { pilot };
        definition.aircraftParameters = New<AircraftParameters>();
        definition.aircraftInfo = new AircraftInfo { maxWeight = 1f };
        aircraft.weaponManager.hardpointSets = new HardpointSet[0];
        leaver = aircraft;
        side = New<FactionHQ>();
        piloted = what.Player ? aircraft : null;
        NOAcesHigh.Encounters.Ace = what.Ace ? aircraft : null;
        GroundControlRts.CommanderAirCommandService.Ordered = what.Ordered ? aircraft : null;

        AIPilotCombatModes state = New<AIPilotCombatModes>();
        Set(state, "pilot", pilot);
        Set(state, "aircraft", aircraft);
        Set(state, "controlInputs", new ControlInputs());
        Set(state, "allowTargetAssessment", what.Assessing);
        Set(state, "attackMode", Enum.Parse(AccessTools.Field(typeof(AIPilotCombatModes), "attackMode").FieldType, what.Mode));
        Set(state, "currentTarget", enemy);
        Set(state, "aircraftParameters", New<AircraftParameters>());
        Set(state, "missileAlerts", new List<Missile>());
        object fuel = FormatterServices.GetUninitializedObject(AccessTools.Inner(typeof(PilotBaseState), "FuelChecker"));
        Set(fuel, "enoughFuel", true);
        Set(fuel, "lastFuelCheck", what.Now);
        Set(state, "fuelChecker", fuel);
        Airbase home = New<Airbase>();
        home.center = New<Transform>();
        field = what.HasBase ? home : null;
        hasRunway = what.HasRunway;
        if (what.KnowsBase) Set(state, "nearestAirbase", home);
        pilot.currentState = state;
        pilot.AILandingState = New<AIPilotLandingState>();
        return state;
    }

    private static WeaponStation Station(string what)
    {
        string[] parts = what.Split(':', '/');
        string kind = parts[0];
        WeaponStation station = New<WeaponStation>();
        station.Ammo = int.Parse(parts[1]);
        station.FullAmmo = int.Parse(parts[2]);
        station.LastFiredTime = 100f;
        station.Cargo = kind == "cargo";
        station.WeaponInfo = New<WeaponInfo>();
        station.WeaponInfo.gun = kind == "gun";
        station.WeaponInfo.jammer = kind == "jammer";
        station.WeaponInfo.energy = kind == "laser" || kind == "jammer";
        if (kind != "camera" && kind != "cargo") station.WeaponInfo.effectiveness = new RoleIdentity { antiAir = 1f };
        return station;
    }

    /// <summary>Whether the pilot has given up its target after the game's five-second look at the battlefield.</summary>
    private static bool GoesHome(Case what)
    {
        AIPilotCombatModes state = Fly(what);
        if (what.Stations.Contains("cargo"))
        {
            // The game itself turns to the delivery then, which needs a real aircraft.
            return Winchester.Rule.IsSpent(Get<Aircraft>(state, "aircraft"));
        }
        AccessTools.Method(typeof(AIPilotCombatModes), "AssessHQTargets").Invoke(state, null);
        return Get<Unit>(state, "currentTarget") == null;
    }

    private static bool Lands(float metres, out float throttle, Action onTheWay = null)
    {
        AIPilotCombatModes state = Fly(new Case());
        AccessTools.Method(typeof(AIPilotCombatModes), "AssessHQTargets").Invoke(state, null);
        distance = metres;
        onTheWay?.Invoke();
        Pilot pilot = Get<Pilot>(state, "pilot");
        try
        {
            // Longer than the 15 seconds after which the game lands a pilot wherever it is. After a change on the way, the five seconds
            // until the pilot looks around again.
            for (int second = 0; second < (onTheWay == null ? 20 : 5) && pilot.currentState == state; second++)
                AccessTools.Method(typeof(AIPilotCombatModes), "NoTarget").Invoke(state, new object[] { false, true });
        }
        catch (TargetInvocationException) when (pilot.currentState != state) { } // the landing itself needs a real airbase
        throttle = Get<ControlInputs>(state, "controlInputs").throttle;
        return pilot.currentState != state;
    }

    private static readonly Unit enemy = New<Aircraft>();
    private static Aircraft piloted, leaver;
    private static Airbase field;
    private static bool hasRunway;
    private static FactionHQ side;
    private static float now, distance;

    private static HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Check), name);

    private static void KeepWingman(ref float ___timeWithoutTarget) => ___timeWithoutTarget = -1f;

    private static void SlowDown(ControlInputs ___controlInputs) => ___controlInputs.throttle = 0.5f;

    private static bool Skip() => false;

    private static bool FindEnemy(ref CombatAI.TargetSearchResults __result)
    {
        __result = new CombatAI.TargetSearchResults(enemy, null, 1f, false, false);
        return false;
    }

    private static bool AnswerPlayer(Aircraft __instance, ref Player __result)
    {
        __result = __instance == piloted ? New<Player>() : null;
        return false;
    }

    private static bool AnswerSide(ref FactionHQ __result)
    {
        __result = side;
        return false;
    }

    private static bool AnswerAirbase(ref Airbase __result)
    {
        __result = field;
        return false;
    }

    private static bool AnswerLanding(ref Airbase.Runway.RunwayUsage? __result)
    {
        __result = hasRunway ? default(Airbase.Runway.RunwayUsage) : (Airbase.Runway.RunwayUsage?)null;
        return false;
    }

    private static bool AnswerMass(ref float __result)
    {
        __result = 1f;
        return false;
    }

    private static bool AnswerTime(ref float __result)
    {
        __result = now;
        return false;
    }

    private static bool AnswerDistance(ref float __result)
    {
        __result = distance;
        return false;
    }
}

namespace NOAcesHigh
{
    internal static class Encounters
    {
        internal static Aircraft Ace;

        internal static object EncounterOf(Aircraft aircraft) => aircraft == Ace ? new object() : null;
    }
}

namespace GroundControlRts
{
    internal sealed class CommanderAirCommandService
    {
        internal enum Mode { Cas }

        internal static Aircraft Ordered;

        internal static CommanderAirCommandService Instance { get; } = new CommanderAirCommandService();

        internal Mode? GetMissionMode(Aircraft aircraft) => aircraft == Ordered ? Mode.Cas : (Mode?)null;
    }
}
