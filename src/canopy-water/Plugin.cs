using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace CanopyWater;

/// <summary>
/// Puts Better Weather's water on canopies and aircraft on top of the weather of Dawn Visual Pack. Alone, either mod works as its
/// author made it; together they would both drive the sky, so Better Weather keeps nothing but that water.
/// </summary>
[BepInPlugin("tanged123.canopywater", "Canopy Water", "1.1.1")]
[BepInDependency(BetterWeatherId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(DawnId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string BetterWeatherId = "local.betterweather", DawnId = "com.dawnvisualpack.environment";

    private void Awake()
    {
        if (!Chainloader.PluginInfos.TryGetValue(BetterWeatherId, out PluginInfo rain) || rain.Instance == null
            || !Chainloader.PluginInfos.TryGetValue(DawnId, out PluginInfo dawn) || dawn.Instance == null)
        {
            Logger.LogInfo("Better Weather and Dawn aren't both running, so there is nothing to do.");
            return;
        }

        var ours = new Harmony(Info.Metadata.GUID);
        try
        {
            // Everything is looked up first: a changed version of either mod must not end up half switched off.
            var water = new RainOnly(rain.Instance);
            var sky = new DawnRain(AppDomain.CurrentDomain.GetAssemblies());
            water.TakeSkyAway();
            water.Install(ours);
            sky.Install(ours);
            RainOnly.Rain = sky.AtTheCamera;
            Logger.LogInfo("Ready: the water on canopies and aircraft is Better Weather's, all other weather is Dawn's.");
        }
        catch (Exception e)
        {
            ours.UnpatchSelf();
            RainOnly.SwitchOff(rain.Instance);
            Logger.LogError($"Off: Better Weather or Dawn is different in this version. Better Weather is switched off, the canopy has Dawn's own rain. {e}");
            return;
        }

        try
        {
            new WetPaving(AppDomain.CurrentDomain.GetAssemblies(), Logger).Install(ours);
        }
        catch (Exception e)
        {
            Logger.LogError($"Runways and roads stay dry, Dawn is different in this version. {e}");
        }
    }
}
