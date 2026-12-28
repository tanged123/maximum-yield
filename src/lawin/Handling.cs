using System;
using System.Reflection;
using HarmonyLib;

namespace Lawin;

/// <summary>How it flies: the numbers of <see cref="PartRules"/> on the T/A-30's parts, stronger engines, big flaps and a lower G limit.</summary>
internal static class Handling
{
    internal const float GLimit = 8f;
    /// <summary>The most it takes off with, in kg: full tanks and three tonnes of weapons.</summary>
    internal const float MostWeight = 11200f;
    /// <summary>Level at sea level, and the slowest with its flaps out and half its fuel, in km/h. model/speeds.py works them out.</summary>
    internal const float ListedSpeed = 1240f, StallSpeed = 162f;
    /// <summary>The game's word for the radar return of the whole aircraft, m² divided by 1,000. A little more than the T/A-30's.</summary>
    internal const float RadarSize = .15f;

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            PartRules.Entry rule = PartRules.Parts[part.transform == aircraft.transform ? "$" : PartRules.Bare(part.name)];
            part.mass = rule.Mass;
            part.dragArea = rule.Drag;
            part.SetWingArea(rule.Wing);
        }
        foreach (FuelTank tank in aircraft.GetComponentsInChildren<FuelTank>(true))
            Set(tank, "fuelCapacity", (tank.transform == aircraft.transform ? "$" : PartRules.Bare(tank.name)) switch
            {
                "$" => PartRules.FrontTank, "cockpit_R" => PartRules.RearTank, "fuselage_R" => PartRules.BackTank, "engine" => PartRules.EngineTank, "wingroot2" => PartRules.RootTank,
                "wing1" => PartRules.WingTank, _ => throw new InvalidOperationException($"the T/A-30 has a new tank, {tank.name}")
            });
        foreach (HighLiftDevice flap in aircraft.GetComponentsInChildren<HighLiftDevice>(true)) Set(flap, "deployedArea", PartRules.FlapArea);
        foreach (Turbojet engine in aircraft.GetComponentsInChildren<Turbojet>(true))
        {
            float more = PartRules.Thrust / engine.maxThrust;
            engine.maxThrust = PartRules.Thrust;
            foreach (string name in new[] { "fuelConsumptionMin", "fuelConsumptionMax" }) Set(engine, name, Get(engine, name) * more);
        }
        aircraft.RCS = RadarSize;
        Set(aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire(), "gLimitPositive", GLimit);
        parameters.aircraftGLimit = GLimit;
        parameters.takeoffDistance = 400f;
        parameters.groundTurningRadius = 14f;
    }

    private static float Get(object owner, string name) => (float)Field(owner.GetType(), name).GetValue(owner);

    private static void Set(object owner, string name, float value) => Field(owner.GetType(), name).SetValue(owner, value);

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
