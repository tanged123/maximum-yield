// Runs the plugin on the real code of the game's pilots, outside the game. run.sh stubs Unity's native calls first, so every position
// and every clock is zero.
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
        ConfigEntry<bool> on = new ConfigFile(Path.GetFullPath("wingmen.cfg"), false).Bind("General", "Enabled", true, "");
        AccessTools.Field(typeof(MissionWingmen.Plugin), "enabledSetting").SetValue(null, on);
        AccessTools.PropertySetter(typeof(MissionWingmen.Plugin), "Log").Invoke(null, new object[] { new BepInEx.Logging.ManualLogSource("check") });
        var harmony = new Harmony("check");
        harmony.Patch(AccessTools.PropertyGetter(typeof(Aircraft), "Player"), new HarmonyMethod(typeof(Check), nameof(AnswerPlayer)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Unit), "NetworkHQ"), new HarmonyMethod(typeof(Check), nameof(AnswerSide)));
        // Signing off needs the aircraft's real sensors, which play no part here.
        harmony.Patch(AccessTools.Method(typeof(AIPilotCombatModes), "LeaveState"), new HarmonyMethod(typeof(Check), nameof(Skip)));
        MissionWingmen.Patches.Install(harmony);
        That(true, "every method and field of the game that the plugin uses is there");

        foreach (bool helicopter in new[] { true, false })
        {
            string kind = helicopter ? "helicopter" : "jet";
            on.Value = false;
            That(Leaves(helicopter, "Modpack Low and Slow", "Owl 2", 4, true), $"{kind}: the game sends a pilot home between two waves");
            on.Value = true;
            That(!Leaves(helicopter, "Modpack Low and Slow", "Owl 2", 4, true), $"{kind}: a wingman stays");
            That(!Leaves(helicopter, "Modpack Low and Slow", "Owl 2", 4, false), $"{kind}: also while no player has an aircraft");
            That(Leaves(helicopter, "Modpack Low and Slow", "Owl 2", 0, true), $"{kind}: one without weapons goes home");
            That(Leaves(helicopter, "Modpack Low and Slow", "somebody", 4, true), $"{kind}: an aircraft that the mission didn't place does as before");
            That(Leaves(helicopter, "Escalation", "Owl 2", 4, true), $"{kind}: so does every pilot in the game's own missions");
        }
    }

    /// <summary>Whether a pilot who has met an enemy and now has no target goes in to land.</summary>
    private static bool Leaves(bool helicopter, string missionName, string name, int ammo, bool withPlayer)
    {
        Mission mission = New<Mission>();
        mission.Name = missionName;
        mission.aircraft = new List<SavedAircraft> { New<SavedAircraft>() };
        Set(mission.aircraft[0], "private_uniqueName", "Owl 2");
        AccessTools.PropertySetter(typeof(MissionManager), "CurrentMission").Invoke(null, new object[] { mission });

        FactionHQ side = New<FactionHQ>();
        Set(side, "factionPlayers", new Mirage.Collections.SyncList<PlayerRef> { new PlayerRef() });
        Aircraft aircraft = Fly(side, name);
        WeaponStation station = New<WeaponStation>();
        station.Ammo = ammo;
        station.WeaponInfo = New<WeaponInfo>();
        aircraft.weaponStations = new List<WeaponStation> { station };
        AccessTools.Field(typeof(Aircraft), "fuelTanks").SetValue(aircraft, Activator.CreateInstance(AccessTools.Field(typeof(Aircraft), "fuelTanks").FieldType));
        UnitRegistry.allAircraft.Clear();
        UnitRegistry.allAircraft.Add(aircraft);
        if (withPlayer)
        {
            Aircraft player = Fly(side, "");
            player.radarAlt = 90f;
            piloted = player;
            UnitRegistry.allAircraft.Add(player);
        }

        Pilot pilot = New<Pilot>();
        pilot.aircraft = aircraft;
        pilot.flightInfo = new Pilot.FlightInfo { EnemyContact = true };
        PilotBaseState state = helicopter ? New<AIHeloCombatState>() : (PilotBaseState)New<AIPilotCombatModes>();
        Airbase home = New<Airbase>();
        home.center = New<Transform>();
        Set(state, "pilot", pilot);
        Set(state, "aircraft", aircraft);
        Set(state, "nearestAirbase", home);
        Set(state, "timeWithoutTarget", 30f);
        Set(state, "controlInputs", new ControlInputs());
        if (!helicopter)
        {
            Set(state, "aircraftParameters", New<AircraftParameters>());
            Set(state, "missileAlerts", new List<Missile>());
            object fuel = FormatterServices.GetUninitializedObject(AccessTools.Inner(typeof(PilotBaseState), "FuelChecker"));
            Set(fuel, "enoughFuel", true);
            Set(state, "fuelChecker", fuel);
        }
        pilot.currentState = state;
        pilot.AIHeloLandingState = New<AIHeloLandingState>();
        pilot.AILandingState = New<AIPilotLandingState>();
        try
        {
            AccessTools.Method(state.GetType(), "NoTarget").Invoke(state, helicopter ? null : new object[] { false, true });
        }
        catch (TargetInvocationException problem) when (pilot.currentState != state)
        {
            _ = problem; // the landing itself needs a real airbase
        }
        bool leaves = pilot.currentState != state;
        if (!leaves && withPlayer) That(Get<float>(state, helicopter ? "desiredHeight" : "targetHeight") > 0f, "      and takes its height from the player");
        return leaves;
    }

    // A real player needs a connection, so the game is told who sits in this one.
    private static Aircraft piloted;
    private static FactionHQ everybodysSide;

    private static bool Skip() => false;

    private static bool AnswerPlayer(Aircraft __instance, ref Player __result)
    {
        __result = __instance == piloted ? New<Player>() : null;
        return false;
    }

    private static bool AnswerSide(ref FactionHQ __result)
    {
        __result = everybodysSide;
        return false;
    }

    private static Aircraft Fly(FactionHQ side, string name)
    {
        Aircraft aircraft = New<Aircraft>();
        aircraft.UniqueName = name;
        everybodysSide = side;
        return aircraft;
    }
}
