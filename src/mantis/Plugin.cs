using System;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;

namespace Mantis;

/// <summary>
/// Turns the MQ-53 Mantis, an unarmed flight prototype, into a slow strike and reconnaissance drone (<see cref="Prototype"/>), and has
/// computer-flown ones circle over the battle (<see cref="Loiter"/>). The author's file isn't changed. Without it, this does nothing.
/// </summary>
[BepInPlugin(Guid, "Mantis", "1.0.0")]
[BepInDependency("com.nikkorap.blueprinter")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.mantis";

    internal static ManualLogSource Log { get; private set; }

    private static Encyclopedia book;
    private static bool packsLoaded;
    private static AircraftDefinition finished;

    private void Awake()
    {
        Log = Logger;
        bool circles = Config.Bind("General", "Circle Without A Target", true,
            "Computer-flown Mantis drones stay over the battle at medium height until they are out of weapons or low on fuel. Off: they fly low and go home "
            + "after 15 seconds without a target, like the game's other aircraft. Takes effect after a restart.").Value;
        WatchList(new Harmony(Guid));
        Api.StateChanged += PacksChanged;
        PacksChanged(Api.CurrentState);
        if (circles) Circle(new Harmony(Guid + ".loiter"));
    }

    /// <summary>Called before Modpack Balance, which is last in line here and reads what this writes.</summary>
    internal static void WatchList(Harmony harmony) =>
        harmony.Patch(Methods.Of(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = Priority.First });

    // Not in Awake: the RTS mode may load after this plugin.
    private void Start()
    {
        try
        {
            OtherMods.Find();
        }
        catch (Exception problem)
        {
            Logger.LogWarning($"The RTS mode is different in this version, so its orders and the drone's own circling may clash ({problem.Message})");
        }
    }

    private static void Circle(Harmony harmony)
    {
        try
        {
            Loiter.Install(harmony);
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Log.LogWarning($"The game is different in this version, so the drones go home without a target ({problem.Message})");
        }
    }

    private static void PacksChanged(Api.State state)
    {
        if (state != Api.State.Ready && state != Api.State.Failed) return;
        Api.StateChanged -= PacksChanged;
        packsLoaded = true;
        Enter();
    }

    private static void ListLoaded(Encyclopedia __instance)
    {
        book = __instance;
        Enter();
    }

    /// <summary>
    /// Once the game's list and the packs are both there. The game and Blueprinter call this in the middle of their start-up, which
    /// an error would stop for good, so none may leave here.
    /// </summary>
    private static void Enter()
    {
        try
        {
            // Before the packs are ready, Blueprinter still fills in what this changes.
            if (book == null || !packsLoaded) return;
            if (!Encyclopedia.Lookup.TryGetValue(Prototype.Key, out UnitDefinition unit) || unit is not AircraftDefinition drone)
            {
                Log.LogInfo("The MQ-53 Mantis isn't installed");
                return;
            }
            if (drone == finished) return;
            finished = drone;
            if (!Encyclopedia.Lookup.TryGetValue("UCAV1", out UnitDefinition donor)) throw new InvalidOperationException("the game has no Q-4D any more");
            Prototype.Finish(drone, donor.unitPrefab.GetComponent<Aircraft>());
        }
        catch (Exception problem)
        {
            Log.LogError($"The MQ-53 stays an unarmed prototype: {problem}");
        }
    }
}
