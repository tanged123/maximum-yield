using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Lists every aircraft, weapon, ship and vehicle with its main numbers, as the game holds them, in
    /// BepInEx\ModpackBalance-units.tsv. The pack guide (tools/pack-guide) reads it, because some mods build
    /// their aircraft in code and their files don't show these numbers.
    /// One line per unit: kind, key, name, then field=value. A number the game doesn't have is left out.
    /// </summary>
    internal static class UnitStats
    {
        private static string ReportFile => Path.Combine(Paths.BepInExRootPath, "ModpackBalance-units.tsv");

        private static int listed;

        /// <summary>Writes the list when a scene has loaded, and again only if a mod has added units since.</summary>
        internal static void WriteReport(Encyclopedia book)
        {
            int units = Count(book.aircraft) + Count(book.ships) + Count(book.vehicles) + Count(book.weaponMounts);
            if (units == listed) return;
            listed = units;
            try
            {
                var watch = Stopwatch.StartNew();
                File.WriteAllLines(ReportFile, Lines(book));
                Plugin.Log.LogInfo($"Unit numbers listed in {ReportFile}, took {watch.Elapsed.TotalMilliseconds:0.0} ms.");
                string copies = string.Join("; ", Copies(book));
                if (copies.Length > 0) Plugin.Log.LogInfo($"One name, different numbers: {copies}.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not write the unit list: {ex}");
            }
        }

        internal static IEnumerable<string> Lines(Encyclopedia book)
        {
            foreach (AircraftDefinition aircraft in Listed(book.aircraft)) yield return Try(aircraft, () => Aircraft(aircraft));
            foreach (ShipDefinition ship in Listed(book.ships)) yield return Try(ship, () => Ship(ship));
            foreach (VehicleDefinition vehicle in Listed(book.vehicles)) yield return Try(vehicle, () => Vehicle(vehicle));

            // The game lists hundreds of houses and hangars as buildings. The guns among them are the ones with a price of ours.
            var priced = new HashSet<string>(UnitTables.GroundPrice.Select(change => change.Key));
            foreach (UnitDefinition gun in Listed(book.buildings).Cast<UnitDefinition>().Concat(Listed(book.otherUnits)).Where(unit => priced.Contains(unit.jsonKey)))
                yield return Try(gun, () => Vehicle(gun));

            // Many racks share a weapon, and one line for each weapon is enough.
            var weapons = new HashSet<string>();
            foreach (WeaponMount mount in book.weaponMounts ?? new List<WeaponMount>())
                if (mount != null && mount.info != null && !string.IsNullOrEmpty(mount.info.weaponName) && weapons.Add(mount.info.weaponName))
                    yield return Weapon(mount.info, book);
        }

        /// <summary>Weapons that share a name but not their numbers. The list above shows only the first of them.</summary>
        internal static IEnumerable<string> Copies(Encyclopedia book)
        {
            return (book.weaponMounts ?? new List<WeaponMount>())
                .Where(mount => mount != null && mount.info != null && !string.IsNullOrEmpty(mount.info.weaponName))
                .GroupBy(mount => mount.info.weaponName)
                .Select(copies => (Name: copies.Key, Kinds: copies.GroupBy(mount => Weapon(mount.info, book)).ToArray()))
                .Where(weapon => weapon.Kinds.Length > 1)
                .Select(weapon => weapon.Name + " (" + string.Join(" / ", weapon.Kinds.Select(kind =>
                    kind.First().jsonKey + " " + string.Join(" ", kind.Key.Split('\t').Skip(3)))) + ")");
        }

        /// <summary>One mod's broken unit must not cost the rest of the list.</summary>
        private static string Try(UnitDefinition unit, Func<string> line)
        {
            try
            {
                return line();
            }
            catch (Exception ex)
            {
                return Line("unreadable", unit.jsonKey, unit.unitName, ("error", ex.GetType().Name));
            }
        }

        private static string Aircraft(AircraftDefinition aircraft)
        {
            AircraftParameters parameters = aircraft.aircraftParameters;
            UnitPart[] parts = In<UnitPart>(aircraft);
            FlareEjector[] flares = In<FlareEjector>(aircraft);
            return Line("aircraft", aircraft.jsonKey, aircraft.unitName,
                ("price", Number(aircraft.value)),
                ("rank", parameters == null ? null : Number(parameters.rankRequired)),
                ("rcs", Number(aircraft.radarSize)),
                // The figure the game's encyclopedia shows. The one in the parameters only guides the autopilot.
                ("speed", aircraft.aircraftInfo == null ? null : Number(aircraft.aircraftInfo.maxSpeed)),
                ("g", parameters == null ? null : Number(parameters.aircraftGLimit)),
                ("radar", RadarRange(aircraft)),
                ("armour", Armour(parts)),
                ("hp", Number(parts.Sum(part => part.hitPoints))),
                ("flares", Number(flares.Sum(flare => flare.ammo))));
        }

        private static string Ship(ShipDefinition ship)
        {
            MissileLauncher[] launchers = In<MissileLauncher>(ship);
            return Line("ship", ship.jsonKey, ship.unitName,
                ("price", Number(ship.value)),
                ("armour", Armour(In<ShipPart>(ship))),
                ("launchers", Number(launchers.Length)),
                ("missiles", Number(launchers.Sum(launcher => launcher.ammo))),
                ("guns", Number(In<Gun>(ship).Length)),
                ("lasers", Number(In<Laser>(ship).Length)),
                ("radar", RadarRange(ship)));
        }

        private static string Vehicle(UnitDefinition vehicle)
        {
            return Line("vehicle", vehicle.jsonKey, vehicle.unitName,
                ("code", vehicle.code), ("price", Number(vehicle.value)), ("tier", Number(vehicle.armorTier)), ("tough", Number(vehicle.damageTolerance)));
        }

        private static string Weapon(WeaponInfo weapon, Encyclopedia book)
        {
            float range = weapon.targetRequirements.maxRange;
            return Line("weapon", weapon.weaponName, weapon.weaponName,
                ("price", Number(weapon.costPerRound)),
                ("mass", Number(weapon.massPerRound)),
                ("range", range > 0 && range < 1e6f ? Number(range / 1000f) : null),
                ("roles", weapon.missile || weapon.bomb || weapon.glideBomb ? Roles(weapon.effectiveness) : null),
                ("nuclear", weapon.nuclear ? "1" : null),
                // As in its name. The pack check looks for nuclear weapons without one.
                ("yield", NuclearNames.YieldOf(weapon, book)),
                ("gun", weapon.gun ? "1" : null));
        }

        /// <summary>
        /// How well the weapon is rated against surface units, aircraft, missiles and radars, such as 0/0/0/1 for an
        /// anti-radar missile. AI pilots see no use for one that is 0/0/0/0. Many mods set this in code, not in their files.
        /// </summary>
        private static string Roles(RoleIdentity rating)
        {
            return string.Join("/", new[] { rating.antiSurface, rating.antiAir, rating.antiMissile, rating.antiRadar }.Select(Number));
        }

        private static T[] In<T>(UnitDefinition unit) where T : Component
        {
            return unit.unitPrefab == null ? Array.Empty<T>() : unit.unitPrefab.GetComponentsInChildren<T>(true);
        }

        /// <summary>The longest radar range in km, 0 for a unit without one.</summary>
        private static string RadarRange(UnitDefinition unit)
        {
            return unit.unitPrefab == null ? null : Number(In<Radar>(unit).Select(radar => (float)Math.Round(radar.RadarParameters.maxRange / 1000f, 1)).DefaultIfEmpty(0f).Max());
        }

        /// <summary>Average armour of all parts against piercing and blast hits, such as 15/60.</summary>
        private static string Armour(UnitPart[] parts)
        {
            ArmorProperties[] armour = parts.Select(part => part.GetArmorProperties()).Where(properties => properties != null).ToArray();
            if (armour.Length == 0) return null;
            return armour.Average(a => a.pierceArmor).ToString("0", CultureInfo.InvariantCulture) + "/" + armour.Average(a => a.blastArmor).ToString("0", CultureInfo.InvariantCulture);
        }

        private static string Number(float value)
        {
            return value.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        private static string Line(string kind, string key, string name, params (string Field, string Value)[] fields)
        {
            IEnumerable<string> cells = new[] { kind, key, name }.Concat(fields.Where(field => field.Value != null).Select(field => field.Field + "=" + field.Value));
            return string.Join("\t", cells.Select(cell => (cell ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')));
        }

        private static IEnumerable<T> Listed<T>(List<T> units) where T : UnitDefinition
        {
            return (units ?? new List<T>()).Where(unit => unit != null && !string.IsNullOrEmpty(unit.jsonKey));
        }

        private static int Count<T>(List<T> list) => list == null ? 0 : list.Count;
    }
}
