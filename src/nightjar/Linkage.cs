using System;
using System.Linq;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// Moves what is seen of one Nightjar: its doors follow the KR-67's, which the game opens and shuts, and its flaps and fins follow
/// the KR-67's control surfaces. Everything underneath, with its forces and joints, stays the KR-67's.
/// The idea of doors that follow the KR-67's comes from Boscali Summer's NightjarMechanism (see LICENSE-Boscali-Summer.txt).
///
/// The game copies this from the template. That only works for plain lists of Unity's own types, not for classes of a plugin.
/// </summary>
public sealed class Linkage : MonoBehaviour
{
    /// <summary>The hinges on one side of the KR-67: its aileron, its flap in three steps, and its tail.</summary>
    internal const int Aileron = 0, Flap = 1, FlapDown = 2, FlapUpper = 3, Tail = 4, Hinges = 5;

    /// <summary>What moves on one side here.</summary>
    internal const int Inner = 0, Outer = 1, Fin = 2, Surfaces = 3;

    /// <summary>A door that is open less than this counts as shut.</summary>
    private const float Shut = .02f;

    [SerializeField] private Detail detail;

    /// <summary>For each door the hinge that is seen, the KR-67's, that one's angle when shut, and how far both open in degrees.</summary>
    [SerializeField] private Transform[] doors = Array.Empty<Transform>(), sources = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] shut = Array.Empty<Quaternion>();
    [SerializeField] private float[] sourceTravel = Array.Empty<float>(), travel = Array.Empty<float>();

    /// <summary>What is behind each door, or nothing. It is hidden while the door is shut, because the hull is flatter than some weapons and the landing gear.</summary>
    [SerializeField] private Transform[] loads = Array.Empty<Transform>();

    /// <summary>The left side, then the right one.</summary>
    [SerializeField] private Transform[] hinges = Array.Empty<Transform>(), surfaces = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] rest = Array.Empty<Quaternion>();
    [SerializeField] private float[] most = Array.Empty<float>();

    private float[] open;
    private Transform[] hung;

    internal void SetDoors(Transform[] seen, Transform[] following, float[] theirTravel, float[] ourTravel, Transform[] behind)
    {
        doors = seen;
        sources = following;
        shut = following.Select(source => source.localRotation).ToArray();
        sourceTravel = theirTravel;
        travel = ourTravel;
        loads = behind;
    }

    internal void SetSurfaces(Detail level, Transform[] theirs, Transform[] ours, float[] limits)
    {
        detail = level;
        hinges = theirs;
        rest = theirs.Select(hinge => hinge.localRotation).ToArray();
        surfaces = ours;
        most = limits;
    }

    private void Awake()
    {
        open = Enumerable.Repeat(-1f, doors.Length).ToArray();
        hung = new Transform[doors.Length];
    }

    private void LateUpdate()
    {
        if (detail != null && detail.Far) return;
        for (int i = 0; i < doors.Length; i++) Follow(i);
        // Parts can be shot off. Without one of the tails, the rest stays as it is.
        if (hinges[Tail] == null || hinges[Hinges + Tail] == null) return;
        float left = Angle(Tail), right = Angle(Hinges + Tail);
        float fins = SurfaceRules.Fins(left, right);
        Steer(0, left, right, fins);
        Steer(1, right, left, fins);
    }

    private void Follow(int i)
    {
        if (sources[i] == null || doors[i] == null) return;
        float now = Mathf.Clamp01(Quaternion.Angle(shut[i], sources[i].localRotation) / sourceTravel[i]);
        Transform load = loads[i];
        if (load != null)
        {
            // Weapons come and go when the aircraft is rearmed.
            Transform last = load.childCount > 0 ? load.GetChild(load.childCount - 1) : null;
            if (last != hung[i] || now < Shut != open[i] < Shut)
                foreach (Renderer thing in load.GetComponentsInChildren<Renderer>(true)) thing.forceRenderingOff = now < Shut;
            hung[i] = last;
        }
        if (now == open[i]) return;
        open[i] = now;
        // The hinge's z lies along the door's line.
        doors[i].localRotation = Quaternion.AngleAxis(now * travel[i], Vector3.forward);
    }

    private void Steer(int side, float tail, float otherTail, float fins)
    {
        int from = side * Hinges, to = side * Surfaces;
        Turn(to + Fin, fins);
        if (hinges[from + Aileron] == null || hinges[from + Flap] == null) return;
        (float inner, float outer) = SurfaceRules.Flaps(Angle(from + Aileron), Angle(from + Flap) + Angle(from + FlapDown), Mathf.Abs(Angle(from + FlapUpper)), tail, otherTail);
        Turn(to + Inner, inner);
        Turn(to + Outer, outer);
    }

    /// <summary>The hinge's x lies along the surface's line.</summary>
    private void Turn(int surface, float angle)
    {
        if (surfaces[surface] != null) surfaces[surface].localRotation = Quaternion.AngleAxis(SurfaceRules.Limit(angle, most[surface]), Vector3.right);
    }

    /// <summary>How far one of the KR-67's hinges has turned about its x since it was at rest, in degrees.</summary>
    private float Angle(int hinge)
    {
        Quaternion turned = Quaternion.Inverse(rest[hinge]) * hinges[hinge].localRotation;
        float angle = 2f * Mathf.Atan2(turned.x, turned.w) * Mathf.Rad2Deg;
        return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
    }
}
