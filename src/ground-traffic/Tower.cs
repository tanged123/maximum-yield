using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GroundTraffic;

/// <summary>
/// One airfield's control tower: tells the <see cref="Controller"/> what every aircraft there is doing and passes its
/// decisions on. It works only while computer-flown aircraft taxi or wait there. Ships' decks are left to the game.
/// </summary>
internal sealed class Tower
{
    private const float Interval = 0.2f, AirborneHeight = 1.5f, VehicleSearchInterval = 1f, VehicleRange = 150f;

    /// <summary>A wreck is taken away after 30 seconds. One that isn't doesn't hold up the airfield for good.</summary>
    private const float IgnoreWreckAfter = 60f;

    private static readonly AccessTools.FieldRef<Airbase.Runway, Queue<Aircraft>> TakeoffQueue = AccessTools.FieldRefAccess<Airbase.Runway, Queue<Aircraft>>("takeoffQueue");
    private static readonly AccessTools.FieldRef<AIPilotTaxiState, PathfindingAgent> Pathfinder = AccessTools.FieldRefAccess<AIPilotTaxiState, PathfindingAgent>("pathfinder");
    private static readonly AccessTools.FieldRef<AIPilotTaxiState, Airbase.Runway.RunwayUsage?> TaxiRunway = AccessTools.FieldRefAccess<AIPilotTaxiState, Airbase.Runway.RunwayUsage?>("takeoffRunwayUsage");
    private static readonly AccessTools.FieldRef<AIPilotTaxiState, bool> Disembarking = AccessTools.FieldRefAccess<AIPilotTaxiState, bool>("disembarking");
    private static readonly AccessTools.FieldRef<AIPilotTakeoffState, Airbase.Runway.RunwayUsage?> TakeoffRunway = AccessTools.FieldRefAccess<AIPilotTakeoffState, Airbase.Runway.RunwayUsage?>("runwayUsage");
    private static readonly AccessTools.FieldRef<AIPilotLandingState, Airbase.Runway.RunwayUsage> LandingRunway = AccessTools.FieldRefAccess<AIPilotLandingState, Airbase.Runway.RunwayUsage>("runwayUsage");
    private static readonly AccessTools.FieldRef<AIPilotLandingState, int> LandingMode = AccessTools.FieldRefAccess<AIPilotLandingState, int>("landingMode");
    private static readonly int JoiningPattern = (int)Enum.Parse(AccessTools.Field(typeof(AIPilotLandingState), "landingMode").FieldType, "Joining_Pattern");
    private static readonly Action<AIPilotLandingState> AbortLanding = FindAbortLanding();

    private static ConditionalWeakTable<Airbase, Tower> towers = new ConditionalWeakTable<Airbase, Tower>();
    private static ConditionalWeakTable<Aircraft, Mover> movers = new ConditionalWeakTable<Aircraft, Mover>();
    private static readonly ConditionalWeakTable<Aircraft, object> putAway = new ConditionalWeakTable<Aircraft, object>();
    private static int lastId;

    private readonly Airbase airbase;
    private readonly List<Strip> strips = new List<Strip>();
    private readonly Controller controller;
    private readonly List<Aircraft> present = new List<Aircraft>();
    private readonly List<Aircraft> scratch = new List<Aircraft>();
    private readonly List<GroundVehicle> vehicles = new List<GroundVehicle>();
    private readonly List<Unit> near = new List<Unit>();
    private float lastStep = float.NegativeInfinity, lastVehicleSearch = float.NegativeInfinity;

    private Tower(Airbase airbase)
    {
        this.airbase = airbase;
        foreach (Airbase.Runway runway in airbase.runways)
            strips.Add(new Strip(ToPoint(runway.Start.GlobalPosition()), ToPoint(runway.End.GlobalPosition()), runway.GetWidth()));
        controller = new Controller(strips);
    }

    internal static Point ToPoint(GlobalPosition position) => new Point(position.x, position.z);

    /// <summary>The tower of an airfield, or null for a ship or a place without runways.</summary>
    internal static Tower For(Airbase airbase) =>
        airbase == null || airbase.AttachedAirbase || airbase.runways == null || airbase.runways.Length == 0
            ? null : towers.GetValue(airbase, at => new Tower(at));

    /// <summary>Whether a tower has told this aircraft to go, because it and another one blocked each other.</summary>
    internal static bool WasPutAway(Aircraft aircraft) => putAway.TryGetValue(aircraft, out _);

    /// <summary>What the tower last decided for an aircraft, or null if it isn't under its control.</summary>
    internal Mover Direct(Aircraft aircraft)
    {
        Update();
        return present.Contains(aircraft) && movers.TryGetValue(aircraft, out Mover mover) ? mover : null;
    }

