using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShipDamage;

/// <summary>A compartment smokes once it is half gone, and burns and throws out debris when it is destroyed.</summary>
internal static class CompartmentFires
{
    private const float SmokesBelow = 50f;

    internal static void Watch(List<Compartment> compartments, ShipFires fires)
    {
        foreach (Compartment compartment in compartments)
        {
            Action react = BattleDamage.Safely(new Watcher(compartment, fires).AfterDamage);
            compartment.Part.onApplyDamage += _ => react();
        }
    }

    private sealed class Watcher
    {
        private readonly Compartment compartment;
        private readonly ShipFires fires;
        private bool smoking, burning;
        private GameObject smoke;

        internal Watcher(Compartment compartment, ShipFires fires)
        {
            this.compartment = compartment;
            this.fires = fires;
        }

        internal void AfterDamage()
        {
            if (burning || compartment.Part.hitPoints > SmokesBelow || !Settings.LocalFires) return;
            if (compartment.Destroyed)
            {
                burning = true;
                fires.PutOut(smoke);
                Vector3 place = PlaceForFire();
                if (fires.TryStart(Effect.SmallFire, place, compartment.Part)) fires.Burst(Effect.Debris, place, compartment.Part);
            }
            else if (!smoking)
            {
                smoking = true;
                smoke = fires.TryStart(Effect.Smoke, PlaceForFire(), compartment.Part);
            }
        }

        private Vector3 PlaceForFire()
        {
            Transform part = compartment.Part.transform;
            return part.TransformPoint(
                Compartment.DeckEdge(compartment.HalfSize, part.localPosition.x, UnityEngine.Random.Range(-1f, 1f)));
        }
    }
}
