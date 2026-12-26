using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BlackWidow;

/// <summary>
/// How it flies. The real one gave up some agility for speed and stealth when it lost to the YF-22, so this one is faster than
/// the F-22E and turns less tightly. It steers with its tails alone; the KR-67's nozzles swing.
/// </summary>
internal static class Handling
{
    internal const float EmptyMass = 15400f, Fuel = 9400f, MaxWeight = 30000f, GLimit = 8f, TopSpeed = 2470f, StallSpeed = 240f, RadarRange = 60000f;

    private static readonly AccessTools.FieldRef<UnitPart, float> BaseMass = AccessTools.FieldRefAccess<UnitPart, float>("baseMass");
    private static readonly AccessTools.FieldRef<FuelTank, float> Capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");
    private static readonly AccessTools.FieldRef<Turbojet, float> MaxSpeed = AccessTools.FieldRefAccess<Turbojet, float>("maxSpeed");
    private static readonly AccessTools.FieldRef<Turbojet, Vector3> Vectoring = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoring");
    private static readonly AccessTools.FieldRef<JetNozzle, float>
        CoolHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMin"), FullHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        AeroPart[] parts = aircraft.GetComponentsInChildren<AeroPart>(true);
        float mass = 0f, fuel = 0f;
        foreach (AeroPart part in parts) mass += part.mass;
        foreach (AeroPart part in parts)
        {
            part.mass = BaseMass(part) = part.mass * EmptyMass / mass;
            part.dragArea *= 0.85f;
        }
        FuelTank[] tanks = aircraft.GetComponentsInChildren<FuelTank>(true);
        foreach (FuelTank tank in tanks) fuel += Capacity(tank);
        foreach (FuelTank tank in tanks) Capacity(tank) *= Fuel / fuel;

        foreach (Turbojet engine in aircraft.GetComponentsInChildren<Turbojet>(true))
        {
            engine.maxThrust = 125000f;
            MaxSpeed(engine) = 640f;
            // The KR-67 has 15 degrees each way.
            Vectoring(engine) = new Vector3(5f, 0f, Mathf.Sign(Vectoring(engine).z) * 4f);
        }
        FieldInfo burners = AccessTools.Field(typeof(JetNozzle), "afterburners"), thrust = AccessTools.Field(burners.FieldType.GetElementType(), "thrust");
        foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
        {
            // The troughs hide the exhausts from below and cool them.
            CoolHeat(nozzle) = 1.2f;
            FullHeat(nozzle) = 3.2f;
            var all = (System.Array)burners.GetValue(nozzle);
            for (int i = 0; i < all.Length; i++)
            {
                object burner = all.GetValue(i);
                thrust.SetValue(burner, 45000f);
                all.SetValue(burner, i);
            }
        }

        object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
        AccessTools.Field(controls.GetType(), "gLimitPositive").SetValue(controls, GLimit);
        AccessTools.Field(controls.GetType(), "maxPitchAngularVel").SetValue(controls, 0.65f);
        foreach (Radar radar in aircraft.GetComponentsInChildren<Radar>(true)) radar.RadarParameters.maxRange = RadarRange;

        parameters.aircraftGLimit = GLimit;
        parameters.maxSpeed = 680f;
        parameters.takeoffDistance = 600f;
    }
}
