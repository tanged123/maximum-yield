using HarmonyLib;
using UnityEngine;

namespace GroundTraffic;

/// <summary>Where the game's AI pilots ask or act, and get the <see cref="Tower"/>'s answer.</summary>
internal static class Patches
{
    private const float ForcedStartAfter = 3f, SpawnPause = 10f;

    /// <summary>What a scrape on the ground is: slow, and the hull stays at more than half of its 100 hit points.</summary>
    private const float ScrapeSpeed = 10f, SoundHull = 50f;

    /// <summary>Above this, damage of any kind is a scratch, such as from a shell that fell far away.</summary>
    private const float ScratchedHull = 90f;

    private static readonly AccessTools.FieldRef<AIPilotTaxiState, Airbase> TaxiAirbase = AccessTools.FieldRefAccess<AIPilotTaxiState, Airbase>("airbase");

    /// <summary>True while the game chooses an AI aircraft to launch. Players may always launch.</summary>
    private static bool isDeploying;

    /// <summary>The game's helicopter pilots wait for this share of the rotor's top speed before they pull up.</summary>
    private const float ReadyRotor = 0.9f;

    /// <summary>
    /// The clock of a helicopter pilot stands here while the rotor speeds up. The game treats the first two seconds as the
    /// landing on the pad, so it must be past those.
    /// </summary>
    private const float ClockWhileSpinningUp = 2.5f;

    /// <summary>A rotor that isn't up to speed by then never will be.</summary>
    private const float LongestSpinUp = 120f;

    /// <summary>The FQ-102 Hydra's rocket sled waits up to 17.5 seconds for the doors of its hangar.</summary>
    private const float LongestLaunchWait = 30f;

    /// <summary>The game gives a standing aircraft up after 30 seconds. The log line comes just before that.</summary>
    private const float ReportStuckAfter = 25f;

    /// <summary>The last collision of any aircraft, for the log: whose it was, the part of it, and what that hit.</summary>
    private static Unit lastBumped;
    private static Collider lastPart, lastTouched;

