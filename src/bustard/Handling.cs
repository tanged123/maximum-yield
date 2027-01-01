using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Bustard;

/// <summary>How it flies: the numbers of <see cref="PartRules"/> on the CI-22's parts, two engines, big flaps, and gentle controls.</summary>
internal static class Handling
{
    internal const float GLimit = 4f;
    /// <summary>The most it takes off with, in kg: a full tank, six tonnes in the hold and guns at the doors.</summary>
    internal const float MostWeight = 14700f;
    /// <summary>Level at sea level, and the slowest with its flaps out and no load, in km/h. model/speeds.py works them out.</summary>
    internal const float ListedSpeed = 495f, StallSpeed = 125f;
    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000. A little more than the CI-22's.</summary>
    internal const float RadarSize = .6f;
    /// <summary>The joints of a small aircraft would break under this one's weight.</summary>
    private const float Stronger = 3f, StrongerTurned = 5f;
    /// <summary>How the propellers' weight resists turning (kg m²), and what an engine burns at full power (kg/s).</summary>
    private const float Inertia = 180f, Burns = .13f;

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            PartRules.Entry rule = PartRules.Parts[part.transform == aircraft.transform ? "$" : PartRules.Bare(part.name)];
            part.mass = rule.Mass;
            part.dragArea = rule.Drag;
            part.SetWingArea(rule.Wing);
            float stronger = PartRules.Bare(part.name) == "nacelle" ? PartRules.StrongerPod : Stronger;
            foreach (PartJoint joint in (IEnumerable<PartJoint>)Field(typeof(AeroPart), "joints").GetValue(part) ?? Enumerable.Empty<PartJoint>())
            {
                joint.breakForce *= stronger;
                joint.breakTorque *= StrongerTurned;
            }
        }
        foreach (FuelTank tank in aircraft.GetComponentsInChildren<FuelTank>(true))
            Set(tank, "fuelCapacity", (tank.transform == aircraft.transform ? "$" : PartRules.Bare(tank.name)) switch
            {
                "$" => PartRules.FrontTank, "fuselage" => PartRules.FloorTank, "wing1" => PartRules.InnerTank, "wing2" => PartRules.MiddleTank, _ => throw new InvalidOperationException($"the CI-22 has a new tank, {tank.name}")
            });
        foreach (HighLiftDevice flap in aircraft.GetComponentsInChildren<HighLiftDevice>(true)) Set(flap, "deployedArea", PartRules.FlapArea);
        foreach (TurbineEngine engine in aircraft.GetComponentsInChildren<TurbineEngine>(true))
        {
            engine.maxPower = PartRules.Power;
            Set(engine, "maxFuelConsumption", Burns);
        }
        foreach (ConstantSpeedProp propeller in aircraft.GetComponentsInChildren<ConstantSpeedProp>(true))
        {
            Set(propeller, "nominalPower", PartRules.Power);
            Set(propeller, "bladeLength", PartRules.Reach);
            Set(propeller, "rpmLimit", PartRules.Turns);
            Set(propeller, "propTorqueLimit", PartRules.Torque);
            Set(propeller, "momentOfInertia", Inertia);
        }
        aircraft.RCS = RadarSize;
        Set(aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire(), "gLimitPositive", GLimit);
        parameters.aircraftGLimit = GLimit;
        parameters.maxSpeed = 142f;
        parameters.turningRadius = 1000f;
        parameters.takeoffDistance = 350f;
        parameters.takeoffSpeed = 55f;
        parameters.landingSpeed = parameters.shortLandingSpeed = 52f;
        parameters.groundTurningRadius = 14f;
    }

    private static void Set(object owner, string name, float value) => Field(owner.GetType(), name).SetValue(owner, value);

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
