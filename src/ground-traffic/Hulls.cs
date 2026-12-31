using System.Collections.Generic;
using UnityEngine;

namespace GroundTraffic;

/// <summary>Finds the solid shapes of aircraft and other units, and switches collisions between them.</summary>
internal static class Hulls
{
    /// <summary>Fills the set with an aircraft's shapes. Parts that move on their own are no longer below it in the scene.</summary>
    internal static void Find(Unit unit, HashSet<Collider> body)
    {
        body.Clear();
        body.UnionWith(unit.GetComponentsInChildren<Collider>());
        if (unit is Aircraft { simplePhysics: true }) return;
        foreach (UnitPart part in unit.partLookup)
            if (part != null && !part.IsDetached()) body.UnionWith(part.GetComponentsInChildren<Collider>());
    }

    internal static void Ignore(IEnumerable<Collider> some, IReadOnlyCollection<Collider> others, bool ignore)
    {
        foreach (Collider one in some)
        {
            if (!IsSolid(one)) continue;
            foreach (Collider other in others)
                if (IsSolid(other)) Physics.IgnoreCollision(other, one, ignore);
        }
    }

    private static bool IsSolid(Collider collider) =>
        collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy;
}
