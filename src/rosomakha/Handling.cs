using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Rosomakha;

/// <summary>
/// How it flies: like the FS-20 with 2.5 times its weight. The FS-20's controls, hovering and computer pilot stay, because weight,
/// lift, push and drag grow together. See <see cref="SizeRules"/>.
/// </summary>
internal static class Handling
{
    internal const float GLimit = 6.5f;

    /// <summary>Without fuel and weapons, and the most it takes off with, in kg.</summary>
    internal const float EmptyWeight = 23950f, MostWeight = 40000f;

    /// <summary>What it reaches level at sea level, in km/h. model/speeds.py works it out.</summary>
    internal const float ListedSpeed = 1370f;

    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000.</summary>
    internal const float RadarSize = .08f;

    /// <summary>Two big engines glow brighter than the FS-20's one.</summary>
    private const float Heat = 1.6f;

    private static readonly AccessTools.FieldRef<JetNozzle, float> HeatMin = AccessTools.FieldRefAccess<JetNozzle, float>("IRMin"), HeatMax = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            part.mass *= SizeRules.Weight;
            part.dragArea *= SizeRules.Weight;
            part.SetWingArea(part.GetWingArea() * SizeRules.Weight);
            foreach (PartJoint joint in Joints(part))
            {
                joint.breakForce *= SizeRules.Weight;
                joint.breakTorque *= SizeRules.Weight * SizeRules.Length;
            }
        }
        foreach (FuelTank tank in aircraft.GetComponentsInChildren<FuelTank>(true)) Grow(tank, "fuelCapacity");
        foreach (HighLiftDevice slat in aircraft.GetComponentsInChildren<HighLiftDevice>(true)) Grow(slat, "deployedArea");
        foreach (Airbrake brake in aircraft.GetComponentsInChildren<Airbrake>(true)) Grow(brake, "dragAmount");
        foreach (LandingGear gear in aircraft.GetComponentsInChildren<LandingGear>(true))
            foreach (string name in new[] { "springRate", "dampingRate", "contactArea", "extendedDrag", "mass" }) Grow(gear, name);

        var jet = aircraft.GetComponentInChildren<Turbojet>(true);
        float before = jet.maxThrust;
        jet.maxThrust = SizeRules.Thrust;
        foreach (string name in new[] { "fuelConsumptionMin", "fuelConsumptionMax" }) Grow(jet, name, SizeRules.Thrust / before);
        foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
        {
            HeatMin(nozzle) *= Heat;
            HeatMax(nozzle) *= Heat;
            Each(nozzle, "afterburners", burner =>
            {
                float push = Get(burner, "thrust");
                Set(burner, "thrust", SizeRules.Afterburner);
                Set(burner, "fuelConsumption", Get(burner, "fuelConsumption") * SizeRules.Afterburner / push);
            });
        }

        var hover = aircraft.GetComponentInChildren<SwivelDuctSystem>(true);
        Each(hover, "liftFans", fan =>
        {
            Set(fan, "pitchFactor", SizeRules.HoverPitch);
            Set(fan, "parasiticLoss", SizeRules.FanLoss);
        });
        Each(hover, "thrusters", thruster => Set(thruster, "maxThrust", SizeRules.HoverRoll));
        Each(hover, "movingPanels", panel => Set(panel, "extraDrag", Get(panel, "extraDrag") * SizeRules.Weight));

        aircraft.RCS = RadarSize;
        Set(aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire(), "gLimitPositive", GLimit);
        parameters.aircraftGLimit = GLimit;
        parameters.turningRadius = 1600f;
        parameters.takeoffDistance = 180f;
        parameters.groundTurningRadius = 18f;
    }

    private static IEnumerable<PartJoint> Joints(AeroPart part) => (IEnumerable<PartJoint>)Field(typeof(AeroPart), "joints").GetValue(part) ?? Enumerable.Empty<PartJoint>();

    /// <summary>Changes every entry of a list that may hold plain values, which have to be put back.</summary>
    private static void Each(object owner, string name, Action<object> change)
    {
        var list = (Array)Field(owner.GetType(), name).GetValue(owner);
        if (list.Length == 0) throw new InvalidOperationException($"the FS-20's {name} are empty");
        for (int i = 0; i < list.Length; i++)
        {
            object entry = list.GetValue(i);
            change(entry);
            list.SetValue(entry, i);
        }
    }

    private static void Grow(object owner, string name, float by = SizeRules.Weight) => Set(owner, name, Get(owner, name) * by);

    private static float Get(object owner, string name) => (float)Field(owner.GetType(), name).GetValue(owner);

    private static void Set(object owner, string name, float value) => Field(owner.GetType(), name).SetValue(owner, value);

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
