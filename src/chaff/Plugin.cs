using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace Chaff;

/// <summary>Gives older jets chaff, and makes chaff work well against old radar missiles, poorly against modern ones and never better than ECM.</summary>
[BepInPlugin("tanged123.chaff", "Chaff", "1.0.1")]
[BepInDependency("tanged123.vanillaweapons", BepInDependency.DependencyFlags.SoftDependency)] // it first takes the MiG-29s' own rules for chaff away
public sealed class Plugin : BaseUnityPlugin
{
    private static ManualLogSource log;
    private static readonly HashSet<string> Said = new();

    private void Awake()
    {
        log = Logger;
        ConfigEntry<bool> on = Config.Bind("Chaff", "Enabled", true,
            "Older jets carry chaff, and it weakens their echo for radar missiles a little less than ECM does. " +
            "Off: only the MiG-29s carry chaff, with the game's rules. Needs a restart.");
        if (!on.Value) return;
        var harmony = new Harmony(Info.Metadata.GUID);
        try
        {
            Clouds.Install(harmony);
            Dispensers.Install(harmony);
            Computer.Install(harmony);
            Logger.LogInfo($"On: chaff for {UnitTables.Bundles.Count} older jets and the MiG-29s");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogError($"Off: the game is different in this version, so its own chaff stays. {problem}");
        }
    }

    /// <summary>One line in the log for each topic, however often it comes up.</summary>
    internal static void Once(string topic, string line, bool fault = false)
    {
        if (Said.Add(topic)) log?.Log(fault ? LogLevel.Error : LogLevel.Info, line);
    }
}
