using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using AngelFlares;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using Point = FlareEjector.EjectionPoint;

/// <summary>Installs the plugin over the real Better Flares and asks it who gets a salvo, when, and from which launchers.</summary>
static class Check
{
    const float Length = 1.2f; // Better Flares' default: 12 steps of 0.1 s

    static readonly Dictionary<Transform, Vector3> places = new Dictionary<Transform, Vector3>();
    static Aircraft player;
    static float now = 100f;
    static bool on = true;
    static int failures;
    static MethodInfo applies, press, sides, running;
    static Type programType;

    static void Expect(bool good, string what)
    {
        Console.WriteLine((good ? "ok    " : "FAIL  ") + what);
        if (!good) failures++;
    }

    static T New<T>() where T : class => (T)FormatterServices.GetUninitializedObject(typeof(T));
    static void Set(object target, string field, object value) => AccessTools.Field(target.GetType(), field).SetValue(target, value);

    // What the engine and the running game would answer.
    static bool Clock(ref float __result) { __result = now; return false; }
    static bool Place(Transform __instance, ref Vector3 __result) { __result = places.TryGetValue(__instance, out Vector3 at) ? at : Vector3.zero; return false; }
    static bool SeenFromThePlane(Vector3 position, ref Vector3 __result) { __result = position; return false; }
    static bool Local(Aircraft aircraftToCheck, ref bool __result) { __result = ReferenceEquals(aircraftToCheck, player); return false; }

