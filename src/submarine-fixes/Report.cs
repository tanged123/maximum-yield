using UnityEngine;

namespace SubmarineFixes;

/// <summary>Writes in the log every five minutes what a crew is doing, so that a quiet boat can be told from a stuck one.</summary>
internal sealed class Report : MonoBehaviour
{
    private const float Every = 300f;

    private float next;

    private void Awake() => next = Time.time + Every;

    /// <summary>Whether it's time for another line. If so, the next one is five minutes away.</summary>
    internal bool IsDue(float now)
    {
        if (now < next) return false;
        next = now + Every;
        return true;
    }

    /// <summary>The distance to the closest enemy ship that the side knows of, or infinity.</summary>
    internal static float NearestShip(FactionHQ side, Vector3 position)
    {
        float nearest = float.PositiveInfinity;
        if (side == null || side.trackingDatabase == null) return nearest;
        foreach (TrackingInfo seen in side.trackingDatabase.Values)
            if (seen != null && seen.TryGetUnit(out Unit unit) && unit is Ship && !unit.disabled && unit.NetworkHQ != null && unit.NetworkHQ != side)
                nearest = Mathf.Min(nearest, Vector3.Distance(position, seen.GetPosition().ToLocalPosition()));
        return nearest;
    }

    internal static string Line(string boat, string state, float deckDepth, float speed, float nearestShip)
    {
        string depth = deckDepth > 0f ? $"deck {deckDepth:0} m down" : "on the surface";
        string ship = float.IsPositiveInfinity(nearestShip) ? "no enemy ship known" : $"nearest known enemy ship {nearestShip / 1000f:0.0} km away";
        return $"{boat}: {state}, {depth}, {speed:0} m/s, {ship}";
    }
}
