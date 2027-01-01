using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace ModpackBalance
{
    /// <summary>
    /// Corrects stats that modded aircraft, weapons and ships copied from the vanilla unit they were made from.
    /// It only changes numbers in memory. The other mods' files stay as their authors made them.
    ///
    /// Hardly anything runs during flight, only <see cref="SpeedLimits"/>. The numbers are written when the game loads its unit list, each time a mod sorts
    /// that list, and when a scene loads, which catches units that a mod adds late.
    /// </summary>
    [BepInPlugin(Guid, "Modpack Balance", "1.88.2")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.modpackbalance";

        internal static ManualLogSource Log;

        private static Balance balance;
        private static Encyclopedia book;
        private static string lastMissing = "", lastUndescribed = "";

        private static Settings settings;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            settings = new Settings(Config);
            balance = new Balance(settings);
            HangarInfo.Use(settings);
            harmony = new Harmony(Guid);

            // Last in line, because several mods write their own prices in these same two places.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = int.MinValue });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), nameof(Encyclopedia.SortByValue)),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeSort)) { priority = int.MinValue });
            LoadoutHooks.Install(harmony, settings);
            if (settings.HideUnused) UnusedWeapons.Install(harmony);
            if (settings.ClearNames) UnitNames.Install(harmony);
            if (settings.HonestOverspeed) Overspeed.Install(harmony);
            if (settings.EngineLimits) SpeedLimits.Install(harmony);
            if (settings.SubmarinesAiOnly) AiOnly.Install(harmony);
            if (settings.RankSeven) Ranks.Install(harmony, settings.RankSevenScore);
            if (settings.FewerShipHypersonics) ShipMissiles.Install(harmony, settings.ShipHypersonicShare, settings.ShipHypersonicSeconds);
            if (settings.BastionRacks)
            {
                BastionRacks.Install(harmony);
                BastionDrones.Install(harmony);
            }
            if (settings.ReadyLoadouts) ReadyLoadouts.Install(harmony);
            if (settings.MoreDrones)
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedUnit), nameof(MountedUnit.AttachToHardpoint)),
                    prefix: new HarmonyMethod(typeof(DroneBays), nameof(DroneBays.BeforeAttach)));
            SceneManager.sceneLoaded += SceneLoaded;
        }

        /// <summary>By now every other plugin has been loaded, so their code can be found.</summary>
        private void Start()
        {
            OtherMods.Patch(harmony, settings);
        }

        private static void ListLoaded(Encyclopedia __instance)
        {
            book = __instance;
            Run("unit list loaded", sort: true);
        }

        private static void BeforeSort(Encyclopedia __instance)
        {
            book = __instance;
            Run("unit list sorted", sort: false);
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SpeedLimits.Forget();
            // Asking the game for the list before it is ready would load it too early, so wait until it was seen.
            if (book == null) return;
            OtherMods.FillBays(book);
            Run("scene loaded", sort: true);
            ReportMissing();
            var watch = Stopwatch.StartNew();
            int ready = ReadyLoadouts.SetDefaults(book);
            if (ready > 0) Log.LogInfo($"{ready} aircraft now start with a ready-made loadout, took {watch.Elapsed.TotalMilliseconds:0} ms.");
            if (settings.Phantom && Phantom.SetAiLoadouts(book)) Log.LogInfo("F-4E: AI pilots use the ready-made loadouts.");
            LoadoutHooks.WriteReport(book);
            ReadyLoadouts.WriteReport(book);
            UnitStats.WriteReport(book);
        }

        private static void Run(string reason, bool sort)
        {
            try
            {
                var watch = Stopwatch.StartNew();
                int drones = settings.MoreDrones ? DroneBays.AddOptions(book) : 0;
                if (drones > 0) Log.LogInfo($"{drones} drone options added ({reason}).");
                int counters = settings.SatelliteCounters ? Counters.AddOptions(book, settings) : 0;
                if (counters > 0) Log.LogInfo($"{counters} satellite counters added ({reason}).");
                int racks = settings.NemesisRacks ? NemesisRacks.AddOptions(book) : 0;
                if (racks > 0) Log.LogInfo($"{racks} bigger Nemesis racks added ({reason}).");
                int sabres = settings.FillWeaponGaps ? SabreRacks.AddOptions(book) : 0;
                if (sabres > 0) Log.LogInfo($"{sabres} racks of Sabres added to the XF-72's bays ({reason}).");
                int gaps = settings.FillWeaponGaps ? WeaponGaps.AddOptions(book) : 0;
                if (gaps > 0) Log.LogInfo($"{gaps} weapon options added where too few were on offer ({reason}).");
                int names = settings.ClearNames ? WeaponGaps.ClearNames(book) + UnitNames.Apply(book) + NuclearNames.Apply(book) : 0;
                if (names > 0) Log.LogInfo($"{names} names cleared up ({reason}).");
                int texts = settings.ClearNames ? Descriptions.Fill(book) : 0;
                if (texts > 0) Log.LogInfo($"{texts} empty descriptions filled ({reason}).");
                int bays = settings.BastionRacks ? BastionRacks.AddOptions(book) : 0;
                if (bays > 0) Log.LogInfo($"{bays} loads added to the Bastion's bays ({reason}).");
                int flankers = settings.Flankers ? Flankers.Apply(book) : 0;
                if (flankers > 0) Log.LogInfo($"J-16 and Su-30VXN: {flankers} numbers set, radar {Flankers.J16RadarRange / 1000f:0} km and {Flankers.Su30GLimit} G ({reason}).");
                int speeds = settings.EngineLimits ? SpeedLimits.ShowSpeeds(book) : 0;
                if (speeds > 0) Log.LogInfo($"{speeds} jets have engines that fade out near their top speed ({reason}).");
                int lighter = settings.PlaneArmour ? PlaneArmour.Apply(book) : 0;
                if (lighter > 0) Log.LogInfo($"{lighter} jets have the armour of their neighbours ({reason}).");
                if (settings.ArsenalShip && ArsenalShip.Apply(book)) Log.LogInfo($"Atlas Class Arsenal Ship: {ArsenalShip.Missiles} anti-ship missiles ({reason}).");
                int changed = balance.Apply(book);
                foreach (string armed in settings.FillWeaponGaps ? WeaponGaps.FillLoadouts(book) : new List<string>()) Log.LogInfo($"{armed} gets a first loadout ({reason}).");
                if (changed == 0) return;
                Log.LogInfo($"{changed} numbers set ({reason}), took {watch.Elapsed.TotalMilliseconds:0.0} ms.");
                if (sort) book.SortByValue();
            }
            catch (Exception ex)
            {
                Log.LogError($"Could not apply the balance changes ({reason}): {ex}");
            }
        }

        private static void ReportMissing()
        {
            string missing = string.Join(", ", balance.Missing(book).OrderBy(key => key, StringComparer.Ordinal));
            if (missing != lastMissing && missing.Length > 0) Log.LogInfo($"Not in the game, so left out: {missing}.");
            lastMissing = missing;

            string undescribed = Descriptions.Missing(book);
            if (undescribed != lastUndescribed && undescribed.Length > 0) Log.LogInfo($"Without a description: {undescribed}.");
            lastUndescribed = undescribed;
        }
    }
}
