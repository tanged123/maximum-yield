using UnityEngine;

namespace TankPack;

/// <summary>For a vehicle both sides use: puts on the paint of the side it belongs to.</summary>
internal sealed class SidePaint : MonoBehaviour
{
    // Public, because Unity only copies such fields into a new vehicle.
    public Material Boscali, Primeva;

    private Unit unit;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        unit.onInitialize += Wear;
    }

    private void Wear()
    {
        unit.onInitialize -= Wear;
        if (unit.NetworkHQ == null || unit.NetworkHQ.faction.factionName != "Primeva") return;
        foreach (MeshRenderer renderer in GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.sharedMaterial == Boscali) renderer.sharedMaterial = Primeva;
    }
}
