using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipDamage;

/// <summary>The game's own effects that this plugin uses. None of them deals damage.</summary>
internal enum Effect { Smoke, SmallFire, Fire, Debris, Fireball }

/// <summary>
/// Starts fires on one ship, and keeps their number and spacing in check. With the mod's own 15 effects a ship stays
/// below the 40 or more that a vanilla destroyer can show.
/// </summary>
internal sealed class ShipFires
{
    internal const int Most = 8;
    internal const float Apart = 7f;

    /// <summary>The vanilla ships to copy the effects from, and what the game calls them.</summary>
    private static readonly string[] Donors = { "Destroyer1", "Corvette1" };
    private static readonly Dictionary<Effect, string> Names = new Dictionary<Effect, string>
    {
        [Effect.Smoke] = "smoulder_small",
        [Effect.SmallFire] = "fire_small",
        [Effect.Fire] = "fire_med",
        [Effect.Debris] = "fragments_med",
        [Effect.Fireball] = "fireball_medium",
    };
    private static Dictionary<Effect, GameObject> prefabs;

    private readonly Unit ship;
    private readonly List<Transform> burning = new List<Transform>();

    internal ShipFires(Unit ship) => this.ship = ship;

    /// <summary>Starts lasting smoke or fire, unless the ship has enough of it or some is burning right there.</summary>
    internal GameObject TryStart(Effect effect, Vector3 place, UnitPart on)
    {
        burning.RemoveAll(fire => fire == null);
        if (!HasRoom(burning.Select(fire => fire.position), place)) return null;
        GameObject started = Burst(effect, place, on);
        if (started != null) burning.Add(started.transform);
        return started;
    }

    internal void PutOut(GameObject fire)
    {
        if (fire == null) return;
        burning.Remove(fire.transform);
        Object.Destroy(fire);
    }

    internal static bool HasRoom(IEnumerable<Vector3> fires, Vector3 place)
    {
        int count = 0;
        foreach (Vector3 fire in fires)
        {
            if (++count >= Most || (fire - place).sqrMagnitude < Apart * Apart) return false;
        }
        return true;
    }

    /// <summary>Plays an effect that ends on its own. It moves with the part it is on.</summary>
    internal GameObject Burst(Effect effect, Vector3 place, UnitPart on)
    {
        if (place.y <= Datum.LocalSeaY || !Prefabs.TryGetValue(effect, out GameObject prefab)) return null;
        GameObject started = Object.Instantiate(prefab, place, Quaternion.identity, on.transform);
        if (started.TryGetComponent(out DamageParticles particles)) ship.spawnedEffects.Add(particles);
        return started;
    }

    private static Dictionary<Effect, GameObject> Prefabs
    {
        get
        {
            if (prefabs != null) return prefabs;
            var byName = new Dictionary<string, GameObject>();
            foreach (string donor in Donors)
            {
                if (!Encyclopedia.Lookup.TryGetValue(donor, out UnitDefinition definition)) continue;
                foreach (UnitPart part in definition.unitPrefab.GetComponentsInChildren<UnitPart>(true))
                    foreach (DamageEffect effect in part.GetDamageEffects())
                        if (effect.prefab != null) byName[effect.prefab.name] = effect.prefab;
            }
            prefabs = Names.Where(name => byName.ContainsKey(name.Value)).ToDictionary(name => name.Key, name => byName[name.Value]);
            string missing = string.Join(", ", Names.Values.Where(name => !byName.ContainsKey(name)));
            if (missing != "") Plugin.Log?.LogWarning($"The game no longer has these ship effects: {missing}.");
            return prefabs;
        }
    }
}
