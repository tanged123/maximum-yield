using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector;

/// <summary>Voices on the radio that react to the battle: the stories of the pack's missions, and packs for every mission.</summary>
[BepInPlugin("tanged123.radiodirector", "Radio Director", "1.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log = new ManualLogSource("Radio Director");
    internal static MonoBehaviour Host { get; private set; }
    internal static ConfigEntry<bool> Enabled { get; private set; }
    internal static ConfigEntry<Amount> Reactions { get; private set; }
    internal static ConfigEntry<float> Volume { get; private set; }

    private void Awake()
    {
        Log = Logger;
        Host = this;
        Enabled = Config.Bind("Radio", "Enabled", true, "Characters talk on the radio in the missions that have a story. From the next mission on.");
        Reactions = Config.Bind("Radio", "Reactions In Every Mission", Amount.Normal,
            "How much pilots and crews talk about the battle, in every mission. Low leaves out most of the background talk. From the next mission on.");
        Volume = Config.Bind("Radio", "Volume", 0.9f, new ConfigDescription("How loud they are.", new AcceptableValueRange<float>(0f, 1f)));
        Speech.ReadPacks(Path.Combine(Path.GetDirectoryName(Info.Location), "packs"));
        var harmony = new Harmony(Info.Metadata.GUID);
        Events.Install(harmony);
        Battlefield.BattleWatch.Install(harmony);
    }

    private void Start() => Battlefield.RtsWatch.Install();

    private void Update()
    {
        Speech.Update(this);
        Events.Update();
        Battlefield.BattleWatch.Update();
    }
}

/// <summary>How much of the talk that belongs to no story is wanted.</summary>
public enum Amount
{
    Off,
    Low,
    Normal
}
