using System;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The look of one wing: our own skin in place of the Huntsman's. While the wing is spread, our flaps and slats hang on the Huntsman's
/// and move with them. For a sweep they first come to rest, then the whole wing turns. The wing tips are clear of the hull, so they go on
/// steering while it is swept. Only the look changes: parts, colliders and lift stay the Huntsman's.
/// </summary>
public sealed class SwingWing : MonoBehaviour
{
    // Of the right wing when fully swept, in degrees; model/joint.py has the same in radians.
    internal const float Sweep = 21.4642f;
    private const float Lean = .4870f;

    [SerializeField] private UnitPart[] parts;
    [SerializeField] private Renderer[] ordinary, inside;
    [SerializeField] private SkinnedMeshRenderer[] skin, lining, afar;
    [SerializeField] private Transform[] pivots;
    [SerializeField] private Quaternion[] pivotRest;
    // What hangs on a flap or a part of the Huntsman's and has to go along with the wing: where it is on its own holder, and where on the
    // wing's pivot. These are plain lists because Unity copies no lists of a plugin's own classes to a new aircraft.
    [SerializeField] private Transform[] riders, riderPivots;
    [SerializeField] private Vector3[] riderRest, riderOnPivot;
    [SerializeField] private Quaternion[] riderRestTurn, riderTurnOnPivot, riderPivotRest;
    [SerializeField] private bool[] riderSteers;
    [SerializeField] private float side;
    // NOWT turns the wing on the HUD's damage diagram and finds these by their names, as in the game's own swing wing: the part that
    // carries the wing, the hinge, whose forward is the axis, and how far the wing has turned about it.
    [SerializeField] private UnitPart part;
    [SerializeField] private Transform anchor;
    private float currentAngle;

    /// <summary>How far the wing is swept, in degrees.</summary>
    internal float Angle => currentAngle;

    private float shown;
    private bool broken;

    /// <summary>Something that goes along with the wing, and the pivot that carries it.</summary>
    internal readonly struct Rider
    {
        internal readonly Transform What, Pivot;
        /// <summary>It goes on moving with its own flap while the wing is swept.</summary>
        internal readonly bool Steers;

        internal Rider(Transform what, Transform pivot, bool steers)
        {
            What = what;
            Pivot = pivot;
            Steers = steers;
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
    /// <param name="root">The part that carries the whole wing.</param>
    /// <param name="hinge">A point on the axis of the sweep, facing along it.</param>
    /// <param name="turning">The points about which the pieces of the wing turn, one on each part that carries some.</param>
    internal void Set(UnitPart[] wing, UnitPart root, Transform hinge, Looks looks, Transform[] turning, Rider[] along, bool left)
    {
        parts = wing;
        part = root;
        anchor = hinge;
        ordinary = looks.Ordinary;
        inside = looks.Inside;
        skin = looks.Skin;
        lining = looks.Lining;
        afar = looks.Afar;
        pivots = turning;
        pivotRest = Array.ConvertAll(turning, pivot => pivot.localRotation);
        riders = Array.ConvertAll(along, rider => rider.What);
        riderPivots = Array.ConvertAll(along, rider => rider.Pivot);
        riderRest = Array.ConvertAll(riders, rider => rider.localPosition);
        riderRestTurn = Array.ConvertAll(riders, rider => rider.localRotation);
        riderOnPivot = Array.ConvertAll(along, rider => rider.Pivot.InverseTransformPoint(rider.What.position));
        riderTurnOnPivot = Array.ConvertAll(along, rider => Quaternion.Inverse(rider.Pivot.rotation) * rider.What.rotation);
        riderPivotRest = Array.ConvertAll(riderPivots, pivot => pivot.localRotation);
        riderSteers = Array.ConvertAll(along, rider => rider.Steers);
        side = left ? -1f : 1f;
        Draw();
    }

    // Copies of the aircraft don't get everything that Draw changes.
    private void Awake() => Draw();

    /// <param name="far">How far the sweep is, 0 to 1.</param>
    internal void Show(float far)
    {
        // A wing that has lost something shows what is left of the Huntsman's own.
        bool lost = Array.Exists(parts, piece => piece == null || piece.IsDetached());
        if (lost) far = 0f;
        if (far == shown && lost == broken)
        {
            // Steering goes on with the wings swept, so what hangs on a flap is put in its place in every frame.
            if (far > 0f) Follow(WingRules.Held(far));
            return;
        }
        bool redraw = lost != broken || far > 0f != shown > 0f;
        shown = far;
        broken = lost;
        if (redraw) Draw();

        float turn = WingRules.Turn(far);
        currentAngle = Sweep * turn;
        Quaternion turned = Quaternion.Euler(Lean * turn, 0f, 0f) * Quaternion.Euler(0f, Sweep * turn * side, 0f);
        for (int i = 0; i < pivots.Length; i++)
            if (pivots[i] != null) pivots[i].localRotation = pivotRest[i] * turned;
        Bend(skin, turn);
        Bend(lining, turn);
        Bend(afar, turn);
        if (far > 0f) Follow(WingRules.Held(far));
        else Return();
    }

    /// <param name="held">0 where its own flap has it, 1 where the wing has it.</param>
    private void Follow(float held)
    {
        for (int i = 0; i < riders.Length; i++)
        {
            Transform rider = riders[i], pivot = riderPivots[i];
            if (rider == null || pivot == null) continue;
            Transform own = rider.parent;
            if (riderSteers[i])
            {
                // Where its flap has it, turned about the pivot as far as the wing has turned.
                Quaternion sweep = pivot.rotation * Quaternion.Inverse(pivot.parent.rotation * riderPivotRest[i]);
                rider.SetPositionAndRotation(pivot.position + sweep * (own.TransformPoint(riderRest[i]) - pivot.position), sweep * (own.rotation * riderRestTurn[i]));
                continue;
            }
            rider.SetPositionAndRotation(Vector3.Lerp(own.TransformPoint(riderRest[i]), pivot.TransformPoint(riderOnPivot[i]), held),
                Quaternion.Slerp(own.rotation * riderRestTurn[i], pivot.rotation * riderTurnOnPivot[i], held));
        }
    }

    private void Return()
    {
        for (int i = 0; i < riders.Length; i++)
        {
            if (riders[i] == null) continue;
            riders[i].localPosition = riderRest[i];
            riders[i].localRotation = riderRestTurn[i];
        }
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
        {
            if (piece == null) continue;
            // Both, because the Huntsman's plugin sets forceRenderingOff on some of these too, whenever its bays open or close.
            piece.enabled = shown <= 0f;
            piece.forceRenderingOff = shown > 0f;
        }
        foreach (SkinnedMeshRenderer piece in skin)
            if (piece != null) piece.enabled = !broken;
        foreach (SkinnedMeshRenderer[] pieces in new[] { lining, afar })
            foreach (SkinnedMeshRenderer piece in pieces)
                if (piece != null) piece.enabled = shown > 0f;
    }
}
