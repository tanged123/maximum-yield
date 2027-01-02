using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;

namespace ModpackBalance
{
    /// <summary>Hull armour as the game stores it. The tier tells the AI which weapons are worth firing.</summary>
    internal readonly struct Armour
    {
        internal readonly float Pierce;
        internal readonly float Blast;
        internal readonly float Tier;
        internal readonly float Toughness;

        private Armour(float pierce, float blast, float tier, float toughness)
        {
            Pierce = pierce;
            Blast = blast;
            Tier = tier;
            Toughness = toughness;
        }

        /// <summary>Reads "pierce/blast/tier/toughness", four numbers that are not negative.</summary>
        internal static bool TryParse(string text, out Armour armour)
        {
            armour = default;
            string[] parts = (text ?? "").Split('/');
            if (parts.Length != 4) return false;
            var numbers = new float[4];
            for (int i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])) return false;
                if (!(numbers[i] >= 0f) || float.IsInfinity(numbers[i])) return false;
            }
            armour = new Armour(numbers[0], numbers[1], numbers[2], numbers[3]);
            return true;
        }
    }

    /// <summary>
    /// The config file, read once at start-up into lookups by unit key. A unit that is set to -1 (or left empty,
    /// for ship armour) is not in the lookup, so its author's value stays.
    /// </summary>
    internal sealed class Settings
    {
        internal readonly Dictionary<string, float> RadarCrossSection;
        internal readonly Dictionary<string, float> AircraftPrice;
        internal readonly Dictionary<string, float> AircraftRank;
        internal readonly Dictionary<string, float> WeaponPrice;
        internal readonly Dictionary<string, float> WeaponRadarCrossSection;
        internal readonly Dictionary<string, float> WeaponPierce;
        internal readonly Dictionary<string, float> WeaponBlast;
        internal readonly Dictionary<string, float> WeaponRange;
        internal readonly Dictionary<string, float> ShipPrice;
        internal readonly Dictionary<string, float> GroundPrice;
        internal readonly Dictionary<string, Armour> ShipArmour = new Dictionary<string, Armour>();

        internal readonly bool RankSeven;
        internal readonly float RankSevenScore;

        internal readonly bool F35ExternalWeapons;
        internal readonly float F35PerWeapon;
        internal readonly bool F35KeepInside;
        internal readonly bool Phantom;
        internal readonly bool Flankers;
        internal readonly bool Boramae;
        internal readonly bool Lansha;
        internal readonly bool PlaneArmour;
        internal readonly bool EngineLimits;
        internal readonly bool RadarRange;
        internal readonly bool FullMissileWarning;
        internal readonly bool FairSeekers;
        internal readonly bool FewerShipHypersonics;
        internal readonly bool StrongerDarkEagle;
        internal readonly float ShipHypersonicShare;
        internal readonly float ShipHypersonicSeconds;

        internal readonly bool MoreDrones;
        internal readonly bool NuclearDrone;
        internal readonly bool SatelliteCounters;
        internal readonly bool NemesisRacks;
        internal readonly bool FillWeaponGaps;
        internal readonly bool ReadyLoadouts;
        internal readonly bool ClearNames;
        internal readonly bool BastionRacks;
        internal readonly bool RateBombs;
        internal readonly bool RackRadar;
        internal readonly bool SubmarinesAiOnly;
        internal readonly bool HonestOverspeed;

        internal readonly bool HideDuplicates;
        internal readonly bool HideUnused;
        internal readonly bool LimitByTier;
        internal readonly bool LimitByNation;
        internal readonly bool LimitQuantities;
        internal readonly HashSet<string> AlwaysAllow;
        internal readonly Dictionary<string, HashSet<string>> Chosen = new Dictionary<string, HashSet<string>>();
        internal readonly Dictionary<string, LoadoutRule> LoadoutRules = new Dictionary<string, LoadoutRule>();

        /// <summary>
        /// The settings version that last changed a default rule (<see cref="AircraftRule.Before"/>) and a default
        /// number (<see cref="Change.Before"/>). To change one, set its Before and the version here to CurrentVersion + 1.
        /// ChosenChanged is the version that last added to the chosen weapons (<see cref="UnitTables.ChosenAdded"/>). Add at the end
        /// there: a saved list that the new one only continues counts as untouched.
        /// </summary>
        private const int RulesChanged = 8;
        private const int NumbersChanged = 11;
        private const int ChosenChanged = 11;
        private const int CurrentVersion = 11;

        internal Settings(ConfigFile config)
        {
            bool enabled = config.Bind("General", "Enabled", true,
                "Turns every change of this mod on or off. All settings here take effect after restarting the game.").Value;

            ConfigEntry<int> version = config.Bind("General", "Settings Version", 1,
                "Set by the mod. It lets a new version replace old defaults once, without touching settings you changed.");
            bool oldRules = version.Value < RulesChanged;
            bool oldNumbers = version.Value < NumbersChanged;
            bool oldChosen = version.Value < ChosenChanged;
            version.Value = CurrentVersion;

            RadarCrossSection = Read(config, enabled, oldNumbers, "Radar Cross Section", UnitTables.RadarCrossSection,
                "Radar cross section without weapons. Halving the detection range takes a 16 times smaller number.");
            AircraftPrice = Read(config, enabled, oldNumbers, "Aircraft Price", UnitTables.AircraftPrice, "Price in millions.");
            AircraftRank = Read(config, enabled, oldNumbers, "Aircraft Rank", UnitTables.AircraftRank, "Rank a player needs, 0 to 7.");
            RankSeven = enabled & config.Bind("Ranks", "Add Rank 7", true,
                "Adds a rank above the game's 6 ranks for the superplanes. Off: they need rank 6.").Value;
            RankSevenScore = config.Bind("Ranks", "Rank 7 Score", 360f,
                new ConfigDescription("Rank score that rank 7 needs. Rank 5 needs 120 and rank 6 needs 240.", new AcceptableValueRange<float>(241f, 10000f))).Value;
            // Without rank 7 nobody could reach an aircraft that needs it.
            if (!RankSeven)
                foreach (string key in AircraftRank.Keys.Where(key => AircraftRank[key] >= Ranks.Highest).ToArray()) AircraftRank[key] = Ranks.Highest - 1;
            WeaponPrice = Read(config, enabled, oldNumbers, "Weapon Price", BalanceTable.WeaponPrice, "Price per round in millions.");
            WeaponRadarCrossSection = Read(config, enabled, oldNumbers, "Weapon Radar Cross Section", BalanceTable.WeaponRadarCrossSection,
                "Radar cross section in flight. Smaller is seen later.");
            WeaponPierce = Read(config, enabled, oldNumbers, "Weapon Pierce Damage", BalanceTable.WeaponPierce, "Damage against armour on a direct hit.");
            WeaponBlast = Read(config, enabled, oldNumbers, "Weapon Blast Yield", BalanceTable.WeaponBlast, "Explosive in the warhead, in kilograms.");
            WeaponRange = Read(config, enabled, oldNumbers, "Weapon Range", BalanceTable.WeaponRange, "How far away it may be fired, in km.");
            RackRadar = enabled & config.Bind("Radar Cross Section Of Racks", "Lower Ka-50 Racks", true,
                "The Ka-50's weapon racks add as much radar cross section as the game's own racks of the same kind. Off: the mod's higher numbers.").Value;
            RateBombs = enabled & config.Bind("Weapon Ratings", "Rate Unrated Bombs", true,
                "Marks the 500 lb JDAM as good against surface units, like the larger ones. Its mod left that out, so AI pilots saw no use for it.").Value;
            ShipPrice = Read(config, enabled, oldNumbers, "Ship Price", UnitTables.ShipPrice, "Price in millions.");
            GroundPrice = Read(config, enabled, oldNumbers, "Ground Unit Price", UnitTables.GroundPrice, "Price in millions. It sets the kill reward and the AI's interest.");

            foreach (ShipChange ship in UnitTables.ShipArmour)
            {
                string text = config.Bind("Ship Armour", OldSettingsNames.OfNumber(ship.Key, ship.Name), ship.Armour,
                    "Hull armour as pierce/blast/tier/toughness. The author's values are 300/300/5/30. Leave empty to keep them.").Value;
                if (!enabled || string.IsNullOrWhiteSpace(text)) continue;
                if (Armour.TryParse(text, out Armour armour)) ShipArmour[ship.Key] = armour;
                else Plugin.Log.LogWarning($"Ship Armour, {ship.Name}: \"{text}\" is not four numbers such as {ship.Armour}. Keeping the author's armour.");
            }

            F35ExternalWeapons = enabled & config.Bind("F-35A", "External Weapons Cost Stealth", true,
                "The F-35A mod caps its radar cross section at 0.05 however much it carries outside. On: no cap.").Value;
            F35PerWeapon = config.Bind("F-35A", "Radar Cross Section Per External Rack", 0.01f,
                new ConfigDescription("The least that each loaded outside rack adds when the setting above is on. The mod itself adds 0.001 to 0.005, by size.",
                    new AcceptableValueRange<float>(0f, 1f))).Value;
            F35KeepInside = enabled & config.Bind("F-35A", "Keep Weapons Inside Bays", true,
                "Places internal weapons behind the closed bay doors, also after a reload, and does not offer racks that are too big for the bay.").Value;
            Phantom = enabled & config.Bind("F-4E", "Keep To Its Own Aircraft", true,
                "The F-4E's mod turns the game's 20 mm gun into a tail hook and makes other aircraft's bomb racks cost millions. On: those stay as they were, the F-4E's radar reaches 40 km instead of 135, and AI pilots fly our loadouts.").Value;
            Flankers = enabled & config.Bind("J-16 and Su-30", "In Line With Other Flankers", true,
                "The J-16's mod no longer relights burnt-out flares. The Su-30VXN shows the 10.5 G that it really pulls, not 12.").Value;
            Boramae = enabled & config.Bind("KF-21", "Undo Side Effects", true,
                "The KF-21's mod no longer relights the burnt-out flares of every aircraft, and its radar signature stays at the number under Radar Cross Section.").Value;
            Lansha = enabled & config.Bind("J-35", "No Keys Of Its Own", true,
                "The J-35's mod folds the wings with F9, shows its radar reflector with F10 and its refuelling probe with F11 or in the radial menu. On: it does none of that, and the wings still fold by themselves.").Value;
            PlaneArmour = enabled & config.Bind("Aircraft Armour", "In Line With Neighbours", true,
                "The Mirage 4000 had the armour of an attack aircraft, more than any other fighter. On: about that of the FS-20. Off: the author's.").Value;
            EngineLimits = enabled & config.Bind("Top Speed", "Engines Fade Out", true,
                "The Su-47, JAS 39E, Mirage 4000, J-16, Su-30VXN, Varun, Opala and Koshchei II flew 1650 to 2900 km/h just above the sea. On: their engines fade out near 1450 km/h there and 1800 to 2300 km/h high up. Off: the authors' engines.").Value;
            RadarRange = enabled & config.Bind("Radar Range", "In Line With Neighbours", true,
                "The J-16's radar reached 120 km and the Koshchei II's 85. On: 50 km, like the FS-20's, KR-67's and Su-35S's. Off: the authors' ranges.").Value;
            FullMissileWarning = enabled & config.Bind("PL Missiles", "Warn At Any Distance", false,
                "PL-15E, PL-16E and PL-17E hide their radar warning until they are 8 to 10 km away. On: they warn like the game's own missiles.").Value;
            FairSeekers = enabled & config.Bind("PL Missiles", "Ordinary Radar Seekers", true,
                "PL-15E, PL-16E and PL-17E lose their lock to jamming and hard turns about as easily as the AIM-174B. Off: the author's stronger seekers.").Value;

            FewerShipHypersonics = enabled & config.Bind("Ship Missiles", "Fewer Hypersonic Missiles", true,
                "Limits the YJ-17, YJ-20 and Dark Eagle on ships with the two numbers below. Off: the author's magazines, emptied as fast as they can fire.").Value;
            StrongerDarkEagle = enabled & config.Bind("Ship Missiles", "Stronger Dark Eagle", true,
                "The Dark Eagle of the Defiant and the Battlecruiser 2000 hits as hard as the YJ-17. Off: the author's warhead, which barely hurts a ship.").Value;
            ShipHypersonicShare = config.Bind("Ship Missiles", "Share Kept", 0.33f,
                new ConfigDescription("Part of these missiles that each launcher keeps, rounded up. 1 keeps all of them.", new AcceptableValueRange<float>(0.01f, 1f))).Value;
            ShipHypersonicSeconds = config.Bind("Ship Missiles", "Seconds Between Launches", 30f,
                new ConfigDescription("Shortest time between two of these missiles from the same launcher. The author's is 0.5.", new AcceptableValueRange<float>(0f, 600f))).Value;

            MoreDrones = enabled & config.Bind("Drones", "More Drones On Carriers", true,
                "Lets the C-31F, MC-260, MRB-100 and SB-150 launch more of the installed drones from the stations that already launch the Q-4D.").Value;

            NuclearDrone = enabled & config.Bind("Drones", "FQ-20AN As An Ordinary Bomber", true,
                "The FQ-20AN carries one GPO-N (1.5kt), dropped like any other bomb. Off: its mod's 10 kt and 500 kt charges, which go off with the drone after a countdown.").Value;

            SatelliteCounters = enabled & config.Bind("StarFront", "Satellite Counters On Strong Aircraft", true,
                "Offers StarFront's Bifrost (against climbing rockets) on aircraft from Elite up that have a pylon for it.").Value;

            NemesisRacks = enabled & config.Bind("Bombers", "More Nemesis Missiles", true,
                "Offers racks with more AGM-111 Nemesis in the bays of the Praetor, Centurion, Darkreach, Alkyon and PB-22.").Value;

            FillWeaponGaps = enabled & config.Bind("Loadouts", "Fill Weapon Gaps", true,
                "Gives aircraft with too few or only fictional weapons more to choose: real ones for the F-16XL and ASF-X, bombs and missiles under the Rafale, the FS-41's Sabre in the XF-72's bays, and a first loadout for the J-36.").Value;
            ReadyLoadouts = enabled & config.Bind("Loadouts", "Ready-Made Loadouts", true,
                "Gives every aircraft up to six ready-made loadouts by job, cargo, troops and AWACS included. The first shows off what the aircraft is best at and is what the hangar starts with. Loadouts that you saved, and the weapons you used last, stay.").Value;
            ClearNames = enabled & config.Bind("Loadouts", "Clear Names", true,
                "Gives racks and units with confusing names the usual ones, such as AGM-99 x50 instead of LEGACY: AGM-99 x50, and writes the names of all mods' units in one style.").Value;
            BastionRacks = enabled & config.Bind("Bombers", "More Weapons In The Bastion", true,
                "Offers bombs, cruise missiles and anti-ship missiles in the three bays of the BG-280 Bastion, and ready-made loadouts. Off: only the GBM-500LR and the guns of its mod.").Value;

            HonestOverspeed = enabled & config.Bind("Cockpit", "Overspeed Warning Fits The Aircraft", true,
                "Modded aircraft warn of overspeed above their own top speed. Off: at the speed of the aircraft that their gauges were copied from.").Value;
            SubmarinesAiOnly = enabled & config.Bind("Submarines", "Computer Controlled Only", true,
                "Takes the Submarine Pack's boats out of every hangar, so that players can't buy or sail them. The computer's own boats still appear.").Value;

            HideDuplicates = enabled & config.Bind("Loadouts", "Hide Duplicate Weapons", true,
                "Lists a weapon once per station when mods have added it several times under the same name and quantity.").Value;
            HideUnused = enabled & config.Bind("Loadouts", "Hide Unused Weapons", true,
                "Leaves missiles and bombs that nothing in the pack can carry out of the encyclopedia.").Value;
            LimitByTier = enabled & config.Bind("Loadouts", "Limit Weapons By Tier", true,
                "Keeps modded super weapons for bombers and superplanes, and limits the price of modded weapons on weaker aircraft. The game's own weapons always stay.").Value;
            LimitByNation = enabled & config.Bind("Loadouts", "Limit Weapons By Nation", true,
                "Real-world weapons only go on aircraft that use that nation's weapons. The game's own weapons and fictional ones always stay.").Value;
            LimitQuantities = enabled & config.Bind("Loadouts", "Limit Quantities", true,
                "Offers one or two quantities of a weapon per station, not every rack that a mod took from another aircraft. The game's own weapons keep all of them on the game's own aircraft.").Value;
            bool chosen = enabled & config.Bind("Loadouts", "Real Jets Use Chosen Weapons", true,
                "Real jets only carry the modded weapons listed for them under Chosen Weapons. Off, the limits by tier and nation apply to them.").Value;
            AlwaysAllow = Names(config.Bind("Loadouts", "Always Allow", "",
                    "Modded weapons that every limit leaves alone, by their name in the hangar, separated by commas. Example: ASN4G, PL-17E").Value);
            foreach (AircraftRule aircraft in UnitTables.Aircraft)
            {
                string setting = OldSettingsNames.OfRule(aircraft.Key, aircraft.Name);
                ConfigEntry<string> entry = config.Bind("Weapon Rules", setting, aircraft.Text,
                    $"Tier; nations. Tiers: {string.Join(", ", Enum.GetNames(typeof(Tier)))}. Nations: {string.Join(", ", Enum.GetNames(typeof(Nation)).Where(n => n != "None"))}.");
                if (oldRules && aircraft.Before != null && entry.Value == aircraft.Before) entry.Value = aircraft.Text;
                string text = entry.Value;
                if (UnitTables.Chosen.TryGetValue(aircraft.Key, out string weapons))
                {
                    string before = weapons;
                    if (UnitTables.ChosenAdded.TryGetValue(aircraft.Key, out string more)) weapons += ", " + more;
                    ConfigEntry<string> list = config.Bind("Chosen Weapons", setting, weapons,
                        "The modded missiles and bombs this jet can select, by their name in the hangar. Empty: the limits by tier and nation apply.");
                    if (oldChosen && (list.Value + ", ").StartsWith(before + ", ", StringComparison.Ordinal) && weapons.StartsWith(list.Value + ", ", StringComparison.Ordinal)) list.Value = weapons;
                    HashSet<string> names = Names(list.Value);
                    if (chosen && names.Count > 0) Chosen[aircraft.Key] = names;
                }
                if (!LimitByTier && !LimitByNation) continue;
                if (LoadoutRule.TryParse(text, out LoadoutRule rule)) LoadoutRules[aircraft.Key] = rule;
                else Plugin.Log.LogWarning($"Weapon Rules, {aircraft.Name}: \"{text}\" is not a tier and nations such as {aircraft.Text}. Its weapons are not limited.");
            }
        }

        private static Dictionary<string, float> Read(ConfigFile config, bool enabled, bool oldNumbers, string section, Change[] changes, string meaning)
        {
            var values = new Dictionary<string, float>();
            foreach (Change change in changes)
            {
                string shipped = change.Shipped.ToString("0.######", CultureInfo.InvariantCulture);
                ConfigEntry<float> entry = config.Bind(section, OldSettingsNames.OfNumber(change.Key, change.Name), change.Value,
                    $"{meaning} The author's value is {shipped}. Set to -1 to keep it.");
                if (oldNumbers && change.Before.HasValue && entry.Value == change.Before.Value) entry.Value = change.Value;
                float value = entry.Value;
                if (enabled && value >= 0f && !float.IsInfinity(value)) values[change.Key] = value;
            }
            return values;
        }

        private static HashSet<string> Names(string list)
        {
            return new HashSet<string>(list.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0), StringComparer.OrdinalIgnoreCase);
        }
    }
}
