using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LiveryPack;

/// <summary>
/// Gives the aircraft that the computer launches a military livery that suits the land around their airbase, where the game takes any
/// of the aircraft's own. Each type wears one livery per side and kind of land for the whole match, like a real squadron. That also
/// keeps memory down, since a livery's picture is loaded once however many aircraft wear it.
/// </summary>
/// <remarks>Aces and the aircraft that a mission places don't come this way and keep theirs.</remarks>
[HarmonyPatch(typeof(Airbase), nameof(Airbase.TrySpawnAircraft))]
internal static class AiLiveries
{
    internal static bool On;

    /// <summary>Only these files are considered. The player's other liveries may be anything.</summary>
    private static Dictionary<string, Theme> files;
    private static readonly Dictionary<(AircraftDefinition, string, Land), LiveryKey?> worn = new Dictionary<(AircraftDefinition, string, Land), LiveryKey?>();
    private static MapSettings match;

    [HarmonyPrefix, HarmonyPriority(Priority.Last)]
    private static void BeforeLaunch(Airbase __instance, Player player, AircraftDefinition definition, ref LiveryKey livery)
    {
        if (!On || player != null || livery.Type != LiveryKey.KeyType.Builtin || (GameManager.gameState != GameState.SinglePlayer && GameManager.gameState != GameState.Multiplayer)) return;
        try
        {
            MapSettings map = NetworkSceneSingleton<LevelInfo>.i.LoadedMapSettings;
            if (match != map)
            {
                match = map;
                worn.Clear();
            }
            string side = __instance.CurrentHQ == null ? "" : __instance.CurrentHQ.faction.factionName;
            var key = (definition, side, LandAround(__instance, map));
            if (!worn.TryGetValue(key, out LiveryKey? choice)) worn.Add(key, choice = Choose(definition, side, key.Item3));
            if (choice != null) livery = choice.Value;
        }
        catch (Exception problem)
        {
            On = false;
            Plugin.Log.LogWarning("The computer's aircraft keep the game's choice of livery: " + problem);
        }
    }

    private static LiveryKey? Choose(AircraftDefinition aircraft, string side, Land land)
    {
        files = files ?? AiPaint.Read(Plugin.Resource("ai-liveries.txt"));
        var options = new List<(LiveryKey Key, string Label)>();
        LoadoutSelector.GetLiveryOptions(options, aircraft, side, true);
        var known = new List<(LiveryKey Key, string Label, Theme Theme)>();
        foreach ((LiveryKey key, string label) in options)
        {
            if (AiPaint.OtherSide(label, key.AppDataName, side)) continue;
            if (key.Type == LiveryKey.KeyType.Builtin) known.Add((key, label, AiPaint.ThemeOf(label)));
            else if (files.TryGetValue(key.Type == LiveryKey.KeyType.Workshop ? key.Id.ToString() : key.AppDataName, out Theme theme)) known.Add((key, label, theme));
        }
        int pick = AiPaint.Pick(known.Select(option => option.Theme).ToList(), land, Random.value);
        if (pick < 0) return null;
        Plugin.Log.LogInfo($"AI livery: {side} {aircraft.unitName} over {land} wears \"{known[pick].Label}\" ({known[pick].Theme}, one of {known.Count}).");
        return known[pick].Key;
    }

    private static Land LandAround(Airbase airbase, MapSettings map)
    {
        if (airbase.AttachedAirbase) return Land.Sea;
        Land? named = map.MapDetails == null ? null : AiPaint.LandOf(map.MapDetails.JsonKey.Path);
        if (named != null) return named.Value;
        Color sum = Color.clear;
        const int Around = 8;
        const float Near = 3000f;
        for (int i = 0; i < Around; i++)
        {
            float angle = i * 2f * Mathf.PI / Around;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Near;
            sum += map.GetTerrainColorAtCoordinate((airbase.center.position + offset).ToGlobalPosition());
        }
        return AiPaint.LandOf(sum.r / Around, sum.g / Around, sum.b / Around);
    }
}
