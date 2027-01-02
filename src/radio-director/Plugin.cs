using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector;

/// <summary>Voices on the radio that react to the battle: the stories of the pack's missions, and packs for every mission.</summary>
[BepInPlugin("tanged123.radiodirector", "Radio Director", "1.5.15")]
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
        try
        {
            Speech.ReadPacks(Packs);
            Speech.ReadHeard();
            var harmony = new Harmony(Info.Metadata.GUID);
            Events.Install(harmony);
            Battlefield.BattleWatch.Install(harmony);
        }
        catch (Exception e) { Log.LogError($"No voices, the game goes on without them: {e}"); }
    }

    private string Packs => Path.Combine(Path.GetDirectoryName(Info.Location), "packs");

    private void Start()
    {
        try { Battlefield.Callsigns.Install(new Harmony(Info.Metadata.GUID + ".callsigns"), Packs); }
        catch (Exception e) { Log.LogError($"Overwatch names aircraft by their role: {e}"); }
        try { Battlefield.PilotVoices.Install(new Harmony(Info.Metadata.GUID + ".pilots"), Packs); }
        catch (Exception e) { Log.LogError($"Overwatch's pilots keep its own voices: {e}"); }
        try { Battlefield.CrewVoices.Install(new Harmony(Info.Metadata.GUID + ".crews"), Packs); }
        catch (Exception e) { Log.LogError($"Overwatch's ground crews and towers keep its own voices: {e}"); }
        try { Battlefield.ShipCalls.Install(new Harmony(Info.Metadata.GUID + ".ships")); }
        catch (Exception e) { Log.LogError($"Overwatch's ships report every hit: {e}"); }
        try { Battlefield.RtsWatch.Install(); }
        catch (Exception e) { Log.LogError($"Nobody answers orders in the RTS mode: {e}"); }
        try { Battlefield.SquadWatch.Install(); }
        catch (Exception e) { Log.LogError($"Squads of soldiers report nothing: {e}"); }
        try { Battlefield.DroneWatch.Install(); }
        catch (Exception e) { Log.LogError($"The drones don't report on the radio: {e}"); }
    }

    private void Update()
    {
        try
        {
            Speech.Update(this);
            Events.Update();
        }
        catch (Exception e) { Speech.GiveUp(e); }
        Battlefield.Tell.Guard(Battlefield.DroneWatch.Update);
        Battlefield.Tell.Guard(Battlefield.BattleWatch.Update); // on its own: a story goes on without the reactions
    }
}

/// <summary>How much of the talk that belongs to no story is wanted.</summary>
public enum Amount
{
    Off,
    Low,
    Normal
}
