using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Object = UnityEngine.Object;

namespace ModpackBalance
{
    /// <summary>
    /// Writes the configured numbers into the game's unit definitions. Running it again changes nothing unless a
    /// mod has added a unit or put its own number back, so it is safe to call from several hooks.
    /// </summary>
    internal sealed class Balance
    {
        private static readonly AccessTools.FieldRef<Encyclopedia, List<UnitDefinition>> SortedCache =
            AccessTools.FieldRefAccess<Encyclopedia, List<UnitDefinition>>("aircraftAndVehiclesCache");

        private static readonly AccessTools.FieldRef<Missile, float> Pierce = AccessTools.FieldRefAccess<Missile, float>("pierceDamage");
        private static readonly AccessTools.FieldRef<Missile, float> Blast = AccessTools.FieldRefAccess<Missile, float>("blastYield");

        private readonly Settings settings;
        private readonly HashSet<ShipDefinition> armoured = new HashSet<ShipDefinition>();

        internal Balance(Settings settings)
        {
            this.settings = settings;
        }

        /// <summary>Applies every setting and returns how many numbers were changed by this call.</summary>
        internal int Apply(Encyclopedia book)
        {
            int changed = 0;
            foreach (AircraftDefinition aircraft in Listed(book.aircraft))
            {
                changed += Set(settings.RadarCrossSection, aircraft.jsonKey, ref aircraft.radarSize);
                changed += Set(settings.AircraftPrice, aircraft.jsonKey, ref aircraft.value);
                changed += SetRank(book, aircraft);
            }
            foreach (MissileDefinition missile in Listed(book.missiles))
            {
                changed += Set(settings.WeaponPrice, missile.jsonKey, ref missile.value);
                changed += Set(settings.WeaponRadarCrossSection, missile.jsonKey, ref missile.radarSize);
            }
            foreach (ShipDefinition ship in Listed(book.ships))
            {
                changed += Set(settings.ShipPrice, ship.jsonKey, ref ship.value);
                changed += SetArmour(ship);
            }
            foreach (UnitDefinition unit in Ground(book)) changed += Set(settings.GroundPrice, unit.jsonKey, ref unit.value);
            changed += SetRacks(book);
            changed += SetCargo(book);
            changed += RateBombs(book);
            if (settings.FairSeekers) changed += Seekers.Apply(book);
            if (settings.StrongerDarkEagle) changed += DarkEagle.Apply(book);
            changed += SetRackRadar(book);
            if (changed > 0) SortedCache(book) = null;
            return changed;
        }

        /// <summary>Units with a setting that the game does not have, because their mod is missing or renamed them.</summary>
        internal IEnumerable<string> Missing(Encyclopedia book)
        {
            var known = new HashSet<string>(Listed(book.aircraft).Cast<UnitDefinition>()
                .Concat(Listed(book.missiles)).Concat(Listed(book.ships)).Concat(Ground(book)).Select(unit => unit.jsonKey));
            return settings.RadarCrossSection.Keys
                .Concat(settings.AircraftPrice.Keys).Concat(settings.AircraftRank.Keys)
                .Concat(settings.WeaponPrice.Keys).Concat(settings.WeaponRadarCrossSection.Keys).Concat(settings.WeaponPierce.Keys).Concat(settings.WeaponBlast.Keys).Concat(settings.WeaponRange.Keys).Concat(settings.ShipPrice.Keys).Concat(settings.GroundPrice.Keys).Concat(settings.ShipArmour.Keys)
                .Distinct().Where(key => !known.Contains(key));
        }

        /// <summary>A mod may register a gun as a vehicle, a building or something else.</summary>
        internal static IEnumerable<UnitDefinition> Ground(Encyclopedia book)
        {
            return Listed(book.vehicles).Cast<UnitDefinition>().Concat(Listed(book.buildings)).Concat(Listed(book.otherUnits));
        }

        private static IEnumerable<T> Listed<T>(List<T> units) where T : UnitDefinition
        {
            return units == null ? Enumerable.Empty<T>() : units.Where(unit => unit != null && unit.jsonKey != null);
        }

        private static int Set(Dictionary<string, float> values, string key, ref float number)
        {
            if (!values.TryGetValue(key, out float value) || number == value) return 0;
            number = value;
            return 1;
        }

        private int SetRank(Encyclopedia book, AircraftDefinition aircraft)
        {
            if (!settings.AircraftRank.TryGetValue(aircraft.jsonKey, out float value)) return 0;
            int rank = (int)Math.Round(value);
            AircraftParameters parameters = aircraft.aircraftParameters;
            if (parameters == null || parameters.rankRequired == rank) return 0;

            // A cloned aircraft may still share this object with the vanilla one, whose rank must not move.
            if (Listed(book.aircraft).Any(other => other != aircraft && other.aircraftParameters == parameters))
                aircraft.aircraftParameters = parameters = Object.Instantiate(parameters);
            parameters.rankRequired = rank;
            return 1;
        }

        private int SetRackRadar(Encyclopedia book)
        {
            if (!settings.RackRadar || book.weaponMounts == null) return 0;
            int changed = 0;
            foreach (WeaponMount mount in book.weaponMounts)
            {
                if (mount == null || !BalanceTable.RackRadarCrossSection.TryGetValue(mount.jsonKey ?? "", out (float Loaded, float Empty) radar)) continue;
                if (mount.RCS == radar.Loaded && mount.emptyRCS == radar.Empty) continue;
                mount.RCS = radar.Loaded;
                mount.emptyRCS = radar.Empty;
                changed++;
            }
            return changed;
        }

