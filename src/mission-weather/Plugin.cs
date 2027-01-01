using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace MissionWeather;

/// <summary>Weather and time of day come from the mission, and are changed on the Customize Mission page, not during a flight.</summary>
[BepInPlugin("tanged123.missionweather", "Mission Weather", "1.0.0")]
[BepInDependency(ClientEffects.Id, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(ClientEffects.Id))
        {
            Logger.LogInfo("Client Effects & Weather isn't installed: nothing to do");
            return;
        }
        var harmony = new Harmony(Info.Metadata.GUID);
        try
        {
            ClientEffects.Install(harmony);
            Logger.LogInfo("Ready: weather and time of day are the mission's");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning($"Off: Client Effects & Weather is different, so it sets the weather as before ({problem.Message})");
        }
    }
}
