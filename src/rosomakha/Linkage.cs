using System;
using System.Linq;
using UnityEngine;

namespace Rosomakha;

/// <summary>
/// Moves what is seen of one Rosomakha with what the FS-20 does underneath: flaps, tails, nozzles, lift fans, tail wheels and canopy. It
/// also hides what is behind shut doors, and lights the left engine's flame like the right one's. The game copies this from the template,
/// which only works for plain lists of Unity's own types.
/// </summary>
public sealed class Linkage : MonoBehaviour
{
    /// <summary>On each side the FS-20's hinges, and what moves here. The tailplane and the canard have none on the FS-20.</summary>
    private const int Flap = 0, Aileron = 1, Rudder = 2, Tail = 3, Canard = 4, TheirSide = 3, OurSide = 5;

    /// <summary>A door that is open less than this many degrees counts as shut.</summary>
    private const float Shut = 1.5f;

    /// <summary>How far the FS-20 opens its airbrake, slats and fan doors, and folds its main legs, in degrees.</summary>
    private const float BrakeOpen = 55f, SlatOut = 25f, FansOpen = 90f, LegFolded = 90f;

    [SerializeField] private Detail detail;
    [SerializeField] private Transform root, thrust, brake, fanDoor, blades, canopyPart, canopyHinge, canopyFrame, canopy;

