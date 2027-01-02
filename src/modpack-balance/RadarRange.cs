using System.Linq;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Radars of jets whose mods let them see much further than their neighbours (`radar_range` in their record). Only the range
    /// changes: how well they see through jamming and ground clutter stays as the author has it.
    /// </summary>
    internal static class RadarRange
    {
        /// <summary>Safe to repeat. Returns how many radars changed.</summary>
        internal static int Apply(Encyclopedia book)
        {
            int changed = 0;
            foreach (AircraftDefinition aircraft in book.aircraft.Where(aircraft => aircraft?.jsonKey != null && aircraft.unitPrefab != null))
            {
                if (!UnitTables.RadarRange.TryGetValue(aircraft.jsonKey, out float metres)) continue;
                changed += aircraft.unitPrefab.GetComponentsInChildren<Radar>(true).Count(radar => Shorten(radar, metres));
            }
            return changed;
        }

        /// <summary>Only ever shorter, so a new version of the mod that settles this itself is left alone.</summary>
        private static bool Shorten(Radar radar, float metres)
        {
            RadarParams values = radar.RadarParameters;
            if (values.maxRange <= metres) return false;
            values.maxRange = metres;
            radar.RadarParameters = values;
            return true;
        }
    }
}