        private int RateBombs(Encyclopedia book)
        {
            if (!settings.RateBombs || book.weaponMounts == null) return 0;
            int changed = 0;
            foreach (WeaponMount mount in book.weaponMounts)
            {
                WeaponInfo info = mount != null ? mount.info : null;
                if (info == null || !BalanceTable.UnratedBombs.Contains(info.weaponName ?? "") || info.effectiveness.antiSurface > 0f) continue;
                info.effectiveness.antiSurface = 1f;
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// The game copies a missile's price into each rack once, while loading. Racks keep that copy, and mods add
        /// racks later, so they are brought in line here. The missile that a rack launches holds the damage.
        /// A round of a "Rapid Loong" or "Rapid Dragon" rack is a whole pallet, which costs as much as all the missiles on it.
        /// </summary>
        private int SetRacks(Encyclopedia book)
        {
            if (settings.WeaponPrice.Count + settings.WeaponPierce.Count + settings.WeaponBlast.Count + settings.WeaponRange.Count == 0 || book.weaponMounts == null) return 0;
            int changed = 0;
            foreach (WeaponMount mount in book.weaponMounts)
            {
                WeaponInfo info = mount != null ? mount.info : null;
                if (info == null || info.weaponPrefab == null || !info.weaponPrefab.TryGetComponent(out Missile missile)) continue;
                string key = missile.definition != null ? missile.definition.jsonKey : null;
                if (key == null) continue;
                if (settings.WeaponPrice.TryGetValue(key, out float price))
                {
                    if (Arsenal.IsPallet(mount.mountName ?? "", out int missiles, out _)) price *= missiles;
                    if (info.costPerRound != price) changed++;
                    info.costPerRound = price;
                }
                changed += Set(settings.WeaponPierce, key, ref Pierce(missile));
                changed += Set(settings.WeaponBlast, key, ref Blast(missile));
                if (settings.WeaponRange.TryGetValue(key, out float range)) changed += SetRange(info, range * 1000f);
            }
            return changed + SetLasers(book);
        }

        /// <summary>
        /// The superplanes' lasers get the reach of the Mercator's laser from their own mods, but only once one has been put on
        /// an aircraft. Until then the hangar and the unit list show a tenth of it. They get it from the start here.
        /// </summary>
        private int SetLasers(Encyclopedia book)
        {
            WeaponMount mercator = book.weaponMounts.FirstOrDefault(mount => mount != null && mount.jsonKey == "laser_CargoJet1");
            if (settings.WeaponRange.Count == 0 || mercator == null || mercator.info == null) return 0;
            return book.weaponMounts.Where(mount => mount != null && mount.info != null && BalanceTable.SuperplaneLasers.Contains(mount.jsonKey))
                .Sum(mount => SetRange(mount.info, mercator.info.targetRequirements.maxRange));
        }

        private static int SetRange(WeaponInfo info, float metres)
        {
            if (info.targetRequirements.maxRange == metres) return 0;
            info.targetRequirements.maxRange = metres;
            return 1;
        }

        /// <summary>
        /// A vehicle bought as cargo costs what its definition said while the game loaded, plus a little for its parachute or
        /// rocket pallet. The pallet has the name that the mod gave the vehicle, with "[RK]" or "[Parachute]" behind
        /// it. A pallet whose price is not the one its author shipped is left alone.
        /// </summary>
        private int SetCargo(Encyclopedia book)
        {
            if (settings.GroundPrice.Count == 0 || book.weaponMounts == null) return 0;
            var shipped = BalanceTable.GroundPrice.ToDictionary(change => change.Key, change => change.Shipped);
            var repriced = new Dictionary<string, UnitDefinition>();
            foreach (UnitDefinition unit in Ground(book))
                if (unit.unitName != null && settings.GroundPrice.ContainsKey(unit.jsonKey) && shipped.ContainsKey(unit.jsonKey)) repriced[UnitNames.GivenByMod(unit)] = unit;

            int changed = 0;
            foreach (WeaponMount mount in book.weaponMounts)
            {
                WeaponInfo info = mount != null ? mount.info : null;
                if (info == null || info.weaponName == null) continue;
                int end = info.weaponName.IndexOf(" [", StringComparison.Ordinal);
                if (end < 0 || !repriced.TryGetValue(info.weaponName.Substring(0, end), out UnitDefinition unit)) continue;
                float pallet = info.costPerRound - shipped[unit.jsonKey];
                if (pallet < -0.001f || pallet > 0.05f) continue;
                info.costPerRound = unit.value + pallet;
                changed++;
            }
            return changed;
        }

        /// <summary>Ships take their armour from the prefab when they spawn, so it is changed there, once.</summary>
        private int SetArmour(ShipDefinition ship)
        {
            if (!settings.ShipArmour.TryGetValue(ship.jsonKey, out Armour armour)) return 0;
            if (ship.unitPrefab == null || !armoured.Add(ship)) return 0;
            foreach (ShipPart part in ship.unitPrefab.GetComponentsInChildren<ShipPart>(true))
            {
                ArmorProperties hull = part.GetArmorProperties();
                if (hull == null) continue;
                hull.pierceArmor = armour.Pierce;
                hull.blastArmor = armour.Blast;
            }
            ship.armorTier = armour.Tier;
            ship.damageTolerance = armour.Toughness;
            return 1;
        }
    }
}
