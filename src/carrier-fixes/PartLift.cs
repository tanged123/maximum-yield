using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// Near the camera each part of an aircraft is a body of its own, and its lift acts at the centre of its shape. Far from it the
/// game joins the parts and lets the same lift act at the part's "lift normal", a transform its author placed. On a few jets those
/// points are so far forward that a jet that is steady near the camera is not steady far from it: its nose rises on its own. The
/// MiG-29s and the Su-34 flipped onto their backs at take-off speed with their controls fully against it. This moves the points to the centres
/// of the shapes. How much lift there is, and all flying near the camera, stay the same.
/// </summary>
internal static class PartLift
{
    /// <summary>Lift must be this far ahead of the weight, in metres, before the menu check names an aircraft.</summary>
    private const float Worrying = 0.1f;

    /// <summary>The jets this is done for, by their keys in the game.</summary>
    internal static readonly HashSet<string> Moved = new HashSet<string> { "mig29_Fulcrum", "mig29smt_Fulcrum", "MY_MiG29K", "Su35S", "Aryx_F22E_StrikeRaptor", "JP_KRB67_A", "F16XL", "ADFX02_Morgan", "Su34_Fullback", "MY_Su34MP", "F4E_Phantom", "MY_F4J", "J16_StrikeFlanker", "KF21_Boramae" };

    private static readonly AccessTools.FieldRef<AeroPart, Transform> LiftNormal = AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");
    private static readonly AccessTools.FieldRef<HighLiftDevice, AeroPart> HighLiftPart = AccessTools.FieldRefAccess<HighLiftDevice, AeroPart>("aeroPart");
    private static readonly AccessTools.FieldRef<Turbojet, Vector3> Vectoring = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoring");
    private static readonly AccessTools.FieldRef<FuelTank, UnitPart> TankPart = AccessTools.FieldRefAccess<FuelTank, UnitPart>("part");
    private static readonly AccessTools.FieldRef<HighLiftDevice, float> HighLiftArea = AccessTools.FieldRefAccess<HighLiftDevice, float>("deployedArea");

    /// <summary>A share of an aircraft's weight or lift, and how far forward it acts near the camera and far from it, in metres.</summary>
    internal readonly struct Share
    {
        internal readonly float Amount;
        internal readonly float Near;
        internal readonly float Far;

        internal Share(float amount, float near, float far)
        {
            Amount = amount;
            Near = near;
            Far = far;
        }
    }

    /// <summary>Runs before the game first reads where the lift of a new aircraft acts.</summary>
    internal static void AfterAwake(Aircraft __instance)
    {
        if (!Plugin.LiftPartsInPlace.Value || __instance.definition == null || !Moved.Contains(__instance.definition.jsonKey)) return;
        foreach (AeroPart part in __instance.GetComponentsInChildren<AeroPart>(true))
        {
            if (!TryCentre(part, out Vector3 centre)) continue;
            // Below the old point, because flaps, slats and tailplanes turn that one.
            Transform point = new GameObject("lift").transform;
            point.SetParent(FarPoint(part), false);
            point.position = centre;
            LiftNormal(part) = point;
        }
    }

    /// <summary>
    /// One log line naming the aircraft that are steady near the camera and not far from it. Nozzles that turn can hold the nose
    /// down, as they do on the game's own KR-67, so aircraft that have them are named apart.
    /// </summary>
    internal static void Report(IEnumerable<AircraftDefinition> definitions)
    {
        int count = 0;
        List<string> unsteady = new List<string>(), held = new List<string>();
        foreach (AircraftDefinition definition in definitions)
        {
            var aircraft = definition.unitPrefab.GetComponent<Aircraft>();
            if (aircraft == null) continue;
            count++;
            if (Plugin.LiftPartsInPlace.Value && Moved.Contains(definition.jsonKey)) continue;
            Share[] lifts = Lifts(aircraft).ToArray(), empty = Weights(aircraft).ToArray();
            // Fuel moves the weight: the Su-34 is steady near the camera only with its tanks filled.
            float ahead = Mathf.Max(LostSteadiness(lifts, empty), LostSteadiness(lifts, empty.Concat(Fuel(aircraft)).ToArray()));
            if (ahead > Worrying) (TurnsNozzles(aircraft) ? held : unsteady).Add($"{definition.unitName} {ahead:0.00} m");
        }
        if (count == 0) return;
        Plugin.Log.LogInfo($"Lift far from the camera: {count} aircraft checked, "
            + (unsteady.Count == 0 ? "none becomes unsteady there" : "unsteady only there, with their lift ahead of their weight: " + string.Join(", ", unsteady))
            + (held.Count == 0 ? "" : "; held steady by nozzles that turn: " + string.Join(", ", held)));
    }

