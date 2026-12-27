using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector;

/// <summary>Voices on the radio that react to the battle: the stories of the pack's missions, and packs for every mission.</summary>
[BepInPlugin("tanged123.radiodirector", "Radio Director", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log = new ManualLogSource("Radio Director");
    internal static MonoBehaviour Host { get; private set; }
    internal static ConfigEntry<bool> Enabled { get; private set; }
    internal static ConfigEntry<bool> General { get; private set; }
    internal static ConfigEntry<float> Volume { get; private set; }

    private void Awake()
    {
        Log = Logger;
        Host = this;
        Enabled = Config.Bind("Radio", "Enabled", true, "Characters talk on the radio in the missions that have a story. From the next mission on.");
        General = Config.Bind("Radio", "Reactions In Every Mission", true, "Pilots and crews react to the battle in every mission. From the next mission on.");
        Volume = Config.Bind("Radio", "Volume", 0.9f, new ConfigDescription("How loud they are.", new AcceptableValueRange<float>(0f, 1f)));
        try
        {
            Speech.ReadPacks(Path.Combine(Path.GetDirectoryName(Info.Location), "packs"));
            Events.Install(new Harmony(Info.Metadata.GUID));
        }
        catch (Exception e) { Log.LogError($"No voices, the game goes on without them: {e}"); }
    }

    private void Update()
    {
        try
        {
            Speech.Update(this);
            Events.Update();
        }
        catch (Exception e) { Speech.GiveUp(e); }
    }
}
