using System;
using System.Collections.Generic;
using System.Linq;

namespace ModpackBalance
{
    /// <summary>
    /// What other mods may ask about an aircraft, a ship, a vehicle or a weapon. NOWT's hangar page and encyclopedia find this class by name, so its name,
    /// the methods and the order of their answers must stay as they are. New fields go at the end.
    /// </summary>
    public static class HangarInfo
    {
        private static Settings settings;

        internal static void Use(Settings current)
        {
            settings = current;
        }

        /// <summary>
        /// The aircraft's tier (as in the settings file), the tier's label for players, and its home nation (see
        /// <see cref="UnitTables.HomeNation"/>; empty if it has none). Null for an aircraft without a rule.
        /// </summary>
        public static string[] Of(string aircraftKey)
        {
            AircraftRule known = UnitTables.Aircraft.FirstOrDefault(rule => rule.Key == aircraftKey);
            if (known == null && aircraftKey != null && UnitTables.AiOnly.ContainsKey(aircraftKey))
                return new[] { Tier.Bomber.ToString(), Label(Tier.Bomber), HomeNation(aircraftKey) };
            if (known == null) return null;
            if (settings == null || !settings.LoadoutRules.TryGetValue(aircraftKey, out LoadoutRule rules)) LoadoutRule.TryParse(known.Text, out rules);
            return new[] { rules.Tier.ToString(), Label(rules.Tier), HomeNation(aircraftKey) };
        }

        /// <summary>
        /// The heading an aircraft stands under in the hangar: Fighters, Superplanes, Attack and trainers, Bombers, Drones,
        /// Superheavies, Helicopters or Support. Null for one without a record.
        /// </summary>
        public static string GroupOf(string aircraftKey)
        {
            return aircraftKey != null && UnitTables.Group.TryGetValue(aircraftKey, out string group) ? group : null;
        }

        /// <summary>
        /// The family of versions that an aircraft, a ship or a vehicle belongs to, what this version is called in it, and
        /// its place in the family from 0 up. The family goes by the one at 0. The second is empty if the unit's name says
        /// what sets it apart. Null for a unit without a family.
        /// </summary>
        public static string[] FamilyOf(string unitKey)
        {
            return unitKey != null && UnitTables.Family.TryGetValue(unitKey, out (string Name, string Version, int Place) family)
                ? new[] { family.Name, family.Version, family.Place.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                : null;
        }

        private static string HomeNation(string aircraftKey)
        {
            return UnitTables.HomeNation.TryGetValue(aircraftKey, out string nation) ? nation : "";
        }

        /// <summary>Bombers are Elite aircraft that may carry super weapons, so players see them as Elite.</summary>
        private static string Label(Tier tier)
        {
            return tier == Tier.Bomber ? nameof(Tier.Elite) : tier.ToString();
        }

        /// <summary>
        /// What the pack guide says about the aircraft: its mod, the mod's author, how often AI pilots fly it, why we changed
        /// it, a note, and the price (millions), rank and radar signature it had before our changes. Fields that don't apply
        /// are empty. Null for an aircraft that the guide doesn't have.
        /// </summary>
        public static string[] FactsOf(string aircraftKey)
        {
            return Find(GuideFacts.Aircraft, aircraftKey);
        }

        /// <summary>
        /// What the pack guide says about a ship or vehicle: its mod, the mod's author, its class, a note (what a launcher
        /// needs next to it), why we changed it, and its price (millions) before our change. Fields that don't apply are
        /// empty. Null for a unit that the guide doesn't have.
        /// </summary>
        public static string[] UnitFactsOf(string unitKey)
        {
            return Find(GuideFacts.Units, unitKey);
        }

        /// <summary>
        /// The same about a weapon, by the name the game shows: its mod, the mod's author, why we changed it, and its price
        /// (millions) before our change.
        /// </summary>
        public static string[] WeaponFactsOf(string weaponName)
        {
            return Find(GuideFacts.Weapons, weaponName) ?? Find(GuideFacts.Weapons, Loadouts.BaseName(weaponName));
        }

        private static string[] Find(Dictionary<string, string[]> table, string key)
        {
            return key != null && table.TryGetValue(key, out string[] facts) ? (string[])facts.Clone() : null;
        }
    }
}
