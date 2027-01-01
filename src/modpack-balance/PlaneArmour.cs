using System;
using System.Linq;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Armour of jets whose mods made them far tougher than their neighbours (`armour` in their record). Each part keeps its
    /// place between weak and strong: all are scaled until their average is the number in the record. Hit points stay.
    /// </summary>
    internal static class PlaneArmour
    {
        /// <summary>Safe to repeat. Returns how many aircraft changed.</summary>
        internal static int Apply(Encyclopedia book)
        {
            int changed = 0;
            foreach (AircraftDefinition aircraft in book.aircraft.Where(aircraft => aircraft?.jsonKey != null && aircraft.unitPrefab != null))
            {
                if (!UnitTables.PlaneArmour.TryGetValue(aircraft.jsonKey, out Vector2 wanted)) continue;
                if (Scale(aircraft.unitPrefab.GetComponentsInChildren<UnitPart>(true).Select(part => part.GetArmorProperties()).ToArray(), wanted)) changed++;
            }
            return changed;
        }

        /// <param name="parts">One entry per part, as the unit report counts them.</param>
        /// <param name="wanted">The average against piercing and against blast hits.</param>
        internal static bool Scale(ArmorProperties[] parts, Vector2 wanted)
        {
            parts = parts.Where(part => part != null).ToArray();
            if (parts.Length == 0) return false;
            float pierce = parts.Average(part => part.pierceArmor), blast = parts.Average(part => part.blastArmor);
            // Only ever weaker, so a new version of the mod that settles this itself is left alone.
            float lessPierce = pierce > wanted.x + 0.5f ? wanted.x / pierce : 1f, lessBlast = blast > wanted.y + 0.5f ? wanted.y / blast : 1f;
            if (lessPierce == 1f && lessBlast == 1f) return false;
            foreach (ArmorProperties part in parts.Distinct())
            {
                part.pierceArmor *= lessPierce;
                part.blastArmor *= lessBlast;
            }
            return true;
        }
    }
}
