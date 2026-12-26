// Runs the plugin on the real Undertow and Submarine Pack and the game's code outside the game. run.sh stubs Unity's
// native calls first. Units don't work out there, so a hunt itself can only be seen in the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Akula941;
using HarmonyLib;
using Undertow.Acoustics;
using Undertow.Content;
using Undertow.Platform;
using Undertow.Stores;
using Undertow.Tracks;
using UndertowCompat;
using UnityEngine;
using Weapons = UndertowCompat.Weapons;

internal static class Check
{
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
        Fits("nobody can take the helm", AirOnly.Install);
        Fits("Undertow's sonar hears the pack's boats", Boats.Install);
        Fits("each mod's weapons sink the other's boats", Weapons.Install);
        Fits("Undertow's submarines dive under Nuclear Ocean", harmony => Ocean.Install(harmony, Assembly.Load("NuclearOcean")));
        DivesUnderNuclearOcean();
        Fits("reloads in flight", Reloads.Install);
        BuysBuoysAtBaseOnly();

        That(AirOnly.NeedsHelm(UndertowCampaignMissions.Strike) && AirOnly.NeedsHelm(UndertowCampaignMissions.Escalation), "missions for a helm are left out");
        That(!AirOnly.NeedsHelm(UndertowCampaignMissions.SilentHunt) && !AirOnly.NeedsHelm(UndertowCampaignMissions.AbyssalLance)
            && !AirOnly.NeedsHelm("Escalation"), "missions for hunters and the game's own stay");

        That(Boats.Level("LVT_Ohio", 5f, 0f, false) < Boats.Level("LVT_Belgorod", 5f, 0f, false), "an Ohio is quieter than a Belgorod");
        That(Boats.Level("LVT_Ohio", 20f, 0f, false) > Boats.Level("LVT_Ohio", 5f, 0f, false) + 9f, "a fast boat is louder");
        That(Boats.Level("LVT_Ohio", 5f, 0f, true) > Boats.Level("LVT_Ohio", 20f, 0f, false), "and one that launches louder still");
        That(Boats.HasFix(new List<Track> { Contact(7, 300f) }, 7), "a good fix goes on the ordinary map");
        That(!Boats.HasFix(new List<Track> { Contact(7, 3000f) }, 7), "a rough one doesn't");
        That(!Boats.HasFix(new List<Track> { Contact(8, 300f) }, 7), "nor does another boat's");

        That(Weapons.Hunters.All(model => TrackStoreCard.For(model) != null), "Undertow knows every weapon that hunts submarines");
        That(Weapons.Hunters.Where(m => m.StartsWith("DCB-")).All(m => DepthChargeShock.SpecFor(m) != null), "and the reach of each depth charge");
        That(!Weapons.HuntsSubmarines("AGM-99") && !Weapons.HuntsSubmarines("IRM-S2U"), "its missiles don't find a boat under water");
        float light = TrackStoreCard.For("LT-324").HitPoints * Weapons.BlastPerPoint;
        That(light >= 380f && light <= 440f, "the LT-324 is as strong as the pack's Mk 54");
        That(Math.Abs(TrackStoreCard.For("DCB-200").HitPoints * Weapons.BlastPerPoint - 650f) < 10f, "the DCB-200 is as strong as its PLAB-250");
        That(Math.Abs(Weapons.Points(light, 0f, 28f) - TrackStoreCard.For("LT-324").HitPoints) < 0.01f, "a Mk 54 hurts Undertow's boats as much as an LT-324");
        That(Weapons.Points(light, 28f, 28f) == 0f, "but not from outside its reach");
    }

    /// <summary>
    /// Asks Nuclear Ocean whether a ship lies on inland water, which it leaves to the game. Out here everything has the
    /// same position, so a ship is at a submarine's place as soon as there is a submarine.
    /// </summary>
    private static void DivesUnderNuclearOcean()
    {
        MethodInfo lookup = AccessTools.Method(Assembly.Load("NuclearOcean").GetType("NuclearOcean.WaveField"), "GetLocalWaterSurfaceY");
        Func<bool> leftToTheGame = () =>
        {
            object[] arguments = { Vector3.zero, 30f, false };
            lookup.Invoke(null, arguments);
            return (bool)arguments[2];
        };

        var ship = (Ship)FormatterServices.GetUninitializedObject(typeof(Ship));
        var platform = (SubmarinePlatform)FormatterServices.GetUninitializedObject(typeof(SubmarinePlatform));
        AccessTools.Property(typeof(SubmarinePlatform), nameof(SubmarinePlatform.Ship)).SetValue(platform, ship);
        That(!leftToTheGame(), "Nuclear Ocean still floats ships at sea");
        SubmarineRegistry.Register(ship, platform);
        That(leftToTheGame(), "but leaves Undertow's submarines to the game");
        SubmarineRegistry.Unregister(ship);
        That(!leftToTheGame(), "until they are gone");
    }

    /// <summary>A rack's stores are parts of a Unity scene, so filling one can only be seen in the game.</summary>
    private static void BuysBuoysAtBaseOnly()
    {
        var aircraft = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        var truck = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        Func<Unit, bool> restocks = rearmer =>
        {
            Reloads.BeforeUnitRearmed(aircraft, new RearmEventArgs { Rearmer = rearmer });
            bool allowed = true;
            Reloads.AfterMayRestock(ref allowed);
            Reloads.AfterUnitRearmed();
            return allowed;
        };
        That(!restocks(aircraft), "a reload in flight buys no sonobuoys");
        That(restocks(truck), "a rearm at a base does");
        bool later = true;
        Reloads.AfterMayRestock(ref later);
        That(later, "and nothing is held back afterwards");
        var missiles = (WeaponStation)FormatterServices.GetUninitializedObject(typeof(WeaponStation));
        missiles.Weapons = new List<Weapon> { (MountedMissile)FormatterServices.GetUninitializedObject(typeof(MountedMissile)) };
        That(Reloads.BeforeRearm(missiles, 1), "the game's own weapons are rearmed as before");
    }

    private static void Fits(string what, Action<Harmony> install)
    {
        string problem = null;
        try { install(new Harmony("check")); }
        catch (Exception e) { problem = e.ToString(); }
        That(problem == null, what + (problem == null ? "" : ": " + problem));
    }

    private static Track Contact(int source, float error)
    {
        var track = (Track)FormatterServices.GetUninitializedObject(typeof(Track));
        track.TruthId = source;
        track.SemiMajor = error;
        track.Solution = TrackSolution.Fix;
        return track;
    }
}
