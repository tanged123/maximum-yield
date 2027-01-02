using System;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// Says which parts of a drone on a rack fold, for the arm that takes drones back aboard. Drone Orders looks for a component of this name
/// with these two fields, which the FQ-102 Hydra's mod also has. So neither may be renamed.
/// </summary>
internal sealed class MountedPose : MonoBehaviour
{
    [SerializeField] private Transform pose;
    [SerializeField] private Transform[] unfold = Array.Empty<Transform>();

    internal void Set(Transform look, Transform[] wings)
    {
        pose = look;
        unfold = wings;
    }
}

/// <summary>The Q-4D's wheels don't quite fit into the slimmer hull, so they are out of sight while they are up.</summary>
internal sealed class HiddenGear : MonoBehaviour
{
    [SerializeField] private Aircraft aircraft;
    [SerializeField] private MeshRenderer[] gear = Array.Empty<MeshRenderer>();

    private bool shown = true;

    internal void Set(Aircraft its, MeshRenderer[] pieces)
    {
        aircraft = its;
        gear = pieces;
    }

    private void LateUpdate()
    {
        bool down = aircraft.gearState != LandingGear.GearState.LockedRetracted;
        if (down == shown) return;
        shown = down;
        foreach (MeshRenderer piece in gear)
            if (piece != null) piece.enabled = down;
    }
}
