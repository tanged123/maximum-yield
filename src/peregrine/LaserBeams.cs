using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// Runs the two lasers of one FR-88 the way the other superplanes' lasers run. Both together draw the power of one, and only a dead
/// aircraft leaves them without: the game's own laser grows weak within seconds as the capacitor empties. It also lets them burn
/// vehicles that stand still, which the game's laser spares.
/// </summary>
public sealed class LaserBeams : MonoBehaviour
{
    /// <summary>What the Medusa's laser and the other superplanes' draw while they burn (kW).</summary>
    private const float Power = 120f;
    /// <summary>The game dims a beam by the air's density at the last place it hit, and shows none before the first hit.</summary>
    private const float LeastBrightness = .2f;
    /// <summary>The share of its fire damage that the game's laser deals each time.</summary>
    private const float Share = .2f;

    private static readonly AccessTools.FieldRef<Laser, Renderer> Beam = AccessTools.FieldRefAccess<Laser, Renderer>("beamRenderer");
    private static readonly AccessTools.FieldRef<Laser, Transform> Struck = AccessTools.FieldRefAccess<Laser, Transform>("hitTransform");
    private static readonly AccessTools.FieldRef<Laser, float> Brightness = AccessTools.FieldRefAccess<Laser, float>("atmoAttenuation");

    private Laser[] lasers;
    private float sinceBurn;

    private void Awake()
    {
        lasers = GetComponentsInChildren<Laser>(true);
        Lasers.TakeReach(lasers);
    }

    private void FixedUpdate()
    {
        foreach (Laser laser in lasers) Brightness(laser) = Mathf.Max(Brightness(laser), LeastBrightness);
        if (!lasers.Any(laser => Beam(laser).enabled)) return;
        Unit owner = lasers[0].attachedUnit;
        if (owner == null) return;
        PowerSupply supply = owner.GetPowerSupply();
        if (supply != null) supply.DrawPower(Power);

        sinceBurn += Time.fixedDeltaTime;
        if (sinceBurn < Lasers.Tick) return;
        sinceBurn = 0f;
        if (!owner.IsServer) return;
        foreach (Laser laser in lasers)
            if (Beam(laser).enabled) BurnParked(laser, owner);
    }

    private static void BurnParked(Laser laser, Unit owner)
    {
        Transform struck = Struck(laser);
        if (struck == null || !struck.TryGetComponent(out IDamageable part)) return;
        // The game's laser burns everything else itself.
        if (!(part.GetUnit() is GroundVehicle vehicle) || vehicle.disabled || vehicle.rb == null || !vehicle.rb.isKinematic || vehicle.IsSlung()) return;
        float strength = laser.GetTheoreticalEffectiveness(struck.position.ToGlobalPosition(), false);
        part.TakeDamage(0f, 0f, 1f, Lasers.Damage * strength * Share, 0f, owner.persistentID);
    }
}
