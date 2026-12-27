using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Leaves missiles and bombs out of the encyclopedia that hang on racks which no aircraft of the pack is offered, and that
    /// no unit has built in. They stay loaded, so missions, saved loadouts and other players' games still find them.
    /// </summary>
    internal static class UnusedWeapons
    {
        /// <summary>
        /// StarFront's rocket, its two satellites and the rod one of them drops. They are missiles only for the game's code: nothing
        /// carries them, they still have the Piledriver's description, and the page lays the rocket down across the hangars.
        /// </summary>
        private static readonly HashSet<string> Spacecraft = new HashSet<string> { "SF_Rocket", "SF_EyeballMk3", "SF_StrikeSatellite", "SF_Impactor" };

        private static HashSet<MissileDefinition> unused = new HashSet<MissileDefinition>();
        private static (int, int) checkedFor;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EncyclopediaBrowser), nameof(EncyclopediaBrowser.SelectMissiles)),
                prefix: new HarmonyMethod(typeof(UnusedWeapons), nameof(BeforeList)), finalizer: new HarmonyMethod(typeof(UnusedWeapons), nameof(AfterList)));
        }

        /// <summary>The page copies the game's list when it opens, so it gets a shorter one for that moment.</summary>
        private static void BeforeList(out List<MissileDefinition> __state)
        {
            Encyclopedia book = Encyclopedia.i;
            __state = book.missiles;
            try
            {
                if (checkedFor != (book.missiles.Count, book.weaponMounts.Count))
                {
                    var watch = Stopwatch.StartNew();
                    unused = Find(book);
                    unused.UnionWith(book.missiles.Where(copy => copy != null && copy.jsonKey != null && Copies.TryGetValue(copy.jsonKey, out string shown)
                        && book.missiles.Any(missile => missile != null && missile.jsonKey == shown && !unused.Contains(missile))).ToArray());
                    checkedFor = (book.missiles.Count, book.weaponMounts.Count);
                    Plugin.Log.LogInfo($"Encyclopedia: {unused.Count} of {book.missiles.Count} missiles and bombs left out, nothing in the pack carries them, took {watch.Elapsed.TotalMilliseconds:0} ms: "
                        + string.Join(", ", unused.Select(missile => missile.unitName).OrderBy(name => name, StringComparer.Ordinal)));
                }
                if (unused.Count > 0) book.missiles = book.missiles.Where(missile => !unused.Contains(missile)).ToList();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not tell which weapons are unused, so the encyclopedia lists all: {ex}");
            }
        }

        private static void AfterList(List<MissileDefinition> __state)
        {
            if (__state != null) Encyclopedia.i.missiles = __state;
        }

<<<<<<< HEAD
        /// <summary>A missile that is on no rack at all is never unused, spacecraft aside: it may be the warhead of another one.</summary>
=======
        /// <summary>The same weapon a second time, from another aircraft's mod, by key: the one that the encyclopedia shows.</summary>
        private static readonly Dictionary<string, string> Copies = new Dictionary<string, string> { { "ADA01B_MPBM", "ADFX02_MPBM" } };

        /// <summary>A missile that is on no rack at all is never unused: it may be the warhead of another one.</summary>
>>>>>>> origin/main
        internal static HashSet<MissileDefinition> Find(Encyclopedia book)
        {
            var used = new HashSet<WeaponInfo>();
            foreach (AircraftDefinition aircraft in book.aircraft.Where(aircraft => aircraft != null && aircraft.unitPrefab != null && !aircraft.NotAllowed(false)))
            {
                if (!aircraft.unitPrefab.TryGetComponent(out Aircraft prefab) || prefab.weaponManager == null || prefab.weaponManager.hardpointSets == null) continue;
                foreach (WeaponMount mount in prefab.weaponManager.hardpointSets.SelectMany(station => LoadoutHooks.Offered(station, prefab)))
                {
                    used.Add(mount.info);
                    AddBuiltIn(used, mount.prefab);
                }
            }
            foreach (UnitDefinition unit in book.aircraft.Cast<UnitDefinition>().Concat(book.vehicles).Concat(book.ships).Concat(book.buildings))
                if (unit != null) AddBuiltIn(used, unit.unitPrefab);

            // Copies made by mods can share the prefab but not the definition, or the other way round.
            var usedPrefabs = new HashSet<GameObject>(Prefabs(used));
            var usedDefinitions = new HashSet<UnitDefinition>(usedPrefabs.Select(Definition).Where(definition => definition != null));
            var onRacks = new HashSet<GameObject>(Prefabs(book.weaponMounts.Where(mount => mount != null).Select(mount => mount.info)));
            return new HashSet<MissileDefinition>(book.missiles.Where(missile => missile != null && missile.unitPrefab != null && (Spacecraft.Contains(missile.jsonKey)
                || onRacks.Contains(missile.unitPrefab) && !usedPrefabs.Contains(missile.unitPrefab) && !usedDefinitions.Contains(missile))));
        }

        private static void AddBuiltIn(HashSet<WeaponInfo> used, GameObject prefab)
        {
            if (prefab == null) return;
            foreach (Weapon weapon in prefab.GetComponentsInChildren<Weapon>(true)) used.Add(weapon.info);
        }

        private static IEnumerable<GameObject> Prefabs(IEnumerable<WeaponInfo> weapons)
        {
            return weapons.Where(info => info != null && info.weaponPrefab != null).Select(info => info.weaponPrefab);
        }

        private static UnitDefinition Definition(GameObject prefab)
        {
            return prefab.TryGetComponent(out Missile missile) ? missile.definition : null;
        }
    }
}
