using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// NO Aces High measures each kind of aircraft when the first ace flies it, once for all time. That takes up to half a minute,
    /// in which the ace has neither paint nor emblem. This has it measure the aces' jets one after the other while a mission runs.
    /// </summary>
    internal sealed class ShapesAhead
    {
        /// <summary>Seconds after a mission starts, and between two jets. The mod spreads the work over many frames by itself.</summary>
        private const float Start = 30f, Pause = 10f;

        private readonly Func<IEnumerable<AircraftDefinition>> jets;
        private readonly ManualLogSource log;
        private readonly ConfigEntry<bool> painting;
        private readonly MethodInfo getAirframe, key;
        private readonly string folder;
        private readonly HashSet<string> tried = new HashSet<string>();

        /// <summary>Throws if an update of the mod renamed something.</summary>
        internal ShapesAhead(Assembly aces, Func<IEnumerable<AircraftDefinition>> jets, ManualLogSource log)
        {
            this.jets = jets;
            this.log = log;
            Type Find(string name) => aces.GetType("NOAcesHigh." + name, true);
            painting = (ConfigEntry<bool>)AccessTools.DeclaredField(Find("Plugin"), "GeneratedLiveries").GetValue(null);
            getAirframe = AccessTools.DeclaredMethod(Find("LiveryForge"), "GetAirframe") ?? throw new MissingMethodException("LiveryForge", "GetAirframe");
            key = AccessTools.Method(Find("AirframeChecklist"), "Key", new[] { typeof(AircraftDefinition) }) ?? throw new MissingMethodException("AirframeChecklist", "Key");
            folder = (string)AccessTools.PropertyGetter(Find("LiveryAirframe"), "Folder").Invoke(null, null);
        }

        internal IEnumerator Run()
        {
            float running = 0f;
            while (true)
            {
                yield return new WaitForSecondsRealtime(Pause);
                running = MissionManager.IsRunning ? running + Pause : 0f;
                if (running < Start || !painting.Value) continue;
                AircraftDefinition jet = Next();
                if (jet == null) continue;
                // Nothing to do with the answer: the mod saves it.
                Type answer = getAirframe.GetParameters()[1].ParameterType;
                Delegate nothing = Delegate.CreateDelegate(answer, this, typeof(ShapesAhead).GetMethod(nameof(Take), BindingFlags.Instance | BindingFlags.NonPublic));
                yield return (IEnumerator)getAirframe.Invoke(null, new object[] { jet, nothing, null, false });
            }
        }

        private void Take(object airframe) { }

        /// <summary>The next jet whose shape isn't on disk. Each is tried once, because some can't be read.</summary>
        private AircraftDefinition Next()
        {
            try
            {
                string[] known = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.bin").Select(Path.GetFileName).ToArray() : new string[0];
                return jets().FirstOrDefault(jet => jet.unitPrefab != null && !Saved(known, (string)key.Invoke(null, new object[] { jet })) && tried.Add(jet.jsonKey));
            }
            catch (Exception ex)
            {
                if (tried.Add("")) log.LogWarning("The aces' jets can't be measured ahead of time, so the first of a kind gets its paint late: " + ex);
                return null;
            }
        }

        /// <summary>The mod names a file after the jet, a dash and 16 characters for its shape.</summary>
        internal static bool Saved(IEnumerable<string> files, string jet) =>
            files.Any(file => file.StartsWith(jet + "-", StringComparison.OrdinalIgnoreCase) && file.LastIndexOf('-') == jet.Length);
    }
}
