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
    static readonly Dictionary<Component, Transform> seats = new Dictionary<Component, Transform>();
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

    static bool Where(Component __instance, ref Transform __result) => !seats.TryGetValue(__instance, out __result);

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

        Fake(fakes, AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform)), nameof(Where));
        CheckSparing(mod, config);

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

    // ---- Who gets the simulated smoke

    const float GameBurn = 4f;
    static bool spare = true;
    static MethodInfo launched, launch;
    static object heats;
    static Type heatState;
    static readonly List<string> lines = new List<string>();

    static Transform At(float x)
    {
        var place = New<Transform>();
        places[place] = new Vector3(x, 0f, 0f);
        return place;
    }

    // A flare as Better Flares has it at that moment: registered, and burning twice as long as the game's.
    static IRFlare Flare(float x)
    {
        var flare = New<IRFlare>();
        seats[flare] = At(x);
        var source = New<IRSource>();
        Set(flare, "IR", source);
        Set(flare, "burnTime", 2f * GameBurn);
        object state = Activator.CreateInstance(heatState, true);
        Set(state, "GameBurn", GameBurn);
        Set(state, "Total", 2f * GameBurn);
        heats.GetType().GetMethod("Add").Invoke(heats, new[] { source, state });
        return flare;
    }

    static bool Simulated(Aircraft plane, float x)
    {
        IRFlare flare = Flare(x);
        launched.Invoke(null, new object[] { flare, plane, null });
        float burns = (float)AccessTools.Field(typeof(IRFlare), "burnTime").GetValue(flare);
        if (burns != GameBurn && burns != 2f * GameBurn) Expect(false, "a flare burns " + burns + " s");
        return burns == 2f * GameBurn;
    }

    // Better Flares' own method needs the running game, so getting into it ends in an error here.
    static bool Shown(Aircraft plane, float x, bool real)
    {
        var point = new Point { transform = At(x) };
        try { launch.Invoke(Program(), new object[] { plane, point, point, point, 0, real }); return false; }
        catch (TargetInvocationException) { return true; }
    }

    static void CheckSparing(Assembly mod, ConfigFile config)
    {
        Type heat = mod.GetType("BetterFlares.FlareHeat");
        heatState = heat.GetNestedType("State", AccessTools.all);
        heats = AccessTools.Field(heat, "flares").GetValue(null);
        launched = AccessTools.DeclaredMethod(mod.GetType("BetterFlares.FlareLook"), "Launched");
        launch = AccessTools.DeclaredMethod(programType, "Launch");
        var log = new BepInEx.Logging.ManualLogSource("Angel Flares");
        log.LogEvent += (sender, e) => lines.Add(e.Data.ToString());
        Sparing.Install(new Harmony("sparing"), mod, config, () => spare, log);

        var camera = New<CameraStateManager>();
        seats[camera] = At(0f);
        Type holder = typeof(SceneSingleton<CameraStateManager>);
        MemberInfo single = (MemberInfo)AccessTools.Field(holder, "i") ?? AccessTools.Property(holder, "i");
        if (single is FieldInfo field) field.SetValue(null, camera); else ((PropertyInfo)single).SetValue(null, camera);

        const float close = 1000f, between = Sparing.Near + 1000f, far = Sparing.Far + 1000f;
        player = Plane("Fighter1");
        Aircraft near = Plane("Fighter1"), distant = Plane("Fighter1"), giant = Plane("C31F_Transport");
        Expect(Simulated(player, far), "the player's own flares are simulated wherever the camera is");
        Expect(Simulated(near, close), "another aircraft's near the camera are too");
        Expect(!Simulated(distant, far), "far away they look and burn as in the game");
        Expect(Shown(player, far, false), "the player's salvo keeps its flares for show");
        Expect(!Shown(giant, far, false), "a salvo far away goes without them");
        Expect(Shown(giant, far, true), "but never without a real one");
        spare = false;
        Expect(Simulated(distant, far) && Shown(giant, far, false), "the setting switches it off");
        spare = true;

        now += 100f;
        int given = 0;
        for (int i = 0; i < Sparing.Most; i++) if (Simulated(Plane("Fighter1"), between)) given++;
        Expect(given == Sparing.Most, "a crowd farther away is simulated up to the limit");
        Expect(!Simulated(Plane("Fighter1"), between), "the next one isn't");
        given = 0;
        for (int i = 0; i < 3 * Sparing.Most; i++) if (Simulated(Plane("Fighter1"), close)) given++;
        Expect(given == 3 * Sparing.Most, "near the camera there is no limit");
        now += Sparing.Window + 0.01f;
        Expect(Simulated(giant, between), "later there is room again, near ones don't take it up");
        for (int i = 1; i < Sparing.Most; i++) Simulated(Plane("Fighter1"), between);
        Expect(Simulated(giant, between), "a salvo that has begun keeps its look");

        now = 5f;
        Expect(Simulated(Plane("Fighter1"), between), "a new mission starts with room");
        lines.Clear();
        ConfigEntryBase debug = config[new ConfigDefinition("Advanced", "Debug log")];
        debug.BoxedValue = true;
        now = 50f;
        Simulated(player, close);
        Simulated(player, close);
        Expect(lines.Count == 1 && lines[0].Contains("simulated"), "with the debug log on it counts them, once in ten seconds");
        debug.BoxedValue = false;
        now = 200f;
    }

    static void GameState(GameState state)
    {
        MemberInfo member = (MemberInfo)AccessTools.Field(typeof(GameManager), "gameState") ?? AccessTools.Property(typeof(GameManager), "gameState");
        if (member is FieldInfo field) field.SetValue(null, state);
        else ((PropertyInfo)member).SetValue(null, state);
    }
}
