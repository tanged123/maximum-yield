using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Fills a cargo bay for the ready-made loadouts, by the game's own rules: its way of packing the floor, and the bay's
    /// height and weight limit. The names are what <see cref="UnitTables.Wanted"/> asks for.
    /// </summary>
    internal static class ReadyCargo
    {
        /// <summary>One of each in turn, for as long as anything fits.</summary>
        internal static readonly Dictionary<string, string[]> Kinds = new Dictionary<string, string[]>
        {
            // Containers never run out. Vehicles come from the base's supply, so a base without them loads fewer.
            ["Supplies"] = new[] { "MunitionsContainer1", "FuelContainer3", "FuelContainer1", "MunitionsPallet1" },
            ["Vehicles"] = new[] { "MBT", "AFV8_IFV", "6x6_1_IFV", "LightTruck1_AT", "UGV1_grenade" },
            ["Air defence"] = new[] { "SPAAG1", "AFV8_SAM", "6x6_1_AA", "LightTruck1_AA", "UGV1_SAM" },
            // NO Infantry's soldiers, who get out. Without that mod there are none, and the game's own squads are used.
            [Troops] = new[] { "LEO_INF_STANDARD_SQUAD" },
            // The Rapid Dragon plugin's boxes of nine JASSM-ER.
            ["Rapid Dragon"] = new[] { "MissilePallet_RapidDragon_JASSMER" }
        };

        /// <summary>The game's own bay for any units. Other cargo racks bring a fixed vehicle.</summary>
        internal const string Mount = "UnitCargo";

        /// <summary>Also what the planner calls the game's own squads, which stay in their seats.</summary>
        internal const string Troops = "Troops";

        /// <summary>Enough for one flight; the game itself stops at 64. Five squads are what the game's own biggest load of troops has.</summary>
        private const int Most = 12, MostSquads = 5;

        internal sealed class Load
        {
            internal string Kind;
            internal List<string> Units;
            internal float Mass, Cost;
        }

        /// <summary>A full bay of each kind and smaller ones, for an aircraft that can't lift or pay for the full one.</summary>
        internal static List<Load> For(HardpointSet bay, float price)
        {
            var loads = new List<Load>();
            foreach (KeyValuePair<string, string[]> kind in Kinds)
                foreach (float share in new[] { 1f, 0.6f, 0.3f })
                {
                    Load load = Fill(bay, kind.Value, kind.Key == Troops ? (int)Math.Round(MostSquads * share) : Most, bay.massLimit * share, LoadoutPlanner.Budget(price) * share);
                    load.Kind = kind.Key;
                    if (load.Units.Count > 0 && !loads.Any(other => other.Units.SequenceEqual(load.Units))) loads.Add(load);
                }
            return loads;
        }

        private static Load Fill(HardpointSet bay, string[] keys, int most, float mass, float cost)
        {
            var load = new Load { Units = new List<string>() };
            var floor = new RectPacker(bay.dimensions.x, bay.dimensions.z);
            for (bool added = true; added;)
            {
                added = false;
                foreach (string key in keys)
                {
                    if (load.Units.Count >= most || !Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit) || !IsCargo(unit)) continue;
                    if (unit.height > bay.dimensions.y || load.Mass + unit.mass > mass || load.Cost + unit.value > cost || !floor.Insert(unit.width, unit.length).HasValue) continue;
                    load.Units.Add(key);
                    load.Mass += unit.mass;
                    load.Cost += unit.value;
                    added = true;
                }
            }
            return load;
        }

        private static bool IsCargo(UnitDefinition unit)
        {
            return unit != null && !(unit is MissileDefinition || unit is BuildingDefinition || unit is SceneryDefinition || unit is AircraftDefinition) && unit.IsAllowed(false);
        }

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.LoadDefaults)),
                prefix: new HarmonyMethod(typeof(ReadyCargo), nameof(BeforeDefaults)), postfix: new HarmonyMethod(typeof(ReadyCargo), nameof(AfterDefaults)));
        }

        private static void BeforeDefaults(Aircraft ___aircraft, out bool __state)
        {
            __state = ___aircraft != null && ___aircraft.definition is AircraftDefinition definition && !GameManager.aircraftCustomization.ContainsKey(definition);
        }

        /// <summary>
        /// For an aircraft that the player has not set up yet, the game fits the default's cargo bay but leaves it empty.
        /// </summary>
        private static void AfterDefaults(LoadoutSelector __instance, Aircraft ___aircraft, Airbase ___airbase, List<WeaponSelector> ___weaponSelectors, bool __state)
        {
            if (!__state) return;
            try
            {
                Loadout loadout = (___aircraft.definition as AircraftDefinition)?.aircraftParameters?.DefaultPlayerLoadout;
                if (loadout == null) return;
                var taken = new Dictionary<VehicleDefinition, int>();
                bool any = false;
                for (int i = 0; i < loadout.mounts.Count && i < ___weaponSelectors.Count; i++)
                {
                    CargoLoad load = loadout.mounts[i].CargoLoad;
                    if (load == null || load.CarriedUnits.Count == 0 || !___weaponSelectors[i].TryGetUnitCargo(out UnitCargo bay) || bay.GetCargoDefinitions().Count > 0) continue;
                    foreach (string key in load.CarriedUnits)
                        if (Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit) && Supplied(___airbase, unit, taken) && bay.TryAddUnit(unit)) any = true;
                }
                if (!any) return;
                __instance.SaveDefaults();
                __instance.UpdateWeapons(respawnWeapons: false);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not load the default cargo: {ex}");
            }
        }

        /// <summary>The game's own rule: vehicles need a depot at the base and one left in supply, containers need nothing.</summary>
        private static bool Supplied(Airbase airbase, UnitDefinition unit, Dictionary<VehicleDefinition, int> taken)
        {
            if (!(unit is VehicleDefinition vehicle)) return true;
            FactionHQ hq = airbase != null ? airbase.CurrentHQ : null;
            if (hq == null || !airbase.HasVehicleDepot()) return false;
            taken.TryGetValue(vehicle, out int count);
            if (!hq.ignoreCargoSupply && !hq.CanWithdrawVehicles(vehicle, count + 1)) return false;
            taken[vehicle] = count + 1;
            return true;
        }
    }
}
