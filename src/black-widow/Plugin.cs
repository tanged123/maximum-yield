using System;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace BlackWidow;

/// <summary>
/// Adds the YF-23 Black Widow II. It copies the game's KR-67 in memory each time the game starts, for its physics, controls and
/// cockpit, and dresses the copy in another model. No file of the game or of another mod is changed.
///
/// If a game update changes the KR-67, or a file of the model is missing, building fails with a line in the log and only this
/// aircraft is missing.
/// </summary>
[BepInPlugin(Guid, "YF-23 Black Widow II", "1.2.0")]
[BepInDependency("com.nikkorap.blueprinter")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.blackwidow";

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
    /// The F-22E's weapon racks come from a Blueprinter pack. Those are only loaded some time after the game's own list, so the
    /// aircraft is built once they are all in. If Blueprinter fails, the game's own racks have to do.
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
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), prefix: new HarmonyMethod(typeof(Livery), nameof(Livery.BeforeSetLivery)));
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
            if (Encyclopedia.Lookup.TryGetValue(Widow.Key, out UnitDefinition listed))
            {
                if (listed == Built) return;
                failed = true;
                Log.LogWarning("Another mod already brings a YF-23. Remove one of the two; this one stays out.");
                return;
            }
            if (Built == null) Built = Build();
            Register(Built);
        }
        catch (Exception problem)
        {
            failed = true;
            Log.LogError($"No YF-23: {problem}");
        }
    }

    private static AircraftDefinition Build()
    {
        var watch = Stopwatch.StartNew();
        if (!Encyclopedia.Lookup.TryGetValue(Widow.IfritKey, out UnitDefinition found) || !(found is AircraftDefinition ifrit))
            throw new InvalidOperationException("the KR-67 is not in the game's list");
        AircraftDefinition aircraft = Widow.Build(ifrit, folder);
        Log.LogInfo($"{aircraft.unitName} built in {watch.Elapsed.TotalMilliseconds:0} ms.");
        return aircraft;
    }

    private static void Register(AircraftDefinition aircraft)
    {
        aircraft.mass = Handling.EmptyMass;
        ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
