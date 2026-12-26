using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace F15Eagle
{
    /// <summary>
    /// Adds an F-15E and a plain F-15 next to the F-15EX/MTD of the Macmillan pack. It copies the finished F-15EX in memory
    /// each time the game starts, for its physics, controls and cockpit, dresses the copies in another model, and gives them
    /// their own numbers. Nothing of that mod is changed on disk or included here, and without it this plugin does nothing.
    ///
    /// If a new version of the F-15EX looks different, or a file of the model is missing, building fails with a line in the
    /// log and only these aircraft are missing.
    /// </summary>
    [BepInPlugin(Guid, "F-15 Eagle", "2.0.2")]
    [BepInDependency(ExGuid)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Guid = "tanged123.f15eagle";
        internal const string ExGuid = "local.f15ex.mtd";

        internal static ManualLogSource Log;

        private static readonly Dictionary<Variant, AircraftDefinition> Built = new Dictionary<Variant, AircraftDefinition>();
        private static string folder;
        private static bool failed;

        private void Awake()
        {
            folder = Path.GetDirectoryName(Info.Location);
            if (!GameManager.IsHeadless) PackedFile.Prepare(folder);
            Apply(new Harmony(Guid), Logger);
        }

        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            Log = log;
            // Right after the F-15EX is registered, and before the mods that add weapons to every aircraft in the list.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded))
                {
                    after = new[] { ExGuid },
                    before = new[] { "com.nikkorap.UnrestrictedWeapons", "com.nikkorap.UnrestrictedWeapons_1.4.0", "com.nikkorap.UnrestrictedWeapons_1.5.0" }
                });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.AddHangar)),
                prefix: new HarmonyMethod(typeof(Hangars), nameof(Hangars.BeforeAddHangar)) { after = new[] { ExGuid } });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Turbojet), "FixedUpdate"),
                prefix: new HarmonyMethod(typeof(EagleEngines), nameof(EagleEngines.BeforeEngine)) { after = new[] { ExGuid } });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetLiveryKey)),
                prefix: new HarmonyMethod(typeof(Livery), nameof(Livery.BeforeSetLivery)));
            ExLinks.Install(harmony);
        }

        private static void ListLoaded(Encyclopedia __instance)
        {
            // The game can load its list again. The aircraft are then still in it, or have to be entered again.
            if (failed || Variant.All.All(variant => Encyclopedia.Lookup.ContainsKey(variant.Key))) return;
            if (Built.Count == 0)
            {
                if (!Encyclopedia.Lookup.TryGetValue(Eagle.ExKey, out UnitDefinition ex) || !(ex is AircraftDefinition original))
                {
                    Log.LogWarning("No F-15E: the F-15EX/MTD is not in the game's list.");
                    return;
                }
                BuildAll(original);
            }
            foreach (AircraftDefinition aircraft in Built.Values)
                if (!Encyclopedia.Lookup.ContainsKey(aircraft.jsonKey)) Register(__instance, aircraft);
        }

        /// <summary>One that can't be built leaves the other alone.</summary>
        private static void BuildAll(AircraftDefinition original)
        {
            Kit kit;
            try
            {
                var watch = Stopwatch.StartNew();
                kit = GameManager.IsHeadless ? null : new Kit(folder, original.unitPrefab.GetComponent<Aircraft>());
                Log.LogInfo($"Model and paint read in {watch.Elapsed.TotalMilliseconds:0} ms.");
            }
            catch (Exception ex)
            {
                failed = true;
                Log.LogError($"No F-15E: the model could not be read. {ex}");
                return;
            }
            // The pack fits its breakaway surfaces a moment after it registers the F-15EX. The copies need them too.
            ExLinks.FinishPrefab(original);
            foreach (Variant variant in Variant.All)
            {
                try
                {
                    var watch = Stopwatch.StartNew();
                    AircraftDefinition aircraft = Eagle.Build(original, variant, kit);
                    Hangars.Add(aircraft);
                    Built.Add(variant, aircraft);
                    Log.LogInfo($"{variant.Name} built from the {original.unitName} in {watch.Elapsed.TotalMilliseconds:0} ms.");
                }
                catch (Exception ex)
                {
                    Log.LogError($"No {variant.Name}: the installed F-15EX/MTD is not the version this was made for (1.2.23). {ex}");
                }
            }
            failed = Built.Count == 0;
        }

        private static void Register(Encyclopedia book, AircraftDefinition aircraft)
        {
            ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
            book.IndexLookup.Add(aircraft);
            book.aircraft.Add(aircraft);
            Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
            book.SortByValue();
            AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
        }
    }
}
