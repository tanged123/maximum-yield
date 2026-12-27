using System;
using HarmonyLib;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// What height and speed do to one Nightjar: how fast its engines may drive it, how hot it looks, and when its weapons are locked.
/// Every player's game works this out for every Nightjar from the speed and height it knows anyway, so nothing has to be sent.
/// </summary>
public sealed class HighSpeed : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<Turbojet, float> MaxSpeed = AccessTools.FieldRefAccess<Turbojet, float>("maxSpeed");
    private static readonly AccessTools.FieldRef<JetNozzle, float> MostHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMax"), LeastHeat = AccessTools.FieldRefAccess<JetNozzle, float>("IRMin");

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Turbojet[] engines = Array.Empty<Turbojet>();
    [SerializeField] private JetNozzle[] nozzles = Array.Empty<JetNozzle>();
    [SerializeField] private float[] most = Array.Empty<float>(), least = Array.Empty<float>();

    internal bool WeaponsLocked => SpeedRules.WeaponsLocked(aircraft.speed);

    internal void Set(Aircraft on)
    {
        aircraft = on;
        engines = on.GetComponentsInChildren<Turbojet>(true);
        nozzles = on.GetComponentsInChildren<JetNozzle>(true);
        if (engines.Length != 2 || nozzles.Length != 2) throw new InvalidOperationException("the KR-67 no longer has two engines");
        most = Array.ConvertAll(nozzles, nozzle => MostHeat(nozzle));
        least = Array.ConvertAll(nozzles, nozzle => LeastHeat(nozzle));
    }

    private void FixedUpdate()
    {
        float limit = SpeedRules.At(SpeedRules.EngineSpeed, aircraft.GlobalPosition().y), heat = SpeedRules.Heat(aircraft.speed);
        foreach (Turbojet engine in engines)
            if (engine != null) MaxSpeed(engine) = limit;
        for (int i = 0; i < nozzles.Length; i++)
        {
            if (nozzles[i] == null) continue;
            // Hot skin glows with the throttle shut, too.
            MostHeat(nozzles[i]) = most[i] * heat;
            LeastHeat(nozzles[i]) = least[i] * heat;
        }
    }

    internal static void Apply(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.LaunchMount)), prefix: new HarmonyMethod(typeof(HighSpeed), nameof(BeforeLaunch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation), nameof(WeaponStation.SafetyIsOn)), postfix: new HarmonyMethod(typeof(HighSpeed), nameof(AfterSafety)));
    }

    /// <summary>Only whoever flies the aircraft is held back. What the other players' games are told has already happened.</summary>
    private static bool BeforeLaunch(Unit owner) => owner == null || !owner.LocalSim || !owner.TryGetComponent(out HighSpeed speed) || !speed.WeaponsLocked;

    /// <summary>The game then shows the weapon as not ready, as it does with the landing gear out.</summary>
    private static void AfterSafety(Aircraft aircraft, ref bool __result)
    {
        if (!__result && aircraft != null && aircraft.TryGetComponent(out HighSpeed speed)) __result = speed.WeaponsLocked;
    }
}
