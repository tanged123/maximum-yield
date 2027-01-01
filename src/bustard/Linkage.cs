using System;
using UnityEngine;

namespace Bustard;

/// <summary>
/// Moves what is seen of one Bustard with the CI-22's own scripts: the double flaps and ailerons, spoilers, rudders, elevator, the lift
/// blowers in the wings and the side doors. Only looks. The game copies this from the template, which only works for plain lists of
/// Unity's own types. The left side always comes before the right one.
/// </summary>
public sealed class Linkage : MonoBehaviour
{
    /// <summary>The order of the surfaces of one side.</summary>
    private const int FlapFore = 0, FlapAft = 1, OuterFore = 2, OuterAft = 3, Spoiler = 4, RudderFore = 5, RudderAft = 6, OfSide = 7;
    /// <summary>The blowers stand up once the flaps are this far out, and turn this fast with full throttle (degrees a second).</summary>
    private const float BlowersFrom = .15f, BlowerSpeed = 2900f;
    /// <summary>How far a side door slides back for a gun (m).</summary>
    private const float DoorSlides = 1.05f, DoorStandsOff = .09f;

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Detail detail;
    [SerializeField] private Transform[] ailerons = Array.Empty<Transform>(), flaps = Array.Empty<Transform>(), rudders = Array.Empty<Transform>();
    [SerializeField] private Transform elevator, ourElevator;
    /// <summary>1 where a rudder of the CI-22 turns about a line that points up, -1 where it points down.</summary>
    [SerializeField] private float[] rudderSense = Array.Empty<float>();
    [SerializeField] private Transform[] surfaces = Array.Empty<Transform>();
    [SerializeField] private float[] most = Array.Empty<float>();
    [SerializeField] private float mostElevator;
    [SerializeField] private Transform[] blowers = Array.Empty<Transform>();
    [SerializeField] private Renderer[] standing = Array.Empty<Renderer>(), folded = Array.Empty<Renderer>();
    [SerializeField] private Transform[] doors = Array.Empty<Transform>(), guns = Array.Empty<Transform>();

    private readonly Quaternion[] aileronRest = new Quaternion[2], flapRest = new Quaternion[2], rudderRest = new Quaternion[2];
    private Quaternion elevatorRest;
    private bool? blowing;
    private float turned, blowerSpeed;

    internal void SetTheirs(Aircraft on, Detail level, Transform[] aileronHinges, Transform[] flapHinges, Transform[] rudderHinges, Transform elevatorHinge, float[] sense)
    {
        aircraft = on;
        detail = level;
        ailerons = aileronHinges;
        flaps = flapHinges;
        rudders = rudderHinges;
        elevator = elevatorHinge;
        rudderSense = sense;
    }

    internal void SetSurfaces(Transform[] ours, float[] furthest, Transform tail, float furthestTail)
    {
        surfaces = ours;
        most = furthest;
        ourElevator = tail;
        mostElevator = furthestTail;
    }

    internal void SetBlowers(Transform[] turning, Renderer[] up, Renderer[] down)
    {
        blowers = turning;
        standing = up;
        folded = down;
    }

    internal void SetDoors(Transform[] sideDoors, Transform[] behind)
    {
        doors = sideDoors;
        guns = behind;
    }

    private void Awake()
    {
        for (int side = 0; side < 2; side++)
        {
            aileronRest[side] = ailerons[side].localRotation;
            flapRest[side] = flaps[side].localRotation;
            rudderRest[side] = rudders[side].localRotation;
        }
        elevatorRest = elevator.localRotation;
        // The first look decides, but the template shows both sets of blades.
        Blow(false);
    }

    private void LateUpdate()
    {
        if (detail != null && detail.Far) return;
        // Parts can be shot off. What hangs on them then stays as it is.
        float outBy = 0f;
        for (int side = 0; side < 2; side++)
        {
            float flap = flaps[side] != null ? SurfaceRules.Out(Angle(flapRest[side], flaps[side])) : 0f;
            outBy = Mathf.Max(outBy, flap);
            (float fore, float aft) = SurfaceRules.Flap(flap, most[FlapFore], most[FlapAft]);
            Turn(side, FlapFore, fore, Vector3.right);
            Turn(side, FlapAft, aft, Vector3.right);
            if (ailerons[side] != null)
            {
                float aileron = Angle(aileronRest[side], ailerons[side]);
                (fore, aft) = SurfaceRules.Outer(aileron, flap, most[OuterFore], most[OuterAft]);
                Turn(side, OuterFore, fore, Vector3.right);
                Turn(side, OuterAft, aft, Vector3.right);
                Turn(side, Spoiler, SurfaceRules.Spoiler(aileron, most[Spoiler]), Vector3.right);
            }
            if (rudders[side] != null)
            {
                (fore, aft) = SurfaceRules.Rudder(Angle(rudderRest[side], rudders[side]) * rudderSense[side], most[RudderFore], most[RudderAft]);
                Turn(side, RudderFore, fore, Vector3.up);
                Turn(side, RudderAft, aft, Vector3.up);
            }
            Slide(side);
        }
        if (elevator != null && ourElevator != null)
            ourElevator.localRotation = Quaternion.AngleAxis(SurfaceRules.Limit(Angle(elevatorRest, elevator), mostElevator), Vector3.right);
        Blow(outBy > BlowersFrom && !aircraft.disabled);
    }

    private void Turn(int side, int surface, float angle, Vector3 axis)
    {
        Transform hinge = surfaces[side * OfSide + surface];
        if (hinge != null) hinge.localRotation = Quaternion.AngleAxis(angle, axis);
    }

    /// <summary>The door is open while a gun stands behind it.</summary>
    private void Slide(int side)
    {
        if (doors[side] == null || guns[side] == null) return;
        doors[side].localPosition = guns[side].childCount > 0 ? new Vector3(side == 0 ? -DoorStandsOff : DoorStandsOff, 0f, -DoorSlides) : Vector3.zero;
    }

    /// <summary>Folded, the blowers' blades lie along the wing. For slow flight they stand out and turn with the throttle, those of one wing against each other.</summary>
    private void Blow(bool on)
    {
        if (blowing != on)
        {
            blowing = on;
            foreach (Renderer blade in standing)
                if (blade != null) blade.forceRenderingOff = !on;
            foreach (Renderer blade in folded)
                if (blade != null) blade.forceRenderingOff = on;
        }
        if (!on)
        {
            blowerSpeed = 0f;
            return;
        }
        blowerSpeed = SurfaceRules.Blowers(blowerSpeed, aircraft.Ignition, aircraft.GetInputs().throttle, aircraft.speed, Time.deltaTime);
        turned = Mathf.Repeat(turned + blowerSpeed * BlowerSpeed * Time.deltaTime, 360f);
        // The hub and the blades of each blower follow each other in the list.
        for (int i = 0; i < blowers.Length; i++)
            if (blowers[i] != null) blowers[i].localRotation = Quaternion.AngleAxis((i / 2 & 1) == 0 ? turned : -turned, Vector3.forward);
    }

    /// <summary>How far something has turned about its x since it was at rest, in degrees.</summary>
    private static float Angle(Quaternion rest, Transform thing)
    {
        Quaternion turn = Quaternion.Inverse(rest) * thing.localRotation;
        float angle = 2f * Mathf.Atan2(turn.x, turn.w) * Mathf.Rad2Deg;
        return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
    }
}
