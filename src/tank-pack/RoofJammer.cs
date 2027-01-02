using System.Collections.Generic;
using UnityEngine;

namespace TankPack;

/// <summary>
/// A jammer on a ground vehicle. The game's own pod draws its power from an aircraft, so it can't work here. This one picks a target,
/// turns to it, and disturbs it the way the pod does: radar missiles on their way first, then the nearest radar. One at a time.
/// </summary>
internal sealed class RoofJammer : MonoBehaviour
{
    private const float Turning = 60f, Tilting = 30f, Lowest = -5f, Highest = 50f;
    /// <summary>Seconds between two pulses, as the game's pod, and between two looks for a target.</summary>
    private const float Pulse = .2f, Look = 1.5f;
    /// <summary>A pulse at point blank. A radar forgets a fifth of its disturbance in the time between two.</summary>
    private const float Strength = .2f;
    /// <summary>How far it sees to missiles, as a share of its range.</summary>
    private const float MissileShare = .4f;
    /// <summary>It turns first. Within this many degrees it works.</summary>
    private const float Aimed = 20f;

    // Public, because Unity only copies such fields into a new vehicle.
    public Transform Table, Panels;
    public float Range;

    private Unit unit, target;
    private float nextLook, nextPulse;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        // Several jammers don't all look in the same frame.
        nextLook = Time.timeSinceLevelLoad + Random.value * Look;
    }

    private void Update()
    {
        if (unit.disabled) { enabled = false; return; }
        if (unit.NetworkHQ == null) return;
        float now = Time.timeSinceLevelLoad;
        if (now >= nextLook)
        {
            nextLook = now + Look;
            target = Choose();
        }
        if (target == null || target.disabled) return;
        bool aimed = Turn(target.transform.position - Panels.position);
        if (!aimed || !unit.IsServer || now < nextPulse) return;
        nextPulse = now + Pulse;
        float amount = Strength * Power(Vector3.Distance(target.transform.position, Panels.position), Range);
        if (amount > 0f) target.Jam(new Unit.JamEventArgs { jamAmount = amount, jammingUnit = unit });
    }

    /// <summary>Full up to half the range, then less and less.</summary>
    internal static float Power(float distance, float range) => Mathf.Clamp01(2f - 2f * distance / range);

    private Unit Choose()
    {
        Unit best = null;
        float least = float.MaxValue;
        foreach (KeyValuePair<PersistentID, TrackingInfo> known in unit.NetworkHQ.trackingDatabase)
        {
            if (!known.Value.TryGetUnit(out Unit other) || other == null || other.disabled || other.NetworkHQ == null || other.NetworkHQ == unit.NetworkHQ) continue;
            bool missile = other is Missile shot && IsRadarGuided(shot);
            if (!missile && !other.HasRadarEmission()) continue;
            float distance = Vector3.Distance(other.transform.position, Panels.position);
            if (distance > Range * (missile ? MissileShare : 1f)) continue;
            // Any missile goes before any radar.
            float rank = missile ? distance - Range : distance;
            if (rank >= least || !unit.NetworkHQ.IsTargetBeingTracked(other) || !Sees(other)) continue;
            least = rank;
            best = other;
        }
        return best;
    }

    private static bool IsRadarGuided(Missile missile) => missile.GetSeekerType() is "ARH" or "SARH";

    private bool Sees(Unit other)
    {
        Transform at = other.radar != null ? other.radar.GetScanPoint() : other.transform;
        return !Physics.Linecast(Panels.position, at.position, PhysicsLayers.StaticsMask);
    }

    private bool Turn(Vector3 toward)
    {
        Vector3 way = Table.parent.InverseTransformDirection(toward);
        float turn = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        float tilt = Mathf.Clamp(Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, Lowest, Highest);
        Table.localRotation = Quaternion.RotateTowards(Table.localRotation, Quaternion.Euler(0f, turn, 0f), Turning * Time.deltaTime);
        Panels.localRotation = Quaternion.RotateTowards(Panels.localRotation, Quaternion.Euler(-tilt, 0f, 0f), Tilting * Time.deltaTime);
        return Quaternion.Angle(Table.localRotation, Quaternion.Euler(0f, turn, 0f)) < Aimed;
    }
}
