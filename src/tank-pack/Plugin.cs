using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mirage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankPack;

/// <summary>
/// Adds seventeen ground vehicles: real tanks and launchers, and some of our own design. Each is made in memory from one of
/// the game's when it starts, with our shapes and paint. Some carry weapons of other mods; without its mod, such a vehicle is left out.
/// </summary>
[BepInPlugin(Guid, "Tank Pack", "1.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.tankpack";
    /// <summary>
    /// Most mods bring their weapons only after the game has loaded three scenes. After this many a missing one goes in the log.
    /// The vehicle still waits, so a slower start costs nothing but that line.
    /// </summary>
    internal const int ScenesBeforeWarning = 8;

    internal static ManualLogSource Log;
    /// <summary>The game's unit list. Encyclopedia.i is still empty while the game is loading it, so this keeps the one the game hands over.</summary>
    internal static Encyclopedia Book;

    private static readonly List<Build> Built = new List<Build>();
    private static readonly List<Vehicle> Waiting = new List<Vehicle>(Vehicle.All);
    private static readonly Dictionary<string, Task<TankFile>> Files = new Dictionary<string, Task<TankFile>>();
    private static Transform holder;
    private static int scenes;

    private void Awake()
    {
        Log = Logger;
        string folder = Path.GetDirectoryName(Info.Location);
        // Read and unpacked beside the game's own loading, so nobody waits for it.
        foreach (string name in Vehicle.All.SelectMany(v => v.Files)) Files[name] = Task.Run(() => TankFile.Read(Path.Combine(folder, name + ".tank")));
        var harmony = new Harmony(Guid);
        Hook(harmony);
        SceneManager.sceneLoaded += SceneLoaded;
    }

    internal static void Hook(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = Priority.Last });
        ShipsOnly.Hook(harmony);
        DroneHangar.Hook(harmony);
    }

    private static void ListLoaded(Encyclopedia __instance)
    {
        Book = __instance;
        Safely(() =>
        {
            // The game can load its list again. Ours are then still in it, or have to be entered again.
            foreach (Build build in Built) Enter(Book, build);
            BuildWaiting(Book);
        });
    }

    /// <summary>The game is in the middle of loading when it calls us. An error that got out would stop it before the menu.</summary>
    internal static void Safely(Action work)
    {
        try { work(); }
        catch (Exception ex) { Log.LogError($"Stopped, so some vehicles may be missing: {ex}"); }
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Waiting.Count == 0 || Book == null) return;
        Safely(() => BuildWaiting(Book));
        if (++scenes != ScenesBeforeWarning) return;
        foreach (Vehicle vehicle in Waiting) Log.LogWarning($"No {vehicle.Name} so far: no mod has its weapon, {vehicle.Borrows}.");
    }

    private static void BuildWaiting(Encyclopedia book)
    {
        if (Waiting.Count == 0) return;
        var watch = Stopwatch.StartNew();
        if (holder == null)
        {
            var off = new GameObject("Tank Pack");
            off.SetActive(false);
            DontDestroyOnLoad(off);
            holder = off.transform;
        }
        Dictionary<string, VehicleDefinition> game = book.vehicles.GroupBy(v => v.jsonKey).ToDictionary(g => g.Key, g => g.First());
        int before = Built.Count;
        foreach (Vehicle vehicle in Waiting.Where(v => v.Borrows == null || Build.Has(v.Borrows)).ToArray())
        {
            Transform bench = new GameObject(vehicle.Key + " parts").transform;
            bench.SetParent(holder, false);
            try
            {
                if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == vehicle.NetworkId)) throw new InvalidOperationException($"another mod uses the network number 0x{vehicle.NetworkId:X8}");
                var build = new Build(vehicle, game, bench, name => Files[name].GetAwaiter().GetResult());
                vehicle.Arm?.Invoke(build);
                Enter(book, build);
                Built.Add(build);
            }
            catch (Exception ex)
            {
                DestroyImmediate(bench.gameObject);
                Log.LogError($"No {vehicle.Name}: {ex}");
            }
            Waiting.Remove(vehicle);
            foreach (string name in vehicle.Files) Files.Remove(name);
        }
        if (Built.Count == before) return;
        book.SortByValue();
        Log.LogInfo($"{Built.Count} of {Vehicle.All.Length} vehicles built, the last {Built.Count - before} in {watch.Elapsed.TotalMilliseconds:0} ms.");
    }

    private static void Enter(Encyclopedia book, Build build)
    {
        VehicleDefinition vehicle = build.Definition;
        // The game weighs everything in its list again, but finds nothing under a switched-off object.
        vehicle.mass = build.Mass;
        if (!Encyclopedia.Lookup.ContainsKey(vehicle.jsonKey)) Encyclopedia.Lookup.Add(vehicle.jsonKey, vehicle);
        if (!book.vehicles.Contains(vehicle)) book.vehicles.Add(vehicle);
        if (!book.IndexLookup.Contains(vehicle))
        {
            ((INetworkDefinition)vehicle).LookupIndex = book.IndexLookup.Count;
            book.IndexLookup.Add(vehicle);
        }
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
