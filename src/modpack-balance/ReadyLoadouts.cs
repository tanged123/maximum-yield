using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Ready-made loadouts for every aircraft, for the hangar and for Equalizer's AI aircraft. They only hold weapons that
    /// the station offers under this mod's rules, and never a nuclear one. The loadouts that came with an aircraft, and
    /// the ones that players saved, stay as they are.
    /// </summary>
    public static class ReadyLoadouts
    {
        private sealed class Known
        {
            internal int Mark;
            internal StandardLoadout[] Loadouts;
        }

        /// <summary>AI aircraft leave weapons alone that cost this much per round, in millions.</summary>
        private const float AiMostPerRound = 5f;

        /// <summary>The least fuel a heavy load may leave room for, as a share of a full tank.</summary>
        private const float LeastFuel = 0.5f;

        /// <summary>How much of the maximum takeoff weight a loadout may use.</summary>
        private const float WeightShare = 0.99f;

        private static readonly Dictionary<AircraftDefinition, Known> known = new Dictionary<AircraftDefinition, Known>();
        private static readonly Dictionary<AircraftParameters, (Loadout Theirs, Loadout Ours, float TheirFuel)> defaults = new Dictionary<AircraftParameters, (Loadout, Loadout, float)>();
        private static readonly HashSet<string> failed = new HashSet<string>();
        private static readonly AccessTools.FieldRef<FuelTank, float> Capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");
        private static bool on;
        private static string lastFile = "";

        internal static void Install(Harmony harmony)
        {
            on = true;
            // Some mods fill an aircraft's stations only when the hangar opens.
            harmony.Patch(AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft)),
                prefix: new HarmonyMethod(typeof(ReadyLoadouts), nameof(BeforeHangar)));
            ReadyCargo.Install(harmony);
        }

        /// <summary>
        /// The aircraft's ready-made loadouts, the one that shows off its strength first. Empty if there are none, never
        /// null. The name is the job. Entries that are disabled are for players only. Each has one mount per
        /// station, in the order of the aircraft's stations. The entries are shared, so copy one before changing it.
        /// </summary>
        public static StandardLoadout[] For(AircraftDefinition definition)
        {
            if (!on || definition == null || definition.jsonKey == null) return Array.Empty<StandardLoadout>();
            try
            {
                Aircraft aircraft = Prefab(definition);
                if (aircraft == null || UnitTables.AiOnly.ContainsKey(definition.jsonKey)) return Array.Empty<StandardLoadout>();
                HardpointSet[] stations = Stations(aircraft);
                int mark = stations.Aggregate(stations.Length, (sum, station) => unchecked(sum * 31 + (station?.weaponOptions?.Count ?? 0)));
                if (known.TryGetValue(definition, out Known found) && found.Mark == mark) return found.Loadouts;
                StandardLoadout[] made = Make(definition, aircraft, stations);
                // The planner never picks nuclear weapons, and one is this aircraft's whole purpose.
                if (NuclearDrone.Is(definition) && NuclearDrone.IsOrdinary(stations)) made = NuclearDrone.Loadouts(stations).Concat(made).ToArray();
                found = new Known { Mark = mark, Loadouts = made };
                known[definition] = found;
                return found.Loadouts;
            }
            catch (Exception ex)
            {
                if (failed.Add(definition.jsonKey)) Plugin.Log.LogError($"No ready-made loadouts for {definition.unitName}: {ex}");
                return Array.Empty<StandardLoadout>();
            }
        }

        /// <summary>The loadout that the aircraft's author chose for new pilots, which <see cref="SetDefault"/> may have replaced.</summary>
        internal static Loadout OwnDefault(AircraftParameters parameters)
        {
            return defaults.TryGetValue(parameters, out var set) && set.Ours == parameters.DefaultPlayerLoadout ? set.Theirs : parameters.DefaultPlayerLoadout;
        }

        private static float OwnFuel(AircraftParameters parameters)
        {
            float fuel = parameters == null ? 1f : defaults.TryGetValue(parameters, out var set) ? set.TheirFuel : parameters.DefaultFuelLevel;
            return fuel > 0f ? fuel : 1f;
        }

        /// <summary>Makes the first loadout of every aircraft the one that the hangar starts with. Returns how many changed.</summary>
        internal static int SetDefaults(Encyclopedia book)
        {
            return on ? book.aircraft.Count(definition => SetDefault(definition, book)) : 0;
        }

        /// <summary>
        /// A player who has flown the aircraft before still gets the weapons used last. A transport that comes with cargo
        /// or troops keeps them, unless ours has some too.
        /// </summary>
        private static bool SetDefault(AircraftDefinition definition, Encyclopedia book)
        {
            AircraftParameters parameters = definition != null ? definition.aircraftParameters : null;
            if (parameters == null) return false;
            StandardLoadout first = For(definition).FirstOrDefault();
            if (first == null || parameters.DefaultPlayerLoadout == first.loadout) return false;
            Loadout theirs = OwnDefault(parameters);
            if (HasCargo(theirs) && !HasCargo(first.loadout)) return false;
            // Some mods share one set of parameters between two aircraft until they have finished loading.
            if (book != null && book.aircraft.Any(other => other != null && other != definition && other.aircraftParameters == parameters)) return false;
            defaults[parameters] = (theirs, first.loadout, OwnFuel(parameters));
            parameters.DefaultPlayerLoadout = Copyable(first.loadout);
            // The hangar starts with this much fuel, and with the usual amount the weapons could be too heavy.
            parameters.DefaultFuelLevel = first.FuelRatio;
            return true;
        }

        /// <summary>
        /// Several mods build their aircraft by copying a vanilla one, some of them after this runs. Unity only copies
        /// what the loadout holds in its saved fields, and a loadout made in code keeps its weapons outside them: the
        /// copy would have no stations at all, which stops the KR-44 from loading.
        /// </summary>
        internal static Loadout Copyable(Loadout loadout)
        {
            loadout.DebugCopyRuntimeToInspector();
            return loadout;
        }

        private static bool HasCargo(Loadout loadout)
        {
            return loadout != null && loadout.mounts.Any(mount => mount.WeaponMount != null && (mount.WeaponMount.Cargo || mount.WeaponMount.Troops));
        }

        private static void BeforeHangar(Aircraft aircraft)
        {
            if (aircraft != null) SetDefault(aircraft.definition as AircraftDefinition, null);
        }

        private static Aircraft Prefab(AircraftDefinition definition)
        {
            return definition.unitPrefab != null && definition.unitPrefab.TryGetComponent(out Aircraft aircraft) && aircraft.weaponManager != null
                && aircraft.weaponManager.hardpointSets != null ? aircraft : null;
        }

        /// <summary>
        /// The stations that the aircraft has in the hangar and in the air. The Bastion's prefab lists one more, a store for its
        /// mod's own menu, and a loadout with an entry for that one stops the hangar from fitting any weapon or fuel.
        /// </summary>
        private static HardpointSet[] Stations(Aircraft aircraft)
        {
            return aircraft.weaponManager.hardpointSets.Where(station => station == null || station.name != "SHGT_ArmamentCatalog").ToArray();
        }

        private static StandardLoadout[] Make(AircraftDefinition definition, Aircraft aircraft, HardpointSet[] stations)
        {
            var offered = stations.Select(station => LoadoutHooks.Offered(station, aircraft).Where(mount => mount.jsonKey != null && !Loadouts.IsNuclear(mount.info))
                .GroupBy(mount => mount.jsonKey).ToDictionary(group => group.Key, group => group.First())).ToArray();
            // A cargo bay takes one rack, and each load of units in it counts as an option of its own.
            var cargo = stations.Select((station, i) =>
            {
                WeaponMount rack = offered[i].Values.FirstOrDefault(mount => mount.jsonKey == ReadyCargo.Mount);
                if (rack == null || station.hardpoints.Count > 1 || station.dimensions.x <= 0f) return new Dictionary<string, (WeaponMount Rack, ReadyCargo.Load Load)>();
                return ReadyCargo.For(station, definition.value).Select((load, n) => (Key: "cargo " + n, Rack: rack, Load: load)).ToDictionary(load => load.Key, load => (load.Rack, load.Load));
            }).ToArray();
            Loadout.Mount MountOf(int i, string key) => cargo[i].TryGetValue(key, out var bay) ? new Loadout.Mount(bay.Rack, new CargoLoad(bay.Load.Units.ToList())) : new Loadout.Mount(offered[i][key]);

            float fuel = definition.unitPrefab.GetComponentsInChildren<FuelTank>(true).Sum(tank => Capacity(tank));
            float room = (definition.aircraftInfo != null ? definition.aircraftInfo.maxWeight : 0f) * WeightShare - EmptyWeight(definition.unitPrefab);
            bool limited = room > fuel * LeastFuel;
            if (!limited) Plugin.Log.LogWarning($"{definition.unitName} is over its maximum takeoff weight without any weapons, so its ready-made loadouts have no weight limit.");
            var craft = new LoadoutPlanner.Craft
            {
                Key = definition.jsonKey,
                Price = definition.value,
                Heavy = UnitTables.Heavy.Contains(definition.jsonKey),
                Real = UnitTables.Chosen.ContainsKey(definition.jsonKey) || UnitTables.AlsoReal.Contains(definition.jsonKey),
                Own = UnitTables.Own.TryGetValue(definition.jsonKey, out string own) ? LoadoutPlanner.OwnOf(own) : new Dictionary<string, string[]>(),
                TakesDronesBack = offered.Any(station => station.Keys.Any(DroneBays.ComesBack)),
                Payload = limited ? room - fuel * LeastFuel : 0f,
                Stations = stations.Select((station, i) => new LoadoutPlanner.Station
                {
                    Name = station?.name ?? "",
                    Points = Math.Max(station?.hardpoints?.Count ?? 1, 1),
                    Blocks = station?.precludingHardpointSets?.Select(other => (int)other).ToArray() ?? Array.Empty<int>(),
                    Options = offered[i].Values.Where(mount => !mount.Cargo && !(mount.Troops && cargo[i].Values.Any(load => load.Load.Kind == ReadyCargo.Troops))).Select(Option).Concat(cargo[i].Select(load => new LoadoutPlanner.Option
                    {
                        Key = load.Key, Weapon = load.Value.Load.Kind, Rack = load.Value.Load.Kind, Rounds = load.Value.Load.Units.Count,
                        Cost = load.Value.Load.Cost, Mass = load.Value.Load.Mass, Sort = LoadoutPlanner.Sort.Cargo
                    })).ToArray()
                }).ToArray()
            };
            if (craft.Stations.All(station => station.Options.All(option => option.Sort == LoadoutPlanner.Sort.Other))) return Array.Empty<StandardLoadout>();
            if (!UnitTables.Wanted.TryGetValue(craft.Key, out string wanted)) wanted = LoadoutPlanner.Usual(definition.roleIdentity.antiAir, definition.roleIdentity.antiSurface);

            float usual = OwnFuel(definition.aircraftParameters);
            return LoadoutPlanner.All(craft, wanted).Select(plan => new StandardLoadout
            {
                Name = plan.Job,
                loadout = new Loadout(plan.Racks.Select((rack, i) => rack == null ? Loadout.Mount.Empty : MountOf(i, rack.Key)).ToList()),
                disabled = !plan.ForAi || plan.Racks.Any(rack => rack != null && rack.Sort == LoadoutPlanner.Sort.Cargo && rack.Weapon != ReadyCargo.Troops) || plan.Racks.Select((rack, i) => rack == null ? null : MountOf(i, rack.Key).WeaponMount).Any(mount => mount != null && TooMuchForAi(mount)),
                FuelRatio = limited && fuel > 0f ? Mathf.Clamp((room - plan.Mass) / fuel, LeastFuel, Math.Max(usual, LeastFuel)) : usual
            }).ToArray();
        }

        /// <summary>
        /// Without fuel and weapons, added up from its parts as the hangar does. The empty weight that the encyclopedia
        /// shows is often another aircraft's: the C-75 weighs 173 t, not 70 t.
        /// </summary>
        private static float EmptyWeight(GameObject prefab)
        {
            return prefab.GetComponentsInChildren<UnitPart>(true).Sum(part => part.mass);
        }

        /// <summary>
        /// A rack's own mass figure can be older than its number of rounds. The Ibis's squad of eight says 20 t there, but the
        /// game weighs a squad by its soldiers.
        /// </summary>
        internal static float MassOf(WeaponMount mount)
        {
            MountedTroops[] squads = mount.Troops && mount.info != null && mount.prefab != null ? mount.prefab.GetComponentsInChildren<MountedTroops>(true) : Array.Empty<MountedTroops>();
            if (squads.Length > 0) return mount.emptyMass + squads.Sum(squad => squad.GetAmmoTotal()) * mount.info.massPerRound;
            return Math.Max(mount.mass, mount.emptyMass + (mount.info != null ? mount.info.massPerRound * mount.ammo : 0f));
        }

        private static bool TooMuchForAi(WeaponMount mount)
        {
            return Loadouts.IsSuper(mount) || mount.info != null && !mount.info.mountedUnit && mount.info.costPerRound >= AiMostPerRound;
        }

        private static LoadoutPlanner.Option Option(WeaponMount mount)
        {
            string weapon = mount.Troops ? ReadyCargo.Troops : mount.info != null ? Loadouts.BaseName(mount.info.weaponName) : "", rack = Loadouts.BaseName(mount.mountName);
            return new LoadoutPlanner.Option
            {
                Key = mount.jsonKey, Weapon = weapon, Rack = rack, Rounds = mount.ammo,
                Cost = mount.emptyCost + (mount.info != null ? mount.info.costPerRound * mount.ammo : 0f),
                Mass = MassOf(mount),
                Sort = SortOf(mount, LoadoutPlanner.Knows(weapon) || LoadoutPlanner.Knows(rack))
            };
        }

        private static LoadoutPlanner.Sort SortOf(WeaponMount mount, bool named)
        {
            WeaponInfo info = mount.info;
            if (mount.tailHook) return LoadoutPlanner.Sort.Hook;
            if (mount.countermeasure) return LoadoutPlanner.Sort.Flares;
            if (info != null && info.jammer) return LoadoutPlanner.Sort.Jammer;
            if (named || info != null && info.mountedUnit) return LoadoutPlanner.Sort.Weapon;
            if (mount.Troops || info != null && info.jato) return LoadoutPlanner.Sort.Cargo;
            if (mount.Cargo || mount.slingloadHook || info != null && (info.cargo || info.troops || info.sling)) return LoadoutPlanner.Sort.Other;
            if (mount.radar) return LoadoutPlanner.Sort.Radar;
            if (info == null) return LoadoutPlanner.Sort.Other;
            if (info.missile || info.bomb || info.glideBomb) return LoadoutPlanner.Sort.Weapon;
            if (info.energy) return LoadoutPlanner.Sort.Laser;
            if (info.gun) return LoadoutPlanner.Sort.Gun;
            return LoadoutPlanner.Sort.Other;
        }

        /// <summary>
        /// Lists every ready-made loadout in ModpackBalance-ready.tsv, with the pylons of each station, and warns about armed aircraft that have none of
        /// their own, such as a new mod's.
        /// </summary>
        internal static void WriteReport(Encyclopedia book)
        {
            if (!on) return;
            try
            {
                var text = new StringBuilder();
                var usual = new List<string>();
                var none = new List<string>();
                var weapons = new HashSet<WeaponInfo>();
                foreach (AircraftDefinition definition in book.aircraft.Where(a => a != null && a.jsonKey != null && !UnitTables.AiOnly.ContainsKey(a.jsonKey)))
                {
                    Aircraft aircraft = Prefab(definition);
                    if (aircraft == null) continue;
                    StandardLoadout[] made = For(definition);
                    if (made.Length > 0) Line(text, new[] { "points", definition.jsonKey }.Concat(Stations(aircraft).Select(station => Number(station?.hardpoints?.Count ?? 1))));
                    foreach (StandardLoadout entry in made)
                    {
                        Line(text, new[] { "loadout", definition.jsonKey, entry.Name, entry.disabled ? "1" : "0", Number(entry.FuelRatio) }
                            .Concat(entry.loadout.mounts.Select(mount => mount.WeaponMount != null ? mount.WeaponMount.jsonKey : "")));
                        for (int i = 0; i < entry.loadout.mounts.Count; i++)
                            if (entry.loadout.mounts[i].CargoLoad != null) Line(text, new[] { "cargo", definition.jsonKey, entry.Name, Number(i), string.Join(",", entry.loadout.mounts[i].CargoLoad.CarriedUnits) });
                        weapons.UnionWith(entry.loadout.mounts.Where(mount => mount.WeaponMount != null && mount.WeaponMount.info != null).Select(mount => mount.WeaponMount.info));
                    }
                    if (made.Length == 0 && Stations(aircraft).Any(station => LoadoutHooks.Offered(station, aircraft).Any(mount => mount.info != null && (mount.info.missile || mount.info.bomb)))) none.Add(definition.unitName);
                    else if (made.Length > 0 && !UnitTables.Wanted.ContainsKey(definition.jsonKey)) usual.Add(definition.unitName);
                }
                foreach (WeaponInfo weapon in weapons)
                    Line(text, new[] { "weapon", weapon.weaponName, Number(weapon.effectiveness.antiAir), Number(weapon.effectiveness.antiSurface), Number(weapon.effectiveness.antiRadar) });

                string file = text.ToString();
                if (file == lastFile) return;
                lastFile = file;
                File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "ModpackBalance-ready.tsv"), file);
                if (none.Count > 0) Plugin.Log.LogWarning($"No ready-made loadout fits: {string.Join(", ", none)}.");
                if (usual.Count > 0) Plugin.Log.LogInfo($"General ready-made loadouts, because units/aircraft.toml has no record of them: {string.Join(", ", usual)}.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not list the ready-made loadouts: {ex}");
            }
        }

        private static void Line(StringBuilder text, IEnumerable<string> cells)
        {
            text.Append(string.Join("\t", cells)).Append('\n');
        }

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
