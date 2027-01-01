using System;
using System.Linq;
using UnityEngine;

namespace Lawin;

/// <summary>
/// Moves what is seen of one Lawin with what the T/A-30 does underneath: flaps, ailerons, tailplanes, rudder and canopy. It also hides
/// what is behind shut doors. The game copies this from the template, which only works for plain lists of Unity's own types.
/// </summary>
public sealed class Linkage : MonoBehaviour
{
    /// <summary>What there is on each side, left before right. Both halves of the one rudder move alike.</summary>
    private const int Flap = 0, Aileron = 1, Tail = 2, Rudder = 3, PerSide = 4;

    /// <summary>A door that is open less than this many degrees counts as shut.</summary>
    private const float Shut = 1.5f;

    /// <summary>How far the T/A-30 opens its airbrake and its front canopy, in degrees.</summary>
    private const float BrakeOpen = 55f, CanopyOpen = 70f;

    [SerializeField] private Detail detail;
    [SerializeField] private Transform brake, canopyPart, canopyHinge, canopyFrame, canopy;
    [SerializeField] private Transform[] hinges = Array.Empty<Transform>(), surfaces = Array.Empty<Transform>(), doors = Array.Empty<Transform>(), loads = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] rest = Array.Empty<Quaternion>();
    [SerializeField] private Quaternion brakeRest = Quaternion.identity;

    /// <summary>How far each surface goes at most.</summary>
    [SerializeField] private float[] most = Array.Empty<float>();
    [SerializeField] private float canopyAngle;

    /// <summary>What goes with the canopy when the crew ejects.</summary>
    [SerializeField] private Renderer[] thrown = Array.Empty<Renderer>();

    private bool[] hidden;
    private bool ejected;

    internal void SetSurfaces(Detail level, Transform airbrake, Transform[] theirs, Transform[] ours, float[] limits)
    {
        detail = level;
        brake = airbrake;
        brakeRest = airbrake.localRotation;
        hinges = theirs;
        rest = theirs.Select(hinge => hinge.localRotation).ToArray();
        surfaces = ours;
        most = limits;
    }

    internal void SetCanopy(Transform part, Transform hinge, Transform frame, Transform ours, float angle, Renderer[] gone)
    {
        canopyPart = part;
        canopyHinge = hinge;
        canopyFrame = frame;
        canopy = ours;
        canopyAngle = angle;
        thrown = gone;
    }

    internal void SetDoors(Transform[] seen, Transform[] behind)
    {
        doors = seen;
        loads = behind;
    }

    private void Awake() => hidden = new bool[doors.Length];

    private void LateUpdate()
    {
        if (detail != null && detail.Far) return;
        for (int i = 0; i < doors.Length; i++) Hide(i);
        float open = brake != null ? Mathf.Clamp01(Quaternion.Angle(brakeRest, brake.localRotation) / BrakeOpen) : 0f;
        for (int side = 0; side < 2; side++)
        {
            int at = side * PerSide;
            Turn(at + Flap, SurfaceRules.Flap(Angle(at + Flap)), Vector3.right);
            Turn(at + Aileron, SurfaceRules.Aileron(Angle(at + Aileron), open), Vector3.right);
            Turn(at + Tail, SurfaceRules.Tail(Angle(at + Tail)), Vector3.right);
            Turn(at + Rudder, Angle(at + Rudder), Vector3.up);
        }
        Canopy();
    }

    private void Hide(int i)
    {
        if (doors[i] == null || loads[i] == null) return;
        bool hide = Quaternion.Angle(Quaternion.identity, doors[i].localRotation) < Shut;
        if (hide == hidden[i]) return;
        foreach (Renderer thing in loads[i].GetComponentsInChildren<Renderer>(true)) thing.forceRenderingOff = hide;
        hidden[i] = hide;
    }

    /// <summary>Parts can be shot off. What hangs on them then stays as it is.</summary>
    private void Turn(int surface, float angle, Vector3 axis)
    {
        if (surfaces[surface] != null && hinges[surface] != null) surfaces[surface].localRotation = Quaternion.AngleAxis(SurfaceRules.Limit(angle, most[surface]), axis);
    }

    /// <summary>How far one of the T/A-30's hinges has turned about its x since it was at rest, in degrees.</summary>
    private float Angle(int hinge)
    {
        if (hinges[hinge] == null) return 0f;
        Quaternion turned = Quaternion.Inverse(rest[hinge]) * hinges[hinge].localRotation;
        float angle = 2f * Mathf.Atan2(turned.x, turned.w) * Mathf.Rad2Deg;
        return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
    }

    /// <summary>The T/A-30's two canopies open to the side, and this one lifts at its front. An ejecting crew throws it off.</summary>
    private void Canopy()
    {
        if (ejected || canopy == null) return;
        // Near the camera the game takes the aircraft's parts apart, so the frame is compared with the part that carries it.
        if (canopyFrame == null || !canopyFrame.IsChildOf(canopyPart))
        {
            ejected = true;
            foreach (Renderer thing in thrown)
                if (thing != null) thing.forceRenderingOff = true;
            return;
        }
        canopy.localRotation = Quaternion.AngleAxis(-canopyAngle * Quaternion.Angle(Quaternion.identity, canopyHinge.localRotation) / CanopyOpen, Vector3.right);
    }
}
