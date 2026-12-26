using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BlackWidow;

/// <summary>
/// Moves the visible landing gear. The game's own legs, which nobody sees, still carry the aircraft, and tell this one how far
/// the springs are pressed, how fast the wheels turn and where the nose wheel points.
/// </summary>
public sealed class GearView : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<LandingGear, float>
        Compression = AccessTools.FieldRefAccess<LandingGear, float>("compressionDistance"),
        Speed = AccessTools.FieldRefAccess<LandingGear, float>("wheelSpeed"),
        Radius = AccessTools.FieldRefAccess<LandingGear, float>("wheelRadius"),
        Steering = AccessTools.FieldRefAccess<LandingGear, float>("steeringAngle");
    private static readonly AccessTools.FieldRef<LandingGear, Transform> Hinge = AccessTools.FieldRefAccess<LandingGear, Transform>("gearHinge");
    private static readonly AccessTools.FieldRef<Aircraft, float> Duration = AccessTools.FieldRefAccess<Aircraft, float>("gearTransitionDuration");

    /// <summary>What comes off with a broken wheel, on each leg. The rest of the leg stays.</summary>
    private static readonly HashSet<string> Lower = new HashSet<string>
    {
        "Tire_01", "F_Suspension_01", "Tire_02", "L_Suspension_02", "Tire_03", "R_Suspension_02"
    };

    private static readonly HashSet<string> Steered = new HashSet<string> { "Tire_01", "F_Suspension_01", "F_Suspension_02" };

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private LandingGear[] legs = Array.Empty<LandingGear>();
    [SerializeField] private Transform[] pieces = Array.Empty<Transform>();
    [SerializeField] private string[] names = Array.Empty<string>();

    /// <summary>For each piece, which of the three legs it belongs to.</summary>
    [SerializeField] private int[] leg = Array.Empty<int>();

    private readonly float[] up = new float[3], spin = new float[3];
    private readonly bool[] broken = new bool[3];
    private Model.Movement[] movements;
    private float down = 1f;
    private bool placed, still;

    internal void Set(Aircraft owner, LandingGear[] all, (string name, int leg, Transform piece)[] shown)
    {
        aircraft = owner;
        legs = all;
        pieces = shown.Select(piece => piece.piece).ToArray();
        names = shown.Select(piece => piece.name).ToArray();
        leg = shown.Select(piece => piece.leg).ToArray();
    }

    private void Start()
    {
        for (int i = 0; i < legs.Length; i++)
        {
            int number = i;
            if (legs[i] != null) legs[i].onGearBreak += _ => Break(number);
        }
    }

    private void LateUpdate()
    {
        try
        {
            Step(Time.deltaTime);
        }
        catch (Exception problem)
        {
            enabled = false;
            Plugin.Log.LogError($"The YF-23's landing gear stopped moving. {problem}");
        }
    }

    /// <summary>How far down the gear is after some time. The whole move takes as long as the game gives it.</summary>
    internal static float Next(LandingGear.GearState state, float down, float seconds, float whole, bool first)
    {
        bool folds = state == LandingGear.GearState.LockedRetracted || state == LandingGear.GearState.Retracting;
        // An aircraft that appears in the air has its gear up at once.
        if (first && state != LandingGear.GearState.Extending && state != LandingGear.GearState.Retracting) return folds ? 0f : 1f;
        return Mathf.MoveTowards(down, folds ? 0f : 1f, seconds / Mathf.Max(whole, 1f));
    }

    private void Step(float seconds)
    {
        LandingGear.GearState state = aircraft.gearState;
        down = Next(state, down, seconds, Duration(aircraft), !placed);
        // Nothing to do while the gear is up; one last step puts everything in place.
        bool rests = down <= 0f;
        if (rests && still) return;
        still = rests;
        Model model = Kit.Current.Model;
        movements ??= names.Select(name => model.Gear[name]).ToArray();
        for (int i = 0; i < legs.Length; i++)
        {
            LandingGear gear = legs[i];
            if (broken[i] || gear == null) continue;
            up[i] = Compression(gear);
            if (Radius(gear) > 0f) spin[i] = (spin[i] + Speed(gear) / Radius(gear) * Mathf.Rad2Deg * seconds) % 360f;
        }
        float steer = legs[0] != null ? Steering(legs[0]) : 0f;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || broken[leg[i]] && Lower.Contains(names[i])) continue;
            GearPose.Place place = GearPose.Of(movements[i], model.Wheels[leg[i]], down, up[leg[i]],
                names[i].StartsWith("Tire", StringComparison.Ordinal) ? spin[leg[i]] : 0f, Steered.Contains(names[i]) ? steer : 0f);
            pieces[i].localPosition = place.At;
            pieces[i].localRotation = place.Turn;
        }
        placed = state != LandingGear.GearState.Uninitialized;
    }

    /// <summary>The game is about to break this leg's wheel off, and throws its own hidden leg away. Ours goes with it.</summary>
    private void Break(int number)
    {
        broken[number] = true;
        up[number] = 0f;
        Transform hinge = Hinge(legs[number]);
        for (int i = 0; i < pieces.Length; i++)
            if (leg[i] == number && pieces[i] != null && Lower.Contains(names[i])) pieces[i].SetParent(hinge, true);
    }
}
