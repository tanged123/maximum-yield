using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// Near the camera each part of an aircraft is a body of its own, and its lift acts at the centre of its shape. Far from it the
/// game joins the parts and lets the same lift act at the part's "lift normal", a transform its author placed. On the MiG-29s
/// those of the inner wings are 1.4 m too far forward and those of the tail 0.7 m too close, so far from the camera the jet
/// flips onto its back at take-off speed with its controls fully against it. This moves the points to the centres of the
/// shapes. How much lift there is, and all flying near the camera, stay the same.
/// </summary>
internal static class PartLift
{
    private const int Shown = 5;

    /// <summary>The jets this is done for, by their keys in the game.</summary>
    internal static readonly HashSet<string> Moved = new HashSet<string> { "mig29_Fulcrum", "mig29smt_Fulcrum" };

    private static readonly AccessTools.FieldRef<AeroPart, Transform> LiftNormal = AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");

    /// <summary>Lift that acts at one place near the camera and at another far from it, in metres forward of the aircraft's middle.</summary>
    internal readonly struct Lift
    {
        internal readonly float Area;
        internal readonly float Near;
        internal readonly float Far;

        internal Lift(float area, float near, float far)
        {
            Area = area;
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

    /// <summary>One log line naming the aircraft whose lift moves forward most when they are far from the camera.</summary>
    internal static void Report(IEnumerable<AircraftDefinition> definitions)
    {
        var shifts = definitions
            .Where(d => !(Plugin.LiftPartsInPlace.Value && Moved.Contains(d.jsonKey)))
            .Select(d => (Name: d.unitName, Shift: Shift(Lifts(d.unitPrefab.GetComponent<Aircraft>()))))
            .OrderByDescending(s => s.Shift).ToArray();
        if (shifts.Length == 0) return;
        Plugin.Log.LogInfo($"Lift far from the camera: {shifts.Length} aircraft checked, furthest forward of where it is nearby: "
            + string.Join(", ", shifts.Take(Shown).Select(s => $"{s.Name} {s.Shift:0.00} m")));
    }

    /// <summary>How far forward the lift of the whole aircraft moves when the game joins its parts, in metres.</summary>
    internal static float Shift(IEnumerable<Lift> lifts)
    {
        float area = 0f, sum = 0f;
        foreach (Lift lift in lifts)
        {
            area += lift.Area;
            sum += lift.Area * (lift.Far - lift.Near);
        }
        return area > 0f ? sum / area : 0f;
    }

    private static IEnumerable<Lift> Lifts(Aircraft aircraft)
    {
        if (aircraft == null) yield break;
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            if (part.WingArea <= 0f || !TryCentre(part, out Vector3 near)) continue;
            Transform far = FarPoint(part);
            // Fins stand upright and don't lift the aircraft.
            float level = Vector3.Dot(far.up, aircraft.transform.up);
            yield return new Lift(part.WingArea * level * level, Forward(near), Forward(far.position));
        }

        float Forward(Vector3 place) => aircraft.transform.InverseTransformPoint(place).z;
    }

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
