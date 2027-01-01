using System;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace Sparrowhawk;

/// <summary>
/// Adds the RH-68 Sparrowhawk, an attack tiltrotor with a crew of two. It copies the game's VT-7 Vagrant in memory each time the game
/// starts, for its physics, controls, cockpit and hovering, and dresses the copy in the model from Boscali Summer. The spinning rotors
/// look and sound like the VL-49 Tarantula's. No file of the game or of another mod is changed.
///
/// If a game update changes the VT-7, or a file of the model is missing, building fails with a line in the log and only this
/// aircraft is missing.
/// </summary>
[BepInPlugin(Guid, "RH-68 Sparrowhawk", "1.1.1")]
[BepInDependency("com.nikkorap.blueprinter")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.sparrowhawk";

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
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), prefix: new HarmonyMethod(typeof(Paint), nameof(Paint.BeforeSetLivery)));
        NozzleGaugeSource.Apply(harmony, Tiltrotor.Key);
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
            if (Encyclopedia.Lookup.TryGetValue(Tiltrotor.Key, out UnitDefinition listed))
            {
                if (listed == Built) return;
                failed = true;
                Log.LogWarning("Boscali Summer already brings its Sparrowhawk, so this one stays out.");
                return;
            }
            if (Built == null) Built = Build();
            Tiltrotor.Register(book, Built);
        }
        catch (Exception problem)
        {
            failed = true;
            Log.LogError($"No RH-68 Sparrowhawk: {problem}");
        }
    }

    private static AircraftDefinition Build()
    {
        var watch = Stopwatch.StartNew();
        AircraftDefinition aircraft = Tiltrotor.Build(Find(Tiltrotor.VagrantKey), Find(Tiltrotor.TarantulaKey), folder);
        Log.LogInfo($"{aircraft.unitName} built in {watch.Elapsed.TotalMilliseconds:0} ms.");
        return aircraft;
    }

    private static AircraftDefinition Find(string key) => Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) && found is AircraftDefinition aircraft
        ? aircraft : throw new InvalidOperationException($"the game has no aircraft named {key} any more");
}
