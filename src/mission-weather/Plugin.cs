using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace MissionWeather;

/// <summary>Weather and time of day come from the mission, and are changed on the Customize Mission page, not during a flight.</summary>
[BepInPlugin("tanged123.missionweather", "Mission Weather", "1.1.0")]
[BepInDependency(ClientEffects.Id, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Dawn.Id, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        Cover("Client Effects & Weather", ClientEffects.Id, (harmony, _) => ClientEffects.Install(harmony));
        Cover("Dawn", Dawn.Id, (harmony, dawn) =>
        {
            Dawn.Install(harmony);
            Dawn.HideSettings(dawn.Config);
        });
    }

    // Each mod on its own, so that a changed version of one doesn't leave the other uncovered.
    private void Cover(string name, string id, Action<Harmony, BaseUnityPlugin> install)
    {
        if (!Chainloader.PluginInfos.TryGetValue(id, out PluginInfo mod) || mod.Instance == null)
        {
            Logger.LogInfo($"{name} isn't installed: nothing to do for it");
            return;
        }
        var harmony = new Harmony(Info.Metadata.GUID + "/" + id);
        try
        {
            install(harmony, mod.Instance);
            Logger.LogInfo($"Ready for {name}: weather and time of day are the mission's");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning($"Off for {name}: it is different, so it sets the weather as before ({problem.Message})");
        }
    }
}
