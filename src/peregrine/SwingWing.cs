using System;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The look of one wing: our own skin in place of the Huntsman's. While the wing is spread, our flaps and slats hang on the Huntsman's
/// and move with them. For a sweep they first come to rest, then the whole wing turns. Only the look changes: parts, colliders and lift
/// stay the Huntsman's.
/// </summary>
public sealed class SwingWing : MonoBehaviour
{
    // Of the right wing when fully swept, in degrees; model/joint.py has the same in radians.
    private const float Sweep = 21.4642f, Lean = .4870f;

    [SerializeField] private UnitPart[] parts;
    [SerializeField] private Renderer[] ordinary, inside;
    [SerializeField] private SkinnedMeshRenderer[] skin, lining, afar;
    [SerializeField] private Transform[] pivots;
    [SerializeField] private Quaternion[] pivotRest;
    [SerializeField] private Rider[] riders;
    [SerializeField] private float side;

    private float shown;
    private bool broken;

    /// <summary>Something that hangs on a flap or a part of the Huntsman's, and has to go along with the wing.</summary>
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

        /// <param name="held">0 where its own flap has it, 1 where the wing has it.</param>
        internal void Follow(float held)
        {
            if (what == null || pivot == null) return;
            Transform own = what.parent;
            what.SetPositionAndRotation(Vector3.Lerp(own.TransformPoint(rest), pivot.TransformPoint(onPivot), held),
                Quaternion.Slerp(own.rotation * restTurn, pivot.rotation * turnOnPivot, held));
        }

        internal void Return()
        {
            if (what == null) return;
            what.localPosition = rest;
            what.localRotation = restTurn;
        }
    }

    /// <summary>What is drawn of a wing, and when.</summary>
    internal struct Looks
    {
        /// <summary>The Huntsman's skin: only when the wing has lost something.</summary>
        internal Renderer[] Ordinary;
        /// <summary>What else the Huntsman has there, and its simpler shapes for the distance: whenever the wing is spread.</summary>
        internal Renderer[] Inside;
        /// <summary>Our skin: always.</summary>
        internal SkinnedMeshRenderer[] Skin;
        /// <summary>Our lining, and our skin again for the distance: while the wing moves or is swept.</summary>
        internal SkinnedMeshRenderer[] Lining, Afar;
    }

    /// <param name="wing">Every part of the aircraft that belongs to this wing.</param>
    /// <param name="turning">The points about which the pieces of the wing turn, one on each part that carries some.</param>
    internal void Set(UnitPart[] wing, Looks looks, Transform[] turning, Rider[] along, bool left)
    {
        parts = wing;
        ordinary = looks.Ordinary;
        inside = looks.Inside;
        skin = looks.Skin;
        lining = looks.Lining;
        afar = looks.Afar;
        pivots = turning;
        pivotRest = Array.ConvertAll(turning, pivot => pivot.localRotation);
        riders = along;
        side = left ? -1f : 1f;
        Draw();
    }

    // Copies of the aircraft don't get everything that Draw changes.
    private void Awake() => Draw();

    /// <param name="far">How far the sweep is, 0 to 1.</param>
    internal void Show(float far)
    {
        // A wing that has lost something shows what is left of the Huntsman's own.
        bool lost = Array.Exists(parts, part => part == null || part.IsDetached());
        if (lost) far = 0f;
        // While the flaps come to rest, they still move.
        if (far == shown && lost == broken && (far == 0f || far >= WingRules.FlapsUntil)) return;
        bool redraw = lost != broken || far > 0f != shown > 0f;
        shown = far;
        broken = lost;
        if (redraw) Draw();

        float turn = WingRules.Turn(far);
        Quaternion turned = Quaternion.Euler(Lean * turn, 0f, 0f) * Quaternion.Euler(0f, Sweep * turn * side, 0f);
        for (int i = 0; i < pivots.Length; i++)
            if (pivots[i] != null) pivots[i].localRotation = pivotRest[i] * turned;
        Bend(skin, turn);
        Bend(lining, turn);
        Bend(afar, turn);
        float held = WingRules.Held(far);
        foreach (Rider rider in riders)
            if (far > 0f) rider.Follow(held);
            else rider.Return();
    }

    private static void Bend(SkinnedMeshRenderer[] pieces, float turn)
    {
        foreach (SkinnedMeshRenderer piece in pieces)
            if (piece != null && piece.sharedMesh.blendShapeCount > 0) piece.SetBlendShapeWeight(0, turn * 100f);
    }

    private void Draw()
    {
        foreach (Renderer piece in ordinary)
        {
            if (piece == null) continue;
            piece.enabled = broken;
            piece.forceRenderingOff = !broken;
        }
        foreach (Renderer piece in inside)
            if (piece != null) piece.forceRenderingOff = shown > 0f;
        foreach (SkinnedMeshRenderer piece in skin)
            if (piece != null) piece.enabled = !broken;
        foreach (SkinnedMeshRenderer[] pieces in new[] { lining, afar })
            foreach (SkinnedMeshRenderer piece in pieces)
                if (piece != null) piece.enabled = shown > 0f;
    }
}
