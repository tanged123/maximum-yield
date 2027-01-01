using System.Collections.Generic;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>The kinds of unit that have voices of their own.</summary>
    internal enum Pool { Pilot, Ground, Ship }

    /// <summary>Finds somebody in the battle who could say a line, so that a voice always belongs to a living unit.</summary>
    internal static class Speakers
    {
        private const int Most = 8;

        /// <summary>How far from the listener a speaker may be, in metres. Ships are few, and their radios strong.</summary>
        public static float Range(Pool pool) => pool == Pool.Ship ? 60000f : pool == Pool.Ground ? 15000f : 30000f;

        private static readonly List<Unit> found = new List<Unit>(Most);

        public static Pool? PoolOf(Unit unit)
        {
            if (unit is Aircraft) return Pool.Pilot;
            if (unit is GroundVehicle) return Pool.Ground;
            if (unit is Ship) return Pool.Ship;
            return null;
        }

        /// <summary>
        /// The nearest living units that fit, in no order, so that it isn't always the same one who speaks. Players are left
        /// out: nobody puts words in their mouths. So are aces, who have their own voices, and drones.
        /// </summary>
        public static List<Unit> Near(Vector3 point, Pool pool, FactionHQ listener, bool enemy, float range, Unit not = null)
        {
            found.Clear();
            float worst = range * range;
            if (pool == Pool.Pilot)
                foreach (Aircraft aircraft in UnitRegistry.allAircraft) Consider(aircraft, point, pool, listener, enemy, not, ref worst);
            else
                foreach (Unit unit in UnitRegistry.allUnits) Consider(unit, point, pool, listener, enemy, not, ref worst);
            for (int i = found.Count - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (found[i], found[other]) = (found[other], found[i]);
            }
            return found;
        }

        /// <summary>Whether a unit can say that nothing is going on: no enemy that it would worry about is near.</summary>
        public static bool AtPeace(Unit unit)
        {
            float range = unit is Aircraft ? 25000f : unit is Ship ? 30000f : 10000f;
            foreach (Unit other in UnitRegistry.allUnits)
                if (other != null && !other.disabled && other.NetworkHQ != null && other.NetworkHQ != unit.NetworkHQ && (other is Aircraft || PoolOf(other) == PoolOf(unit))
                    && (other.transform.position - unit.transform.position).sqrMagnitude < range * range) return false;
            return true;
        }

        private static void Consider(Unit unit, Vector3 point, Pool pool, FactionHQ listener, bool enemy, Unit not, ref float worst)
        {
            if (unit == null || unit == not || unit.disabled || PoolOf(unit) != pool) return;
            FactionHQ side = unit.NetworkHQ;
            if (side == null || side == listener == enemy) return;
            float distance = (unit.transform.position - point).sqrMagnitude;
            if (distance >= worst) return;
            if (unit is Aircraft aircraft && (aircraft.Player != null || aircraft.radarAlt < 15f)) return;
            if (Uncrewed.Is(unit.definition) || AceWatch.IsAce(unit)) return;
            if (found.Count == Most) found.RemoveAt(Most - 1);
            int at = found.Count;
            while (at > 0 && (found[at - 1].transform.position - point).sqrMagnitude > distance) at--;
            found.Insert(at, unit);
            if (found.Count == Most) worst = (found[Most - 1].transform.position - point).sqrMagnitude;
        }
    }
}
