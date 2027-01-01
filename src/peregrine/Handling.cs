using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// How it flies without its scramjets: faster in a straight line than the Huntsman, and with a lower G limit than any other superplane.
/// Weights, lift and engines stay the Huntsman's.
/// </summary>
internal static class Handling
{
    internal const float GLimit = 7.5f, ListedSpeed = 2400f;

    /// <summary>
    /// The game's engines lose their thrust between their top speed and a fifth more. With this one, nothing is left at 2,420 km/h.
    /// </summary>
    private const float EngineSpeed = 560f;
    private const float MoreThrust = 1.12f;

    private const int RigidSteps = 19;
    /// <summary>The air's pull on every part grows with the square of the speed, and the scramjets go beyond what the Huntsman was built for.</summary>
    private const float Stronger = ScramRules.BurstSpeed / ScramRules.NormalSpeed * (ScramRules.BurstSpeed / ScramRules.NormalSpeed);
    /// <summary>
    /// What holds the Huntsman's rear engine sections. They also hang on the tail, whose only joint to the hull has less than a
    /// quarter of it, so at high speed the tail tore off in level flight.
    /// </summary>
    private const float TailHold = 77000f;
    private static readonly string[] WingParts = { "NX_Wing_Mid_L", "NX_Wing_Mid_R", "NX_Wing_Outer_L", "NX_Wing_Outer_R", "NX_Tiperon_L", "NX_Tiperon_R" };

    private static readonly AccessTools.FieldRef<Turbojet, float> MaxSpeed = AccessTools.FieldRefAccess<Turbojet, float>("maxSpeed");

    internal static void Apply(Aircraft aircraft, AircraftParameters parameters)
    {
        foreach (Turbojet engine in aircraft.GetComponentsInChildren<Turbojet>(true))
        {
            engine.maxThrust *= MoreThrust;
            MaxSpeed(engine) = EngineSpeed;
        }

        StiffenWings(aircraft);
        StrengthenJoints(aircraft);

        // The G limit is kept in three places: the game's fly-by-wire, the limit that pilots are told, and the Huntsman's own controls.
        object controls = aircraft.GetComponentInChildren<ControlsFilter>(true).GetFlyByWire();
        AccessTools.Field(controls.GetType(), "gLimitPositive").SetValue(controls, GLimit);
        parameters.aircraftGLimit = GLimit;
        Transform tuning = aircraft.transform.Cast<Transform>().FirstOrDefault(child => child.name.StartsWith("FCSCFG_", StringComparison.Ordinal));
        string[] values = tuning != null ? tuning.name.Split('_') : Array.Empty<string>();
        int at = Array.FindIndex(values, value => value.StartsWith("G", StringComparison.Ordinal));
        if (at < 0) throw new InvalidOperationException("the Huntsman's controls have no G limit");
        values[at] = FormattableString.Invariant($"G{GLimit}");
        tuning.name = string.Join("_", values);

        parameters.maxSpeed = 680f;
    }

    /// <summary>
    /// The Huntsman's plugin makes its own wings stiff only after this copy has been made, so the copy gets the same here. The game
    /// joins parts with a springy hinge from 20 solver steps on, and rigidly below that.
    /// </summary>
    private static void StiffenWings(Aircraft aircraft)
    {
        AeroPart[] parts = aircraft.GetComponentsInChildren<AeroPart>(true);
        foreach (string name in WingParts)
        {
            AeroPart part = parts.FirstOrDefault(p => p.name == name) ?? throw new InvalidOperationException($"the Huntsman has no {name} any more");
            foreach (PartJoint joint in part.Joints) joint.solverIterations = Math.Min(joint.solverIterations, RigidSteps);
        }
    }

    /// <summary>Damage still weakens the joints as in the Huntsman, only from a higher start.</summary>
    private static void StrengthenJoints(Aircraft aircraft)
    {
        AeroPart[] parts = aircraft.GetComponentsInChildren<AeroPart>(true);
        AeroPart tail = parts.FirstOrDefault(part => part.name == "NX_Fuselage_Tail") ?? throw new InvalidOperationException("the Huntsman has no tail part any more");
        foreach (PartJoint joint in tail.Joints)
        {
            joint.breakForce = Math.Max(joint.breakForce, TailHold);
            joint.breakTorque = Math.Max(joint.breakTorque, TailHold);
        }
        foreach (PartJoint joint in parts.SelectMany(part => part.Joints))
        {
            joint.breakForce *= Stronger;
            joint.breakTorque *= Stronger;
        }
    }
}
