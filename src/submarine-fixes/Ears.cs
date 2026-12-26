using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// Passive sonar for a mission's submarine. The pack's crews only attack ships that their side already tracks, and a
/// submerged boat has its radar down. So without other forces nearby, it would let every ship pass.
/// </summary>
internal sealed class Ears : MonoBehaviour
{
    /// <summary>In metres. A crew fires torpedoes from 9.5 km, so it has some time to turn towards a ship.</summary>
    internal const float Range = 12000f;

    private const float Interval = 3f;

    private Unit boat;
    private float next;

    private void Awake()
    {
        boat = GetComponent<Unit>();
        next = Time.time + Random.value * Interval;
    }

    private void Update()
    {
        if (Time.time < next) return;
        next = Time.time + Interval;
        FactionHQ side = boat.NetworkHQ;
        if (boat.disabled || side == null || !NetworkManagerNuclearOption.i.Server.Active) return;

        foreach (FactionHQ other in FactionRegistry.GetAllHQs())
            if (other != null && other != side)
                Report(side, other.factionUnits);
    }

    private void Report(FactionHQ side, IReadOnlyList<PersistentID> units)
    {
        // An index, because reporting a unit could change the list.
        for (int i = 0; i < units.Count; i++)
            if (units[i].TryGetUnit(out Unit unit) && unit is Ship && !unit.disabled
                && FastMath.InRange(unit.GlobalPosition(), boat.GlobalPosition(), Range))
                side.CmdUpdateTrackingInfo(unit.persistentID);
    }
}
