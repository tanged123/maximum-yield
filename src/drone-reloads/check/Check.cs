// Runs the plugin on the real WeaponStation, MountedUnit.Rearm and Ace Combat Reloads code outside the game. run.sh
// stubs Unity's native calls first. MountedUnit.Fire is replaced, because spawning an aircraft needs a running game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using AceCombatReloads.Core;
using AceCombatReloads.Game;
using BepInEx.Configuration;
using DroneReloads;
using Plugin = DroneReloads.Plugin;
using HarmonyLib;
using UnityEngine;

internal static class Check
{
    private const double ReloadSeconds = 60;
    private static readonly Harmony Harmony = new Harmony("check");
    private static readonly List<MountedUnit> Launched = new List<MountedUnit>();
    private static readonly HashSet<MountedUnit> Leaving = new HashSet<MountedUnit>();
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

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        Harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedUnit), "Fire"), prefix: new HarmonyMethod(typeof(Check), nameof(FakeFire)));
        Harmony.Patch(AccessTools.DeclaredMethod(typeof(DroneRack), "Show"), prefix: new HarmonyMethod(typeof(Check), nameof(Skip)));
        Harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), "UpdateLastFired"), prefix: new HarmonyMethod(typeof(Check), nameof(CountAsHost)));
        Harmony.Patch(AccessTools.DeclaredMethod(typeof(DroneRack), "IsLeaving"), prefix: new HarmonyMethod(typeof(Check), nameof(FakeIsLeaving)));

        WeaponStation station = Station<MountedUnit>(8);
        LaunchTimes(station, 8);
        station.Rearm(8);
        That(station.Ammo == 8 && LaunchTimes(station, 8) == 0, "without the plugin, 8 reloaded drones are counted but none launches (the bug)");

        Plugin.Apply(Harmony);

        station = Station<MountedUnit>(8);
        That(LaunchTimes(station, 9) == 8, "a full rack launches 8 drones and then stops");
        station.Rearm(8);
        That(station.Ammo == 8 && LaunchTimes(station, 9) == 8, "after a full rearm all 8 launch again");

        station.Rearm(1);
        That(station.Ammo == 1 && LaunchTimes(station, 3) == 1, "one reloaded drone gives one launch, not eight");

        station = Station<MountedUnit>(8);
        LaunchTimes(station, 3);
        station.Rearm(1);
        That(station.Ammo == 6 && LaunchTimes(station, 9) == 6, "a half-empty rack launches what is left plus the reloaded one");
        That(Launched.Count == 9 && Launched.Distinct().Count() == 8, "only the reloaded rack launches twice");

        station = Station<MountedUnit>(4);
        LaunchTimes(station, 2);
        Leaving.Add((MountedUnit)station.Weapons[0]);
        station.Rearm(2);
        That(station.Weapons[0].GetAmmoLoaded() == 0 && station.Ammo == 3, "a rack whose drone is still sliding off is not refilled yet");
        That(LaunchTimes(station, 9) == 3, "launching skips that rack");
        Leaving.Clear();

        station = Station<MountedUnit>(2);
        var wreck = (MountedUnit)station.Weapons[0];
        FieldInfo destroyed = AccessTools.Field(typeof(MountedUnit), "detached");
        destroyed.SetValue(wreck, true);
        LaunchTimes(station, 2);
        station.Rearm(2);
        That(!(bool)destroyed.GetValue(wreck) && station.Ammo == 2, "a drone destroyed on its rack is replaced");

        station = Station<MountedMissile>(4);
        AccessTools.Field(typeof(WeaponStation), "weaponIndex").SetValue(station, 4);
        foreach (Weapon missile in station.Weapons) AccessTools.Field(typeof(MountedMissile), "fired")?.SetValue(missile, true);
        bool original = DroneRack.BeforeRearm(station, 1);
        That(original && NextRack(station) == 4, "missile stations are left to the game");

        CheckSpares();
        CheckMothership();
        WithAceCombatReloads(reserve: 8, consecutive: false);
        WithAceCombatReloads(reserve: 8, consecutive: true);
    }

    // Ace Combat Reloads' own settings and rules, with their defaults.
    private static void CheckSpares()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, Path.Combine(folder, "BepInEx.cfg"));
        var config = new ConfigFile(Path.Combine(folder, "drones.cfg"), false);
        Plugin.Spares = config.Bind("Test", "Spares", 8);
        Plugin.SecondsPerDrone = config.Bind("Test", "Seconds", 60f);
        AceCombatReloads.Plugin.Log = new BepInEx.Logging.ManualLogSource("check");
        var settings = new AceCombatReloads.Settings(new ConfigFile(Path.Combine(folder, "reloads.cfg"), false));
        WeaponStation drones = Station<MountedUnit>(8);
        WeaponInfo info = drones.WeaponInfo;
        info.weaponName = info.shortName = "Q-4D (A2A)";
        AccessTools.Field(typeof(WeaponInfo), "massPerRound").SetValue(info, 90f);
        // The mod looks up the game's weapons itself; outside the game it is given the one it matched in a game log.
        WeaponInfo bomb = New<WeaponInfo>();
        AccessTools.Field(typeof(WeaponInfo), "massPerRound").SetValue(bomb, 80f);
        AccessTools.Field(typeof(WeaponRules), "_stock").SetValue(null,
            new List<(WeaponInfo, AceCombatReloads.WeaponEntry)> { (bomb, settings.FindWeapon("PAB-80LR", "PAB-80LR")) });
        That(Is(WeaponRules.For(drones, 8, settings), 48, 12), "without the plugin, the Q-4D (A2A) gets 48 spares at 12 seconds");

        SpareDrones.Install(Harmony);
        That(Is(WeaponRules.For(drones, 8, settings), 8, 60), "every drone type gets 8 spares at 60 seconds");

        settings.Overrides.Entry.Value = "Q-4D (A2A)=3,20";
        That(Is(WeaponRules.For(drones, 8, settings), 3, 20), "a per-weapon override wins");
        settings.Overrides.Entry.Value = "";

        Plugin.Spares.Value = 0;
        That(WeaponRules.For(drones, 8, settings).Category == Category.None, "0 spares turns drone reloads off");
        Plugin.Spares.Value = 8;

        info.nuclear = true;
        That(WeaponRules.For(drones, 8, settings).Category == Category.None, "nuclear drones still don't reload");

        WeaponStation missiles = Station<MountedMissile>(4);
        missiles.WeaponInfo.weaponName = missiles.WeaponInfo.shortName = "Other";
        AccessTools.Field(typeof(WeaponInfo), "massPerRound").SetValue(missiles.WeaponInfo, 90f);
        settings.Overrides.Entry.Value = "Other=5,7";
        That(Is(WeaponRules.For(missiles, 4, settings), 5, 7), "missiles keep their own values");
    }

    // The mod itself isn't loaded here, so the look for its Deck is answered here.
    private static void CheckMothership()
    {
        Harmony.Patch(AccessTools.DeclaredMethod(typeof(DroneRack), "HasOwnReloads"), prefix: new HarmonyMethod(typeof(Check), nameof(FakeHasOwnReloads)));
        ownReloads = true;
        WeaponStation station = Station<MountedUnit>(2);
        AccessTools.Field(typeof(WeaponInfo), "massPerRound").SetValue(station.WeaponInfo, 90f);
        var settings = new AceCombatReloads.Settings(new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "reloads.cfg"), false));
        That(WeaponRules.For(station, 2, settings).Category == Category.None, "a C-75 Mothership gets no spare drones");
        LaunchTimes(station, 2);
        That(DroneRack.BeforeRearm(station, 2) && NextRack(station) == 2, "its racks are left to its own mod");
        ownReloads = false;
        That(Is(WeaponRules.For(station, 2, settings), 8, 60), "any other aircraft still gets 8 spares");
    }

    private static bool ownReloads;

    private static bool FakeHasOwnReloads(ref bool __result)
    {
        __result = ownReloads;
        return false;
    }

    private static bool Is(StationParams p, int reserve, float seconds) =>
        p.Category == Category.Ordnance && p.Reserve == reserve && p.ReloadTime == seconds && p.Chunk == 1;

    // Launches as fast as the rack allows, with Ace Combat Reloads' own counting, checked four times a second as in the game.
    private static void WithAceCombatReloads(int reserve, bool consecutive)
    {
        WeaponStation station = Station<MountedUnit>(8);
        var tracker = new StationTracker(reserve);
        bool agree = true;
        for (double now = 0; now < 1000; now += 0.25)
        {
            tracker.Sync(8, station.GetAmmoTotal(), now, (float)ReloadSeconds, 1, consecutive);
            int due = Math.Min(tracker.DueRounds(now), Math.Min(8 - station.GetAmmoTotal(), tracker.Reserve));
            if (due > 0)
            {
                int before = station.Ammo;
                tracker.CompleteDue(now, due);
                station.Rearm(due);
                agree &= station.Ammo == before + due;
            }
            station.LaunchMount(owner, null, default(GlobalPosition));
        }
        string mode = consecutive ? "one after another" : "all at once";
        That(agree, $"Ace Combat Reloads, {mode}: the rack gets exactly the drones taken from the reserve");
        That(Launched.Count == 8 + reserve && tracker.Reserve == 0, $"Ace Combat Reloads, {mode}: 8 + {reserve} drones launch in all (got {Launched.Count})");
    }

    private static Aircraft owner;

    private static WeaponStation Station<T>(int racks) where T : Weapon
    {
        Launched.Clear();
        owner = New<Aircraft>();
        AccessTools.Property(typeof(Unit), "rb")?.SetValue(owner, New<Rigidbody>());
        AccessTools.Field(typeof(Unit), "rb")?.SetValue(owner, New<Rigidbody>());
        var station = New<WeaponStation>();
        station.Weapons = new List<Weapon>();
        station.WeaponInfo = New<WeaponInfo>();
        for (int i = 0; i < racks; i++)
        {
            T weapon = New<T>();
            weapon.ammo = 1;
            weapon.info = station.WeaponInfo;
            station.Weapons.Add(weapon);
        }
        station.AccountAmmo();
        return station;
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static int LaunchTimes(WeaponStation station, int times)
    {
        int before = Launched.Count;
        for (int i = 0; i < times; i++) station.LaunchMount(owner, null, default(GlobalPosition));
        return Launched.Count - before;
    }

    private static int NextRack(WeaponStation station) => (int)AccessTools.Field(typeof(WeaponStation), "weaponIndex").GetValue(station);

    private static bool FakeFire(MountedUnit __instance, ref bool ___fired)
    {
        if (___fired) return false;
        ___fired = true;
        __instance.ammo = 0;
        Launched.Add(__instance);
        return false;
    }

    private static bool Skip() => false;

    // What the game does after a launch in single player or as host; it asks the network manager, which is missing here.
    private static bool CountAsHost(WeaponStation __instance)
    {
        __instance.AccountAmmo();
        return false;
    }

    private static bool FakeIsLeaving(MountedUnit drone, ref bool __result)
    {
        __result = Leaving.Contains(drone);
        return false;
    }
}
