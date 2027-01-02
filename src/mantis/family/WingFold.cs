using System;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// Turns the outer wings about their hinges. On the carrier version they fold up while it stands on a ship, and on the air-launched one they
/// follow the Q-4D's own wings, which unfold after release. Only what one sees moves: in the air the game flies with wings of its own.
/// </summary>
internal sealed class WingFold : MonoBehaviour
{
    private const float Seconds = 6f;

    /// <summary>The hinges stand straight when the wings are spread. Unity copies these to every new aircraft, so they are plain lists.</summary>
    [SerializeField] private Transform[] hinges = Array.Empty<Transform>();
    [SerializeField] private Quaternion[] folded = Array.Empty<Quaternion>();

    /// <summary>Pieces that have to stay where the game put them, such as the ailerons, and the hinge that each goes round with.</summary>
    [SerializeField] private Transform[] riders = Array.Empty<Transform>();
    [SerializeField] private int[] riderHinge = Array.Empty<int>();
    [SerializeField] private Vector3[] riderAt = Array.Empty<Vector3>();
    [SerializeField] private Quaternion[] riderTurn = Array.Empty<Quaternion>();

    /// <summary>The solid wings, which would be in the way of others on deck.</summary>
    [SerializeField] private Collider[] solid = Array.Empty<Collider>();

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private FoldingWing follows;

    private static readonly HarmonyLib.AccessTools.FieldRef<FoldingWing, float> Progress = HarmonyLib.AccessTools.FieldRefAccess<FoldingWing, float>("progress");

    private float spread = 1f, shown = -1f, nextLook;
    private bool onShip, began;

    /// <summary>How much a carrier has folded them on their way in or out, and in which frame it said so.</summary>
    private float held;
    private int heldIn = -1;

    internal void Set(Aircraft its, Transform[] hinge, Quaternion[] fold, FoldingWing like = null)
    {
        aircraft = its;
        hinges = hinge;
        folded = fold;
        follows = like;
    }

    internal void Carry((Transform Piece, int Hinge)[] pieces, Collider[] wings)
    {
        riders = Array.ConvertAll(pieces, one => one.Piece);
        riderHinge = Array.ConvertAll(pieces, one => one.Hinge);
        riderAt = Array.ConvertAll(riders, one => one.localPosition);
        riderTurn = Array.ConvertAll(riders, one => one.localRotation);
        solid = wings;
    }

    /// <summary>For a carrier that takes the drone through a hatch. Palisade Fixes sends this by name in every frame: 1 is folded, 0 is spread.</summary>
    private void HoldWings(float share)
    {
        held = share;
        heldIn = Time.frameCount;
    }

    private void LateUpdate()
    {
        if (follows != null) spread = Mathf.Min(Progress(follows), Time.frameCount - heldIn <= 1 ? 1f - held : 1f);
        else if (aircraft != null)
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 1f;
                onShip = aircraft.radarAlt < 20f && aircraft.speed < 30f && OnShip();
            }
            bool stands = onShip && FoldRules.Stands(aircraft.speed, aircraft.GetInputs().throttle, spread < 1f);
            spread = began ? Mathf.MoveTowards(spread, stands ? 0f : 1f, Time.deltaTime / Seconds) : stands ? 0f : 1f;
            began = true;
        }
        if (spread == shown) return;
        Show(spread);
    }

    private void Show(float share)
    {
        if ((share < 1f) != (shown < 1f && shown >= 0f))
            foreach (Collider wing in solid)
                if (wing != null) wing.enabled = share >= 1f;
        shown = share;
        float eased = Mathf.SmoothStep(0f, 1f, share);
        for (int i = 0; i < hinges.Length; i++) hinges[i].localRotation = Quaternion.Slerp(folded[i], Quaternion.identity, eased);
        for (int i = 0; i < riders.Length; i++)
        {
            Transform rider = riders[i], hinge = hinges[riderHinge[i]];
            if (rider == null) continue;
            Quaternion turn = hinge.rotation * Quaternion.Inverse(hinge.parent.rotation);
            Vector3 at = rider.parent.TransformPoint(riderAt[i]);
            rider.SetPositionAndRotation(hinge.position + turn * (at - hinge.position), turn * (rider.parent.rotation * riderTurn[i]));
        }
    }

    /// <summary>What it stands on. The aircraft itself is in the way of the look down, so this passes its own parts.</summary>
    private bool OnShip()
    {
        foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<Ship>() != null) return true;
        return false;
    }
}
