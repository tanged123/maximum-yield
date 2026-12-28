using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The scramjets of one FR-88. <see cref="ScramRules"/> decides when they burn. Every player's game works that out for every FR-88,
/// for its exhaust, its wings and its heat. The one that simulates the aircraft also pushes it and burns its fuel.
/// </summary>
public sealed class Scramjet : MonoBehaviour
{
    /// <summary>Kilograms a second, about four times what the afterburners take.</summary>
    private const float Fuel = 30f, FuelStep = .5f;
    /// <summary>How much hotter it looks to heat seekers.</summary>
    private const float Hotter = 3f;
    /// <summary>How fast the push follows, and the most it may be (m/s²).</summary>
    private const float Gain = 3f, MostPush = 90f, Smoothing = .15f;

    private static readonly AccessTools.FieldRef<Turbojet, bool> Operable = AccessTools.FieldRefAccess<Turbojet, bool>("operable");
    private static readonly AccessTools.FieldRef<JetNozzle, float> MostHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax");

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Exhaust[] exhausts;
    [SerializeField] private SwingWing[] wings;
    [SerializeField] private Turbojet[] engines;
    [SerializeField] private JetNozzle[] nozzles;
    [SerializeField] private float[] ordinaryHeat;

    private readonly ScramRules rules = new ScramRules();
    private readonly WingRules sweep = new WingRules();
    private readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
    private float push, speedBefore = -1f, measured, fuelTime;

    internal void Set(Aircraft on, Exhaust[] both, SwingWing[] sweeping)
    {
        aircraft = on;
        exhausts = both;
        wings = sweeping;
        engines = on.GetComponentsInChildren<Turbojet>(true);
        nozzles = on.GetComponentsInChildren<JetNozzle>(true);
        ordinaryHeat = Array.ConvertAll(nozzles, nozzle => MostHeat(nozzle));
        if (engines.Length != 2 || nozzles.Length != 2) throw new InvalidOperationException("the Huntsman no longer has two engines");
    }

    internal bool WeaponsLocked => rules.WeaponsLocked(aircraft.speed);

    /// <summary>Lights the scramjets for a camera, wherever the aircraft is. Ace Tiers calls this by its name for an ace squadron's intro.</summary>
    public void Show(float seconds) => rules.Show(seconds);

    private void FixedUpdate()
    {
        ControlInputs inputs = aircraft.GetInputs();
        if (inputs == null || aircraft.rb == null) return;
        float time = Time.fixedDeltaTime, speed = aircraft.speed;
        bool able = !aircraft.disabled && aircraft.Ignition && aircraft.GetFuelLevel() > 0f && engines.All(engine => engine != null && Operable(engine));
        rules.Step(time, inputs.throttle, speed, aircraft.GlobalPosition().y, able);
        for (int i = 0; i < nozzles.Length; i++)
            if (nozzles[i] != null) MostHeat(nozzles[i]) = ordinaryHeat[i] * Mathf.Lerp(1f, Hotter, rules.Flame);
        if (aircraft.LocalSim && !aircraft.disabled) Push(time);
    }

    /// <summary>
    /// Speeds the aircraft up as the rules ask, or slows it down after a burst. Drag and the engines do their part as well, so this
    /// measures how the speed changes and adds what is missing. Every piece of the aircraft gets the same, so nothing pulls at its joints.
    /// </summary>
    private void Push(float time)
    {
        Vector3 velocity = aircraft.rb.linearVelocity;
        float speed = velocity.magnitude;
        if (speedBefore >= 0f) measured += ((speed - speedBefore) / time - measured) * Mathf.Min(1f, time / Smoothing);
        speedBefore = speed;
        float? wanted = rules.WantedPush(speed);
        if (wanted == null || speed < 1f)
        {
            push = 0f;
            return;
        }
        push += (wanted.Value - measured) * Gain * time;
        // Lit, they never hold it back. Slowing down, they never push.
        push = rules.Burning ? Mathf.Clamp(push, 0f, MostPush) : Mathf.Clamp(push, -MostPush, 0f);

        bodies.Clear();
        bodies.Add(aircraft.rb);
        foreach (UnitPart part in aircraft.partLookup)
            if (part != null && part.rb != null && !part.IsDetached()) bodies.Add(part.rb);
        Vector3 along = velocity / speed * push;
        foreach (Rigidbody body in bodies) body.AddForce(along, ForceMode.Acceleration);

        if (rules.Flame <= 0f) return;
        fuelTime += time;
        if (fuelTime < FuelStep) return;
        aircraft.UseFuel(Fuel * fuelTime);
        fuelTime = 0f;
    }

    private void LateUpdate()
    {
        foreach (Exhaust exhaust in exhausts)
            if (exhaust != null) exhaust.Show(rules.Flaps, rules.Flame, rules.Glow);
        // Swept wings mean locked weapons, so anyone can see when it is ready to fight again.
        sweep.Step(Time.deltaTime, WeaponsLocked);
        foreach (SwingWing wing in wings)
            if (wing != null) wing.Show(sweep.Swept);
    }
}
