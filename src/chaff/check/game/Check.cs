// Runs the plugin on the game's real code, outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Chaff;
using HarmonyLib;
using UnityEngine;

internal static class Check
{
    private const float Echo = 10f;
    private static int failures, fired;
    private static float now = 100f;
    private static string seeker;
    private static bool flownByPlayer;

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

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object owner, string field, object value) => AccessTools.Field(owner.GetType(), field).SetValue(owner, value);
    private static T Get<T>(object owner, string field) => (T)AccessTools.Field(owner.GetType(), field).GetValue(owner);

    // What the running game would answer. Unity calls an object dead that the engine doesn't know, so "== null" gets a plain answer.
    private static bool Clock(ref float __result) { __result = now; return false; }
    private static bool Strength(ref float __result) { __result = Echo; return false; }
    private static bool Seeker(ref string __result) { __result = seeker; return false; }
    private static bool Same(object x, object y, ref bool __result) { __result = ReferenceEquals(x, y); return false; }
    private static bool Pilot(ref object __result) { __result = flownByPlayer ? New<NuclearOption.Networking.Player>() : null; return false; }
    private static bool Shot() { fired++; return false; }
    private static bool Skip() => false;

    private static void Fake(Harmony harmony, MethodBase method, string with) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(Check), with));

    private static T Named<T>(string name, int ammo) where T : Countermeasure
    {
        T made = New<T>();
        made.displayName = name;
        made.ammo = ammo;
        return made;
    }

    private static string[] Names(CountermeasureManager manager) =>
        Get<IList>(manager, "countermeasureStations").Cast<object>().Select(station => Get<string>(station, "displayName")).ToArray();

    private static CountermeasureManager Manager(params Countermeasure[] aboard)
    {
        var manager = new CountermeasureManager();
        FieldInfo stations = AccessTools.Field(typeof(CountermeasureManager), "countermeasureStations");
        stations.SetValue(manager, Activator.CreateInstance(stations.FieldType));
        foreach (Countermeasure one in aboard) manager.RegisterCountermeasure(one);
        return manager;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        var fakes = new Harmony("fakes");
        Fake(fakes, AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeSinceLevelLoad)), nameof(Clock));
        Fake(fakes, AccessTools.Method(typeof(UnityEngine.Object), "op_Equality"), nameof(Same));
        Fake(fakes, AccessTools.Method(typeof(Aircraft), nameof(Aircraft.GetRadarReturn)), nameof(Strength));
        Fake(fakes, AccessTools.Method(typeof(Missile), nameof(Missile.GetSeekerType)), nameof(Seeker));
        Fake(fakes, AccessTools.PropertyGetter(typeof(Aircraft), nameof(Aircraft.Player)), nameof(Pilot));
        Fake(fakes, AccessTools.Method(typeof(ChaffEjector), nameof(ChaffEjector.Fire)), nameof(Shot));
        Fake(fakes, AccessTools.Method(typeof(RadarJammer), nameof(RadarJammer.Fire)), nameof(Skip));
        Fake(fakes, AccessTools.Method(typeof(Aircraft), nameof(Aircraft.RequestRearm)), nameof(Skip));
        Fake(fakes, AccessTools.Method(AccessTools.Inner(typeof(CountermeasureManager), "CountermeasureStation"), "CountAmmo"), nameof(Skip));
        Fake(fakes, AccessTools.Method(typeof(GameManager), nameof(GameManager.IsLocalAircraft), new[] { typeof(Aircraft) }), nameof(Skip));

        var plugin = new Harmony("plugin");
        Clouds.Install(plugin);
        Dispensers.Install(plugin);
        Computer.Install(plugin);
        That(true, "every method and field of the game that the plugin uses is there");

        Aircraft jet = New<Aircraft>(), other = New<Aircraft>();
        Missile missile = New<Missile>();
        Func<Aircraft, Unit, string, float> Seen = (by, emitter, type) =>
        {
            seeker = type;
            return by.GetRadarReturn(default(Vector3), null, emitter, 3000f, 0f, default(RadarParams), false);
        };
        That(Seen(jet, missile, "SARH") == Echo, "without chaff a missile sees the whole echo");
        for (int i = 0; i < 40; i++) Clouds.Add(jet, now - 1f);
        That(Seen(jet, missile, "SARH") == Echo - Rules.AgainstOld, "a full cloud weakens it for a semi-active missile");
        That(Seen(jet, missile, "ARH") == Echo - Rules.AgainstModern, "and less for an active one");
        That(Seen(jet, other, "SARH") == Echo, "a radar sees the aircraft as before");
        That(Seen(other, missile, "SARH") == Echo, "the cloud covers only its own aircraft");
        now += Rules.Lasts;
        That(Seen(jet, missile, "SARH") == Echo, "the cloud falls behind");

        var active = New<ARHSeeker>();
        var semi = New<SARHSeeker>();
        AccessTools.Method(typeof(ARHSeeker), "ARHSeeker_OnChaff").Invoke(active, new object[] { null });
        AccessTools.Method(typeof(SARHSeeker), "SARHSeeker_OnChaff").Invoke(semi, new object[] { null });
        That(true, "the game's own sums are skipped");

        var chaff = Named<ChaffEjector>("Radar Chaff", 60);
        var jammer = Named<RadarJammer>("Radar ECM", 0);
        CountermeasureManager manager = Manager(chaff, jammer, Named<FlareEjector>("IR Flares", 64));
        That(Names(manager).SequenceEqual(new[] { "IR Flares", "Radar ECM", "Radar Chaff" }), "flares, ECM, then chaff: " + string.Join(", ", Names(manager)));
        manager = Manager(Named<FlareEjector>("Flares (ALE-20)", 192), chaff, jammer, Named<ChaffEjector>("Chaff Pod", 30));
        That(Names(manager).Take(2).SequenceEqual(new[] { "Flares (ALE-20)", "Radar ECM" }) && Names(manager).Length == 4, "also with two kinds of chaff");

        manager = Manager(Named<FlareEjector>("IR Flares", 64), jammer, chaff);
        Func<byte, bool, int> Shots = (station, player) =>
        {
            fired = 0;
            flownByPlayer = player;
            manager.activeIndex = station;
            manager.DeployCountermeasure(jet);
            return fired;
        };
        That(Shots(1, false) == 1, "the computer releases chaff with its ECM");
        That(Shots(1, true) == 0, "the player's ECM is only ECM");
        That(Shots(2, true) == 1, "the player's chaff is the player's to fire");
        chaff.ammo = 0;
        That(Shots(1, false) == 0, "the computer stops when it has run out");

        var flares = New<FlareEjector>();
        var part = New<UnitPart>();
        var place = New<Transform>();
        Set(flares, "ejectionPoints", new[] { new FlareEjector.EjectionPoint { part = part, transform = place } });
        var from = Named<ChaffEjector>("Radar Chaff", 90);
        Set(from, "ejectionGrouping", 2);
        Set(from, "ejectionVelocity", 30f);
        var fitted = New<ChaffEjector>();
        Dispensers.Fill(fitted, from, flares, jet, 60);
        var points = Get<ChaffEjector.EjectionPoint[]>(fitted, "ejectionPoints");
        That(points.Length == 1 && ReferenceEquals(points[0].part, part) && ReferenceEquals(points[0].transform, place), "the chaff leaves where the flares do");
        That(fitted.ammo == 60 && fitted.displayName == "Radar Chaff" && ReferenceEquals(fitted.aircraft, jet) && Get<float>(fitted, "ejectionVelocity") == 30f
            && Get<Array>(fitted, "flareDoors").Length == 0, "the rest is the MiG-29's, with this jet's own count");
    }
}
