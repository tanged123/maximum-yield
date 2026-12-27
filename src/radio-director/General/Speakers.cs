using System.Collections.Generic;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>The kinds of unit that have voices of their own.</summary>
    internal enum Pool { Pilot, Ground, Ship }

    /// <summary>Finds somebody in the battle who could say a line, so that a voice always belongs to a living unit.</summary>
    internal static class Speakers
    {
        /// <summary>How far from the listener a speaker may be, in metres. Ships are few, and their radios strong.</summary>
        private static float Range(Pool pool, bool enemy) => pool == Pool.Ship ? 80000f : pool == Pool.Ground ? 25000f : enemy ? 40000f : 50000f;

        private static readonly List<Unit> found = new List<Unit>(4);

        public static Pool? PoolOf(Unit unit)
        {
            if (unit is Aircraft) return Pool.Pilot;
            if (unit is GroundVehicle) return Pool.Ground;
            if (unit is Ship) return Pool.Ship;
            return null;
        }

        /// <summary>
        /// One of the four nearest living units that fit, at random, so that it isn't always the same one who
        /// speaks. Players are left out: nobody puts words in their mouths. So are aces, who have their own voices.
        /// </summary>
        public static Unit Near(Vector3 point, Pool pool, FactionHQ listener, bool enemy, Unit not = null)
        {
            found.Clear();
            float range = Range(pool, enemy), worst = range * range;
            if (pool == Pool.Pilot)
                foreach (Aircraft aircraft in UnitRegistry.allAircraft) Consider(aircraft, point, pool, listener, enemy, not, ref worst);
            else
                foreach (Unit unit in UnitRegistry.allUnits) Consider(unit, point, pool, listener, enemy, not, ref worst);
            return found.Count == 0 ? null : found[Random.Range(0, found.Count)];
        }

        private static void Consider(Unit unit, Vector3 point, Pool pool, FactionHQ listener, bool enemy, Unit not, ref float worst)
        {
            if (unit == null || unit == not || unit.disabled || PoolOf(unit) != pool) return;
            FactionHQ side = unit.NetworkHQ;
            if (side == null || side == listener == enemy) return;
            float distance = (unit.transform.position - point).sqrMagnitude;
            if (distance >= worst) return;
            if (unit is Aircraft aircraft && (aircraft.Player != null || aircraft.radarAlt < 15f || Uncrewed(aircraft))) return;
            if (AceWatch.IsAce(unit)) return;
            if (found.Count == 4) found.RemoveAt(3);
            int at = found.Count;
            while (at > 0 && (found[at - 1].transform.position - point).sqrMagnitude > distance) at--;
            found.Insert(at, unit);
            if (found.Count == 4) worst = (found[3].transform.position - point).sqrMagnitude;
        }

        /// <summary>Drones have nobody on board to speak.</summary>
        private static bool Uncrewed(Aircraft aircraft) => aircraft.pilots == null || aircraft.pilots.Length == 0;
    }
}
