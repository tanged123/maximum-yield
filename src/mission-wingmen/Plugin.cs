using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MissionWingmen;

/// <summary>Keeps the wingmen that a modpack mission gives the player in the fight, instead of flying home after the first one.</summary>
[BepInPlugin("tanged123.missionwingmen", "Mission Wingmen", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private static ConfigEntry<bool> enabledSetting;

    internal static ManualLogSource Log { get; private set; }

    internal static bool IsOn => enabledSetting.Value;

    private void Awake()
    {
        Log = Logger;
        enabledSetting = Config.Bind("General", "Enabled", true, "Wingmen in the modpack's missions stay with you and fight until they are out of weapons or fuel.");
        var harmony = new Harmony(Info.Metadata.GUID);
        try
        {
            Patches.Install(harmony);
            Logger.LogInfo("Ready: wingmen in the modpack's missions stay in the fight");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning($"Off: the game is different, so wingmen fly home early as before ({problem.Message})");
        }
    }
}
