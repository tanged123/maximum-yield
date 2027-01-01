using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TakeoffMusic;

/// <summary>
/// Chooses the takeoff music per aircraft. The swap happens when the game asks for the track, so the aircraft
/// mods' files and data stay untouched and a changed setting applies at the next takeoff. Only aircraft that come
/// without any track are given one.
/// </summary>
[BepInPlugin("compat.takeoffmusic", "Takeoff Music", "1.3.2")]
public sealed class Plugin : BaseUnityPlugin
{
    private static readonly Dictionary<string, ConfigEntry<string>> Settings = new Dictionary<string, ConfigEntry<string>>();
    private static ConfigFile config;
    private static ManualLogSource log;
    private static Aircraft checking;

    private void Awake()
    {
        Init(Config, Logger);
        Patch(new Harmony("compat.takeoffmusic"));
        SceneManager.sceneLoaded += (_, _) => AddSettings();
    }

    internal static void Init(ConfigFile file, ManualLogSource logger)
    {
        config = file;
        log = logger;
    }

    internal static void Patch(Harmony harmony)
    {
        // The game starts takeoff music inside CheckRadarAlt. Going by that and not by the aircraft's music field
        // also covers mods that hand the game another clip there, as the J-20 does.
        harmony.Patch(AccessTools.Method(typeof(Aircraft), nameof(Aircraft.CheckRadarAlt)),
            prefix: new HarmonyMethod(typeof(Plugin), nameof(EnterTakeoffCheck)),
            finalizer: new HarmonyMethod(typeof(Plugin), nameof(LeaveTakeoffCheck)));
        harmony.Patch(AccessTools.Method(typeof(MusicManager), nameof(MusicManager.CrossFadeMusic)),
            prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeCrossFade)) { priority = Priority.First });
    }

    /// <summary>Aircraft mods register at different times, so this runs on every scene and adds what is new.</summary>
    internal static void AddSettings()
    {
        try
        {
            if (Encyclopedia.Lookup == null)
                return;
            int before = Settings.Count;
            foreach (AircraftDefinition aircraft in Encyclopedia.Lookup.Values.OfType<AircraftDefinition>().ToList())
            {
                Tracks.FillSilent(aircraft);
                SettingFor(aircraft);
            }
            if (Settings.Count > before)
                log.LogInfo($"{Settings.Count} aircraft; other music on: " + string.Join(", ",
                    Settings.Where(s => s.Value.Value != Tracks.Original).Select(s => $"{s.Key} ({s.Value.Value})")));
        }
        catch (Exception e)
        {
            log.LogWarning($"Could not list the aircraft: {e.Message}");
        }
    }

    private static ConfigEntry<string> SettingFor(AircraftDefinition aircraft)
    {
        string key = aircraft.jsonKey;
        if (string.IsNullOrEmpty(key))
            return null;
        if (!Settings.TryGetValue(key, out ConfigEntry<string> setting))
        {
            setting = config.Bind("Takeoff music", Clean(key), Tracks.DefaultFor(key), new ConfigDescription(
                $"Music when the {aircraft.unitName} takes off. Original is the aircraft's own track, None is silence, "
                + "the others are the game's own tracks, named after their aircraft. Applies at the next takeoff.",
                new AcceptableValueList<string>(Tracks.Choices)));
            Settings[key] = setting;
        }
        return setting;
    }

    /// <summary>BepInEx refuses these characters in a setting's name.</summary>
    private static string Clean(string key) =>
        string.Join("_", key.Split('=', '\n', '\t', '\\', '"', '\'', '[', ']')).Trim();

    private static void EnterTakeoffCheck(Aircraft __instance) => checking = __instance;

    private static void LeaveTakeoffCheck() => checking = null;

    private static bool BeforeCrossFade(ref AudioClip audioClip)
    {
        // No clip means the wheels were already up; the game plays nothing then.
        if (checking is null || audioClip is null)
            return true;
        try
        {
            return Choose(checking.definition, ref audioClip);
        }
        catch (Exception e)
        {
            log.LogWarning($"Kept the original track: {e.Message}");
            return true;
        }
    }

    /// <summary>Swaps an aircraft's takeoff clip for the chosen one. False means play nothing.</summary>
    internal static bool Choose(AircraftDefinition definition, ref AudioClip clip)
    {
        string track = SettingFor(definition)?.Value ?? Tracks.Original;
        if (track == Tracks.None)
            return false;
        if (track == Tracks.Original)
            return true;
        AudioClip replacement = Tracks.Find(track);
        if (replacement is null)
            log.LogWarning($"The game has no track for {track}; kept the original.");
        else
            clip = replacement;
        return true;
    }
}
