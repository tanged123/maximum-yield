using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>Both hangars are full of Q-4D armed for aircraft: 48 of them. Without this the mod's own settings fill them.</summary>
internal static class Hangars
{
    private const string Drone = "UCAV1", Kit = "Air patrol";

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay));
        harmony.Patch(Mod.Method("Palisade", "Embark"), prefix: new HarmonyMethod(typeof(Hangars), nameof(BeforeEmbark)));
    }

    private static bool BeforeEmbark(Component __instance)
    {
        try
        {
            int kind = Array.IndexOf((string[])Mod.Field("Wing", "Types").GetValue(null), Drone);
            if (kind < 0 || !Encyclopedia.Lookup.TryGetValue(Drone, out UnitDefinition drone)) throw new KeyNotFoundException(Drone);
            int kit = KitOf((AircraftDefinition)drone);
            foreach (object bay in Ship.Bays(__instance)) Bay.Fill(bay, kind, kit);
            return false;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The AC-91's hangars don't get our drones, so the mod's own settings fill them: {e}");
            return true;
        }
    }

    /// <summary>The number of the mod's loadout for air combat, or 0 for the usual one.</summary>
    private static int KitOf(AircraftDefinition drone)
    {
        int count = (int)Mod.Method("Presets", "Count").Invoke(null, new object[] { drone });
        for (int i = 0; i < count; i++)
            if ((string)Mod.Method("Presets", "Name").Invoke(null, new object[] { drone, i }) == Kit) return i;
        return 0;
    }
}
