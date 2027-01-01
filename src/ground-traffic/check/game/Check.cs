// Runs the plugin on the game's real airbase and AI pilot code outside the game. run.sh stubs Unity's native calls first,
// so every position is zero: who goes when is checked in check/sim, and here that the plugin and the game fit together.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using GroundTraffic;
using HarmonyLib;
using RoadPathfinding;
using UnityEngine;
using Patches = GroundTraffic.Patches;
using Plugin = GroundTraffic.Plugin;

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
        Plugin.Configure(true, true);
        Patches.Install(new Harmony("check"));
        foreach (string type in new[] { "Tower", "TaxiRoute", "HangarExit", "VehiclePass", "TakeoffPitch", "TakeoffRecorder" })
            RuntimeHelpers.RunClassConstructor(typeof(Plugin).Assembly.GetType("GroundTraffic." + type).TypeHandle);
        That(true, "every method and field of the game that the plugin uses is there");

        Airbase airfield = Base(null), deck = Base(New<Ship>());
        That(Tower.For(airfield) != null, "an airfield has a tower");
        That(Tower.For(deck) == null, "a ship has none");
        That(Tower.For(null) == null && Plugin.HasRoom(null, null), "no airbase does no harm");
        That(Plugin.HasRoom(airfield, null) && Plugin.HasRoom(deck, null), "empty airbases have room");

        Airbase pads = Base(null), padDeck = Base(New<Ship>());
        AircraftDefinition plane = New<AircraftDefinition>();
        That(Plugin.HasRoom(airfield, plane), "a plane may start from an airfield");
        pads.runways[0].Takeoff = padDeck.runways[0].Takeoff = false;
        That(!Plugin.HasRoom(pads, plane) && !Plugin.CanTakeOff(pads, plane), "but not where no runway is for take-offs");
        pads.runways = new Airbase.Runway[0];
        That(!Plugin.HasRoom(pads, plane), "nor from a place with nothing but pads");
        pads.runways = null;
        That(!Plugin.HasRoom(pads, plane) && Plugin.HasRoom(pads, null), "a missing list of runways does no harm");
        That(Plugin.HasRoom(padDeck, plane), "ships are left to the game");
        AircraftDefinition heavy = New<AircraftDefinition>();
        heavy.jsonKey = "A10E_Thunderbolt";
        Action<Airbase, float> Lengthen = (at, metres) => AccessTools.Property(typeof(Airbase.Runway), "Length").SetValue(at.runways[0], metres);
        float before = airfield.runways[0].Length;
        Lengthen(airfield, 1199f);
        That(!Plugin.HasRoom(airfield, heavy) && Plugin.HasRoom(airfield, plane), "an A-10E isn't launched from a short runway, others are");
        Lengthen(airfield, 2006f);
        That(Plugin.HasRoom(airfield, heavy) && Plugin.HasRoom(deck, heavy), "it is from a long one, and ships are left to the game");
        Lengthen(airfield, before);
        CheckLaunch(airfield, pads, plane);
        CheckBrakes(airfield, pads);
        CheckNewTaxiways(airfield);

        for (int i = 0; i < 2; i++) deck.ControlledAircraft.Add(Leaving(deck));
        That(!Plugin.HasRoom(deck, null), "a deck with two aircraft on their way has no room");
        deck.ControlledAircraft[0].pilots[0].flightInfo.HasTakenOff = true;
        That(Plugin.HasRoom(deck, null), "until one of them has left");

        for (int i = 0; i < 5; i++) airfield.ControlledAircraft.Add(Leaving(airfield));
        Aircraft jet = airfield.ControlledAircraft[0];
        Step();
        That(Tower.For(airfield).Direct(jet)?.Phase == Phase.Outbound, "a taxiing jet is on its way out");
        Plugin.HasRoom(airfield, null);
        Step();
        That(!Plugin.HasRoom(airfield, null), "an airfield with five jets standing in line has no room");

        // A lander that broke off stays on the game's list and closes the runway.
        Airbase.Runway runway = airfield.runways[0];
        Aircraft gone = Leaving(airfield);
        gone.pilots[0].currentState = New<AIPilotCombatModes>();
        runway.GetLandingList().Add(gone);
        runway.QueueTakeoff(gone);
        That(!runway.IsAvailableForTakeoff(gone), "a lander that broke off closes the runway in the game");
        Step();
        That(Tower.For(airfield).Direct(jet) != null && runway.GetLandingList().Count == 0, "the tower takes it off the list");
        That(((Queue<Aircraft>)AccessTools.Field(typeof(Airbase.Runway), "takeoffQueue").GetValue(runway)).Count == 0, "and out of the queue");
        That(runway.IsAvailableForTakeoff(jet) && !airfield.AircraftApproachingRunwayInUse(jet), "the game no longer holds aircraft that the tower holds");

        Aircraft lander = Leaving(airfield);
        lander.pilots[0].currentState = New<AIPilotLandingState>();
        lander.radarAlt = 300f;
        runway.GetLandingList().Add(lander);
        Step();
        That(Tower.For(airfield).Direct(lander) == null, "a lander that still flies to the pattern holds nobody up");
        SetMode(lander, "Stabilized_Approach");
        Step();
        That(Tower.For(airfield).Direct(lander)?.Phase == Phase.Landing, "one on its way down does");

        That(!GivesUp(new UnitPart.OnApplyDamage { impactDamage = 20f, hitPoints = 80f }), "a pilot carries on after a scrape");
        That(GivesUp(new UnitPart.OnApplyDamage { impactDamage = 60f, hitPoints = 40f }), "but not with a badly damaged hull");
        That(GivesUp(new UnitPart.OnApplyDamage { impactDamage = 5f, hitPoints = 95f, detached = true }), "or a hull in pieces");
        That(GivesUp(new UnitPart.OnApplyDamage { pierceDamage = 20f, hitPoints = 80f }), "or after a hit by a weapon");
        That(!GivesUp(new UnitPart.OnApplyDamage { blastDamage = 0.2f, hitPoints = 99.8f }), "a shell that fell far away doesn't count");
        That(GivesUp(new UnitPart.OnApplyDamage { impactDamage = 20f, hitPoints = 80f }, 30f), "or after a bump at speed");
        Plugin.Configure(false, true);
        That(GivesUp(new UnitPart.OnApplyDamage { impactDamage = 20f, hitPoints = 80f }), "switched off, the game's rule is back");
        Plugin.Configure(true, true);

        foreach (Type state in new[] { typeof(AIPilotTakeoffState), typeof(AIHeloTakeoffState) })
        {
            That(!Accepts(state, new UnitPart.OnApplyDamage { impactDamage = 5f, hitPoints = 40f }), $"{state.Name}: a badly damaged hull is given up");
            That(Accepts(state, new UnitPart.OnApplyDamage { impactDamage = 20f, hitPoints = 80f }), "a touch of the tail isn't");
            That(!Accepts(state, new UnitPart.OnApplyDamage { impactDamage = 5f, hitPoints = 95f, detached = true }), "a hull in pieces is");
        }
        CheckTakeoffPitch();
        That(Clock(20f, 10f) == 2.5f, "the clock of a helicopter pilot waits while the rotor speeds up");
        That(Clock(20f, 95f) == 20f, "and runs once it has its speed");
        That(Clock(1f, 10f) == 1f, "the first two seconds are left alone");
        That(!ChecksForCrash(0f, 0f, 5f), "an aircraft that has just appeared on the ground isn't a wreck");
        That(ChecksForCrash(0f, 0f, 31f), "after half a minute it is");
        That(ChecksForCrash(50f, 0f, 5f) && ChecksForCrash(0f, 20f, 5f), "one in the air or on the move is looked at as before");
        Plugin.Configure(false, true);
        That(ChecksForCrash(0f, 0f, 5f), "switched off, so is every other");
        That(Clock(20f, 10f) == 20f, "switched off, the clock is the game's");
        Plugin.Configure(true, true);

        That(Plugin.Directs(airfield) && !Plugin.Directs(deck), "other mods learn that airfields are directed, and ships are not");
        That(!Plugin.WasPutAway(jet) && !Plugin.WasPutAway(null), "nobody was put away");
        Plugin.Configure(false, true);
        That(!Plugin.Directs(airfield) && Plugin.HasRoom(airfield, null), "switched off, it directs nothing and has room everywhere");
    }

    /// <summary>The AI's launches are refused without a runway, whether or not they wait for the queue. Players' never are.</summary>
    private static void CheckLaunch(Airbase airfield, Airbase pads, AircraftDefinition plane)
    {
        Func<Airbase, bool> Refused = airbase =>
        {
            object[] arguments = { airbase, plane, true };
            return !(bool)AccessTools.Method(typeof(Patches), "BeforeCanSpawn").Invoke(null, arguments) && !(bool)arguments[2];
        };
        That(!Refused(pads), "a player may start a jump jet from a pad");
        AccessTools.Method(typeof(Patches), "BeforeDeploy").Invoke(null, null);
        That(Refused(pads) && !Refused(airfield), "the AI only launches planes where there is a runway");
        Plugin.Configure(true, false);
        That(Refused(pads) && !Refused(airfield), "also when launches don't wait");
        Plugin.Configure(false, true);
        That(!Refused(pads), "switched off, it's the game's choice");
        Plugin.Configure(true, true);
        AccessTools.Method(typeof(Patches), "AfterDeploy").Invoke(null, null);
    }

    private static void CheckBrakes(Airbase airfield, Airbase pads)
    {
        Func<Airbase, bool, bool> Stays = (airbase, hasFlown) =>
        {
            Pilot pilot = Leaving(airfield).pilots[0];
            Set(pilot.currentState, "airbase", airbase);
            pilot.flightInfo.HasTakenOff = hasFlown;
            return (bool)AccessTools.Method(typeof(Patches), "HasNowhereToGo").Invoke(null, new object[] { pilot.currentState, pilot });
        };
        That(Stays(pads, false), "a jet without a runway keeps its brakes on");
        That(!Stays(airfield, false) && !Stays(pads, true) && !Stays(null, false), "one with a runway, one that has landed and one still looking don't");
    }

    /// <summary>A jet at zero on its way past the first junction of three taxiways in a row, while a hangar is joined to them.</summary>
    private static void CheckNewTaxiways(Airbase airfield)
    {
        AccessTools.Field(typeof(SceneSingleton<CameraStateManager>), "i")?.SetValue(null, New<CameraStateManager>());
        Func<float, float, float, float, Road> Taxiway = (x, z, toX, toZ) =>
        {
            Road road = new Road();
            for (int i = 0; i <= 5; i++) road.AddPoint(new GlobalPosition(x + (toX - x) * i / 5f, 0f, z + (toZ - z) * i / 5f));
            road.CalcLength();
            return road;
        };
        RoadNetwork network = new RoadNetwork();
        network.roads.Add(Taxiway(0f, -20f, 0f, 200f));
        network.roads.Add(Taxiway(0f, 200f, 200f, 200f));
        network.roads.Add(Taxiway(200f, 200f, 200f, 500f));
        network.RegenerateNetwork();
        Set(airfield, "taxiNetwork", network);
        GlobalPosition goal = new GlobalPosition(60f, 0f, 205f);

        // Follows the way to its end, as the game does when the aircraft gets to each point.
        Func<PathfindingAgent, GlobalPosition?> Follow = way =>
        {
            var points = (List<GlobalPosition>)AccessTools.Field(typeof(PathfindingAgent), "waypoints").GetValue(way);
            GlobalPosition? last = null;
            try
            {
                for (int i = 0; i < 100 && way.GetSteerpoint(new GlobalPosition(0f, 0f, 0f), Vector3.forward, 5f, false).HasValue; i++)
                {
                    if (points.Count == 0) break;
                    last = points[0];
                    points.RemoveAt(0);
                }
            }
            catch (ArgumentOutOfRangeException) { return null; }
            return last;
        };
        Func<bool, PathfindingAgent> Start = rebuild =>
        {
            Aircraft jet = Leaving(airfield);
            var way = new PathfindingAgent(jet);
            Set(jet.pilots[0].currentState, "pathfinder", way);
            way.Pathfind(network, goal, null);
            if (rebuild)
            {
                network.roads.Add(Taxiway(200f, 200f, 300f, 200f));
                network.RegenerateNetwork();
            }
            return way;
        };
        Func<GlobalPosition?, bool> Arrives = at => at.HasValue && FastMath.InRange(at.Value, goal, 1f);
        That(Arrives(Follow(Start(false))), "a taxiing jet finds its way");
        PathfindingAgent kept = Start(false);
        That(!TaxiRoute.Renew(kept, network) && Arrives(Follow(kept)), "which stays as it is while the taxiways do");
        That(Follow(Start(true)) == null, "in the game the pathfinder fails when the taxiways are rebuilt");
        PathfindingAgent renewed = Start(true);
        That(TaxiRoute.Renew(renewed, network) && !TaxiRoute.Renew(renewed, network) && Arrives(Follow(renewed)), "now it gets a new one, once");
        That(!TaxiRoute.Renew(null, network) && !TaxiRoute.Renew(renewed, null) && !TaxiRoute.Renew(renewed, new RoadNetwork()), "without a way or taxiways nothing happens");
        Set(airfield, "taxiNetwork", null);
    }

    private static void CheckTakeoffPitch()
    {
        // A part 1 m above the runway and 4.5 m behind the wheels touches at 12.5 degrees.
        float tail = TakeoffPitch.Angle(4.5f, 1f);
        That(Math.Abs(tail - 12.5f) < 0.1f, "the angle at which a tail touches the runway");
        float onRunway = TakeoffPitch.HighestNose(tail, 4.5f, 0f);
        That(onRunway < tail - 3f, "on the runway the nose stays well below it");
        That(TakeoffPitch.HighestNose(tail, 4.5f, 1f) > onRunway, "and may rise with the height");
        That(TakeoffPitch.HighestNose(tail, 4.5f, 5f) < 15f && TakeoffPitch.HighestNose(tail, 4.5f, 75f) > 18f, "but not at once");
        That(TakeoffPitch.WheelHeight(0.2f, 9f, 1.27f) < 0.01f, "a raised nose doesn't count as height while the wheels are on the runway");
        That(TakeoffPitch.WheelHeight(5f, 9f, 1.27f) > 4.7f, "in the air the height counts");
        That(TakeoffPitch.Pitch(-1f, 0f, 0f, onRunway) == -1f, "with the nose down the pilot pulls as hard as before");
        That(TakeoffPitch.Pitch(-1f, 5f, 0f, onRunway) > -1f, "near the limit less");
        That(TakeoffPitch.Pitch(-1f, 5f, 10f, onRunway) > 0f, "and pushes if the nose rises fast");
        That(TakeoffPitch.Pitch(0.5f, 0f, 0f, onRunway) == 0.5f, "a pilot who pushes is left alone");
        That(!TakeoffPitch.MayPull(53f, 75f, 0f) && !TakeoffPitch.MayPull(53f, 75f, 3f), "the pilot doesn't pull at 70% of the take-off speed, even in a hop");
        That(TakeoffPitch.MayPull(83f, 75f, 0f), "but does once the jet is fast enough");
        That(TakeoffPitch.IsTailStrike(65f, 16.6f, 2f, "airbase_mountains"), "a tail on the runway makes a type careful");
        That(!TakeoffPitch.IsTailStrike(71f, -1.4f, 0f, "terrain2"), "an A-10E that ran off the end doesn't");
        That(!TakeoffPitch.IsTailStrike(100f, 2.4f, 24f, "airbase_city") && !TakeoffPitch.IsTailStrike(80f, 8f, 24f, "airbase_city"), "nor does a wingtip");
        That(!TakeoffPitch.IsTailStrike(60f, 8f, 0f, "gear_R_sprung"), "nor its own broken leg");
        That(VehiclePass.Gap(20f, 14f, 8f, 7f) < 10f && VehiclePass.Gap(45f, 14f, 8f, 7f) > 20f, "a vehicle beside the wing is passed, one far off is not");
        That(TakeoffPitch.MayPull(60f, 75f, 20f), "and always well above the runway");
    }

    /// <summary>Whether the pilot of a taxiing aircraft gets out after this damage.</summary>
    private static bool GivesUp(UnitPart.OnApplyDamage damage, float speed = 2f)
    {
        var aircraft = New<Aircraft>();
        aircraft.speed = speed;
        var state = New<AIPilotTaxiState>();
        Set(state, "aircraft", aircraft);
        Set(state, "mainPart", New<AeroPart>());
        AccessTools.Method(typeof(AIPilotTaxiState), "Taxi_OnTakeDamage").Invoke(state, new object[] { damage });
        return (bool)AccessTools.Field(typeof(AIPilotTaxiState), "disembarking").GetValue(state);
    }

    /// <summary>Whether the pilot of an aircraft that takes off carries on after this damage. Asks the patch that decides.</summary>
    private static bool Accepts(Type state, UnitPart.OnApplyDamage damage)
    {
        var aircraft = New<Aircraft>();
        aircraft.speed = 65f;
        if (state == typeof(AIPilotTakeoffState))
            return !(bool)AccessTools.Method(typeof(Patches), "BeforeTakeoffDamage").Invoke(null, new object[] { damage, aircraft });
        var pilot = New<Pilot>();
        pilot.flightInfo = new Pilot.FlightInfo();
        return !(bool)AccessTools.Method(typeof(Patches), "BeforeHelicopterDamage").Invoke(null, new object[] { damage, aircraft, pilot });
    }

    /// <summary>Whether the game still looks for a wreck this long after the aircraft appeared. The clock stands at zero here.</summary>
    private static bool ChecksForCrash(float height, float speed, float age)
    {
        var aircraft = New<Aircraft>();
        aircraft.radarAlt = height;
        aircraft.speed = speed;
        var pilot = New<Pilot>();
        pilot.flightInfo = new Pilot.FlightInfo { spawnTime = -age };
        return (bool)AccessTools.Method(typeof(Patches), "BeforeCrashCheck").Invoke(null, new object[] { aircraft, pilot });
    }

    /// <summary>What a helicopter pilot's clock shows after the patch, with the rotor at this percentage of its top speed.</summary>
    private static float Clock(float clock, float rotor)
    {
        var shaft = New<RotorShaft>();
        Set(shaft, "angularSpeed", rotor / 9.55414f);
        var pilot = New<Pilot>();
        pilot.flightInfo = new Pilot.FlightInfo();
        var arguments = new object[] { pilot, shaft, 100f, clock };
        AccessTools.Method(typeof(Patches), "BeforeHelicopterTakeoff").Invoke(null, arguments);
        return (float)arguments[3];
    }

    private static void SetMode(Aircraft lander, string mode)
    {
        var field = AccessTools.Field(typeof(AIPilotLandingState), "landingMode");
        field.SetValue(lander.pilots[0].currentState, System.Enum.Parse(field.FieldType, mode));
    }

    /// <summary>Lets enough time pass for the towers to look again.</summary>
    private static void Step()
    {
        foreach (Airbase airbase in bases)
            if (Tower.For(airbase) is Tower tower) AccessTools.Field(typeof(Tower), "lastStep").SetValue(tower, -5f);
    }

    private static readonly List<Airbase> bases = new List<Airbase>();

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static Aircraft Leaving(Airbase airbase)
    {
        var aircraft = New<Aircraft>();
        ((Unit)aircraft).definition = New<AircraftDefinition>();
        aircraft.definition.length = 16f;
        aircraft.definition.width = 11f;
        AccessTools.Property(typeof(Unit), "rb")?.SetValue(aircraft, New<Rigidbody>());
        AccessTools.Field(typeof(Unit), "rb")?.SetValue(aircraft, New<Rigidbody>());
        var pilot = New<Pilot>();
        pilot.aircraft = aircraft;
        pilot.flightInfo = new Pilot.FlightInfo();
        var state = New<AIPilotTaxiState>();
        Set(state, "airbase", airbase);
        Set(state, "takeoffRunwayUsage", (Airbase.Runway.RunwayUsage?)new Airbase.Runway.RunwayUsage(airbase.runways[0], false));
        pilot.currentState = state;
        aircraft.pilots = new[] { pilot };
        return aircraft;
    }

    private static void Set(object target, string field, object value) => AccessTools.Field(target.GetType(), field).SetValue(target, value);

    private static Airbase Base(Unit ship)
    {
        var airbase = New<Airbase>();
        Set(airbase, "attachedUnit", ship);
        AccessTools.Property(typeof(Airbase), "ControlledAircraft").SetValue(airbase, new List<Aircraft>());
        var runway = new Airbase.Runway { Takeoff = true, Landing = true, airbase = airbase, Start = New<Transform>(), End = New<Transform>() };
        airbase.runways = new[] { runway };
        bases.Add(airbase);
        return airbase;
    }
}
