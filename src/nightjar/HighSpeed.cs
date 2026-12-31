using System;
using HarmonyLib;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// What height and speed do to one Nightjar: how strongly its engines push, whether the scramjets burn, and how hot it looks.
/// Every player's game works this out for every Nightjar from the throttle, speed and height it knows anyway, so nothing has to be sent.
/// </summary>
public sealed class HighSpeed : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<Turbojet, float> MaxSpeed = AccessTools.FieldRefAccess<Turbojet, float>("maxSpeed");
    private static readonly AccessTools.FieldRef<Turbojet, bool> Operable = AccessTools.FieldRefAccess<Turbojet, bool>("operable");
    private static readonly AccessTools.FieldRef<JetNozzle, float> MostHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax"), LeastHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMin");

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Turbojet[] engines = Array.Empty<Turbojet>();
    [SerializeField] private JetNozzle[] nozzles = Array.Empty<JetNozzle>();
    [SerializeField] private float[] push = Array.Empty<float>(), most = Array.Empty<float>(), least = Array.Empty<float>();

    private readonly SpeedRules rules = new SpeedRules();

    /// <summary>How long and bright the scramjets' flame is, 0 to 1.</summary>
    internal float Flame => rules.Show(aircraft.speed);

    internal void Set(Aircraft on)
    {
        aircraft = on;
        engines = on.GetComponentsInChildren<Turbojet>(true);
        nozzles = on.GetComponentsInChildren<JetNozzle>(true);
        if (engines.Length != 2 || nozzles.Length != 2) throw new InvalidOperationException("the KR-67 no longer has two engines");
        push = Array.ConvertAll(engines, engine => engine.maxThrust);
        most = Array.ConvertAll(nozzles, nozzle => MostHeat(nozzle));
        least = Array.ConvertAll(nozzles, nozzle => LeastHeat(nozzle));
    }

    private void FixedUpdate()
    {
        ControlInputs inputs = aircraft.GetInputs();
        if (inputs == null) return;
        float height = aircraft.GlobalPosition().y;
        bool able = !aircraft.disabled && aircraft.Ignition && aircraft.GetFuelLevel() > 0f && Array.TrueForAll(engines, engine => engine != null && Operable(engine));
        rules.Step(Time.fixedDeltaTime, inputs.throttle, aircraft.speed, height, able);
        float share = rules.Thrust(height), limit = rules.EngineSpeed, heat = SpeedRules.Heat(aircraft.speed);
        for (int i = 0; i < engines.Length; i++)
        {
            // An engine can be shot off.
            if (engines[i] == null) continue;
            engines[i].maxThrust = push[i] * share;
            MaxSpeed(engines[i]) = limit;
        }
        for (int i = 0; i < nozzles.Length; i++)
        {
            if (nozzles[i] == null) continue;
            // Hot skin glows with the throttle shut, too.
            MostHeat(nozzles[i]) = most[i] * heat;
            LeastHeat(nozzles[i]) = least[i] * heat;
        }
    }
}