    static void Fake(Harmony harmony, MethodBase method, string with) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(Check), with));

    static Aircraft Plane(string key, params FlareEjector[] ejectors)
    {
        var plane = New<Aircraft>();
        var definition = New<AircraftDefinition>();
        definition.jsonKey = key;
        AccessTools.Field(typeof(Unit), "definition").SetValue(plane, definition);
        var warning = New<MissileWarning>();
        warning.knownMissiles = new List<Missile>();
        Set(plane, "missileWarning", warning);
        var manager = New<CountermeasureManager>();
        FieldInfo stations = AccessTools.Field(typeof(CountermeasureManager), "countermeasureStations");
        Type stationType = stations.FieldType.GetGenericArguments()[0];
        var list = (IList)Activator.CreateInstance(stations.FieldType);
        object station = FormatterServices.GetUninitializedObject(stationType);
        Set(station, "countermeasures", new List<Countermeasure>(ejectors));
        list.Add(station);
        stations.SetValue(manager, list);
        plane.countermeasureManager = manager;
        foreach (FlareEjector ejector in ejectors) ejector.aircraft = plane;
        return plane;
    }

    static FlareEjector Ejector(int ammo, params float[] across)
    {
        var ejector = New<FlareEjector>();
        ejector.ammo = ammo;
        Set(ejector, "maxAmmo", ammo);
        Set(ejector, "ejectionPoints", Array.ConvertAll(across, x =>
        {
            var place = New<Transform>();
            places[place] = new Vector3(x, 0f, 0f);
            return new Point { part = New<UnitPart>(), transform = place };
        }));
        return ejector;
    }

    static bool MayHave(Aircraft plane) => (bool)applies.Invoke(null, new object[] { plane });
    static object Program() => FormatterServices.GetUninitializedObject(programType);
    static bool Starts(FlareEjector ejector)
    {
        object program = Program();
        press.Invoke(program, new object[] { ejector });
        return (bool)running.Invoke(program, null);
    }

    static (float Left, float Right) Streams(FlareEjector ejector)
    {
        object program = Program();
        press.Invoke(program, new object[] { ejector });
        var arguments = new object[] { ejector.aircraft, null, null };
        if (!(bool)running.Invoke(program, null) || !(bool)sides.Invoke(program, arguments)) return (float.NaN, float.NaN);
        return (places[((Point)arguments[1]).transform].x, places[((Point)arguments[2]).transform].x);
    }

    static int Main(string[] args)
    {
        Assembly mod = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var fakes = new Harmony("check");
        Fake(fakes, AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeSinceLevelLoad)), nameof(Clock));
        Fake(fakes, AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position)), nameof(Place));
        Fake(fakes, AccessTools.DeclaredMethod(typeof(Transform), nameof(Transform.InverseTransformPoint), new[] { typeof(Vector3) }), nameof(SeenFromThePlane));
        Fake(fakes, AccessTools.DeclaredMethod(typeof(GameManager), nameof(GameManager.IsLocalAircraft), new[] { typeof(Aircraft) }), nameof(Local));

        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, Path.GetFullPath("bepinex.cfg"));
        var config = new ConfigFile(Path.GetFullPath("flares.cfg"), false);
        Type settings = mod.GetType("BetterFlares.FlareSettings");
        AccessTools.Field(mod.GetType("BetterFlares.FlareHeat"), "Settings").SetValue(null, Activator.CreateInstance(settings, config));
        Type rule = mod.GetType("BetterFlares.AngelWingsPatch");
        programType = mod.GetType("BetterFlares.AngelWingsProgram");
        applies = AccessTools.DeclaredMethod(rule, "Applies");
        press = AccessTools.DeclaredMethod(programType, "Press");
        sides = AccessTools.DeclaredMethod(programType, "Sides");
        running = AccessTools.PropertyGetter(programType, "Running");
        Salvo.Install(new Harmony("plugin"), mod, config, () => on);

        GameState(global::GameState.SinglePlayer);
        Aircraft c75 = Plane("CargoJet1"), giant = Plane("C31F_Transport"), fighter = Plane("Fighter1");
        player = c75;
        Expect(MayHave(c75), "the player's C-75 has it, as in Better Flares");
        player = giant;
        Expect(MayHave(giant), "the player's C-31F has it");
        player = fighter;
        Expect(!MayHave(fighter), "the player's fighter doesn't");
        Expect(!MayHave(giant), "the computer's C-31F doesn't while nothing follows it");
        giant.GetMissileWarningSystem().knownMissiles.Add(null);
        Expect(MayHave(giant), "it does with a missile behind it");
        GameState(global::GameState.Multiplayer);
        Expect(!MayHave(giant), "nobody does in multiplayer");
        GameState(global::GameState.SinglePlayer);
        on = false;
        Expect(!MayHave(giant), "the setting switches it off");
        on = true;
        ConfigEntryBase usedBy = config[new ConfigDefinition("Angel wings", "Used by")];
        object mercator = usedBy.BoxedValue;
        usedBy.BoxedValue = Enum.Parse(mercator.GetType(), "Off");
        Expect(!MayHave(giant), "Better Flares' own Off holds for every plane");
        usedBy.BoxedValue = mercator;

        FlareEjector first = Ejector(40, -3f, 3f), second = Ejector(60, -9f, 9f);
        player = Plane("B52J", first, second);
        Expect(!Starts(first), "the launcher with fewer flares waits");
        Expect(Starts(second), "the fullest one starts");
        Expect(!Starts(second), "no second salvo while the first one runs");
        now += Length + 0.01f;
        Expect(Starts(second), "the player can fire the next one at once");
        now += Length + 0.01f;
        second.ammo = 20;
        Expect(Starts(first), "then it is the other launcher's turn");
        now += Length + 0.01f;
        first.ammo = second.ammo = 0;
        Expect(!Starts(first) && !Starts(second), "nothing starts without flares");

        FlareEjector enemy = Ejector(100, -3f, 3f);
        Plane("CargoJet1", enemy);
        Expect(Starts(enemy), "the computer's salvo starts");
        now += Length + 0.01f;
        Expect(!Starts(enemy), "it waits after a salvo");
        now += Salvo.ComputerWaits;
        Expect(Starts(enemy), "and fires again afterwards");

        FlareEjector left = Ejector(50, -8f, -5f), right = Ejector(40, 6f, 11f);
        player = Plane("baanish_praetor", left, right);
        Expect(Streams(left).Equals((-5f, 6f)), "a launcher on the left borrows the innermost one on the right");
        now += Length + 0.01f;
        left.ammo = 0;
        Expect(Streams(right).Equals((-5f, 6f)), "and the other way round");
        FlareEjector lone = Ejector(50, 4f);
        player = Plane("YAL1", lone);
        Expect(Streams(lone).Equals((4f, 4f)), "a lone launcher does both sides, as in Better Flares");

        Console.WriteLine(failures == 0 ? "All good" : failures + " failed");
        return failures == 0 ? 0 : 1;
    }

    static void GameState(GameState state)
    {
        MemberInfo member = (MemberInfo)AccessTools.Field(typeof(GameManager), "gameState") ?? AccessTools.Property(typeof(GameManager), "gameState");
        if (member is FieldInfo field) field.SetValue(null, state);
        else ((PropertyInfo)member).SetValue(null, state);
    }
}