    internal bool HasRoom()
    {
        Update();
        int runways = 0;
        foreach (Airbase.Runway runway in airbase.runways)
            if (runway.Takeoff) runways++;
        return Room.HasRoom(controller.Movers, Math.Max(runways, 1));
    }

    private void Update()
    {
        float now = Time.timeSinceLevelLoad;
        if (now >= lastStep && now - lastStep < Interval) return;
        float seconds = Mathf.Clamp(now - lastStep, 0f, 1f);
        lastStep = now;
        Look(seconds);
        LookForVehicles(now);
        controller.Step(seconds);
        for (int i = 0; i < present.Count; i++) PassOn(present[i], controller.Movers[i]);
    }

    /// <summary>Fills the controller's list with everybody on the ground here and everybody about to land.</summary>
    private void Look(float seconds)
    {
        scratch.Clear();
        scratch.AddRange(present);
        present.Clear();
        controller.Movers.Clear();
        for (int i = 0; i < airbase.runways.Length; i++)
        {
            Tidy(airbase.runways[i]);
            foreach (Aircraft lander in airbase.runways[i].GetLandingList()) Add(lander, i, seconds);
        }
        foreach (Aircraft aircraft in airbase.ControlledAircraft) Add(aircraft, -1, seconds);
    }

    /// <summary>Tells the controller where the ground vehicles near taxiing aircraft are. The search itself is done once a second.</summary>
    private void LookForVehicles(float now)
    {
        if (now < lastVehicleSearch || now - lastVehicleSearch >= VehicleSearchInterval)
        {
            lastVehicleSearch = now;
            vehicles.Clear();
            for (int i = 0; i < present.Count; i++)
            {
                if (!controller.Movers[i].IsTaxiing) continue;
                BattlefieldGrid.GetUnitsInRangeNonAlloc(present[i].GlobalPosition(), VehicleRange, near);
                foreach (Unit unit in near)
                {
                    if (!(unit is GroundVehicle vehicle) || !FastMath.InRange(vehicle.transform.position, present[i].transform.position, VehicleRange)) continue;
                    if (!vehicles.Contains(vehicle)) vehicles.Add(vehicle);
                    VehiclePass.Look(present[i], vehicle);
                }
            }
        }
        controller.Vehicles.Clear();
        foreach (GroundVehicle vehicle in vehicles)
        {
            // One on a helicopter's sling is a unit as well.
            if (vehicle == null || vehicle.disabled || vehicle.radarAlt > AirborneHeight * 2f) continue;
            Vector3 forward = vehicle.transform.forward;
            controller.Vehicles.Add(new Vehicle(ToPoint(vehicle.GlobalPosition()), new Point(forward.x, forward.z).Unit, vehicle.speed, vehicle.definition.length, vehicle.definition.width));
        }
    }

    private void Add(Aircraft aircraft, int landingOn, float seconds)
    {
        if (aircraft == null || aircraft.rb == null || aircraft.pilots.Length == 0 || present.Contains(aircraft)) return;
        Mover mover = movers.GetValue(aircraft, _ => new Mover(++lastId));
        if (!scratch.Contains(aircraft)) mover.Reset();
        mover.Airborne = aircraft.radarAlt > AirborneHeight;
        mover.Position = ToPoint(aircraft.GlobalPosition());
        Vector3 forward = aircraft.transform.forward;
        mover.Heading = new Point(forward.x, forward.z).Unit;
        mover.Speed = aircraft.speed;
        mover.HalfLength = aircraft.definition.length * 0.5f;
        mover.HalfWidth = aircraft.definition.width * 0.5f;
        mover.Route.Clear();
        SetPhase(aircraft, mover, landingOn);
        if (mover.Phase == Phase.Other && (mover.Airborne || aircraft.disabled && mover.StoodFor > IgnoreWreckAfter)) return;
        present.Add(aircraft);
        controller.Movers.Add(mover);
    }