    internal static void Install(Harmony harmony)
    {
        Patch(typeof(AIPilotTaxiState), "FixedUpdateState", nameof(BeforeTaxi), nameof(AfterTaxi));
        Patch(typeof(AIPilotTaxiState), "CheckObstacles", nameof(BeforeCheckObstacles), null);
        Patch(typeof(AIPilotTaxiState), "Taxi_OnTakeDamage", nameof(BeforeTaxiDamage), null);
        Patch(typeof(AIPilotTakeoffState), "FixedUpdateState", nameof(BeforeTakeoff), nameof(AfterTakeoff));
        Patch(typeof(Aircraft), nameof(Aircraft.FilterInputs), nameof(BeforeFilterInputs), null);
        Patch(typeof(AIPilotTakeoffState), "Takeoff_OnTakeDamage", nameof(BeforeTakeoffDamage), null);
        Patch(typeof(AIHeloTakeoffState), "FixedUpdateState", nameof(BeforeHelicopterTakeoff), null);
        Patch(typeof(AIHeloTakeoffState), "Takeoff_OnTakeDamage", nameof(BeforeHelicopterDamage), null);
        Patch(typeof(AIPilotCombatModes), "EjectionCheck", nameof(BeforeCrashCheck), null);
        Patch(typeof(Airbase.Runway), nameof(Airbase.Runway.IsAvailableForTakeoff), nameof(BeforeIsAvailable), null);
        Patch(typeof(Airbase.Runway), nameof(Airbase.Runway.GetDistance), nameof(BeforeGetDistance), null);
        Patch(typeof(Airbase), nameof(Airbase.AircraftApproachingRunwayInUse), nameof(BeforeCrossing), null);
        Patch(typeof(Airbase), nameof(Airbase.CanSpawnAircraft), nameof(BeforeCanSpawn), null);
        Patch(typeof(Aircraft), nameof(Aircraft.SetSimplePhysics), null, nameof(AfterPhysicsChange));
        Patch(typeof(Aircraft), nameof(Aircraft.SetComplexPhysics), null, nameof(AfterPhysicsChange));
        Patch(typeof(AeroPart), "OnCollisionEnter", nameof(BeforeCollision), null);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(FactionHQ), "DeployAIAircraft"),
            prefix: new HarmonyMethod(typeof(Patches), nameof(BeforeDeploy)), finalizer: new HarmonyMethod(typeof(Patches), nameof(AfterDeploy)));

        void Patch(System.Type type, string method, string prefix, string postfix) => harmony.Patch(AccessTools.DeclaredMethod(type, method),
            prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix) { priority = Priority.Last },
            postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix) { priority = Priority.Last });
    }

    private static Mover Direct(Aircraft aircraft)
    {
        if (!Plugin.IsOn || aircraft == null || aircraft.pilots.Length == 0) return null;
        return aircraft.pilots[0].currentState is AIPilotTaxiState taxi ? Tower.For(TaxiAirbase(taxi))?.Direct(aircraft) : null;
    }

    /// <summary>The game asks its pathfinder for the way in this step, so an outdated one must be gone before.</summary>
    private static void BeforeTaxi(AIPilotTaxiState __instance, Pilot pilot, bool ___disembarking)
    {
        Airbase airbase = TaxiAirbase(__instance);
        if (Plugin.IsOn && !___disembarking && airbase != null) Tower.RenewRoute(pilot.aircraft, __instance, airbase);
    }

    /// <summary>Lowers the speed the game chose to what the tower allows. Steering stays the game's.</summary>
    private static void AfterTaxi(AIPilotTaxiState __instance, Pilot pilot, bool ___disembarking, ref float ___stuckTimerSpeed, ref float ___stuckTimerYaw)
    {
        if (___disembarking) return;
        if (HasNowhereToGo(__instance, pilot))
        {
            ControlInputs still = pilot.aircraft.GetInputs();
            still.throttle = 0f;
            still.brake = 1f;
            return;
        }
        Mover mover = Direct(pilot.aircraft);
        if (mover == null || !mover.IsTaxiing) return;
        ControlInputs inputs = pilot.aircraft.GetInputs();
        float speed = pilot.aircraft.speed;
        if (mover.IsHeld)
        {
            inputs.throttle = 0.01f;
            inputs.brake = 1f;
            ___stuckTimerSpeed = ___stuckTimerYaw = 0f;
            __instance.stateDisplayName = mover.IsWaitingForRunway ? "waiting for takeoff clearance" : "waiting in line";
            return;
        }
        __instance.stateDisplayName = mover.Phase == Phase.Outbound ? "taxiing to takeoff" : "taxiing to resupply";
        inputs.throttle = Mathf.Min(inputs.throttle, Mathf.Clamp((mover.SpeedLimit - speed) * 0.1f, 0f, 0.5f));
        inputs.brake = Mathf.Max(inputs.brake, Mathf.Clamp01((speed - mover.SpeedLimit) * 0.3f));
        // The game never gives more than a third of the throttle in a turn. Heavy jets don't get going on that.
        if (mover.StoodFor > ForcedStartAfter && mover.SpeedLimit > 2f && Time.timeSinceLevelLoad - pilot.flightInfo.spawnTime > SpawnPause)
        {
            inputs.throttle = Mathf.Clamp(0.3f + (mover.StoodFor - ForcedStartAfter) * 0.1f, 0.3f, 1f);
            inputs.brake = 0f;
        }
        if (___stuckTimerSpeed > ReportStuckAfter && ___stuckTimerSpeed - Time.deltaTime <= ReportStuckAfter) ReportStuck(pilot.aircraft, inputs);
    }

    /// <summary>
    /// Whether an aircraft that wants to take off has no runway to go to. The game rolls it straight ahead then, without
    /// steering, into a wall or off the edge. With the brakes on, its pilot gives up after the game's 30 seconds.
    /// </summary>
    private static bool HasNowhereToGo(AIPilotTaxiState taxi, Pilot pilot)
    {
        Airbase airbase = TaxiAirbase(taxi);
        return Plugin.IsOn && airbase != null && !pilot.flightInfo.HasTakenOff && !Plugin.HasWayOut(airbase);
    }

    private static void ReportStuck(Aircraft aircraft, ControlInputs inputs)
    {
        Hangar hangar = aircraft.NetworkspawningHangar;
        string place = hangar == null ? "" : $", {Vector3.Distance(aircraft.transform.position, hangar.GetSpawnTransform().position):0} m from where it appeared in {hangar.name}";
        Plugin.Log.LogInfo($"{aircraft.unitName} can't get going{place}: throttle {inputs.throttle:0.0}, brake {inputs.brake:0.0}");
    }

    /// <summary>The game's own look at other aircraft can make two brake for each other for good.</summary>
    private static bool BeforeCheckObstacles(Aircraft ___aircraft, ref float ___brakeUrgency, ref Vector3 ___obstacleAvoidVector)
    {
        if (Direct(___aircraft) == null) return true;
        ___brakeUrgency = 0f;
        ___obstacleAvoidVector = Vector3.zero;
        return false;
    }

    private static void AfterPhysicsChange(Aircraft __instance) => HangarExit.AfterPhysicsChange(__instance);

    private static void BeforeCollision(AeroPart __instance, Collision collision)
    {
        lastBumped = __instance.parentUnit;
        lastPart = collision.thisCollider;
        lastTouched = collision.collider;
    }

    /// <summary>
    /// The game's pilots leave a taxiing aircraft at the first damage of any kind, even a scrape or a splinter from far
    /// away. Now only damage that matters counts.
    /// </summary>
    private static bool BeforeTaxiDamage(UnitPart.OnApplyDamage __0, Aircraft ___aircraft)
    {
        if (!Plugin.IsOn) return true;
        bool isScrape = __0.pierceDamage <= 0f && __0.blastDamage <= 0f && __0.fireDamage <= 0f
            && __0.hitPoints >= SoundHull && ___aircraft.speed <= ScrapeSpeed;
        bool carriesOn = !__0.detached && (isScrape || __0.hitPoints >= ScratchedHull);
        Report(__0, ___aircraft, "taxiing", carriesOn);
        return !carriesOn;
    }

    /// <summary>
    /// On the take-off run as well, where a tail that touches the ground was enough. An aircraft that is nearly flying is
    /// better off in the air, so more damage is accepted here.
    /// </summary>
    private static bool BeforeTakeoffDamage(UnitPart.OnApplyDamage __0, Aircraft ___aircraft)
    {
        if (!Plugin.IsOn) return true;
        bool carriesOn = !__0.detached && __0.hitPoints >= SoundHull;
        Report(__0, ___aircraft, "taking off", carriesOn);
        TakeoffRecorder.Report(___aircraft);
        if (__0.impactDamage > 0f && ___aircraft.pilots?.Length > 0 && ___aircraft.pilots[0].currentState is AIPilotTakeoffState)
            TakeoffPitch.AfterBump(___aircraft, lastBumped == ___aircraft && lastTouched != null ? lastTouched.name : null);
        return !carriesOn;
    }

    /// <summary>The game's helicopter pilots only look at damage until they are in the air for the first time.</summary>
    private static bool BeforeHelicopterDamage(UnitPart.OnApplyDamage __0, Aircraft ___aircraft, Pilot ___pilot) =>
        ___pilot.flightInfo.HasTakenOff || BeforeTakeoffDamage(__0, ___aircraft);

    private static void Report(UnitPart.OnApplyDamage damage, Aircraft aircraft, string doing, bool carriesOn)
    {
        string cause = $"impact {damage.impactDamage:0.#}";
        if (damage.impactDamage > 0f && lastBumped == aircraft && lastPart != null && lastTouched != null) cause += $" of {lastPart.name} on {lastTouched.name}";
        Plugin.Log.LogInfo($"{aircraft.unitName} was damaged while {doing} and {(carriesOn ? "carries on" : "is given up")}: "
            + $"{cause}, pierce {damage.pierceDamage:0.#}, blast {damage.blastDamage:0.#}, fire {damage.fireDamage:0.#}, "
            + $"{damage.hitPoints:0} hit points left, {aircraft.speed:0} m/s{TakeoffPitch.Describe(aircraft)}");
    }

    /// <summary>
    /// A helicopter pilot leaves after 30 seconds on the ground. The rotors of a heavy one such as the VL-85 need most of
    /// that to speed up, so the clock only starts when they have.
    /// </summary>
    private static void BeforeHelicopterTakeoff(Pilot pilot, RotorShaft ___rotorShaft, float ___maxRPM, ref float ___spawnTime)
    {
        if (!Plugin.IsOn || ___rotorShaft == null || ___spawnTime <= ClockWhileSpinningUp) return;
        bool isSpinningUp = ___rotorShaft.GetRPM() < ___maxRPM * ReadyRotor;
        if (isSpinningUp && Time.timeSinceLevelLoad - pilot.flightInfo.spawnTime < LongestSpinUp) ___spawnTime = ClockWhileSpinningUp;
    }

    /// <summary>Holds an aircraft at the start of its runway until it may go.</summary>
    private static bool BeforeTakeoff(Pilot pilot, Airbase ___airbase, ref float ___stuckTimer)
    {
        if (!Plugin.IsOn || pilot.aircraft == null) return true;
        // On a ship the deck ends long before a tail matters, and a ramp raises the nose by itself.
        if (___airbase != null && !___airbase.AttachedAirbase) TakeoffPitch.Begin(pilot.aircraft);
        if (pilot.aircraft.radarAlt > 1f) return true;
        Mover mover = Tower.For(___airbase)?.Direct(pilot.aircraft);
        if (mover == null || mover.Phase != Phase.TakingOff || mover.MayRoll) return true;
        ControlInputs inputs = pilot.aircraft.GetInputs();
        inputs.throttle = 0.01f;
        inputs.brake = 1f;
        ___stuckTimer = 0f;
        return false;
    }

    private static void AfterTakeoff() => TakeoffPitch.End();

    private static void BeforeFilterInputs(Aircraft __instance) => TakeoffPitch.Limit(__instance);

    /// <summary>
    /// A pilot in combat takes an aircraft that stands on the ground for a wreck, and leaves within five seconds. The
    /// FQ-102 Hydra starts in combat, because a rocket sled throws it into the air, but first the hangar has to open.
    /// </summary>
    private static bool BeforeCrashCheck(Aircraft ___aircraft, Pilot ___pilot) =>
        !Plugin.IsOn || ___aircraft.radarAlt >= 1f || ___aircraft.speed >= 1f
        || Time.timeSinceLevelLoad - ___pilot.flightInfo.spawnTime > LongestLaunchWait;

    /// <summary>The tower holds aircraft itself, at the edge of the runway, so the game needn't do it as well.</summary>
    private static bool BeforeIsAvailable(Aircraft querier, ref bool __result)
    {
        if (Direct(querier) == null) return true;
        __result = true;
        return false;
    }

    private static bool BeforeCrossing(Aircraft aircraft, ref bool __result)
    {
        if (Direct(aircraft) == null) return true;
        __result = false;
        return false;
    }

    /// <summary>
    /// The game sends everybody to the runway end that was used last, for as long as there is traffic. This sends each
    /// aircraft to the end nearest to it, and so both ends share the queue.
    /// </summary>
    private static bool BeforeGetDistance(Airbase.Runway __instance, Transform fromTransform, ref Airbase.Runway.RunwayDistanceResult __result)
    {
        if (!Plugin.IsOn || !__instance.Reversable || Tower.For(__instance.airbase) == null) return true;
        float start = Vector3.Distance(__instance.Start.position, fromTransform.position), end = Vector3.Distance(__instance.End.position, fromTransform.position);
        __result = new Airbase.Runway.RunwayDistanceResult(Mathf.Min(start, end), end < start);
        return false;
    }

    private static void BeforeDeploy() => isDeploying = true;

    private static void AfterDeploy() => isDeploying = false;

    /// <summary>Lets the AI launch from the next airbase, or a little later, while this one is full or has no runway for it.</summary>
    private static bool BeforeCanSpawn(Airbase __instance, AircraftDefinition definition, ref bool __result)
    {
        if (!isDeploying || !Plugin.IsOn) return true;
        if (Plugin.HoldsLaunches ? Plugin.HasRoom(__instance, definition) : Plugin.CanTakeOff(__instance, definition)) return true;
        __result = false;
        return false;
    }
}