    private static bool TurnsNozzles(Aircraft aircraft) => aircraft.GetComponentsInChildren<Turbojet>(true).Any(engine => Vectoring(engine).x != 0f);

    /// <summary>
    /// How far the lift is ahead of the weight far from the camera, in metres. 0 if the aircraft is steady there, or if it is not
    /// steady near the camera either: then its author meant it to be so, and its controls cope.
    /// </summary>
    internal static float LostSteadiness(Share[] lifts, Share[] weights)
    {
        float near = Centre(lifts, s => s.Near) - Centre(weights, s => s.Near);
        float far = Centre(lifts, s => s.Far) - Centre(weights, s => s.Far);
        return near < 0f && far > 0f ? far : 0f;
    }

    private static float Centre(Share[] shares, Func<Share, float> place)
    {
        float all = shares.Sum(s => s.Amount);
        return all > 0f ? shares.Sum(s => s.Amount * place(s)) / all : 0f;
    }

    /// <summary>The lifting area as it is at take-off, with the high-lift devices out.</summary>
    private static IEnumerable<Share> Lifts(Aircraft aircraft)
    {
        ILookup<AeroPart, float> more = aircraft.GetComponentsInChildren<HighLiftDevice>(true).ToLookup(d => HighLiftPart(d), d => HighLiftArea(d));
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            if (part.WingArea <= 0f) continue;
            Transform far = FarPoint(part);
            // Fins stand upright and don't lift the aircraft. The offset from the point to the lift is the same in both cases.
            float level = Vector3.Dot(far.up, aircraft.transform.up);
            float offset = Forward(aircraft, far.TransformPoint(part.CenterOfLift)) - Forward(aircraft, far.position);
            yield return new Share((part.WingArea + more[part].Sum()) * level * level, Near(aircraft, part) + offset, Forward(aircraft, far.position) + offset);
        }
    }

    private static IEnumerable<Share> Weights(Aircraft aircraft)
    {
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
            yield return Weight(aircraft, part, part.mass);
    }

    /// <summary>Full tanks. Their fuel weighs on the part that holds them.</summary>
    private static IEnumerable<Share> Fuel(Aircraft aircraft)
    {
        foreach (FuelTank tank in aircraft.GetComponentsInChildren<FuelTank>(true))
        {
            // The game looks for a missing part in the same place.
            UnitPart holder = TankPart(tank) != null ? TankPart(tank) : tank.GetComponent<UnitPart>();
            if (holder is AeroPart part) yield return Weight(aircraft, part, tank.FuelCapacity);
        }
    }

    private static Share Weight(Aircraft aircraft, AeroPart part, float mass) =>
        new Share(mass, Near(aircraft, part), Forward(aircraft, (part.CenterOfMass != null ? part.CenterOfMass : part.transform).position));

    private static float Near(Aircraft aircraft, AeroPart part) => Forward(aircraft, TryCentre(part, out Vector3 centre) ? centre : part.transform.position);

    private static float Forward(Aircraft aircraft, Vector3 place) => Vector3.Dot(place - aircraft.transform.position, aircraft.transform.forward);

    private static Transform FarPoint(AeroPart part) => LiftNormal(part) != null ? LiftNormal(part) : part.transform;

    /// <summary>Where the game puts a part's lift near the camera: its marked centre of weight, or else the middle of its shape.</summary>
    private static bool TryCentre(AeroPart part, out Vector3 centre)
    {
        centre = default;
        if (part.CenterOfMass != null)
        {
            centre = part.CenterOfMass.position;
            return true;
        }
        Vector3[] middles = part.GetComponents<Collider>().Where(c => !c.isTrigger).Select(Middle).Where(m => m.HasValue).Select(m => m.Value).ToArray();
        if (middles.Length == 0) return false;
        foreach (Vector3 middle in middles) centre += middle / middles.Length;
        centre = part.transform.TransformPoint(centre);
        return true;
    }

    /// <summary>The middle of a collider, seen from its part. Works on prefabs too, where Collider.bounds is empty.</summary>
    private static Vector3? Middle(Collider collider) => collider switch
    {
        MeshCollider mesh when mesh.sharedMesh != null => mesh.sharedMesh.bounds.center,
        BoxCollider box => box.center,
        CapsuleCollider capsule => capsule.center,
        SphereCollider sphere => sphere.center,
        _ => null,
    };
}
