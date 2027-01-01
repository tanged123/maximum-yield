using System;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace Peregrine;

/// <summary>
/// Adds the FR-88 Peregrine, a superplane built on the FR-80 Huntsman. It copies the installed Huntsman in memory each time the game
/// starts, with its hull, cockpit, code and effects, and adds to the copy. No file of the Huntsman or of the game is changed, and none
/// of the Huntsman's files are in this plugin.
///
/// If the Huntsman is missing or an update changes what this relies on, building fails with a line in the log, only this aircraft is
/// missing, and the Huntsman flies as before.
/// </summary>
[BepInPlugin(Guid, "FR-88 Peregrine", "1.4.12")]
[BepInDependency("com.nikkorap.blueprinter")]
[BepInDependency("nukeops.huntsmen", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.peregrine";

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

    /// <summary>The Huntsman comes from a Blueprinter pack. Those are only loaded some time after the game's own list.</summary>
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
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)), prefix: new HarmonyMethod(typeof(Liveries), nameof(Liveries.BeforeSetLivery)));
        WeaponLimits.Apply(harmony);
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
            if (Encyclopedia.Lookup.ContainsKey(Superplane.Key)) return;
            if (!Encyclopedia.Lookup.TryGetValue(Superplane.HuntsmanKey, out UnitDefinition found) || !(found is AircraftDefinition huntsman))
            {
                failed = true;
                Log.LogWarning("The FR-80 Huntsman isn't installed, so there is no FR-88 Peregrine.");
                return;
            }
            if (Built == null)
            {
                var watch = Stopwatch.StartNew();
                Built = Superplane.Build(huntsman, folder);
                Log.LogInfo($"{Built.unitName} built in {watch.Elapsed.TotalMilliseconds:0} ms.");
            }
            Superplane.Register(book, Built);
        }
        catch (Exception problem)
        {
            failed = true;
            Log.LogError($"No FR-88 Peregrine: {problem}");
        }
    }
}
