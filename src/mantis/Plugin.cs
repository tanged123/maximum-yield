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
[BepInPlugin(Guid, "Mantis", "1.1.0")]
[BepInDependency("com.nikkorap.blueprinter")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.mantis";

    internal static ManualLogSource Log { get; private set; }

    private static Encyclopedia book;
    private static bool packsLoaded, family;
    private static AircraftDefinition finished;

    private void Awake()
    {
        Log = Logger;
        bool circles = Config.Bind("General", "Circle Without A Target", true,
            "Computer-flown Mantis drones stay over the battle at medium height until they are out of weapons or low on fuel. Off: they fly low and go home "
            + "after 15 seconds without a target, like the game's other aircraft. Takes effect after a restart.").Value;
        WatchList(new Harmony(Guid));
        if (Config.Bind("General", "Family", true, "Adds three more aircraft made from the Mantis: the MQ-53N for carriers, the RQ-53 radar drone and the MQ-53L, which "
            + "large aircraft carry. Everyone in a game needs the same setting. Takes effect after a restart.").Value) AddFamily(new Harmony(Guid + ".family"));
        Api.StateChanged += PacksChanged;
        PacksChanged(Api.CurrentState);
        if (circles) Circle(new Harmony(Guid + ".loiter"));
    }

    /// <summary>Called before Modpack Balance, which is last in line here and reads what this writes.</summary>
    internal static void WatchList(Harmony harmony) =>
        harmony.Patch(Methods.Of(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = Priority.First });

    /// <summary>All of what the variants need from the game is found here, before any of them is made.</summary>
    internal static void AddFamily(Harmony harmony)
    {
        try
        {
            harmony.Patch(Methods.Of(typeof(Airbase), nameof(Airbase.AddHangar)), new HarmonyMethod(typeof(Family.Hangars), nameof(Family.Hangars.BeforeAddHangar)));
            harmony.Patch(Methods.Of(typeof(Unit), nameof(Unit.GetPrefabMass)), new HarmonyMethod(typeof(Family.FamilyList), nameof(Family.FamilyList.BeforeWeigh)));
            harmony.Patch(Methods.Of(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListComplete)) { priority = Priority.VeryLow });
            family = true;
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Log.LogWarning($"The game is different in this version, so there is only the one Mantis ({problem.Message})");
        }
    }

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

    /// <summary>After the mods that enter their weapons by themselves, and before Modpack Balance sorts out who keeps which.</summary>
    private static void ListComplete()
    {
        try
        {
            Family.SeaMantis.Stock();
        }
        catch (Exception problem)
        {
            Log.LogError($"The MQ-53N has only the game's weapons: {problem}");
        }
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
            if (!Encyclopedia.Lookup.TryGetValue("UCAV1", out UnitDefinition donor)) throw new InvalidOperationException("the game has no Q-4D any more");
            Aircraft hammerhead = donor.unitPrefab.GetComponent<Aircraft>();
            bool first = drone != finished;
            if (first)
            {
                finished = drone;
                Prototype.Finish(drone, hammerhead);
            }
            if (family)
            {
                Family.FamilyList.Enter(book, drone, (AircraftDefinition)donor);
                Family.SeaMantis.Stock();
            }
            // Last, because the variants are made from its whole skin.
            if (first) Look.Breakup.Try(drone.unitName, () => Look.Breakup.Fit(drone.unitPrefab.GetComponent<Aircraft>(), hammerhead));
        }
        catch (Exception problem)
        {
            Log.LogError($"The MQ-53 stays an unarmed prototype: {problem}");
        }
    }
}
