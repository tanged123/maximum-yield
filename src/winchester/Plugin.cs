using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace Winchester;

/// <summary>Sends the computer's jets home when they have fired all their missiles, instead of fighting on with the gun until they're shot down.</summary>
[BepInPlugin("tanged123.winchester", "Winchester", "1.0.1")]
public sealed class Plugin : BaseUnityPlugin
{
    private static ConfigEntry<bool> enabledSetting;

    internal static ManualLogSource Log { get; private set; }

    internal static bool IsOn => enabledSetting != null && enabledSetting.Value;

    private void Awake()
    {
        Log = Logger;
        enabledSetting = Config.Bind("General", "Enabled", true, "Computer-flown jets go home when they have no missiles, bombs or rockets left.");
    }

    // Not in Awake: the mods that it asks may load after this one.
    private void Start()
    {
        var harmony = new Harmony(Info.Metadata.GUID);
        try
        {
            OtherMods.Find();
            Patches.Install(harmony);
            Logger.LogInfo("Ready: jets without missiles go home");
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Logger.LogWarning($"Off: the game or another mod is different, so jets fight on with the gun as before ({problem.Message})");
        }
    }
}
