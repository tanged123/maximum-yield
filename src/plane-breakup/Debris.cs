using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PlaneBreakup;

/// <summary>
/// In the game, 8 to 43 parts of an aircraft throw a cloud of fragments when they break off. Some mods left that out. Their heavier
/// parts get the game's fragments here, in the size the game gives to parts of that weight.
/// </summary>
internal static class Debris
{
    /// <summary>The aircraft whose mods give no part any debris, or only three, by the game's keys. Other mods throw their own, some from code.</summary>
    internal static readonly HashSet<string> Without = new HashSet<string>(StringComparer.Ordinal)
    {
        "B52J", "Eroge_J36_Yulong", "Aryx_F16M_KingViper", "Aryx_LightFighter1", "Aryx_PropAttacker1", "Aryx_CargoPlane1",
        "PB22Trident", "kestrel", "OH58D_Kiowa", "AH16N_LittleOwl", "PWMK1",
    };

    /// <summary>The game's own parts with less than this share of the aircraft's weight throw nothing.</summary>
    private const float LeastShare = .01f;
    private const int MostParts = 24, Enough = 8;

    /// <summary>The game's fragments, and the lightest part in kilograms that throws each.</summary>
    internal static readonly (string name, float from)[] Sizes = { ("fragments_large", 4000f), ("fragments_med", 600f), ("fragments_small", 0f) };

    /// <summary>Aircraft of the game that together have all three.</summary>
    private static readonly string[] Donors = { "CAS1", "EW1", "CargoJet1" };

    private static readonly AccessTools.FieldRef<UnitPart, GameObject[]> thrown = AccessTools.FieldRefAccess<UnitPart, GameObject[]>("disintegrationEffects");
    private static Dictionary<string, GameObject> fragments;

    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void AfterAwake(Aircraft __instance)
    {
        if (__instance.definition != null && Without.Contains(__instance.definition.jsonKey)) Plugin.Try(__instance.definition.jsonKey, () => Add(__instance));
    }

    private static string Add(Aircraft aircraft)
    {
        AeroPart[] parts = aircraft.GetComponentsInChildren<AeroPart>(true);
        // A newer version of the mod may bring its own.
        if (parts.Count(part => thrown(part)?.Length > 0) >= Enough) return "has debris of its own by now";
        fragments ??= Find();
        AeroPart[] chosen = Choose(parts, part => part.mass, part => part.transform == aircraft.transform || part.GetComponent<ControlSurface>() != null || thrown(part)?.Length > 0);
        foreach (AeroPart part in chosen) thrown(part) = new[] { fragments[SizeOf(part.mass)] };
        return $"{chosen.Length} of {parts.Length} parts throw debris now";
    }

    /// <summary>The heaviest parts, down to a hundredth of the aircraft.</summary>
    internal static T[] Choose<T>(T[] parts, Func<T, float> mass, Func<T, bool> leaveOut)
    {
        float least = parts.Sum(mass) * LeastShare;
        return parts.Where(part => mass(part) >= least && !leaveOut(part)).OrderByDescending(mass).Take(MostParts).ToArray();
    }

    internal static string SizeOf(float mass) => Sizes.First(size => mass >= size.from).name;

    private static Dictionary<string, GameObject> Find()
    {
        var found = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        foreach (string donor in Donors)
        {
            if (!Encyclopedia.Lookup.TryGetValue(donor, out UnitDefinition definition) || definition.unitPrefab == null) continue;
            foreach (GameObject effect in definition.unitPrefab.GetComponentsInChildren<UnitPart>(true).SelectMany(part => thrown(part) ?? Array.Empty<GameObject>()))
                if (effect != null) found[effect.name] = effect;
        }
        string missing = Sizes.Select(size => size.name).FirstOrDefault(name => !found.ContainsKey(name));
        return missing == null ? found : throw new InvalidOperationException($"the game has no {missing}");
    }
}