    [SerializeField] private Transform[] hinges = Array.Empty<Transform>(), surfaces = Array.Empty<Transform>(), slatHinges = Array.Empty<Transform>(), slats = Array.Empty<Transform>(),
        fanDoors = Array.Empty<Transform>(), fans = Array.Empty<Transform>(), firstJoints = Array.Empty<Transform>(), secondJoints = Array.Empty<Transform>(),
        legs = Array.Empty<Transform>(), tailWheels = Array.Empty<Transform>(), doors = Array.Empty<Transform>(), loads = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] rest = Array.Empty<Quaternion>();
    [SerializeField] private Quaternion brakeRest = Quaternion.identity;

    /// <summary>Whether an FS-20 hinge's own axis points the way that this plugin counts, 1 or -1, and how far each surface goes.</summary>
    [SerializeField] private float[] sense = Array.Empty<float>(), most = Array.Empty<float>();
    [SerializeField] private Vector3[] fanDoorAngles = Array.Empty<Vector3>();
    [SerializeField] private float slatAngle, tailWheelAngle;

    /// <summary>The right engine's flame and glowing ring, then the left one's.</summary>
    [SerializeField] private Renderer[] fire = Array.Empty<Renderer>();

    /// <summary>What goes with the canopy when the crew ejects.</summary>
    [SerializeField] private Renderer[] thrown = Array.Empty<Renderer>();

    private bool[] hidden;
    private int[] hung;
    private bool ejected;
    private float shownDown = -1f;

    internal void SetSurfaces(Detail level, Transform[] theirs, float[] senses, Transform[] ours, float[] limits)
    {
        detail = level;
        hinges = theirs;
        rest = theirs.Select(hinge => hinge.localRotation).ToArray();
        sense = senses;
        surfaces = ours;
        most = limits;
    }

    internal void SetSlats(Transform[] theirs, Transform[] ours, float angle)
    {
        slatHinges = theirs;
        slats = ours;
        slatAngle = angle;
    }

    internal void SetFans(Transform door, Transform turning, Transform[] opening, Vector3[] angles, Transform[] rotors)
    {
        fanDoor = door;
        blades = turning;
        fanDoors = opening;
        fanDoorAngles = angles;
        fans = rotors;
    }

    internal void SetNozzles(Transform aircraft, Transform push, Transform[] first, Transform[] second, Renderer[] burning)
    {
        root = aircraft;
        thrust = push;
        firstJoints = first;
        secondJoints = second;
        fire = burning;
    }

    internal void SetRest(Transform airbrake, Transform[] mainLegs, Transform[] wheels, float angle)
    {
        brake = airbrake;
        brakeRest = airbrake.localRotation;
        legs = mainLegs;
        tailWheels = wheels;
        tailWheelAngle = angle;
    }

    internal void SetCanopy(Transform part, Transform hinge, Transform frame, Transform ours, Renderer[] gone)
    {
        canopyPart = part;
        canopyHinge = hinge;
        canopyFrame = frame;
        canopy = ours;
        thrown = gone;
    }

    internal void SetDoors(Transform[] seen, Transform[] behind)
    {
        doors = seen;
        loads = behind;
    }

    private void Awake()
    {
        hidden = new bool[doors.Length];
        hung = Enumerable.Repeat(-1, doors.Length).ToArray();
    }

    private void LateUpdate()
    {
        Burn();
        if (detail != null && detail.Far) return;
        for (int i = 0; i < doors.Length; i++) Hide(i);
        // Parts can be shot off. What hangs on them then stays as it is.
        float open = brake != null ? Quaternion.Angle(brakeRest, brake.localRotation) / BrakeOpen : 0f;
        for (int side = 0; side < 2; side++)
        {
            int from = side * TheirSide, to = side * OurSide;
            if (hinges[from + Flap] != null)
            {
                float inner = Angle(from + Flap);
                (float tail, float canard) = SurfaceRules.Pitch(inner);
                Turn(to + Flap, inner, Vector3.right);
                Turn(to + Tail, tail, Vector3.right);
                Turn(to + Canard, canard, Vector3.right);
            }
            if (hinges[from + Aileron] != null) Turn(to + Aileron, Angle(from + Aileron), Vector3.right);
            if (hinges[from + Rudder] != null) Turn(to + Rudder, SurfaceRules.Rudder(Angle(from + Rudder), open, side == 1), Vector3.up);
            if (legs[side] != null && tailWheels[side] != null)
                tailWheels[side].localRotation = Quaternion.AngleAxis(tailWheelAngle * Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, legs[side].localRotation) / LegFolded), Vector3.right);
        }
        for (int i = 0; i < slats.Length; i++)
            if (slats[i] != null && slatHinges[i] != null) slats[i].localRotation = Quaternion.AngleAxis(slatAngle * Quaternion.Angle(Quaternion.identity, slatHinges[i].localRotation) / SlatOut, Vector3.right);
        Fans();
        Nozzles();
        Canopy();
    }

    private void Hide(int i)
    {
        if (doors[i] == null || loads[i] == null) return;
        bool hide = Quaternion.Angle(Quaternion.identity, doors[i].localRotation) < Shut;
        // Weapons come and go when the aircraft is rearmed.
        int now = loads[i].childCount;
        if (hide == hidden[i] && now == hung[i]) return;
        foreach (Renderer thing in loads[i].GetComponentsInChildren<Renderer>(true)) thing.forceRenderingOff = hide;
        hidden[i] = hide;
        hung[i] = now;
    }

    private void Turn(int surface, float angle, Vector3 axis)
    {
        if (surfaces[surface] != null) surfaces[surface].localRotation = Quaternion.AngleAxis(SurfaceRules.Limit(angle, most[surface]), axis);
    }

    /// <summary>How far one of the FS-20's hinges has turned about its x since it was at rest, in degrees.</summary>
    private float Angle(int hinge) => sense[hinge] * About(Quaternion.Inverse(rest[hinge]) * hinges[hinge].localRotation);

    private static float About(Quaternion turned)
    {
        float angle = 2f * Mathf.Atan2(turned.x, turned.w) * Mathf.Rad2Deg;
        return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
    }

    /// <summary>The doors above and below the fans open with the FS-20's, and the fans turn with its one fan, neighbours against each other.</summary>
    private void Fans()
    {
        if (fanDoor == null) return;
        float open = Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, fanDoor.localRotation) / FansOpen);
        for (int i = 0; i < fanDoors.Length; i++)
            if (fanDoors[i] != null) fanDoors[i].localRotation = Quaternion.Euler(fanDoorAngles[i] * open);
        if (open <= 0f || blades == null) return;
        float turned = blades.localEulerAngles.y;
        for (int i = 0; i < fans.Length; i++)
            if (fans[i] != null) fans[i].localRotation = Quaternion.AngleAxis((i & 1) == 0 ? turned : -turned, Vector3.up);
    }

    /// <summary>Both nozzles point where the game pushes.</summary>
    private void Nozzles()
    {
        if (thrust == null) return;
        Vector3 push = root.InverseTransformDirection(thrust.forward);
        float down = Mathf.Atan2(push.y, push.z) * Mathf.Rad2Deg;
        if (Mathf.Abs(down - shownDown) < .05f) return;
        shownDown = down;
        (float first, float second) = NozzleRules.Joints(down);
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 1 ? 1f : -1f;
            if (firstJoints[side] != null) firstJoints[side].localRotation = Quaternion.AngleAxis(first * sign, Vector3.forward);
            if (secondJoints[side] != null) secondJoints[side].localRotation = Quaternion.AngleAxis(second * sign, Vector3.right);
        }
    }

    /// <summary>The game lights the right engine. The left one does the same.</summary>
    private void Burn()
    {
        int half = fire.Length / 2;
        for (int i = 0; i < half; i++)
        {
            Renderer right = fire[i], left = fire[i + half];
            if (right == null || left == null) continue;
            left.enabled = right.enabled;
            if (!right.enabled) continue;
            left.sharedMaterial = right.sharedMaterial;
            left.transform.localScale = right.transform.localScale;
        }
    }

    /// <summary>The FS-20's canopy opens from its back, and this one from its front. An ejecting crew throws it off.</summary>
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
        canopy.localRotation = Quaternion.AngleAxis(-About(canopyHinge.localRotation), Vector3.right);
    }
}
