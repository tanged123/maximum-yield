using UnityEngine;

namespace Peregrine;

/// <summary>
/// Tells the HUD how far the wings are swept, the way the game's own swing wings do. NOWT finds the wings themselves by the names of
/// <see cref="rotators"/> and of the fields in SwingWing that say what turns, where and how far, and turns them on its damage diagram.
/// </summary>
public sealed class SweepGauge : MonoBehaviour, IWingAngleGauge
{
    [SerializeField] private SwingWing[] rotators;

    internal void Set(SwingWing[] wings) => rotators = wings;

    /// <summary>In degrees. A wing that is lost or damaged stays spread, so the other one counts.</summary>
    public float GetWingAngle()
    {
        float angle = 0f;
        foreach (SwingWing wing in rotators)
            if (wing != null) angle = Mathf.Max(angle, wing.Angle);
        return angle;
    }

    public float GetLowerAngleLimit() => 0f;

    public float GetUpperAngleLimit() => SwingWing.Sweep;
}
