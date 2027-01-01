using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>
/// Moves what is seen of one Sparrowhawk with what the VT-7 does underneath: flaps, tails, the gun under the nose and the camera ball.
/// It also hides what is behind shut doors. The game copies this from the template, which only works for plain lists of Unity's own types.
/// </summary>
public sealed class Linkage : MonoBehaviour
{
    /// <summary>The VT-7's hinges: flap, aileron and tail on the left, then on the right, then the rudder.</summary>
    internal const int Flap = 0, Aileron = 1, Tail = 2, Side = 3, Rudder = 6, Hinges = 7;

    /// <summary>What moves here, in the same order, without a rudder.</summary>
    internal const int Surfaces = 6;

    /// <summary>A door that is open less than this many degrees counts as shut.</summary>
    private const float Shut = 1.5f;

    private const float GunSearch = .5f, BallRate = 90f, BallLimit = 110f;

    private static readonly AccessTools.FieldRef<Gun, Transform[]> Muzzles = AccessTools.FieldRefAccess<Gun, Transform[]>("muzzles");
    private static readonly AccessTools.FieldRef<Gun, Transform> SpinOf = AccessTools.FieldRefAccess<Gun, Transform>("spinTransform");

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Detail detail;

    [SerializeField] private Transform[] hinges = Array.Empty<Transform>(), surfaces = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] rest = Array.Empty<Quaternion>();

    /// <summary>Whether a VT-7 hinge's own axis points the way that this plugin counts, 1 or -1.</summary>
    [SerializeField] private float[] sense = Array.Empty<float>(), most = Array.Empty<float>();

    /// <summary>For each bay and wheel well one of its doors, that one's angle when shut, and what is behind it.</summary>
    [SerializeField] private Transform[] doors = Array.Empty<Transform>(), loads = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] shut = Array.Empty<Quaternion>();

    /// <summary>The main legs that pull in while they fold; see Undercarriage.</summary>
    [SerializeField] private Transform[] legs = Array.Empty<Transform>(), struts = Array.Empty<Transform>(), feet = Array.Empty<Transform>();
    [SerializeField] private Vector3[] feetOut = Array.Empty<Vector3>(), feetIn = Array.Empty<Vector3>();
    [SerializeField] private float legFold, legPulled;

    [SerializeField] private Transform gunStation, yoke, cradle, barrels, muzzle, ball;

    private bool[] hidden, pulled;
    private int[] hung;
    private Gun gun;
    private Transform spin;
    private float nextSearch, ballYaw;

    internal void SetSurfaces(Aircraft on, Detail level, Transform[] theirs, float[] senses, Transform[] ours, float[] limits)
    {
        aircraft = on;
        detail = level;
        hinges = theirs;
        rest = theirs.Select(hinge => hinge.localRotation).ToArray();
        sense = senses;
        surfaces = ours;
        most = limits;
    }

    internal void SetDoors(Transform[] seen, Quaternion[] closed, Transform[] behind)
    {
        doors = seen;
        shut = closed;
        loads = behind;
    }

    /// <param name="degrees">How far the legs turn until they are folded.</param>
    /// <param name="share">What is left of their length then.</param>
    internal void SetLegs(Undercarriage.Leg[] main, float degrees, float share)
    {
        legs = main.Select(leg => leg.Hinge).ToArray();
        struts = main.Select(leg => leg.Strut).ToArray();
        feet = main.Select(leg => leg.Foot).ToArray();
        feetOut = main.Select(leg => leg.Out).ToArray();
        feetIn = main.Select(leg => leg.In).ToArray();
        legFold = degrees;
        legPulled = share;
    }

    internal void SetGun(Transform station, Transform yaw, Transform pitch, Transform turning, Transform tip, Transform camera)
    {
        gunStation = station;
        yoke = yaw;
        cradle = pitch;
        barrels = turning;
        muzzle = tip;
        ball = camera;
    }

    private void Awake()
    {
        hidden = new bool[doors.Length];
        pulled = new bool[legs.Length];
        hung = Enumerable.Repeat(-1, doors.Length).ToArray();
    }

    private void LateUpdate()
    {
        for (int i = 0; i < legs.Length; i++) Pull(i);
        if (detail != null && detail.Far) return;
        for (int i = 0; i < doors.Length; i++) Hide(i);
        // Parts can be shot off. What hangs on them then stays as it is.
        float rudder = hinges[Rudder] != null ? Angle(Rudder) : 0f;
        for (int side = 0; side < 2; side++)
        {
            int from = side * Side;
            if (hinges[from + Flap] != null && hinges[from + Aileron] != null)
            {
                (float inner, float outer) = SurfaceRules.Flaps(Angle(from + Flap), Angle(from + Aileron));
                Turn(from + Flap, inner);
                Turn(from + Aileron, outer);
            }
            if (hinges[from + Tail] != null) Turn(from + Tail, SurfaceRules.Tail(Angle(from + Tail), rudder, side == 1));
        }
        Aim();
        Look();
    }

    /// <summary>Pulls a leg in as far as it is folded. While it stands, its foot is the spring's.</summary>
    private void Pull(int i)
    {
        if (legs[i] == null || struts[i] == null || feet[i] == null) return;
        float folded = Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, legs[i].localRotation) / legFold);
        bool now = folded > .001f;
        if (!now && !pulled[i]) return;
        pulled[i] = now;
        struts[i].localScale = new Vector3(1f, 1f, 1f - (1f - legPulled) * folded);
        feet[i].localPosition = Vector3.Lerp(feetOut[i], feetIn[i], folded);
    }

    private void Hide(int i)
    {
        if (doors[i] == null || loads[i] == null) return;
        bool hide = Quaternion.Angle(shut[i], doors[i].localRotation) < Shut;
        // Weapons come and go when the aircraft is rearmed.
        int now = loads[i].childCount;
        if (hide == hidden[i] && now == hung[i]) return;
        foreach (Renderer thing in loads[i].GetComponentsInChildren<Renderer>(true)) thing.forceRenderingOff = hide;
        hidden[i] = hide;
        hung[i] = now;
    }

    /// <summary>The surface's x lies along its line.</summary>
    private void Turn(int surface, float angle)
    {
        if (surfaces[surface] != null) surfaces[surface].localRotation = Quaternion.AngleAxis(SurfaceRules.Limit(angle, most[surface]), Vector3.right);
    }

    /// <summary>How far one of the VT-7's hinges has turned about its x since it was at rest, in degrees.</summary>
    private float Angle(int hinge)
    {
        Quaternion turned = Quaternion.Inverse(rest[hinge]) * hinges[hinge].localRotation;
        float angle = 2f * Mathf.Atan2(turned.x, turned.w) * Mathf.Rad2Deg;
        return sense[hinge] * (angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle);
    }

    /// <summary>The game's own 20 mm turret does the shooting. It isn't seen, and the gun of the model points where it does.</summary>
    private void Aim()
    {
        if (gunStation == null || yoke == null || cradle == null) return;
        if (gun == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + GunSearch;
            gun = gunStation.GetComponentInChildren<Gun>(true);
            if (gun == null) return;
            foreach (MeshRenderer theirs in gunStation.GetComponentsInChildren<MeshRenderer>(true)) theirs.enabled = false;
            spin = SpinOf(gun);
            // Its flash and its rounds leave where the barrels end here.
            foreach (Transform tip in Muzzles(gun))
                if (tip != null) tip.localPosition = gun.transform.InverseTransformVector(gun.transform.forward * Vector3.Distance(cradle.position, muzzle.position));
        }
        Vector3 aim = yoke.parent.InverseTransformDirection(gun.transform.forward);
        yoke.localRotation = Quaternion.AngleAxis(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, Vector3.up);
        cradle.localRotation = Quaternion.AngleAxis(-Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg, Vector3.right);
        if (barrels != null && spin != null) barrels.localRotation = Quaternion.AngleAxis(spin.localEulerAngles.z, Vector3.forward);
    }

    /// <summary>The camera ball turns towards the first target that is marked.</summary>
    private void Look()
    {
        if (ball == null || aircraft.weaponManager == null) return;
        var targets = aircraft.weaponManager.GetTargetList();
        float wanted = 0f;
        if (targets != null && targets.Count > 0 && targets[0] != null)
        {
            Vector3 there = ball.parent.InverseTransformPoint(targets[0].transform.position);
            wanted = Mathf.Clamp(Mathf.Atan2(there.x, there.z) * Mathf.Rad2Deg, -BallLimit, BallLimit);
        }
        ballYaw = Mathf.MoveTowards(ballYaw, wanted, BallRate * Time.deltaTime);
        ball.localRotation = Quaternion.AngleAxis(ballYaw, Vector3.up);
    }
}
