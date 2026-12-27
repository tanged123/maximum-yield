using System.Linq;
using UnityEngine;

namespace Peregrine;

/// <summary>Brings the micromissiles, which come and go with the loadout, together with the launchers, which belong to the aircraft.</summary>
public sealed class MicroRack : MonoBehaviour
{
    /// <summary>Right, then left.</summary>
    [SerializeField] private MicroBay[] bays;

    internal SalvoRules Salvo { get; } = new SalvoRules();

    internal void Set(MicroBay[] both) => bays = both;

    internal void Load(MountedMissile[] missiles)
    {
        for (int side = 0; side < bays.Length; side++)
            if (bays[side] != null) bays[side].Load(missiles.Where((_, i) => i % 2 == side).ToArray());
    }

    internal void Fired(MountedMissile missile)
    {
        int side = Micromissiles.Sides.IndexOf(missile.name[0]);
        if (side >= 0 && bays[side] != null) bays[side].Fired();
    }
}
