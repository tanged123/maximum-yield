using System;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The look of one wing. While it is spread the Huntsman's own surfaces are drawn, with everything that moves on them. During a sweep
/// our copies take their place. Only the look changes: parts, colliders and lift stay the Huntsman's.
/// </summary>
public sealed class SwingWing : MonoBehaviour
{
    // Of the right wing when fully swept, in degrees; model/joint.py has the same in radians.
    private const float Sweep = 21.4642f, Lean = .4870f;

    [SerializeField] private UnitPart[] parts;
    [SerializeField] private Renderer[] ordinary;
    [SerializeField] private SkinnedMeshRenderer[] swept;
    [SerializeField] private Transform[] pivots;
    [SerializeField] private Quaternion[] pivotRest;
    [SerializeField] private Rider[] riders;
    [SerializeField] private float side;

    private float shown;

    /// <summary>A lamp or marker of the Huntsman's that has to go along with the wing.</summary>
    [Serializable]
    internal sealed class Rider
    {
        [SerializeField] private Transform what, pivot;
        [SerializeField] private Vector3 rest, onPivot;
        [SerializeField] private Quaternion restTurn, turnOnPivot;

        internal Rider(Transform rider, Transform on)
        {
            what = rider;
            pivot = on;
            rest = rider.localPosition;
            restTurn = rider.localRotation;
            onPivot = on.InverseTransformPoint(rider.position);
            turnOnPivot = Quaternion.Inverse(on.rotation) * rider.rotation;
        }

        internal void Follow()
        {
            if (what != null && pivot != null) what.SetPositionAndRotation(pivot.TransformPoint(onPivot), pivot.rotation * turnOnPivot);
        }

        internal void Return()
        {
            if (what == null) return;
            what.localPosition = rest;
            what.localRotation = restTurn;
        }
    }

    /// <param name="wing">Every part of the aircraft that belongs to this wing.</param>
    /// <param name="spread">What is drawn while it is spread.</param>
    /// <param name="sweeping">What is drawn during a sweep.</param>
    /// <param name="turning">The points about which the pieces of the wing turn, one on each part that carries some.</param>
    internal void Set(UnitPart[] wing, Renderer[] spread, SkinnedMeshRenderer[] sweeping, Transform[] turning, Rider[] along, bool left)
    {
        parts = wing;
        ordinary = spread;
        swept = sweeping;
        pivots = turning;
        pivotRest = Array.ConvertAll(turning, pivot => pivot.localRotation);
        riders = along;
        side = left ? -1f : 1f;
        foreach (SkinnedMeshRenderer piece in sweeping) piece.enabled = false;
    }

    /// <param name="far">How far the sweep is, 0 to 1.</param>
    internal void Show(float far)
    {
        // A wing that has lost something shows what is left of the Huntsman's own.
        if (far > 0f && Array.Exists(parts, part => part == null || part.IsDetached())) far = 0f;
        if (far == shown) return;
        if (far == 0f || shown == 0f) Swap(far > 0f);
        shown = far;
        float turn = WingRules.Turn(far);
        Quaternion turned = Quaternion.Euler(Lean * turn, 0f, 0f) * Quaternion.Euler(0f, Sweep * turn * side, 0f);
        for (int i = 0; i < pivots.Length; i++)
            if (pivots[i] != null) pivots[i].localRotation = pivotRest[i] * turned;
        foreach (SkinnedMeshRenderer piece in swept)
            if (piece != null && piece.sharedMesh.blendShapeCount > 0) piece.SetBlendShapeWeight(0, far * 100f);
        foreach (Rider rider in riders)
            if (far > 0f) rider.Follow();
            else rider.Return();
    }

    private void Swap(bool sweeping)
    {
        foreach (Renderer piece in ordinary)
            if (piece != null) piece.forceRenderingOff = sweeping;
        foreach (SkinnedMeshRenderer piece in swept)
            if (piece != null) piece.enabled = sweeping;
    }
}
