using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;

namespace PlaneVariants;

/// <summary>
/// Adds more versions of aircraft that are already in the pack. Each is a copy of an installed aircraft, made in memory at every start
/// and changed there, so no file of its author is changed or included. What it looks like is the business of our plugin Looks.
/// </summary>
[BepInPlugin(Guid, "Plane Variants", "1.3.0")]
[BepInDependency("com.nikkorap.blueprinter")]
[BepInDependency("tanged123.legacymodcompat", BepInDependency.DependencyFlags.SoftDependency)] // it repairs some of the originals, so it goes first
[BepInDependency("com.user.f4phantom", BepInDependency.DependencyFlags.SoftDependency)] // the F-4J patches its code
[BepInDependency(Su57m.StrongFelon.Mod, BepInDependency.DependencyFlags.SoftDependency)] // as do the Su-57M and the B-1R theirs
[BepInDependency("tanged123.bustard", BepInDependency.DependencyFlags.SoftDependency)] // it makes the AC-48's original, so it goes first
[BepInDependency(F35b.JumpJet.Mod, BepInDependency.DependencyFlags.SoftDependency)] // the F-35B patches its code
[BepInDependency(J20s.TwinSeat.Mod, BepInDependency.DependencyFlags.SoftDependency)] // and the J-20S
[BepInDependency(B1r.Regional.Mod, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.planevariants";

    internal static ManualLogSource Log { get; private set; }

    private static readonly Variant[] all =
    {
        new Su39.Frogfoot39(), new Mig29k.SeaFulcrum(), new P220m.SubHunter(), new F4j.NavyPhantom(),
        new Su57m.StrongFelon(), new B1r.Regional(), new Su34mp.Jammer(),
        new Ac48.Gunship(), new F35b.JumpJet(), new J20s.TwinSeat(),
    };

    private static Encyclopedia book;
    private static bool packsLoaded;

    private void Awake()
    {
        Log = Logger;
        Variant[] wanted = all.Where(one => Config.Bind("Aircraft", one.Name, true, $"{one.Summary} Everyone in a game needs the same setting. Takes effect after a restart.").Value).ToArray();
        if (wanted.Length == 0) return;
        Roster.Choose(wanted);
        Apply(new Harmony(Guid), wanted);
        Api.StateChanged += PacksChanged;
        PacksChanged(Api.CurrentState);
    }

    /// <summary>Called before Modpack Balance, which is last in line at the list and reads what this writes.</summary>
    internal static void Apply(Harmony harmony, IEnumerable<Variant> wanted)
    {
        harmony.Patch(Methods.Of(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = Priority.VeryLow });
        harmony.Patch(Methods.Of(typeof(Airbase), nameof(Airbase.AddHangar)), new HarmonyMethod(typeof(Roster), nameof(Roster.BeforeAddHangar)) { priority = Priority.Last }); // after the mods that enter their originals here
        foreach (string name in new[] { "GetAvailableAircraft", "CanSpawnAircraft" }) harmony.Patch(Methods.Of(typeof(Hangar), name), new HarmonyMethod(typeof(Roster), nameof(Roster.BeforeOffer)) { priority = Priority.Last });
        foreach (Variant one in wanted)
        {
            try
            {
                one.Patch(harmony);
            }
            catch (Exception problem)
            {
                Log?.LogError($"The {one.Name} may not work right, because its original has changed: {problem}");
            }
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
    /// Once the game's list and the packs are both there. The game and Blueprinter call this in the middle of their start-up, which an
    /// error would stop for good, so none may leave here.
    /// </summary>
    private static void Enter()
    {
        try
        {
            if (book != null && packsLoaded) Roster.Enter(book);
        }
        catch (Exception problem)
        {
            Log.LogError($"The variants are missing: {problem}");
        }
    }
}
