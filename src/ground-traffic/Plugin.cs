using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace GroundTraffic;

/// <summary>Ground control for computer-flown aircraft at airfields: they queue, give way and share the runways.</summary>
[BepInPlugin("tanged123.groundtraffic", "Ground Traffic", "1.3.5")]
public sealed class Plugin : BaseUnityPlugin
{
    /// <summary>On a ship there is less room to wait than on an airfield.</summary>
    private const int MostOnDeck = 2;

    internal static ManualLogSource Log = new ManualLogSource("Ground Traffic");
    private static readonly ConditionalWeakTable<AircraftDefinition, object> taxiing = new ConditionalWeakTable<AircraftDefinition, object>();

    /// <summary>
    /// Runway, in metres, that a loaded aircraft needs with the game's pilot, by its key in the game, where its mod promises
    /// far less. The A-10E says 450 m. With full tanks and weapons it weighs 23.7 t and lifts off after about 1,450 m by
    /// calculation. In matches it ran off the ends of runways of 889 and 1,199 m, still on its wheels.
    /// </summary>
    private static readonly Dictionary<string, float> longRuns = new Dictionary<string, float> { ["A10E_Thunderbolt"] = 1450f };

    internal static bool IsOn { get; private set; }
    internal static bool HoldsLaunches { get; private set; }

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> on = Config.Bind("Ground Traffic", "Enabled", true,
            "Computer-flown aircraft take turns on runways and taxiways, so they no longer get stuck in traffic jams at airfields.");
        ConfigEntry<bool> hold = Config.Bind("Ground Traffic", "Hold Launches", true,
            "The AI waits, or uses another airbase, while too many aircraft are still on their way to the runway.");
        Config.SettingChanged += (_, _) => Configure(on.Value, hold.Value);
        Configure(on.Value, hold.Value);
        Patches.Install(new Harmony(Info.Metadata.GUID));
        Logger.LogInfo("Ready");
    }

    private void FixedUpdate()
    {
        HangarExit.Update();
        VehiclePass.Update();
    }

    internal static void Configure(bool on, bool holdLaunches)
    {
        IsOn = on;
        HoldsLaunches = holdLaunches;
    }

    /// <summary>
    /// Whether an airbase, on land or on a ship, has room for one more computer-flown aircraft on its way to the runway.
    /// Cheap, so mods that launch aircraft can ask as often as they like. Always true for aircraft that don't taxi, and
    /// never for one that does where there is no runway to taxi to. Without an aircraft (null) it only tells whether the
    /// line has room, whatever the type.
    /// </summary>
    public static bool HasRoom(Airbase airbase, AircraftDefinition aircraft)
    {
        if (!IsOn || airbase == null || aircraft != null && !Taxis(aircraft)) return true;
        if (aircraft != null && !CanTakeOff(airbase, aircraft)) return false;
        Tower tower = Tower.For(airbase);
        return tower != null ? tower.HasRoom() : CountLeaving(airbase.ControlledAircraft) < MostOnDeck;
    }

    /// <summary>
    /// Whether the game's pilots can leave from here. Those of planes only know how to take off from a runway, jump jets
    /// included, so a place on land with nothing but pads is for helicopters and tiltrotors. Ships are left to the game.
    /// </summary>
    internal static bool CanTakeOff(Airbase airbase, AircraftDefinition aircraft)
    {
        longRuns.TryGetValue(aircraft.jsonKey ?? "", out float needed);
        return HasWayOut(airbase, needed) || !Taxis(aircraft);
    }

    internal static bool HasWayOut(Airbase airbase, float length = 0f) =>
        airbase.AttachedAirbase || airbase.runways != null && Array.Exists(airbase.runways, runway => runway.Takeoff && runway.Length >= length);

    /// <summary>Whether this plugin directs the traffic of an airbase. Mods with their own ground control should leave it alone then.</summary>
    public static bool Directs(Airbase airbase) => IsOn && Tower.For(airbase) != null;

    /// <summary>Whether this plugin has put an aircraft away, because it and another one blocked each other. Nothing is wrong with it.</summary>
    public static bool WasPutAway(Aircraft aircraft) => aircraft != null && Tower.WasPutAway(aircraft);

    /// <summary>Only the pilots of planes taxi. Those of helicopters and tiltrotors lift off where they stand.</summary>
    private static bool Taxis(AircraftDefinition definition) => (bool)taxiing.GetValue(definition, d =>
    {
        Aircraft prefab = d.unitPrefab == null ? null : d.unitPrefab.GetComponent<Aircraft>();
        return prefab == null || prefab.pilots.Length == 0 || prefab.pilots[0].pilotType == Pilot.PilotType.Plane;
    });

    private static int CountLeaving(List<Aircraft> aircraft)
    {
        int leaving = 0;
        foreach (Aircraft one in aircraft)
            if (one != null && !one.disabled && one.pilots.Length > 0 && !one.pilots[0].flightInfo.HasTakenOff && one.radarAlt < 1.5f
                && one.pilots[0].currentState is AIPilotTaxiState or AIPilotTakeoffState) leaving++;
        return leaving;
    }
}
