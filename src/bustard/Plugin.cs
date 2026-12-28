using System;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace Bustard;

/// <summary>
/// Adds the UC-48 Bustard, a small transport with two propellers and a ramp. It copies the game's CI-22 Cricket in memory each time the
/// game starts, for its controls, first-person cockpit, propeller and engine, gives the copy its own size and weight, and dresses it in
/// the model from Boscali Summer. No file of the game or of another mod is changed.
///
/// If a game update changes the CI-22, or a file of the model is missing, building fails with a line in the log and only this
/// aircraft is missing.
/// </summary>
[BepInPlugin(Guid, "UC-48 Bustard", "1.0.1")]
[BepInDependency("com.nikkorap.blueprinter")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.bustard";

    internal static ManualLogSource Log;

    /// <summary>The finished aircraft, once there is one.</summary>
    internal static AircraftDefinition Built { get; private set; }

    private static string folder;
    private static bool packsLoaded, failed;

    /// <summary>The game's list, from the moment it has loaded. Asking the game for it any earlier than that fails.</summary>
    private static Encyclopedia book;

    private void Awake()
    {
        Log = Logger;
        folder = Path.GetDirectoryName(Info.Location);
        PackedFile.Prepare(folder);
        Apply(new Harmony(Guid));
        Api.StateChanged += BlueprinterChanged;
        BlueprinterChanged(Api.CurrentState);
    }

    /// <summary>
    /// Mods can change the game's aircraft and weapons some time after the game's own list has loaded. The copy is made after that.
    /// </summary>
    private static void BlueprinterChanged(Api.State state)
    {
        if (state != Api.State.Ready && state != Api.State.Failed) return;
        Api.StateChanged -= BlueprinterChanged;
        packsLoaded = true;
        Enter();
    }

    internal static void Apply(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.AddHangar)), prefix: new HarmonyMethod(typeof(Hangars), nameof(Hangars.BeforeAddHangar)));
        var stayDown = new HarmonyMethod(typeof(FixedGear), nameof(FixedGear.StayDown));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetGear), new[] { typeof(bool) }), prefix: stayDown);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), "GearStateChanged", new[] { typeof(bool) }), prefix: stayDown);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), prefix: new HarmonyMethod(typeof(Paint), nameof(Paint.BeforeSetLivery)));
    }

    private static void ListLoaded(Encyclopedia __instance)
    {
        book = __instance;
        Enter();
    }

    /// <summary>
    /// Builds the aircraft and enters it in the game's list, once both the list and the packs are there. The game and Blueprinter
    /// call this in the middle of their start-up, which an error would stop for good, so none may leave here.
    /// </summary>
    private static void Enter()
    {
        if (failed || !packsLoaded || book == null) return;
        try
        {
            // The game can load its list again. The aircraft is then still in it, or has to be entered again.
            if (Encyclopedia.Lookup.TryGetValue(Transport.Key, out UnitDefinition listed))
            {
                if (listed == Built) return;
                failed = true;
                Log.LogWarning("Boscali Summer already brings its UC-48, so this one stays out.");
                return;
            }
            if (Built == null) Built = Build();
            Transport.Register(book, Built);
        }
        catch (Exception problem)
        {
            failed = true;
            Log.LogError($"No UC-48 Bustard: {problem}");
        }
    }

    private static AircraftDefinition Build()
    {
        var watch = Stopwatch.StartNew();
        AircraftDefinition aircraft = Transport.Build(Find(Transport.CricketKey), folder);
        Log.LogInfo($"{aircraft.unitName} built in {watch.Elapsed.TotalMilliseconds:0} ms.");
        return aircraft;
    }

    private static AircraftDefinition Find(string key) => Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) && found is AircraftDefinition aircraft
        ? aircraft : throw new InvalidOperationException($"the game has no aircraft named {key} any more");
}
