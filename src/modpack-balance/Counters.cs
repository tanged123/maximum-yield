using System.Collections.Generic;
using System.Linq;

namespace ModpackBalance
{
    /// <summary>
    /// StarFront lets each side launch a radar satellite and an orbital strike. Only its Mjolnir missile reaches a
    /// satellite; it is too long for an ordinary pylon, so StarFront and Star Front Carriers hang it on the aircraft it fits.
    /// This offers the smaller Bifrost, against the rocket as it climbs, on every strong aircraft with a pylon for it.
    /// </summary>
    internal static class Counters
    {
        internal static readonly string[] Racks = { "SF_LoftMissile_single" };

        /// <summary>The game's rack for one AShM-300. StarFront's Bifrost rack hangs from the same point.</summary>
        internal const string Pylon = "AShM3_single";

        /// <summary>StarFront picks the Bifrost pylons of these itself, beside their Mjolnir, so they get no more.</summary>
        private static readonly HashSet<string> FittedByStarFront = new HashSet<string> { "Aryx_Interceptor1", "Aryx_F22E_StrikeRaptor" };

        /// <summary>
        /// Adds the missing racks and returns how many. Safe to repeat: mods finish their aircraft at different times
        /// while the game loads. Without StarFront there is nothing to add.
        /// </summary>
        internal static int AddOptions(Encyclopedia book, Settings settings)
        {
            WeaponMount[] racks = Racks.Select(key => Encyclopedia.WeaponLookup != null && Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount rack) ? rack : null)
                .Where(rack => rack != null).ToArray();
            if (racks.Length == 0) return 0;

            int added = 0;
            foreach (AircraftDefinition definition in book.aircraft.Where(a => a != null && a.jsonKey != null && a.unitPrefab != null))
            {
                if (FittedByStarFront.Contains(definition.jsonKey) || !Reaches(definition.jsonKey, settings)) continue;
                if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) continue;
                foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                    if (station?.weaponOptions != null && station.weaponOptions.Any(mount => mount != null && mount.jsonKey == Pylon))
                        added += AddOptions(station.weaponOptions, racks);
            }
            return added;
        }

        /// <summary>Aircraft of the upper tiers, and real jets that list one of the missiles.</summary>
        private static bool Reaches(string aircraft, Settings settings)
        {
            if (settings.Chosen.TryGetValue(aircraft, out HashSet<string> chosen)) return Arsenal.HighEnd.Any(chosen.Contains);
            return settings.LoadoutRules.TryGetValue(aircraft, out LoadoutRule rule) && rule.Tier >= Tier.Elite;
        }

        private static int AddOptions(List<WeaponMount> options, WeaponMount[] racks)
        {
            WeaponMount[] missing = racks.Where(rack => !options.Any(mount => mount != null && mount.jsonKey == rack.jsonKey)).ToArray();
            options.AddRange(missing);
            return missing.Length;
        }
    }
}
