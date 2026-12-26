using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;

namespace ModpackBalance
{
    /// <summary>
    /// The places where the game asks what a station offers: the hangar's weapon lists and the AI's own choice.
    /// The mission editor still shows everything, so opening an existing mission there changes nothing in it.
    /// </summary>
    internal static class LoadoutHooks
    {
        private static Loadouts loadouts;
        private static string lastReport = "";
        private static readonly HashSet<string> appended = new HashSet<string>();
        private static readonly HashSet<string> failed = new HashSet<string>();
        private static readonly HashSet<string> shown = new HashSet<string>();

        internal static void Install(Harmony harmony, Settings settings)
        {
            if (!settings.HideDuplicates && !settings.LimitQuantities && settings.LoadoutRules.Count == 0 && settings.Chosen.Count == 0 && !settings.F35KeepInside) return;
            loadouts = new Loadouts(settings) { Changed = Append, OwnerMissing = WarnOwnerMissing };
            harmony.Patch(AccessTools.Method(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc)),
                postfix: new HarmonyMethod(typeof(LoadoutHooks), nameof(LeaveOut)) { priority = int.MinValue });
            harmony.Patch(AccessTools.Method(typeof(WeaponSelector), nameof(WeaponSelector.SetValue)),
                prefix: new HarmonyMethod(typeof(LoadoutHooks), nameof(UseTwin)));
            harmony.Patch(AccessTools.Method(typeof(WeaponSelector), nameof(WeaponSelector.Initialize), new[] { typeof(Aircraft), typeof(HardpointSet), typeof(FactionHQ), typeof(Airbase) }),
                prefix: new HarmonyMethod(typeof(LoadoutHooks), nameof(NameAircraft)));
            harmony.Patch(AccessTools.Method(typeof(WeaponSelector), "PopulateOptions"),
                postfix: new HarmonyMethod(typeof(LoadoutHooks), nameof(LogShown)) { priority = int.MinValue });
        }

        /// <summary>Rapid Dragon asks this for every pallet that a cargo plane could load.</summary>
        internal static void AfterAllows(AircraftDefinition plane, WeaponMount pallet, ref bool __result)
        {
            if (__result && loadouts != null) __result = loadouts.MayLoad(plane, pallet);
        }

        private static void NameAircraft(Aircraft aircraft, HardpointSet hardpointSet)
        {
            if (aircraft != null && hardpointSet != null) loadouts.Remember(hardpointSet, aircraft);
        }

        /// <summary>
        /// Records what a hangar list really holds, once per aircraft, station and content. The report is worked out on
        /// the prefabs, so only this shows whether the limits reached the player.
        /// </summary>
        private static void LogShown(Aircraft ___aircraft, HardpointSet ___hardpointSet, List<WeaponMount> ___getCache)
        {
            if (___aircraft == null || ___hardpointSet?.weaponOptions == null || GameManager.gameState == GameState.Editor) return;
            string aircraft = ___aircraft.definition != null ? ___aircraft.definition.unitName : "Unknown aircraft";
            string[] names = ___getCache.Where(mount => mount != null).Select(mount => mount.mountName).ToArray();
            string title = $"{aircraft}, {___hardpointSet.name}: {names.Length} of {___hardpointSet.weaponOptions.Count(mount => mount != null)}";
            string text = $"\n=== Shown in the hangar: {title}\n  {string.Join(", ", names)}\n";
            if (!shown.Add(text)) return;
            Plugin.Log.LogInfo($"Hangar list: {title} weapons shown");
            Append(text);
        }

        private static void LeaveOut(HardpointSet hardpointSet, bool allowEmpty, List<WeaponMount> outAvailable)
        {
            if (GameManager.gameState == GameState.Editor) return;
            Loadouts.Verdict verdict = Judge(hardpointSet);
            if (verdict == null || verdict.Hidden.Count == 0) return;
            outAvailable.RemoveAll(mount => mount != null && verdict.Hidden.ContainsKey(mount));
            if (allowEmpty && outAvailable.Count == 0) outAvailable.Add(null);
        }

        /// <summary>A remembered loadout can name a duplicate that is no longer listed. The same weapon is then selected.</summary>
        private static void UseTwin(HardpointSet ___hardpointSet, ref WeaponMount weaponMount)
        {
            if (weaponMount == null || ___hardpointSet == null || GameManager.gameState == GameState.Editor) return;
            Loadouts.Verdict verdict = Judge(___hardpointSet);
            if (verdict != null && verdict.Twin.TryGetValue(weaponMount, out WeaponMount twin)) weaponMount = twin;
        }

        private static void WarnOwnerMissing(HardpointSet station)
        {
            if (failed.Add("owner of " + station.name)) Plugin.Log.LogWarning($"No aircraft found for a station named {station.name}, so only duplicates are left out there.");
        }

        /// <summary>A mistake here must never keep an aircraft from being armed, so on an error everything is offered.</summary>
        private static Loadouts.Verdict Judge(HardpointSet station)
        {
            if (station?.weaponOptions == null) return null;
            try
            {
                return loadouts.Judge(station);
            }
            catch (Exception ex)
            {
                if (failed.Add(station.name + ex.Message)) Plugin.Log.LogError($"Could not check the weapons of station {station.name}, so all are offered: {ex}");
                return null;
            }
        }

        /// <summary>What a station offers under the rules. Everything, if the rules are switched off.</summary>
        internal static IEnumerable<WeaponMount> Offered(HardpointSet station, Aircraft aircraft)
        {
            if (station?.weaponOptions == null) return Enumerable.Empty<WeaponMount>();
            loadouts?.Remember(station, aircraft);
            Loadouts.Verdict verdict = loadouts != null ? Judge(station) : null;
            return station.weaponOptions.Where(mount => mount != null && (verdict == null || !verdict.Hidden.ContainsKey(mount)));
        }

        private static string ReportFile => Path.Combine(Paths.BepInExRootPath, "ModpackBalance-loadouts.txt");

        /// <summary>Some mods only add their weapons when the hangar opens, after the list was written.</summary>
        private static void Append(string text)
        {
            if (!appended.Add(text)) return; // a mod that keeps swapping its options would fill the file
            try
            {
                File.AppendAllText(ReportFile, text);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not add to the loadout list: {ex.Message}");
            }
        }

        /// <summary>Writes the full list next to the log whenever it has changed.</summary>
        internal static void WriteReport(Encyclopedia book)
        {
            if (loadouts == null) return;
            try
            {
                var watch = Stopwatch.StartNew();
                string report = loadouts.Report(book, out int hidden, out int total);
                if (report == lastReport) return;
                lastReport = report;
                File.WriteAllText(ReportFile, report);
                Plugin.Log.LogInfo($"Loadouts: {hidden} of {total} weapon options left out, listed in {ReportFile}, took {watch.Elapsed.TotalMilliseconds:0.0} ms.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not write the loadout list: {ex}");
            }
        }
    }
}