    private void SetPhase(Aircraft aircraft, Mover mover, int landingOn)
    {
        mover.Phase = Phase.Other;
        PilotBaseState state = aircraft.pilots[0].currentState;
        if (aircraft.disabled) return;
        if (IsComputerFlown(aircraft))
        {
            if (state is AIPilotTaxiState taxi)
            {
                if (Disembarking(taxi)) return;
                if (aircraft.pilots[0].flightInfo.HasTakenOff) mover.Phase = Phase.Inbound;
                else if (TaxiRunway(taxi) is Airbase.Runway.RunwayUsage goal && Use(mover, goal)) mover.Phase = Phase.Outbound;
                else return;
                RenewRoute(aircraft, taxi, airbase);
                TaxiRoute.Read(Pathfinder(taxi), mover);
                return;
            }
            if (state is AIPilotTakeoffState takeoff)
            {
                if (TakeoffRunway(takeoff) is Airbase.Runway.RunwayUsage from && Use(mover, from)) mover.Phase = Phase.TakingOff;
                return;
            }
        }
        // One still flying to the pattern, or circling there until it is called in, isn't on its way down.
        if (landingOn < 0 || IsComputerFlown(aircraft) && state is AIPilotLandingState landing && LandingMode(landing) == JoiningPattern) return;
        mover.Phase = Phase.Landing;
        mover.Runway = strips[landingOn];
        mover.Reverse = Point.Dot(mover.Heading, mover.Runway.End - mover.Runway.Start) < 0f;
    }

    /// <summary>Gives a taxiing aircraft a new way if the taxiways it was following were rebuilt.</summary>
    internal static void RenewRoute(Aircraft aircraft, AIPilotTaxiState taxi, Airbase airbase)
    {
        if (TaxiRoute.Renew(Pathfinder(taxi), airbase.GetTaxiNetwork()))
            Plugin.Log.LogInfo($"{airbase.name}: the taxiways changed, {aircraft.unitName} has a new way");
    }

    private bool Use(Mover mover, Airbase.Runway.RunwayUsage usage)
    {
        int index = Array.IndexOf(airbase.runways, usage.Runway);
        if (index < 0) return false;
        mover.Runway = strips[index];
        mover.Reverse = usage.Reverse;
        return true;
    }

    private static bool IsComputerFlown(Aircraft aircraft) => aircraft.Player == null && !aircraft.pilots[0].playerControlled;

    /// <summary>
    /// Takes aircraft that are gone, or do something else by now, off a runway's lists. The game leaves some on them, such
    /// as one that broke off its landing, and then nobody may take off until it comes back.
    /// </summary>
    private static void Tidy(Airbase.Runway runway)
    {
        List<Aircraft> landing = runway.GetLandingList();
        for (int i = landing.Count - 1; i >= 0; i--)
            if (landing[i] == null || landing[i].disabled || IsComputerFlown(landing[i]) && !IsLanding(landing[i])) landing.RemoveAt(i);
        Queue<Aircraft> queue = TakeoffQueue(runway);
        if (queue == null) return;
        for (int left = queue.Count; left > 0; left--)
        {
            Aircraft aircraft = queue.Dequeue();
            if (aircraft != null && !aircraft.disabled && (!IsComputerFlown(aircraft) || IsLeaving(aircraft))) queue.Enqueue(aircraft);
        }
    }

    private static bool IsLanding(Aircraft aircraft)
    {
        PilotBaseState state = aircraft.pilots[0].currentState;
        return state is AIPilotLandingState || state is AIPilotShortLandingState || state is AIHeloLandingState;
    }

    private static bool IsLeaving(Aircraft aircraft)
    {
        PilotBaseState state = aircraft.pilots[0].currentState;
        return aircraft.radarAlt < AirborneHeight && (state is AIPilotTakeoffState || state is AIPilotTaxiState && !aircraft.pilots[0].flightInfo.HasTakenOff);
    }

    private void PassOn(Aircraft aircraft, Mover mover)
    {
        PilotBaseState state = aircraft.pilots[0].currentState;
        if (mover.ShouldLeave && (state is AIPilotTaxiState || state is AIPilotTakeoffState))
        {
            putAway.GetValue(aircraft, _ => new object());
            // What the game does with an aircraft that has reached its stand: the pilot gets out and it is put away.
            if (state is AIPilotTaxiState taxi) Disembarking(taxi) = true;
            else
            {
                aircraft.StartEjectionSequence();
                aircraft.pilots[0].SwitchState(aircraft.pilots[0].parkedState);
            }
            Plugin.Log.LogInfo($"{airbase.name}: {aircraft.definition.unitName} and another aircraft blocked each other, put away");
        }
        else if (mover.ShouldGoAround && state is AIPilotLandingState landing && !aircraft.GetAircraftParameters().verticalLanding)
        {
            AbortLanding(landing);
            LandingRunway(landing).Runway.DeregisterLanding(aircraft);
            Plugin.Log.LogInfo($"{airbase.name}: {aircraft.definition.unitName} goes around, the runway is in use");
        }
    }

    private static Action<AIPilotLandingState> FindAbortLanding()
    {
        var change = AccessTools.Method(typeof(AIPilotLandingState), "SwitchMode");
        object aborting = Enum.Parse(change.GetParameters()[0].ParameterType, "Aborting_Landing");
        return state => change.Invoke(state, new[] { aborting });
    }
}
